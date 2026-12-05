using System.Security.Cryptography;
using System.Text.Json;
using MySqlConnector;

internal static class MissionRewardEndpoints
{
    public static void MapMissionRewards(this WebApplication app)
    {
        app.MapPost("/v1/missions/start", async (HttpRequest request, MissionStart input,
            IConfiguration config, CancellationToken ct) =>
        {
            if (!ValidRunId(input.RunId) || input.MissionId is < 1 or > 3)
                return Results.BadRequest(new { error = "invalid_mission" });
            try
            {
                await using var db = await Open(config, ct);
                var account = await AccountId(db, request, ct);
                if (account == null) return Results.Unauthorized();
                await using var tx = await db.BeginTransactionAsync(ct);
                await using (var hostLock = new MySqlCommand(
                    "SELECT account_id FROM player_profiles WHERE account_id = @account FOR UPDATE", db, tx))
                {
                    hostLock.Parameters.AddWithValue("@account", account);
                    if (await hostLock.ExecuteScalarAsync(ct) == null) return Results.Unauthorized();
                }
                await using (var active = new MySqlCommand(
                    "SELECT COUNT(*) FROM mission_runs WHERE host_account_id = @account " +
                    "AND finished_at IS NULL AND started_at > UTC_TIMESTAMP() - INTERVAL 45 MINUTE " +
                    "AND run_id <> @run", db, tx))
                {
                    active.Parameters.AddWithValue("@account", account);
                    active.Parameters.AddWithValue("@run", input.RunId);
                    if (Convert.ToInt32(await active.ExecuteScalarAsync(ct)) != 0)
                        return Results.Conflict(new { error = "active_run_exists" });
                }
                await using (var create = new MySqlCommand(
                    "INSERT INTO mission_runs (run_id, host_account_id, mission_id, started_at) " +
                    "VALUES (@run, @host, @mission, UTC_TIMESTAMP()) " +
                    "ON DUPLICATE KEY UPDATE run_id = run_id", db, tx))
                {
                    create.Parameters.AddWithValue("@run", input.RunId);
                    create.Parameters.AddWithValue("@host", account);
                    create.Parameters.AddWithValue("@mission", input.MissionId);
                    await create.ExecuteNonQueryAsync(ct);
                }
                await using (var check = new MySqlCommand(
                    "SELECT host_account_id, mission_id FROM mission_runs WHERE run_id = @run FOR UPDATE", db, tx))
                {
                    check.Parameters.AddWithValue("@run", input.RunId);
                    await using var reader = await check.ExecuteReaderAsync(ct);
                    if (!await reader.ReadAsync(ct) || reader.GetString(0) != account ||
                        Convert.ToInt32(reader.GetValue(1)) != input.MissionId)
                        return Results.Conflict(new { error = "run_id_in_use" });
                }
                await using (var join = new MySqlCommand(
                    "INSERT IGNORE INTO mission_participants (run_id, account_id, joined_at) " +
                    "VALUES (@run, @account, UTC_TIMESTAMP())", db, tx))
                {
                    join.Parameters.AddWithValue("@run", input.RunId);
                    join.Parameters.AddWithValue("@account", account);
                    await join.ExecuteNonQueryAsync(ct);
                }
                await tx.CommitAsync(ct);
                return Results.Ok(new { runId = input.RunId });
            }
            catch (Exception e) when (StorageError(e))
            {
                app.Logger.LogError(e, "Mission registration failed");
                return Results.Problem("Mission storage is unavailable.", statusCode: 503);
            }
        });

        app.MapPost("/v1/missions/{runId}/join", async (string runId, HttpRequest request,
            IConfiguration config, CancellationToken ct) =>
        {
            if (!ValidRunId(runId)) return Results.BadRequest(new { error = "invalid_run" });
            try
            {
                await using var db = await Open(config, ct);
                var account = await AccountId(db, request, ct);
                if (account == null) return Results.Unauthorized();
                await using var tx = await db.BeginTransactionAsync(ct);
                await using (var run = new MySqlCommand(
                    "SELECT finished_at, TIMESTAMPDIFF(SECOND, started_at, UTC_TIMESTAMP()) " +
                    "FROM mission_runs WHERE run_id = @run FOR UPDATE", db, tx))
                {
                    run.Parameters.AddWithValue("@run", runId);
                    await using var reader = await run.ExecuteReaderAsync(ct);
                    if (!await reader.ReadAsync(ct)) return Results.NotFound();
                    if (!reader.IsDBNull(0) || Convert.ToInt32(reader.GetValue(1)) > 300)
                        return Results.Conflict(new { error = "roster_closed" });
                }
                await using (var count = new MySqlCommand(
                    "SELECT COUNT(*) FROM mission_participants WHERE run_id = @run", db, tx))
                {
                    count.Parameters.AddWithValue("@run", runId);
                    if (Convert.ToInt32(await count.ExecuteScalarAsync(ct)) >= 4)
                    {
                        await using var existing = new MySqlCommand(
                            "SELECT COUNT(*) FROM mission_participants WHERE run_id = @run " +
                            "AND account_id = @account", db, tx);
                        existing.Parameters.AddWithValue("@run", runId);
                        existing.Parameters.AddWithValue("@account", account);
                        if (Convert.ToInt32(await existing.ExecuteScalarAsync(ct)) == 0)
                            return Results.Conflict(new { error = "party_full" });
                    }
                }
                await using (var join = new MySqlCommand(
                    "INSERT IGNORE INTO mission_participants (run_id, account_id, joined_at) " +
                    "VALUES (@run, @account, UTC_TIMESTAMP())", db, tx))
                {
                    join.Parameters.AddWithValue("@run", runId);
                    join.Parameters.AddWithValue("@account", account);
                    await join.ExecuteNonQueryAsync(ct);
                }
                await tx.CommitAsync(ct);
                return Results.Ok(new { runId });
            }
            catch (Exception e) when (StorageError(e))
            {
                app.Logger.LogError(e, "Mission participant registration failed");
                return Results.Problem("Mission storage is unavailable.", statusCode: 503);
            }
        });

        app.MapPost("/v1/missions/{runId}/finish", async (string runId, HttpRequest request,
            MissionFinish input, IConfiguration config, CancellationToken ct) =>
        {
            if (!ValidRunId(runId) || input.Phase is not (6 or 7 or 10) ||
                input.CompletedObjectives is < 0 or > 2 ||
                !float.IsFinite(input.RouteProgress) || input.RouteProgress is < 0f or > 1f ||
                input.Phase == 6 && input.RouteProgress < .99f)
                return Results.BadRequest(new { error = "invalid_result" });
            try
            {
                await using var db = await Open(config, ct);
                var account = await AccountId(db, request, ct);
                if (account == null) return Results.Unauthorized();
                await using var tx = await db.BeginTransactionAsync(ct);
                await using (var run = new MySqlCommand(
                    "SELECT host_account_id, phase, " +
                    "TIMESTAMPDIFF(SECOND, started_at, UTC_TIMESTAMP()) " +
                    "FROM mission_runs WHERE run_id = @run FOR UPDATE", db, tx))
                {
                    run.Parameters.AddWithValue("@run", runId);
                    await using var reader = await run.ExecuteReaderAsync(ct);
                    if (!await reader.ReadAsync(ct)) return Results.NotFound();
                    if (reader.GetString(0) != account) return Results.StatusCode(403);
                    if (!reader.IsDBNull(1))
                        return Results.Conflict(new { error = "result_already_recorded" });
                    var minimumSeconds = input.Phase == 6
                        ? Math.Max(0, config.GetValue<int?>("Missions:MinimumCompletionSeconds") ?? 600)
                        : input.Phase == 10 && input.RouteProgress >= .5f
                            ? Math.Max(0, config.GetValue<int?>("Missions:MinimumEscapeSeconds") ?? 240)
                            : 0;
                    if (Convert.ToInt32(reader.GetValue(2)) < minimumSeconds)
                        return Results.Conflict(new { error = "mission_too_short" });
                }
                await using (var finish = new MySqlCommand(
                    "UPDATE mission_runs SET phase = @phase, completed_objectives = @objectives, " +
                    "route_progress = @progress, finished_at = UTC_TIMESTAMP() WHERE run_id = @run", db, tx))
                {
                    finish.Parameters.AddWithValue("@run", runId);
                    finish.Parameters.AddWithValue("@phase", input.Phase);
                    finish.Parameters.AddWithValue("@objectives", input.CompletedObjectives);
                    finish.Parameters.AddWithValue("@progress", input.RouteProgress);
                    await finish.ExecuteNonQueryAsync(ct);
                }
                var participants = new List<string>();
                await using (var roster = new MySqlCommand(
                    "SELECT account_id FROM mission_participants WHERE run_id = @run ORDER BY account_id", db, tx))
                {
                    roster.Parameters.AddWithValue("@run", runId);
                    await using var reader = await roster.ExecuteReaderAsync(ct);
                    while (await reader.ReadAsync(ct)) participants.Add(reader.GetString(0));
                }
                var credits = RewardCredits(input);
                foreach (var participant in participants)
                {
                    ProfileProgress? progress;
                    await using (var load = new MySqlCommand(
                        "SELECT progress_json FROM player_profiles WHERE account_id = @account FOR UPDATE", db, tx))
                    {
                        load.Parameters.AddWithValue("@account", participant);
                        var json = await load.ExecuteScalarAsync(ct) as string;
                        progress = json == null ? null : JsonSerializer.Deserialize<ProfileProgress>(json);
                    }
                    if (progress == null) throw new InvalidOperationException("Participant profile is missing.");
                    var paidIds = (progress.PaidMissionIds ?? Array.Empty<string>()).ToList();
                    if (!paidIds.Contains(runId, StringComparer.Ordinal)) paidIds.Add(runId);
                    if (paidIds.Count > 64) paidIds.RemoveRange(0, paidIds.Count - 64);
                    progress = progress with
                    {
                        Credits = Math.Min(1000000, (progress.Credits ?? 30) + credits),
                        Level = Math.Min(20, progress.Level + (input.Phase == 6 ? 1 : 0)),
                        WalletVersion = 1,
                        PaidMissionIds = paidIds.ToArray()
                    };
                    await using (var save = new MySqlCommand(
                        "UPDATE player_profiles SET progress_json = @progress WHERE account_id = @account", db, tx))
                    {
                        save.Parameters.AddWithValue("@progress", JsonSerializer.Serialize(progress));
                        save.Parameters.AddWithValue("@account", participant);
                        await save.ExecuteNonQueryAsync(ct);
                    }
                    await using (var receipt = new MySqlCommand(
                        "INSERT INTO mission_rewards (run_id, account_id, credits, level_awarded, paid_at) " +
                        "VALUES (@run, @account, @credits, @level, UTC_TIMESTAMP())", db, tx))
                    {
                        receipt.Parameters.AddWithValue("@run", runId);
                        receipt.Parameters.AddWithValue("@account", participant);
                        receipt.Parameters.AddWithValue("@credits", credits);
                        receipt.Parameters.AddWithValue("@level", input.Phase == 6);
                        await receipt.ExecuteNonQueryAsync(ct);
                    }
                }
                await tx.CommitAsync(ct);
                return Results.Ok(new { runId, participants = participants.Count, credits });
            }
            catch (Exception e) when (StorageError(e))
            {
                app.Logger.LogError(e, "Mission settlement failed");
                return Results.Problem("Mission settlement is unavailable.", statusCode: 503);
            }
        });

        app.MapGet("/v1/missions/{runId}/reward", async (string runId, HttpRequest request,
            IConfiguration config, CancellationToken ct) =>
        {
            if (!ValidRunId(runId)) return Results.BadRequest(new { error = "invalid_run" });
            try
            {
                await using var db = await Open(config, ct);
                var account = await AccountId(db, request, ct);
                if (account == null) return Results.Unauthorized();
                await using var command = new MySqlCommand(
                    "SELECT r.credits, r.level_awarded, p.progress_json FROM mission_rewards r " +
                    "JOIN player_profiles p ON p.account_id = r.account_id " +
                    "WHERE r.run_id = @run AND r.account_id = @account", db);
                command.Parameters.AddWithValue("@run", runId);
                command.Parameters.AddWithValue("@account", account);
                await using var reader = await command.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct)) return Results.Accepted();
                return Results.Ok(new MissionRewardReceipt(runId, account,
                    Convert.ToInt32(reader.GetValue(0)),
                    reader.GetBoolean(1), JsonSerializer.Deserialize<ProfileProgress>(reader.GetString(2))!));
            }
            catch (Exception e) when (StorageError(e))
            {
                app.Logger.LogError(e, "Mission reward lookup failed");
                return Results.Problem("Mission reward is unavailable.", statusCode: 503);
            }
        });
    }

    private static int RewardCredits(MissionFinish result) => result.Phase switch
    {
        6 => 20 + result.CompletedObjectives * 6,
        10 when result.RouteProgress >= .5f => (int)MathF.Floor(result.RouteProgress * 8),
        _ => 0
    };

    private static bool ValidRunId(string? id) => Guid.TryParseExact(id, "N", out _);

    private static bool StorageError(Exception e) => e is MySqlException or InvalidOperationException or
        TimeoutException or JsonException;

    private static async Task<MySqlConnection> Open(IConfiguration config, CancellationToken ct)
    {
        var connection = config["Database:ConnectionString"];
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Database is not configured.");
        var db = new MySqlConnection(connection);
        await db.OpenAsync(ct);
        return db;
    }

    private static async Task<string?> AccountId(MySqlConnection db, HttpRequest request, CancellationToken ct)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var token = header[7..].Trim();
        if (token.Length != 64 || !token.All(Uri.IsHexDigit)) return null;
        var hash = Convert.ToHexString(SHA256.HashData(Convert.FromHexString(token)));
        await using var command = new MySqlCommand(
            "SELECT account_id FROM player_profiles WHERE token_hash = UNHEX(@hash) " +
            "UNION ALL SELECT account_id FROM account_sessions WHERE token_hash = UNHEX(@hash) " +
            "AND expires_at > UTC_TIMESTAMP() LIMIT 1", db);
        command.Parameters.AddWithValue("@hash", hash);
        return await command.ExecuteScalarAsync(ct) as string;
    }

    private sealed record MissionStart(string RunId, int MissionId);
    private sealed record MissionFinish(int Phase, int CompletedObjectives, float RouteProgress);
    private sealed record MissionRewardReceipt(string RunId, string AccountId, int Credits, bool LevelAwarded,
        ProfileProgress Progress);
}

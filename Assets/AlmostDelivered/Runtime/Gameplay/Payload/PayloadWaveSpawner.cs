using System;
using System.Collections.Generic;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Networking;
using AlmostDelivered.Presentation;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Payload
{
    public enum CommanderWaveKind { Travel, Checkpoint, Recon, Random }

    public sealed class CommanderWaveDebugSnapshot
    {
        public CommanderWaveKind Kind { get; }
        public int SequenceId { get; }
        public int Budget { get; }
        public int Spent { get; }
        public int ScoutCount { get; }
        public IReadOnlyList<MissionMobArchetype> Units { get; }

        public CommanderWaveDebugSnapshot(CommanderWaveKind kind, int sequenceId,
            int budget, int spent, MissionMobArchetype[] units, int scoutCount = 0)
        {
            Kind = kind;
            SequenceId = sequenceId;
            Budget = budget;
            Spent = spent;
            ScoutCount = scoutCount;
            Units = Array.AsReadOnly((MissionMobArchetype[])(units ??
                Array.Empty<MissionMobArchetype>()).Clone());
        }
    }

    public sealed class PayloadWaveSpawner : MonoBehaviour
    {
        public const int RecoveryWaveId = 0;
        public const int PreplacedSentryWaveId = -2000;
        public const int SideCommanderWaveId = -3001;
        public const int SideCommanderEnemyId = -3001001;
        private const int ActivationSequenceBase = 900;
        private static readonly int[] CheckpointWaveCounts = { 10, 14, 18 };

        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform cargoTarget;
        [SerializeField] private GameObject projectileTemplate;
        [SerializeField] private GameObject meleeVisualPrefab;
        [SerializeField] private GameObject rangedVisualPrefab;
        [SerializeField] private GameObject shieldVisualPrefab;
        [SerializeField] private GameObject commanderVisualPrefab;
        [SerializeField] private GameObject chargerVisualPrefab;
        [SerializeField] private GameObject cargoSaboteurVisualPrefab;
        [SerializeField] private Transform[] spawnAnchors = Array.Empty<Transform>();
        [SerializeField] private int missionSeed;
        [SerializeField] private int planetId = MissionPlanetCatalog.CivicWorld;
        [SerializeField, Min(1)] private int activeCap = 18;
        private float enemyHealthMultiplier = 1f;
        private MissionCommanderDirector commander;
        private MissionMinimap minimap;
        private Rect reinforcementBounds;

        private readonly Queue<PendingEnemy> pending = new Queue<PendingEnemy>();
        private readonly Dictionary<int, MissionMobController> living = new Dictionary<int, MissionMobController>();
        private readonly HashSet<int> checkpointEnemyIds = new HashSet<int>();
        private readonly HashSet<int> recoveryEnemyIds = new HashSet<int>();
        private readonly HashSet<int> preplacedSentryIds = new HashSet<int>();
        private readonly List<CommanderWaveDebugSnapshot> commanderWaveHistory =
            new List<CommanderWaveDebugSnapshot>();
        private int activeCheckpointWaveId = -1;
        private bool shuttingDown;
        private Transform extractionRallyTarget;

        public IReadOnlyCollection<MissionMobController> LivingEnemies => living.Values;
        public int ActiveCount => living.Count;
        public int CargoAssaultCount
        {
            get
            {
                var count = 0;
                foreach (var enemy in living.Values)
                    if (enemy != null && !enemy.IsDefeated &&
                        enemy.WaveId != RecoveryWaveId &&
                        enemy.WaveId != PreplacedSentryWaveId &&
                        enemy.WaveId != SideCommanderWaveId)
                        count++;
                return count;
            }
        }
        public int PendingCount => pending.Count;
        public int ActiveCap => activeCap;
        public float EnemyHealthMultiplier => enemyHealthMultiplier;
        public int PlanetId => planetId;
        public IReadOnlyList<CommanderWaveDebugSnapshot> RecentCommanderWaves => commanderWaveHistory;
        public CommanderWaveDebugSnapshot LastCommanderWave => commanderWaveHistory.Count > 0
            ? commanderWaveHistory[commanderWaveHistory.Count - 1] : null;

        public MissionMobController FindEnemy(int id) => living.TryGetValue(id, out var enemy) ? enemy : null;

        public NetworkEnemyState[] CaptureNetworkEnemies()
        {
            var result = new List<NetworkEnemyState>(living.Count);
            foreach (var pair in living)
            {
                var enemy = pair.Value;
                if (enemy == null || enemy.IsDefeated) continue;
                var health = enemy.GetComponent<ActorHealth>();
                if (health == null) continue;
                result.Add(new NetworkEnemyState
                {
                    id = pair.Key,
                    waveId = enemy.WaveId,
                    archetype = (int)enemy.Definition.Archetype,
                    position = enemy.transform.position,
                    rotation = enemy.transform.rotation,
                    health = health.CurrentHealth,
                    maximumHealth = health.MaxHealth
                });
            }
            return result.ToArray();
        }

        public void ApplyNetworkEnemies(NetworkEnemyState[] states)
        {
            if (!NetworkSession.IsClientOnly || states == null) return;
            var present = new HashSet<int>();
            foreach (var state in states)
            {
                if (!Enum.IsDefined(typeof(MissionMobArchetype), state.archetype) ||
                    !present.Add(state.id)) continue;
                if (!living.TryGetValue(state.id, out var enemy) || enemy == null)
                {
                    var definition = MissionMobDefinition.For((MissionMobArchetype)state.archetype);
                    enemy = CreateEnemy(new PendingEnemy(state.waveId, state.id, definition,
                        state.position, false, default, state.rotation * Vector3.forward));
                    living[state.id] = enemy;
                    enemy.enabled = false;
                    var ranged = enemy.GetComponent<RangedAttackController>();
                    if (ranged != null) ranged.enabled = false;
                    var controller = enemy.GetComponent<CharacterController>();
                    if (controller != null) controller.enabled = false;
                    enemy.GetComponent<ActorHealth>()?.SetNetworkReplica(true);
                }
                enemy.transform.SetPositionAndRotation(state.position, state.rotation);
                enemy.GetComponent<ActorHealth>()?.ApplyNetworkSnapshot(state.health, state.maximumHealth);
            }

            var removed = new List<int>();
            foreach (var pair in living)
                if (!present.Contains(pair.Key)) removed.Add(pair.Key);
            foreach (var id in removed)
            {
                var enemy = living[id];
                living.Remove(id);
                if (enemy != null) Destroy(enemy.gameObject);
            }
        }

        public void SetCommander(MissionCommanderDirector director) => commander = director;

        public void SetPlanet(int missionPlanetId)
        {
            planetId = MissionPlanetCatalog.IsValidId(missionPlanetId)
                ? missionPlanetId : MissionPlanetCatalog.CivicWorld;
        }

        public void SetEnemyHealthMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f)
                throw new ArgumentOutOfRangeException(nameof(multiplier));
            enemyHealthMultiplier = multiplier;
        }

        public static int WaveCountFor(int checkpointIndex, bool finalWave)
        {
            return finalWave
                ? 22
                : CheckpointWaveCounts[Mathf.Clamp(checkpointIndex, 0, CheckpointWaveCounts.Length - 1)];
        }

        public static int ActivationWaveId(int waveIndex)
        {
            return -(ActivationSequenceBase + Mathf.Max(0, waveIndex) + 1);
        }

        public event Action<int, IReadOnlyCollection<int>> WaveStarted;
        public event Action<int, int> EnemyRemoved;

        public void ConfigureCargoTarget(Transform cargo)
        {
            cargoTarget = cargo;
        }

        public void ConfigureReinforcementVisibility(MissionMinimap map, Rect bounds)
        {
            minimap = map;
            reinforcementBounds = bounds;
        }

        public bool TryResolveReinforcementPosition(Vector3 intended, int enemyId,
            out Vector3 position)
        {
            if (minimap != null) return TryPlaceOutsideMinimap(intended, enemyId, out position);
            position = intended;
            return true;
        }

        public void RallyToExtraction(Transform site)
        {
            if (site == null) return;
            extractionRallyTarget = site;
            foreach (var enemy in living.Values)
                if (enemy != null && !enemy.IsDefeated) enemy.ConfigureExtractionAssault(site);
        }

        public void Configure(
            Transform target,
            GameObject projectile,
            GameObject meleeVisual,
            GameObject rangedVisual,
            GameObject shieldVisual,
            GameObject commanderVisual,
            GameObject chargerVisual,
            Transform[] anchors,
            int seed,
            int maximumActiveEnemies,
            GameObject saboteurVisual = null)
        {
            playerTarget = target;
            projectileTemplate = projectile;
            meleeVisualPrefab = meleeVisual;
            rangedVisualPrefab = rangedVisual;
            shieldVisualPrefab = shieldVisual;
            commanderVisualPrefab = commanderVisual;
            chargerVisualPrefab = chargerVisual;
            cargoSaboteurVisualPrefab = saboteurVisual;
            spawnAnchors = anchors ?? Array.Empty<Transform>();
            missionSeed = seed;
            activeCap = Mathf.Max(1, maximumActiveEnemies);
            enemyHealthMultiplier = 1f;
            extractionRallyTarget = null;
            shuttingDown = false;
            commanderWaveHistory.Clear();
        }

        public void SpawnWave(int waveId, int checkpointIndex, bool finalWave)
        {
            if (activeCheckpointWaveId >= 0)
            {
                throw new InvalidOperationException("The previous payload wave is still active.");
            }

            MissionMobArchetype[] commanderPlan = null;
            var hasCommanderPlan = commander != null &&
                commander.TryPlanCheckpointGroup(waveId, finalWave, out commanderPlan);
            var count = hasCommanderPlan ? commanderPlan.Length : WaveCountFor(checkpointIndex, finalWave);
            var random = new System.Random(unchecked(missionSeed * 486187739 + waveId * 397 + checkpointIndex * 31));
            var anchor = ResolveAnchor(checkpointIndex);
            var identifiers = new int[count];
            var deployedTypes = new MissionMobArchetype[count];

            for (var index = 0; index < count; index++)
            {
                var archetype = hasCommanderPlan ? commanderPlan[index] :
                    SelectArchetype(random, finalWave, index);
                deployedTypes[index] = archetype;
                var enemyId = unchecked(waveId * 1000 + index + 1);
                identifiers[index] = enemyId;
                checkpointEnemyIds.Add(enemyId);
                pending.Enqueue(new PendingEnemy(
                    waveId,
                    enemyId,
                    MissionMobDefinition.For(archetype),
                    SpawnPosition(random, anchor)));
            }

            activeCheckpointWaveId = waveId;
            RecordCommanderWave(hasCommanderPlan ? CommanderWaveKind.Checkpoint : CommanderWaveKind.Random,
                waveId, hasCommanderPlan ? Mathf.Max(1, commander.WaveBudget.tokensPerWave) : 0,
                hasCommanderPlan
                    ? MissionCommanderAssaultPlanner.SpentTokens(deployedTypes, commander.WaveBudget) : 0,
                deployedTypes);
            WaveStarted?.Invoke(waveId, Array.AsReadOnly(identifiers));
            SpawnUntilCap();
        }

        public IReadOnlyCollection<int> SpawnRecoveryGuardGroup(
            Vector3 cargoPosition,
            int requestedCount,
            Rect missionBounds)
        {
            if (!IsFinite(cargoPosition) || requestedCount <= 0 || recoveryEnemyIds.Count > 0)
            {
                return Array.Empty<int>();
            }

            var count = Mathf.Max(0, requestedCount);
            var identifiers = new int[count];
            var random = new System.Random(unchecked(missionSeed * 486187739 + 17041));
            for (var index = 0; index < count; index++)
            {
                var enemyId = 101 + index;
                var guardPosition = RecoveryGuardPosition(
                    random,
                    cargoPosition,
                    index,
                    count,
                    missionBounds);
                identifiers[index] = enemyId;
                recoveryEnemyIds.Add(enemyId);
                pending.Enqueue(new PendingEnemy(
                    RecoveryWaveId,
                    enemyId,
                    MissionMobDefinition.For(SelectRecoveryArchetype(random, index)),
                    guardPosition,
                    true,
                    guardPosition,
                    guardPosition - cargoPosition));
            }

            SpawnUntilCap();
            return Array.AsReadOnly(identifiers);
        }

        public IReadOnlyCollection<int> SpawnPreplacedSentries(
            IReadOnlyList<Vector3> positions,
            IReadOnlyList<Vector3> facingDirections)
        {
            if (positions == null || positions.Count == 0 || preplacedSentryIds.Count > 0)
            {
                return Array.Empty<int>();
            }

            var random = new System.Random(unchecked(missionSeed * 486187739 + 29063));
            var identifiers = new List<int>(positions.Count);
            for (var index = 0; index < positions.Count; index++)
            {
                if (!IsFinite(positions[index]))
                {
                    continue;
                }

                var enemyId = unchecked(PreplacedSentryWaveId * 1000 - index - 1);
                var facing = facingDirections != null && index < facingDirections.Count
                    ? facingDirections[index]
                    : Vector3.forward;
                identifiers.Add(enemyId);
                preplacedSentryIds.Add(enemyId);
                pending.Enqueue(new PendingEnemy(
                    PreplacedSentryWaveId,
                    enemyId,
                    MissionMobDefinition.For(SelectRecoveryArchetype(random, index)),
                    positions[index],
                    true,
                    positions[index],
                    facing));
            }

            SpawnUntilCap();
            return identifiers.AsReadOnly();
        }

        public int SpawnSideCommanderGroup(Vector3 outpost)
        {
            if (!IsFinite(outpost)) return -1;
            for (var index = 0; index < 5; index++)
            {
                var angle = index * Mathf.PI * 2f / 5f;
                var position = index == 0
                    ? outpost
                    : outpost + new Vector3(Mathf.Cos(angle) * 4f, 0f, Mathf.Sin(angle) * 4f);
                var enemyId = SideCommanderEnemyId - index;
                var archetype = index == 0 ? MissionMobArchetype.CommanderBoss
                    : index % 2 == 0 ? MissionMobArchetype.Ranged : MissionMobArchetype.Melee;
                pending.Enqueue(new PendingEnemy(SideCommanderWaveId, enemyId,
                    MissionMobDefinition.For(archetype), position, true, position,
                    cargoTarget != null ? cargoTarget.position - position : Vector3.forward));
            }
            SpawnUntilCap();
            return SideCommanderEnemyId;
        }

        public void ReleaseSideCommanderGroup()
        {
            foreach (var enemy in living.Values)
                if (enemy != null && enemy.WaveId == SideCommanderWaveId && !enemy.IsDefeated)
                    enemy.ReleaseGuardPostToCargo(cargoTarget);
        }

        public bool SpawnTravelGroup(
            PayloadEscortEncounter encounter,
            Vector3 payloadPosition,
            Vector3 routeDirection,
            Rect missionBounds,
            float exclusionRadius,
            Camera visibilityCamera = null,
            bool forceCargoSaboteur = false,
            bool allowRecon = true,
            int bonusTokens = 0,
            int maximumCommanderUnits = 0)
        {
            if (encounter.GroupSize <= 0 || !IsFinite(payloadPosition))
            {
                return false;
            }

            if (allowRecon && commander != null &&
                commander.TryDeployRecon(encounter.SequenceId, payloadPosition, forceCargoSaboteur))
            {
                RecordCommanderWave(CommanderWaveKind.Recon, encounter.SequenceId,
                    Mathf.Max(1, commander.WaveBudget.tokensPerWave),
                    commander.LastReconDeployedCount * Mathf.Max(1, commander.WaveBudget.scoutCost),
                    null, commander.LastReconDeployedCount);
                return true;
            }

            var forward = HorizontalDirection(routeDirection, Vector3.forward);
            var right = new Vector3(forward.z, 0f, -forward.x);
            var random = new System.Random(unchecked(missionSeed * 486187739 + encounter.SequenceId * 397));
            var approach = ApproachDirection(encounter.Pattern, forward, right);
            var approachDistance = 18f + (float)random.NextDouble() * 6f;
            var minimumDistance = Mathf.Max(0f, exclusionRadius) + 2f;
            var includeCargoSaboteur = forceCargoSaboteur || encounter.SequenceId % 3 == 0;
            MissionMobArchetype[] plannedArchetypes = null;
            var hasCommanderPlan = commander != null &&
                                   commander.TryPlanTravelGroup(encounter, includeCargoSaboteur,
                                       maximumCommanderUnits > 0
                                           ? Mathf.Min(maximumCommanderUnits, Mathf.Max(1, 12 - CargoAssaultCount))
                                           : Mathf.Max(1, 12 - CargoAssaultCount), bonusTokens,
                                       out plannedArchetypes);
            var groupSize = hasCommanderPlan ? plannedArchetypes.Length : encounter.GroupSize;
            var travelGroup = new List<PendingEnemy>(groupSize);
            var deployedTypes = new MissionMobArchetype[groupSize];

            for (var index = 0; index < groupSize; index++)
            {
                var angle = (float)(random.NextDouble() * Math.PI * 2d);
                var scatter = 3f + (float)random.NextDouble() * 2f;
                if (!TryResolveTravelPosition(
                        payloadPosition,
                        approach,
                        approachDistance,
                        angle,
                        scatter,
                        missionBounds,
                        minimumDistance,
                        visibilityCamera,
                        out var candidate))
                {
                    return false;
                }

                var enemyId = unchecked(-((encounter.SequenceId + 1) * 1000 + index + 1));
                var standardArchetype = SelectStandardArchetype(random);
                var archetype = hasCommanderPlan
                    ? plannedArchetypes[index]
                    : index == 0 && includeCargoSaboteur
                        ? MissionMobArchetype.CargoSaboteur
                        : standardArchetype;
                deployedTypes[index] = archetype;
                travelGroup.Add(new PendingEnemy(
                    -(encounter.SequenceId + 1),
                    enemyId,
                    MissionMobDefinition.For(archetype),
                    candidate,
                    false,
                    default,
                    payloadPosition - candidate));
            }

            foreach (var enemy in travelGroup)
            {
                pending.Enqueue(enemy);
            }

            RecordCommanderWave(hasCommanderPlan ? CommanderWaveKind.Travel : CommanderWaveKind.Random,
                encounter.SequenceId,
                hasCommanderPlan ? Mathf.Max(1, commander.WaveBudget.tokensPerWave) + Mathf.Max(0, bonusTokens) : 0,
                hasCommanderPlan
                    ? MissionCommanderAssaultPlanner.SpentTokens(deployedTypes, commander.WaveBudget) : 0,
                deployedTypes);
            SpawnUntilCap();
            return true;
        }

        private void RecordCommanderWave(CommanderWaveKind kind, int sequenceId, int budget,
            int spent, MissionMobArchetype[] units, int scoutCount = 0)
        {
            commanderWaveHistory.Add(new CommanderWaveDebugSnapshot(kind, sequenceId,
                budget, spent, units, scoutCount));
            if (commanderWaveHistory.Count > 3) commanderWaveHistory.RemoveAt(0);
        }

        public bool SpawnActivationResponseWave(
            int waveIndex,
            Vector3 payloadPosition,
            Vector3 routeDirection,
            Rect missionBounds,
            float exclusionRadius)
        {
            var sanitizedWaveIndex = Mathf.Max(0, waveIndex);
            return SpawnTravelGroup(
                new PayloadEscortEncounter(
                    ActivationSequenceBase + sanitizedWaveIndex,
                    3,
                    sanitizedWaveIndex % 2 == 0
                        ? PayloadAssaultPattern.LeftAmbush
                        : PayloadAssaultPattern.RightAmbush),
                payloadPosition,
                routeDirection,
                missionBounds,
                exclusionRadius,
                null, false, false, 0, 3);
        }

        public bool SpawnEvacuationWave(int waveIndex, Vector3 site, Rect bounds)
        {
            if (waveIndex < 0 || !IsFinite(site) || pending.Count >= 12) return false;
            var random = new System.Random(unchecked(missionSeed * 486187739 + waveIndex * 1129 + 7079));
            var count = Mathf.Min(10, 4 + waveIndex);
            var types = new MissionMobArchetype[count];
            for (var index = 0; index < count; index++)
            {
                var angle = (index + (float)random.NextDouble() * .35f) * Mathf.PI * 2f / count;
                var radius = 18f + (float)random.NextDouble() * 3f;
                var point = new Vector3(
                    Mathf.Clamp(site.x + Mathf.Cos(angle) * radius, bounds.xMin + 2f, bounds.xMax - 2f),
                    site.y,
                    Mathf.Clamp(site.z + Mathf.Sin(angle) * radius, bounds.yMin + 2f, bounds.yMax - 2f));
                var archetype = index % 4 == 0 ? MissionMobArchetype.Ranged
                    : index % 4 == 1 ? MissionMobArchetype.Shield : MissionMobArchetype.Melee;
                types[index] = archetype;
                pending.Enqueue(new PendingEnemy(-5000 - waveIndex,
                    -500000 - waveIndex * 100 - index,
                    MissionMobDefinition.For(archetype), point,
                    false, default, site - point, true, site));
            }
            RecordCommanderWave(CommanderWaveKind.Random, 5000 + waveIndex, 0, 0, types);
            SpawnUntilCap();
            return true;
        }

        private void OnDisable()
        {
            shuttingDown = true;
        }

        private void OnDestroy()
        {
            shuttingDown = true;
            foreach (var enemy in living.Values)
            {
                if (enemy != null)
                {
                    enemy.Removed -= HandleRemoved;
                }
            }

            living.Clear();
            pending.Clear();
            checkpointEnemyIds.Clear();
            recoveryEnemyIds.Clear();
            preplacedSentryIds.Clear();
            activeCheckpointWaveId = -1;
        }

        private void SpawnUntilCap()
        {
            while (!shuttingDown && isActiveAndEnabled && gameObject.activeInHierarchy && living.Count < activeCap && pending.Count > 0)
            {
                var next = pending.Peek();
                var relocated = next.Position;
                if (!next.HasGuardPost && minimap != null &&
                    !TryPlaceOutsideMinimap(next.Position, next.EnemyId, out relocated)) break;
                pending.Dequeue();
                if (!next.HasGuardPost && minimap != null)
                    next = new PendingEnemy(next.WaveId, next.EnemyId, next.Definition,
                        relocated, false, default, next.FacingDirection,
                        next.AssaultExtraction, next.ExtractionTarget);
                var controller = CreateEnemy(next);
                living.Add(next.EnemyId, controller);
                controller.Removed += HandleRemoved;
            }
        }

        private bool TryPlaceOutsideMinimap(Vector3 intended, int enemyId, out Vector3 position)
        {
            var view = minimap.CompactViewBounds;
            var expanded = Rect.MinMaxRect(view.xMin - 3f, view.yMin - 3f,
                view.xMax + 3f, view.yMax + 3f);
            var point = new Vector2(intended.x, intended.z);
            var safeWorld = Rect.MinMaxRect(reinforcementBounds.xMin + 2f,
                reinforcementBounds.yMin + 2f, reinforcementBounds.xMax - 2f,
                reinforcementBounds.yMax - 2f);
            if (safeWorld.Contains(point) && !expanded.Contains(point))
            {
                position = intended;
                return true;
            }
            var center = new Vector3(view.center.x, intended.y, view.center.y);
            var direction = Vector3.ProjectOnPlane(intended - center, Vector3.up);
            if (direction.sqrMagnitude < .01f)
            {
                var angle = Mathf.Abs(enemyId % 360) * Mathf.Deg2Rad;
                direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
            direction.Normalize();
            var radius = Mathf.Max(view.width, view.height) * .5f + 5f;
            for (var index = 0; index < 24; index++)
            {
                var swing = index == 0 ? 0f : (index + 1) / 2 * 30f * (index % 2 == 0 ? -1f : 1f);
                var candidate = center + Quaternion.Euler(0f, swing, 0f) * direction * radius;
                var flat = new Vector2(candidate.x, candidate.z);
                if (!safeWorld.Contains(flat) || expanded.Contains(flat)) continue;
                position = candidate;
                return true;
            }
            position = default;
            return false;
        }

        private MissionMobController CreateEnemy(PendingEnemy pendingEnemy)
        {
            var actor = new GameObject(pendingEnemy.Definition.Archetype == MissionMobArchetype.CargoSaboteur
                ? $"Wave {pendingEnemy.WaveId} Cargo Saboteur {pendingEnemy.EnemyId}"
                : $"Wave {pendingEnemy.WaveId} Enemy {pendingEnemy.EnemyId}");
            actor.transform.SetParent(transform, false);
            actor.transform.position = pendingEnemy.Position;
            actor.transform.forward = HorizontalDirection(pendingEnemy.FacingDirection, Vector3.forward);

            var health = actor.AddComponent<ActorHealth>();
            actor.AddComponent<CombatTeam>().Team = CombatTeamId.Enemy;
            var character = actor.AddComponent<CharacterController>();
            character.height = 2f;
            character.radius = .5f;
            character.center = Vector3.up;
            character.slopeLimit = 45f;
            character.stepOffset = .3f;
            var hurtboxObject = new GameObject("Combat Hurtbox", typeof(CapsuleCollider), typeof(CombatHurtbox));
            hurtboxObject.transform.SetParent(actor.transform, false);
            var hurtbox = hurtboxObject.GetComponent<CapsuleCollider>();
            hurtbox.isTrigger = true;
            hurtbox.radius = HurtboxRadiusFor(pendingEnemy.Definition.Archetype);
            hurtbox.height = pendingEnemy.Definition.Archetype == MissionMobArchetype.CommanderBoss ||
                             pendingEnemy.Definition.Archetype == MissionMobArchetype.ChargerBoss ? 2.4f : 2.2f;
            hurtbox.center = Vector3.up * (hurtbox.height * .5f);

            RangedAttackController rangedAttack = null;
            if (IsRanged(pendingEnemy.Definition.Archetype) &&
                projectileTemplate != null &&
                projectileTemplate.GetComponent<CombatProjectile>() != null)
            {
                rangedAttack = actor.AddComponent<RangedAttackController>();
                var muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(actor.transform, false);
                muzzle.localPosition = new Vector3(0f, .65f, .8f);
                if (pendingEnemy.Definition.Archetype == MissionMobArchetype.Ranged)
                    rangedAttack.Configure(projectileTemplate, muzzle,
                        planetId == MissionPlanetCatalog.QuarryWorld ? 10f :
                            planetId == MissionPlanetCatalog.IcePortWorld ? 7f : 8f,
                        planetId == MissionPlanetCatalog.QuarryWorld ? 1.55f :
                            planetId == MissionPlanetCatalog.IcePortWorld ? .95f : 1.2f,
                        planetId == MissionPlanetCatalog.IcePortWorld ? 25f : 22f, 1f);
                else
                    rangedAttack.Configure(projectileTemplate, muzzle, 8f, 1f, 15f, 2.5f);
            }

            var controller = actor.AddComponent<MissionMobController>();
            controller.AssignIdentity(pendingEnemy.WaveId, pendingEnemy.EnemyId);
            var definition = pendingEnemy.Definition;
            if (planetId == MissionPlanetCatalog.QuarryWorld)
                definition = new MissionMobDefinition(definition.Archetype,
                    definition.MaxHealth * 1.16f, definition.MoveSpeed * .96f,
                    definition.ContactRange, definition.ContactDamage * 1.06f,
                    definition.ContactCooldown, definition.StandOffRange);
            else if (planetId == MissionPlanetCatalog.IcePortWorld &&
                     definition.Archetype == MissionMobArchetype.Ranged)
                definition = new MissionMobDefinition(definition.Archetype,
                    definition.MaxHealth, definition.MoveSpeed, definition.ContactRange,
                    definition.ContactDamage, definition.ContactCooldown,
                    definition.StandOffRange + 1.5f);
            if (enemyHealthMultiplier != 1f && pendingEnemy.WaveId != RecoveryWaveId &&
                pendingEnemy.WaveId != PreplacedSentryWaveId)
                definition = new MissionMobDefinition(definition.Archetype,
                    definition.MaxHealth * enemyHealthMultiplier, definition.MoveSpeed,
                    definition.ContactRange, definition.ContactDamage,
                    definition.ContactCooldown, definition.StandOffRange);
            controller.Configure(definition, playerTarget, rangedAttack);
            if (extractionRallyTarget != null)
            {
                controller.ConfigureExtractionAssault(extractionRallyTarget);
            }
            else if (pendingEnemy.AssaultExtraction)
            {
                controller.ConfigureGuardPost(pendingEnemy.ExtractionTarget, 13f);
            }
            else if (pendingEnemy.HasGuardPost)
            {
                controller.ConfigureGuardPost(pendingEnemy.GuardPost, 13f);
            }
            else
            {
                controller.ConfigureCargoAssault(cargoTarget);
            }

            var visualPrefab = VisualFor(pendingEnemy.Definition.Archetype);
            if (visualPrefab != null)
            {
                var visual = Instantiate(visualPrefab, actor.transform);
                visual.name = "VisualRoot";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.GetComponent<ProceduralPoseAnimator>()?.BindMotionSource(actor.transform);
                MissionPlanetEnemyStyle.Apply(visual.transform,
                    pendingEnemy.Definition.Archetype, planetId);
                if (pendingEnemy.Definition.Archetype == MissionMobArchetype.Ranged && rangedAttack != null)
                {
                    var carbineMuzzle = visual.transform.Find(
                        "BodyPivot/RightArmPivot/Weapon/Carbine Muzzle");
                    if (carbineMuzzle != null)
                    {
                        rangedAttack.Muzzle.SetParent(carbineMuzzle, false);
                        rangedAttack.Muzzle.localPosition = Vector3.zero;
                        rangedAttack.Muzzle.localRotation = Quaternion.identity;
                    }
                }
            }

            actor.AddComponent<EnemyHitFeedback>().Bind(pendingEnemy.Definition.Archetype);

            WorldHealthBar.Attach(actor, new Vector3(0f, 2.2f, 0f));
            return controller;
        }

        private void HandleRemoved(MissionMobController enemy)
        {
            if (shuttingDown || !isActiveAndEnabled || !gameObject.activeInHierarchy || enemy == null)
            {
                return;
            }

            if (!living.TryGetValue(enemy.EnemyId, out var tracked) || tracked != enemy)
            {
                return;
            }

            enemy.Removed -= HandleRemoved;
            living.Remove(enemy.EnemyId);
            recoveryEnemyIds.Remove(enemy.EnemyId);
            preplacedSentryIds.Remove(enemy.EnemyId);
            if (checkpointEnemyIds.Remove(enemy.EnemyId) && checkpointEnemyIds.Count == 0)
            {
                activeCheckpointWaveId = -1;
            }
            EnemyRemoved?.Invoke(enemy.WaveId, enemy.EnemyId);
            SpawnUntilCap();
        }

        private Transform ResolveAnchor(int checkpointIndex)
        {
            if (spawnAnchors != null && spawnAnchors.Length > 0)
            {
                var anchor = spawnAnchors[Mathf.Clamp(checkpointIndex, 0, spawnAnchors.Length - 1)];
                if (anchor != null)
                {
                    return anchor;
                }
            }

            return transform;
        }

        private GameObject VisualFor(MissionMobArchetype archetype)
        {
            switch (archetype)
            {
                case MissionMobArchetype.Ranged:
                    return rangedVisualPrefab;
                case MissionMobArchetype.Shield:
                    return shieldVisualPrefab;
                case MissionMobArchetype.CommanderBoss:
                    return commanderVisualPrefab;
                case MissionMobArchetype.ChargerBoss:
                    return chargerVisualPrefab;
                case MissionMobArchetype.CargoSaboteur:
                    return cargoSaboteurVisualPrefab != null ? cargoSaboteurVisualPrefab : meleeVisualPrefab;
                default:
                    return meleeVisualPrefab;
            }
        }

        private static MissionMobArchetype SelectArchetype(System.Random random, bool finalWave, int index)
        {
            if (finalWave && index == 0)
            {
                return MissionMobArchetype.Shield;
            }

            if (finalWave && index == 1)
            {
                return MissionMobArchetype.ChargerBoss;
            }

            var standardArchetype = SelectStandardArchetype(random);
            if (index == (finalWave ? 2 : 0))
                return MissionMobArchetype.CargoSaboteur;

            return standardArchetype;
        }

        private static MissionMobArchetype SelectStandardArchetype(System.Random random) =>
            (MissionMobArchetype)random.Next(0, 3);

        private static MissionMobArchetype SelectRecoveryArchetype(System.Random random, int index)
        {
            if (index == 0)
            {
                return MissionMobArchetype.Shield;
            }

            if (index == 1)
            {
                return MissionMobArchetype.Ranged;
            }

            if (index == 2)
            {
                return MissionMobArchetype.Melee;
            }

            return (MissionMobArchetype)random.Next(0, 3);
        }

        private static Vector3 RecoveryGuardPosition(
            System.Random random,
            Vector3 cargoPosition,
            int index,
            int count,
            Rect missionBounds)
        {
            var baseAngle = count > 0 ? index * Mathf.PI * 2f / count : 0f;
            var angle = baseAngle + ((float)random.NextDouble() - .5f) * .35f;
            var radius = 5.5f + (float)random.NextDouble() * 2f;
            var position = cargoPosition + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            if (missionBounds.width > 0f && missionBounds.height > 0f)
            {
                position.x = Mathf.Clamp(position.x, missionBounds.xMin + 1f, missionBounds.xMax - 1f);
                position.z = Mathf.Clamp(position.z, missionBounds.yMin + 1f, missionBounds.yMax - 1f);
            }

            return position;
        }

        private static Vector3 SpawnPosition(System.Random random, Transform anchor)
        {
            var angle = (float)(random.NextDouble() * Math.PI * 2d);
            var radius = 6f + (float)random.NextDouble() * 4f;
            return anchor.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        private static Vector3 ApproachDirection(PayloadAssaultPattern pattern, Vector3 forward, Vector3 right)
        {
            switch (pattern)
            {
                case PayloadAssaultPattern.LeftAmbush:
                    return -right;
                case PayloadAssaultPattern.RightAmbush:
                    return right;
                case PayloadAssaultPattern.RearPursuit:
                    return -forward;
                default:
                    return forward;
            }
        }

        private static bool TryResolveTravelPosition(
            Vector3 payloadPosition,
            Vector3 approach,
            float approachDistance,
            float scatterAngle,
            float scatter,
            Rect bounds,
            float minimumDistance,
            Camera visibilityCamera,
            out Vector3 position)
        {
            const int candidateCount = 16;
            for (var attempt = 0; attempt < candidateCount; attempt++)
            {
                var offset = attempt == 0
                    ? 0f
                    : ((attempt + 1) / 2) * 45f * (attempt % 2 == 0 ? -1f : 1f);
                var rotatedApproach = Quaternion.Euler(0f, offset, 0f) * approach;
                var center = payloadPosition + rotatedApproach * approachDistance;
                var angle = scatterAngle + attempt * 2.39996323f;
                var candidate = center + new Vector3(Mathf.Cos(angle) * scatter, 0f, Mathf.Sin(angle) * scatter);
                if (!TrySanitizeTravelPosition(candidate, payloadPosition, bounds, minimumDistance, out candidate))
                {
                    continue;
                }

                if (visibilityCamera != null && IsVisible(visibilityCamera, candidate))
                {
                    continue;
                }

                position = candidate;
                return true;
            }

            position = default;
            return false;
        }

        private static bool TrySanitizeTravelPosition(
            Vector3 candidate,
            Vector3 payloadPosition,
            Rect bounds,
            float minimumDistance,
            out Vector3 position)
        {
            var insetBounds = Rect.MinMaxRect(
                bounds.xMin + 1f,
                bounds.yMin + 1f,
                bounds.xMax - 1f,
                bounds.yMax - 1f);
            if (insetBounds.width <= 0f || insetBounds.height <= 0f)
            {
                insetBounds = bounds;
            }

            candidate = new Vector3(
                Mathf.Clamp(IsFinite(candidate.x) ? candidate.x : payloadPosition.x, insetBounds.xMin, insetBounds.xMax),
                0f,
                Mathf.Clamp(IsFinite(candidate.z) ? candidate.z : payloadPosition.z, insetBounds.yMin, insetBounds.yMax));
            var delta = Vector3.ProjectOnPlane(candidate - payloadPosition, Vector3.up);
            if (delta.magnitude + .001f >= minimumDistance)
            {
                position = candidate;
                return true;
            }

            var towardCenter = new Vector3(insetBounds.center.x - payloadPosition.x, 0f, insetBounds.center.y - payloadPosition.z);
            var direction = HorizontalDirection(delta, HorizontalDirection(towardCenter, Vector3.back));
            candidate = payloadPosition + direction * (minimumDistance + .05f);
            candidate.x = Mathf.Clamp(candidate.x, insetBounds.xMin, insetBounds.xMax);
            candidate.z = Mathf.Clamp(candidate.z, insetBounds.yMin, insetBounds.yMax);
            if (Vector3.Distance(candidate, payloadPosition) + .001f >= minimumDistance)
            {
                position = candidate;
                return true;
            }

            var corners = new[]
            {
                new Vector3(insetBounds.xMin, 0f, insetBounds.yMin),
                new Vector3(insetBounds.xMin, 0f, insetBounds.yMax),
                new Vector3(insetBounds.xMax, 0f, insetBounds.yMin),
                new Vector3(insetBounds.xMax, 0f, insetBounds.yMax)
            };
            var farthest = corners[0];
            var farthestDistance = (farthest - payloadPosition).sqrMagnitude;
            for (var index = 1; index < corners.Length; index++)
            {
                var distance = (corners[index] - payloadPosition).sqrMagnitude;
                if (distance > farthestDistance)
                {
                    farthest = corners[index];
                    farthestDistance = distance;
                }
            }

            if (Vector3.Distance(farthest, payloadPosition) + .001f >= minimumDistance)
            {
                position = farthest;
                return true;
            }

            position = default;
            return false;
        }

        private static bool IsVisible(Camera camera, Vector3 position)
        {
            var feet = camera.WorldToViewportPoint(position);
            var head = camera.WorldToViewportPoint(position + Vector3.up * 2f);
            return IsInsideViewport(feet) || IsInsideViewport(head);
        }

        private static bool IsInsideViewport(Vector3 viewport)
        {
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        private static Vector3 HorizontalDirection(Vector3 value, Vector3 fallback)
        {
            if (!IsFinite(value))
            {
                value = fallback;
            }

            value = Vector3.ProjectOnPlane(value, Vector3.up);
            if (value.sqrMagnitude < .0001f)
            {
                value = Vector3.ProjectOnPlane(fallback, Vector3.up);
            }

            return value.sqrMagnitude < .0001f ? Vector3.forward : value.normalized;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsRanged(MissionMobArchetype archetype)
        {
            return archetype == MissionMobArchetype.Ranged || archetype == MissionMobArchetype.CommanderBoss;
        }

        private static float HurtboxRadiusFor(MissionMobArchetype archetype)
        {
            switch (archetype)
            {
                case MissionMobArchetype.CommanderBoss:
                case MissionMobArchetype.ChargerBoss:
                    return .9f;
                case MissionMobArchetype.Shield:
                    return .8f;
                default:
                    return .72f;
            }
        }

        private readonly struct PendingEnemy
        {
            public PendingEnemy(
                int waveId,
                int enemyId,
                MissionMobDefinition definition,
                Vector3 position,
                bool hasGuardPost = false,
                Vector3 guardPost = default,
                Vector3 facingDirection = default,
                bool assaultExtraction = false,
                Vector3 extractionTarget = default)
            {
                WaveId = waveId;
                EnemyId = enemyId;
                Definition = definition;
                Position = position;
                HasGuardPost = hasGuardPost;
                GuardPost = guardPost;
                FacingDirection = facingDirection;
                AssaultExtraction = assaultExtraction;
                ExtractionTarget = extractionTarget;
            }

            public int WaveId { get; }
            public int EnemyId { get; }
            public MissionMobDefinition Definition { get; }
            public Vector3 Position { get; }
            public bool HasGuardPost { get; }
            public Vector3 GuardPost { get; }
            public Vector3 FacingDirection { get; }
            public bool AssaultExtraction { get; }
            public Vector3 ExtractionTarget { get; }
        }
    }
}

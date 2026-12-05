using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay;
using UnityEngine;
using UnityEngine.Networking;

namespace AlmostDelivered.Networking
{
    /// <summary>Registers a host-owned run and receives account-specific server settlement.</summary>
    public sealed class MissionRewardSync : MonoBehaviour
    {
        [Serializable] private sealed class StartBody { public string runId; public int missionId; }
        [Serializable] private sealed class FinishBody
        {
            public int phase;
            public int completedObjectives;
            public float routeProgress;
        }
        [Serializable] private sealed class Receipt
        {
            public string runId;
            public string accountId;
            public int credits;
            public bool levelAwarded;
            public PlayerTraitProgress progress;
        }

        private static MissionRewardSync instance;
        private readonly HashSet<string> registeredRuns = new HashSet<string>();
        private readonly HashSet<string> joiningRuns = new HashSet<string>();
        private readonly HashSet<string> joinedRuns = new HashSet<string>();
        private readonly HashSet<string> finishingRuns = new HashSet<string>();
        private readonly HashSet<string> failedRuns = new HashSet<string>();
        private readonly Dictionary<string, string> runTokens = new Dictionary<string, string>();
        private readonly Dictionary<string, string> runAccounts = new Dictionary<string, string>();
        private string status = "서버 보상 연결 대기";
        private readonly HashSet<string> pollingRuns = new HashSet<string>();
        private readonly Dictionary<string, List<Action<int>>> listeners =
            new Dictionary<string, List<Action<int>>>();
        public static string Status => instance != null ? instance.status : "서버 보상 연결 대기";

        public static MissionRewardSync Ensure()
        {
            if (instance != null) return instance;
            var holder = new GameObject("Almost Delivered Mission Rewards");
            DontDestroyOnLoad(holder);
            return holder.AddComponent<MissionRewardSync>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
        }

        public void StartRun(string runId, int missionId)
        {
            if (!Guid.TryParseExact(runId, "N", out _) || !MissionPlanetCatalog.IsValidId(missionId)) return;
            if (!joiningRuns.Add(runId)) return;
            StartCoroutine(Register(runId, missionId));
        }

        public void JoinRun(string runId)
        {
            if (!Guid.TryParseExact(runId, "N", out _) || !joiningRuns.Add(runId)) return;
            StartCoroutine(Join(runId));
        }

        public void FinishRun(string runId, int phase, int completedObjectives, float routeProgress)
        {
            if (!Guid.TryParseExact(runId, "N", out _) || !finishingRuns.Add(runId)) return;
            StartCoroutine(Finish(runId, phase, completedObjectives, routeProgress));
        }

        public void WaitForReward(string runId, Action<int> onPaid)
        {
            if (!Guid.TryParseExact(runId, "N", out _)) return;
            if (failedRuns.Contains(runId)) { onPaid?.Invoke(-1); return; }
            if (onPaid != null)
            {
                if (!listeners.TryGetValue(runId, out var callbacks))
                    listeners[runId] = callbacks = new List<Action<int>>();
                callbacks.Add(onPaid);
            }
            if (pollingRuns.Add(runId)) StartCoroutine(PollReward(runId));
        }

        private IEnumerator Register(string runId, int missionId)
        {
            while (!registeredRuns.Contains(runId) && !failedRuns.Contains(runId))
            {
                var token = TokenFor(runId);
                if (string.IsNullOrEmpty(token)) { yield return new WaitForSecondsRealtime(2f); continue; }
                using (var request = Post("/v1/missions/start", new StartBody
                    { runId = runId, missionId = missionId }, token))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        registeredRuns.Add(runId);
                        status = "임무 등록 완료";
                        yield break;
                    }
                    if (request.responseCode == 409)
                    {
                        Fail(runId, "이미 진행 중인 임무가 있어 보상 등록에 실패했습니다");
                        yield break;
                    }
                    status = "임무 등록 대기 · 서버 연결 확인 중";
                }
                yield return new WaitForSecondsRealtime(5f);
            }
        }

        private IEnumerator Join(string runId)
        {
            while (!joinedRuns.Contains(runId))
            {
                var token = TokenFor(runId);
                if (string.IsNullOrEmpty(token)) { yield return new WaitForSecondsRealtime(2f); continue; }
                using (var request = Post("/v1/missions/" + runId + "/join", new StartBody(), token))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        joinedRuns.Add(runId);
                        status = "보상 참가 등록 완료";
                        yield break;
                    }
                    if (request.responseCode == 409)
                    {
                        Fail(runId, "보상 참가 등록 실패 · 파티 또는 등록 시간 확인");
                        yield break;
                    }
                    status = "보상 참가 등록 대기 · 서버 연결 확인 중";
                }
                yield return new WaitForSecondsRealtime(5f);
            }
        }

        private IEnumerator Finish(string runId, int phase, int objectives, float progress)
        {
            while (!registeredRuns.Contains(runId) && !failedRuns.Contains(runId))
                yield return new WaitForSecondsRealtime(1f);
            if (failedRuns.Contains(runId)) yield break;
            while (true)
            {
                var token = TokenFor(runId);
                if (string.IsNullOrEmpty(token)) { yield return new WaitForSecondsRealtime(2f); continue; }
                using (var request = Post("/v1/missions/" + runId + "/finish", new FinishBody
                    { phase = phase, completedObjectives = objectives, routeProgress = progress }, token))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success ||
                        request.responseCode == 409 && request.downloadHandler.text.Contains("result_already_recorded"))
                        yield break;
                    if (request.responseCode == 409 &&
                        !request.downloadHandler.text.Contains("mission_too_short"))
                    {
                        Fail(runId, "임무 결과 등록 실패 · 서버 기록을 확인하세요");
                        yield break;
                    }
                    status = request.responseCode == 409 ? "임무 결과 지급 조건 대기" :
                        "임무 결과 저장 대기 · 서버 연결 확인 중";
                }
                yield return new WaitForSecondsRealtime(5f);
            }
        }

        private IEnumerator PollReward(string runId)
        {
            while (true)
            {
                if (failedRuns.Contains(runId)) { pollingRuns.Remove(runId); yield break; }
                var token = TokenFor(runId);
                if (string.IsNullOrEmpty(token)) { yield return new WaitForSecondsRealtime(2f); continue; }
                using (var request = UnityWebRequest.Get(FrontendAccountSession.ApiUrl +
                    "/v1/missions/" + runId + "/reward"))
                {
                    request.timeout = 5;
                    request.SetRequestHeader("Authorization", "Bearer " + token);
                    yield return request.SendWebRequest();
                    if (request.responseCode == 200 &&
                        request.result == UnityWebRequest.Result.Success &&
                        !string.IsNullOrEmpty(request.downloadHandler.text))
                    {
                        var receipt = JsonUtility.FromJson<Receipt>(request.downloadHandler.text);
                        if (receipt != null && receipt.runId == runId && receipt.progress != null)
                        {
                            ApplyReceipt(receipt);
                            status = "보상 지급 완료";
                            pollingRuns.Remove(runId);
                            yield break;
                        }
                    }
                    else if (request.responseCode != 202)
                        status = "보상 확인 대기 · 서버 연결 확인 중";
                }
                yield return new WaitForSecondsRealtime(3f);
            }
        }

        private void ApplyReceipt(Receipt receipt)
        {
            var profile = FindObjectOfType<MissionPlayerController>()?.GetComponent<PlayerTraitProfile>();
            if (profile == null) profile = FindObjectOfType<HubPlayerController>()?.GetComponent<PlayerTraitProfile>();
            if (profile != null && profile.IsLocalOwner && profile.AccountId == receipt.accountId)
            {
                var merged = profile.Progress.Copy();
                merged.credits = receipt.progress.credits;
                merged.level = receipt.progress.level;
                merged.paidMissionIds = receipt.progress.paidMissionIds;
                profile.ApplyServerSnapshot(profile.AccountId, merged);
            }
            else if (!string.IsNullOrEmpty(receipt.accountId))
            {
                var store = new LocalPlayerTraitStore();
                var merged = store.Load(receipt.accountId);
                merged.credits = receipt.progress.credits;
                merged.level = receipt.progress.level;
                merged.paidMissionIds = receipt.progress.paidMissionIds;
                store.Save(receipt.accountId, merged);
            }
            if (!listeners.TryGetValue(receipt.runId, out var callbacks)) return;
            listeners.Remove(receipt.runId);
            foreach (var callback in callbacks) callback?.Invoke(receipt.credits);
        }

        private static string CurrentToken => FrontendAccountSession.IsSignedIn
            ? FrontendAccountSession.AccountToken : FrontendAccountSession.GuestToken;

        private string TokenFor(string runId)
        {
            var account = LocalPlayerAccount.CurrentAccountId;
            var current = CurrentToken;
            if (runAccounts.TryGetValue(runId, out var originalAccount) &&
                originalAccount == account && !string.IsNullOrEmpty(current))
                return runTokens[runId] = current;
            if (runTokens.TryGetValue(runId, out var token)) return token;
            if (string.IsNullOrEmpty(current)) return current;
            runAccounts[runId] = account;
            return runTokens[runId] = current;
        }

        private void Fail(string runId, string reason)
        {
            status = reason;
            failedRuns.Add(runId);
            pollingRuns.Remove(runId);
            if (!listeners.TryGetValue(runId, out var callbacks)) return;
            listeners.Remove(runId);
            foreach (var callback in callbacks) callback?.Invoke(-1);
        }

        private static UnityWebRequest Post(string path, object body, string token)
        {
            var request = new UnityWebRequest(FrontendAccountSession.ApiUrl + path, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 5;
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + token);
            return request;
        }
    }
}

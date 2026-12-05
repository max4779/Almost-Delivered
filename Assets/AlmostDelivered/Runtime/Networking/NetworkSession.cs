using System;
using System.Collections;
using AlmostDelivered.Frontend;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlmostDelivered.Networking
{
    /// <summary>Prototype session. One Unity server owns scene changes; account storage follows later.</summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        public const ushort DefaultPort = 7777;
        public const int MaxPartySize = 4;
        private const string AvatarResource = "Network/NetworkPlayerAvatar";

        private NetworkManager manager;
        private UnityTransport transport;
        private string status = "연결되지 않음";
        private bool disconnecting;
        private bool switchingRoom;
        private string roomCode;
        private string missionRunId;

        public static NetworkSession Instance { get; private set; }
        public static bool IsConnected => Instance != null && Instance.manager != null && Instance.manager.IsListening;
        public static bool IsClientOnly => IsConnected && !Instance.manager.IsServer;
        public string Status => status;
        public string RoomCode => roomCode;
        public string CurrentMissionRunId => missionRunId;

        public void ApplyMissionRunId(string runId)
        {
            if (!IsClientOnly || !Guid.TryParseExact(runId, "N", out _)) return;
            if (missionRunId == runId) return;
            missionRunId = runId;
            MissionRewardSync.Ensure().JoinRun(runId);
        }
        public bool IsHost => manager != null && manager.IsHost;
        public bool IsFullyConnected => manager != null && manager.IsConnectedClient;
        public int PlayerCount => manager != null && manager.IsServer ? manager.ConnectedClientsIds.Count : 0;
        public bool IsClientConnected(ulong clientId)
        {
            if (manager == null || !manager.IsServer) return false;
            foreach (var connectedId in manager.ConnectedClientsIds)
                if (connectedId == clientId) return true;
            return false;
        }
        private NetworkPlayerAvatar LocalAvatar => manager != null && manager.SpawnManager != null
            ? manager.SpawnManager.GetLocalPlayerObject()?.GetComponent<NetworkPlayerAvatar>() : null;
        public int SelectedMissionId => LocalAvatar != null ? LocalAvatar.SelectedMissionId : 0;
        public bool IsLocalReady => LocalAvatar != null && LocalAvatar.IsReadyForDeparture;
        public int PartySize => manager != null && manager.IsServer ? PlayerCount :
            (LocalAvatar != null ? LocalAvatar.PartySize : 0);
        public int ReadyCount
        {
            get
            {
                var count = 0;
                foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
                    if (avatar.IsSpawned && avatar.IsReadyForDeparture) count++;
                return count;
            }
        }
        public bool CanStartSelectedMission => IsConnected &&
            MissionPlanetCatalog.IsValidId(SelectedMissionId) &&
            PartySize > 0 && ReadyCount == PartySize;

        public static NetworkSession Ensure()
        {
            if (Instance != null) return Instance;
            var holder = new GameObject("Almost Delivered Network Session");
            DontDestroyOnLoad(holder);
            return holder.AddComponent<NetworkSession>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            transport = gameObject.AddComponent<UnityTransport>();
            manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.PlayerPrefab = Resources.Load<GameObject>(AvatarResource);
            manager.ConnectionApprovalCallback += ApproveConnection;
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public bool StartHost(ushort port = DefaultPort)
        {
            if (!CanStart()) return false;
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            if (!manager.StartHost())
            {
                status = "서버 시작 실패";
                return false;
            }
            status = "호스트 실행 중 · 포트 " + port;
            roomCode = PartyInviteCode.CreateHostCode(port);
            LoadSharedScene(GameSceneFlow.DepartureHubScene);
            return true;
        }

        public bool Join(string address, ushort port = DefaultPort)
        {
            if (!CanStart()) return false;
            if (string.IsNullOrWhiteSpace(address))
            {
                status = "서버 주소를 입력하세요";
                return false;
            }
            transport.SetConnectionData(address.Trim(), port);
            if (!manager.StartClient())
            {
                status = "서버 접속 실패";
                return false;
            }
            status = "서버에 접속 중...";
            return true;
        }

        public bool BeginJoinRoomCode(string code)
        {
            if (switchingRoom)
            {
                status = "이미 다른 방으로 이동 중입니다";
                return false;
            }
            if (SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene)
            {
                status = "기지에서만 방을 옮길 수 있습니다";
                return false;
            }
            if (!PartyInviteCode.TryResolve(code, out var address, out var port))
            {
                status = "방 코드를 확인해 주세요";
                return false;
            }
            if (string.Equals(CompactCode(code), CompactCode(roomCode), StringComparison.OrdinalIgnoreCase))
            {
                status = "이미 이 방에 있습니다";
                return false;
            }
            StartCoroutine(SwitchRoom(address, port, code.Trim().ToUpperInvariant()));
            return true;
        }

        private IEnumerator SwitchRoom(string address, ushort port, string code)
        {
            switchingRoom = true;
            disconnecting = true;
            status = "현재 방에서 나가는 중...";
            if (manager.IsListening) manager.Shutdown();
            while (manager.ShutdownInProgress || manager.IsListening) yield return null;
            yield return null;
            disconnecting = false;
            roomCode = null;
            if (!Join(address, port))
            {
                switchingRoom = false;
                yield break;
            }
            status = "초대 코드로 접속 중...";
            var deadline = Time.realtimeSinceStartup + 12f;
            while (!manager.IsConnectedClient && manager.IsListening &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            if (manager.IsConnectedClient)
            {
                roomCode = code;
                status = "다른 방에 합류했습니다";
                switchingRoom = false;
                yield break;
            }
            var reason = string.IsNullOrWhiteSpace(manager.DisconnectReason)
                ? "호스트에 연결할 수 없습니다" : manager.DisconnectReason;
            disconnecting = true;
            if (manager.IsListening) manager.Shutdown();
            while (manager.ShutdownInProgress || manager.IsListening) yield return null;
            yield return null;
            disconnecting = false;
            switchingRoom = false;
            if (StartHost()) status = "합류 실패: " + reason + " · 내 방으로 복귀했습니다";
            else status = "합류 실패: " + reason;
        }

        private static string CompactCode(string code) =>
            string.IsNullOrEmpty(code) ? string.Empty : code.Replace("-", string.Empty).Replace(" ", string.Empty);

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            var host = request.ClientNetworkId == NetworkManager.ServerClientId;
            var available = host || SceneManager.GetActiveScene().name == GameSceneFlow.DepartureHubScene &&
                manager.ConnectedClientsIds.Count < MaxPartySize;
            response.Approved = available;
            response.CreatePlayerObject = available;
            response.Pending = false;
            if (!available)
                response.Reason = SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene
                    ? "진행 중인 임무에는 합류할 수 없습니다" : "방이 가득 찼습니다";
        }

        public void RequestMission()
        {
            if (!IsConnected) return;
            if (manager.IsServer)
            {
                if (CanStartSelectedMission)
                    LoadSharedScene(MissionPlanetCatalog.ById(SelectedMissionId).SceneName);
                return;
            }
            LocalAvatar?.RequestMissionServerRpc();
        }

        public void SelectMission(int missionId) => LocalAvatar?.SelectMissionServerRpc(missionId);

        public void ToggleLocalReady() => LocalAvatar?.ToggleDepartureReadyServerRpc();

        public bool SubmitRelayChoice(int round, string optionId)
        {
            var avatar = LocalAvatar;
            if (avatar == null || round <= 0 || string.IsNullOrEmpty(optionId)) return false;
            avatar.SubmitRelayChoiceServerRpc(round, optionId);
            return true;
        }

        public void ReportMissionAttack(Vector3 aimPoint, PlayerWeaponType weapon)
        {
            if (IsClientOnly) LocalAvatar?.RequestAttackServerRpc(aimPoint, (int)weapon);
        }

        public void ReportMissionReload()
        {
            if (IsClientOnly) LocalAvatar?.RequestReloadServerRpc();
        }

        public void ReportMissionHeal()
        {
            if (IsClientOnly) LocalAvatar?.RequestHealServerRpc();
        }

        public void ReportMissionShieldUse(int availableBeforeUse)
        {
            if (IsClientOnly) LocalAvatar?.RequestShieldServerRpc(availableBeforeUse);
        }

        public void ReportMissionInteract()
        {
            if (IsClientOnly) LocalAvatar?.RequestInteractServerRpc();
        }

        public void BroadcastRelayChoiceStarted(int round)
        {
            if (manager == null || !manager.IsServer || round <= 0) return;
            LocalAvatar?.BroadcastRelayChoiceStartedClientRpc(round);
        }

        public void RequestReturnToHub()
        {
            if (!IsConnected) return;
            if (manager.IsServer)
            {
                LoadSharedScene(GameSceneFlow.DepartureHubScene);
                return;
            }
            // A guest abandoning a mission leaves only their own party session.
            // They must never move the host and the remaining crew out of the mission.
            StartCoroutine(LeavePartyForHub());
        }

        private IEnumerator LeavePartyForHub()
        {
            if (disconnecting) yield break;
            disconnecting = true;
            status = "파티에서 나가는 중...";
            if (manager.IsListening) manager.Shutdown();
            while (manager.ShutdownInProgress || manager.IsListening) yield return null;
            roomCode = null;
            missionRunId = null;
            SceneManager.LoadScene(GameSceneFlow.DepartureHubScene, LoadSceneMode.Single);
            status = "기지로 복귀했습니다 · 파티 연결 해제";
            disconnecting = false;
        }

        public void LoadSharedScene(string sceneName)
        {
            if (manager == null || !manager.IsServer) return;
            if (SceneManager.GetActiveScene().name == sceneName) return;
            if (MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name) &&
                !string.IsNullOrEmpty(missionRunId))
                MissionRewardSync.Ensure().FinishRun(missionRunId,
                    (int)AlmostDelivered.Gameplay.Payload.PayloadMissionPhase.Failed, 0, 0f);
            missionRunId = MissionPlanetCatalog.IsMissionScene(sceneName)
                ? Guid.NewGuid().ToString("N") : null;
            var planet = MissionPlanetCatalog.ByScene(sceneName);
            if (planet != null) MissionRewardSync.Ensure().StartRun(missionRunId, planet.Id);
            manager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        public void Disconnect()
        {
            if (manager != null && manager.IsServer &&
                MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name) &&
                !string.IsNullOrEmpty(missionRunId))
                MissionRewardSync.Ensure().FinishRun(missionRunId,
                    (int)AlmostDelivered.Gameplay.Payload.PayloadMissionPhase.Failed, 0, 0f);
            disconnecting = true;
            if (manager != null && manager.IsListening) manager.Shutdown();
            roomCode = null;
            status = "연결되지 않음";
            disconnecting = false;
        }

        private bool CanStart()
        {
            if (manager == null || manager.NetworkConfig.PlayerPrefab == null)
            {
                status = "네트워크 플레이어 에셋이 없습니다";
                Debug.LogError("NetworkPlayerAvatar prefab is missing from Resources/Network.");
                return false;
            }
            if (manager.IsListening)
            {
                status = "이미 연결되어 있습니다";
                return false;
            }
            return true;
        }

        private void OnClientConnected(ulong clientId)
        {
            Debug.Log("AD_NETWORK_CONNECTED " + clientId);
            if (manager != null && manager.IsServer) NetworkPlayerAvatar.RefreshPartySizeForAll();
            if (manager != null && clientId == manager.LocalClientId)
                status = manager.IsServer ? "호스트 실행 중" : "서버에 연결됨";
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (manager != null && manager.IsServer)
            {
                NetworkPlayerAvatar.RefreshPartySizeForAll();
                NetworkPlayerAvatar.ReviewRelayChoiceAfterPartyChange();
            }
            if (manager == null || clientId != manager.LocalClientId) return;
            status = string.IsNullOrWhiteSpace(manager.DisconnectReason)
                ? "서버 연결이 끊어졌습니다" : manager.DisconnectReason;
            if (!disconnecting && !switchingRoom && SceneManager.GetActiveScene().name != GameSceneFlow.FrontendScene)
                SceneManager.LoadScene(GameSceneFlow.FrontendScene);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (manager != null)
            {
                manager.ConnectionApprovalCallback -= ApproveConnection;
                manager.OnClientConnectedCallback -= OnClientConnected;
                manager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == GameSceneFlow.DepartureHubScene && IsClientOnly)
                missionRunId = null;
            if (MissionPlanetCatalog.IsMissionScene(scene.name) && IsClientOnly)
            {
                FindObjectOfType<AlmostDelivered.Gameplay.Payload.PayloadMissionController>()?.SetNetworkAuthority(false);
                Debug.Log("AD_NETWORK_CLIENT_AUTHORITY_DISABLED " + scene.name);
            }
            if (scene.name == GameSceneFlow.DepartureHubScene && manager != null && manager.IsServer)
                NetworkPlayerAvatar.ResetHubMissionForAll();
            if (IsConnected) Debug.Log("AD_NETWORK_SCENE " + scene.name);
        }
    }
}

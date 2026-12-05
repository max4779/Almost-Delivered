using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay;
using AlmostDelivered.Gameplay.Payload;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

namespace AlmostDelivered.Networking
{
    /// <summary>First multiplayer milestone: a visible, synchronized teammate in hub and mission.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkPlayerAvatar : NetworkBehaviour
    {
        [SerializeField, Min(.02f)] private float sendInterval = .1f;
        private Transform localActor;
        private Renderer[] renderers;
        private float nextSendTime;
        private int relayChoiceRound = -1;
        private string relayChoiceId;
        private bool interactionHeld;
        private PlayerWeaponType combatWeapon = (PlayerWeaponType)(-1);
        private bool combatWeaponLocked;
        private float lastPoseAt;
        private ActorHealth combatHealth;
        private RangedAttackController combatRanged;
        private MeleeAttackController combatMelee;
        private int combatSceneHandle = -1;
        private int serverSyringes;
        private int serverSyringeCapacity = 2;
        private int serverShields;
        private bool shieldLoadoutLocked;
        private float shieldReadyAt;
        private float shieldExpiresAt;
        private float protectionUntil;
        private bool receivedMissionState;
        private readonly NetworkVariable<int> selectedMission = new NetworkVariable<int>();
        private readonly NetworkVariable<int> readyForDeparture = new NetworkVariable<int>();
        private readonly NetworkVariable<int> partySize = new NetworkVariable<int>();

        public int SelectedMissionId => selectedMission.Value;
        public bool IsReadyForDeparture => readyForDeparture.Value != 0;
        public int PartySize => partySize.Value;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                foreach (var other in FindObjectsOfType<NetworkPlayerAvatar>())
                {
                    if (other == this || !other.IsSpawned) continue;
                    selectedMission.Value = other.selectedMission.Value;
                    break;
                }
                RefreshPartySizeForAll();
            }
            SetVisible(!IsOwner);
            Debug.Log("AD_NETWORK_AVATAR " + OwnerClientId + (IsOwner ? " OWNER" : " REMOTE"));
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindLocalActor();
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (IsServer)
            {
                RefreshPartySizeForAll();
            }
        }

        // The local scene actor owns input. On the host, remote avatars are its
        // combat representation so enemies and the escort sensor see every player.
        private void EnsureHostCombatProxy()
        {
            if (!IsServer || IsOwner ||
                !MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name)) return;
            var sceneHandle = SceneManager.GetActiveScene().handle;
            if (combatHealth != null && combatSceneHandle == sceneHandle) return;
            combatSceneHandle = sceneHandle;
            combatHealth = GetComponent<ActorHealth>() ?? gameObject.AddComponent<ActorHealth>();
            combatHealth.ConfigureMaximum(100f);
            serverSyringes = 2;
            serverSyringeCapacity = 2;
            serverShields = 0;
            shieldLoadoutLocked = false;
            shieldReadyAt = 0f;
            shieldExpiresAt = 0f;
            (GetComponent<CombatTeam>() ?? gameObject.AddComponent<CombatTeam>()).Team = CombatTeamId.Player;
            var collider = GetComponent<CapsuleCollider>() ?? gameObject.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up;
            collider.height = 2f;
            collider.radius = .45f;
            collider.enabled = true;
            combatWeapon = (PlayerWeaponType)(-1);
            combatWeaponLocked = false;
            ConfigureHostWeapon(PlayerWeaponType.AutomaticRifle);
        }

        private void ConfigureHostWeapon(PlayerWeaponType weapon)
        {
            if (!IsServer || IsOwner || combatHealth == null || combatWeapon == weapon) return;
            combatWeapon = weapon;
            if (weapon == PlayerWeaponType.Melee)
            {
                combatMelee = GetComponent<MeleeAttackController>() ?? gameObject.AddComponent<MeleeAttackController>();
                combatMelee.enabled = true;
                combatMelee.Configure(MeleeWeaponStats.DefaultDamage, 2.8f, 140f, .55f);
                if (combatRanged != null) combatRanged.enabled = false;
                return;
            }
            if (combatMelee != null) combatMelee.enabled = false;
            var localPlayer = FindObjectOfType<MissionPlayerController>();
            var template = localPlayer != null
                ? localPlayer.GetComponent<RangedAttackController>()?.ProjectileTemplate : null;
            if (template == null) return;
            combatRanged = GetComponent<RangedAttackController>() ?? gameObject.AddComponent<RangedAttackController>();
            var muzzle = transform.Find("Network Muzzle");
            if (muzzle == null)
            {
                muzzle = new GameObject("Network Muzzle").transform;
                muzzle.SetParent(transform, false);
                muzzle.localPosition = new Vector3(0f, 1f, .6f);
            }
            combatRanged.enabled = true;
            combatRanged.Configure(template, muzzle, 1f, .2f, 30f, 1f);
            PlayerWeaponLoadout.ConfigureFirearm(combatRanged, weapon);
        }

        public static Transform ClosestMissionPlayer(Vector3 position, Transform localPlayer)
        {
            var localHealth = localPlayer != null ? localPlayer.GetComponent<ActorHealth>() : null;
            var closest = localHealth == null || localHealth.IsDead ? null : localPlayer;
            var distance = closest != null ? (closest.position - position).sqrMagnitude : float.MaxValue;
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned || !avatar.IsServer || avatar.IsOwner) continue;
                avatar.EnsureHostCombatProxy();
                if (avatar.combatHealth == null || avatar.combatHealth.IsDead) continue;
                var candidate = (avatar.transform.position - position).sqrMagnitude;
                if (candidate >= distance) continue;
                closest = avatar.transform;
                distance = candidate;
            }
            return closest;
        }

        public static bool IsRemoteInteractingNear(Vector3 position, float radius)
        {
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
                if (avatar.IsSpawned && avatar.IsServer && !avatar.IsOwner &&
                    avatar.interactionHeld && avatar.combatHealth != null &&
                    !avatar.combatHealth.IsDead &&
                    Vector3.ProjectOnPlane(avatar.transform.position - position, Vector3.up).sqrMagnitude <=
                    radius * radius) return true;
            return false;
        }

        public static bool IsLivingRemoteNear(Vector3 position, float radius)
        {
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
                if (avatar.IsSpawned && avatar.IsServer && !avatar.IsOwner &&
                    avatar.combatHealth != null && !avatar.combatHealth.IsDead &&
                    Vector3.ProjectOnPlane(avatar.transform.position - position, Vector3.up).sqrMagnitude <=
                    radius * radius) return true;
            return false;
        }

        public static bool HasLivingRemote()
        {
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
                if (avatar.IsSpawned && avatar.IsServer && !avatar.IsOwner &&
                    avatar.combatHealth != null && !avatar.combatHealth.IsDead) return true;
            return false;
        }

        public static void ReviewRelayChoiceAfterPartyChange()
        {
            var session = NetworkSession.Instance;
            if (session == null || !session.IsHost) return;
            NetworkPlayerAvatar host = null;
            var round = 0;
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned || !session.IsClientConnected(avatar.OwnerClientId)) continue;
                if (avatar.OwnerClientId == NetworkManager.ServerClientId) host = avatar;
                round = Mathf.Max(round, avatar.relayChoiceRound);
            }
            host?.TryFinishRelayChoice(round);
        }

        [ServerRpc]
        public void SubmitRelayChoiceServerRpc(int round, string optionId)
        {
            if (!MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name) ||
                round <= 0 || string.IsNullOrEmpty(optionId) || relayChoiceRound == round) return;
            var mission = FindObjectOfType<PayloadMissionController>();
            if (mission == null || round != mission.RelayChoiceRound ||
                !mission.IsRelayChoicePending) return;
            var valid = false;
            foreach (var option in mission.RouteOptions)
                if (option != null && option.id == optionId) { valid = true; break; }
            if (!valid) return;
            relayChoiceRound = round;
            relayChoiceId = optionId;
            TryFinishRelayChoice(round);
        }

        [ClientRpc]
        public void BroadcastRelayChoiceStartedClientRpc(int round)
        {
            FindObjectOfType<PayloadMissionController>()?.OpenPartyRelayChoice(round);
        }

        private void TryFinishRelayChoice(int round)
        {
            if (!IsServer || round <= 0) return;
            var mission = FindObjectOfType<PayloadMissionController>();
            if (mission == null || !mission.IsRelayChoicePending ||
                mission.RelayChoiceRound != round) return;
            var votes = new System.Collections.Generic.Dictionary<string, int>();
            var count = 0;
            string hostChoice = null;
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned || NetworkSession.Instance == null ||
                    !NetworkSession.Instance.IsClientConnected(avatar.OwnerClientId)) continue;
                count++;
                if (avatar.relayChoiceRound != round || string.IsNullOrEmpty(avatar.relayChoiceId))
                    return;
                votes.TryGetValue(avatar.relayChoiceId, out var existing);
                votes[avatar.relayChoiceId] = existing + 1;
                if (avatar.OwnerClientId == NetworkManager.ServerClientId)
                    hostChoice = avatar.relayChoiceId;
            }
            if (count == 0 || NetworkSession.Instance == null ||
                count != NetworkSession.Instance.PlayerCount) return;
            var winner = hostChoice;
            var best = -1;
            foreach (var vote in votes)
                if (vote.Value > best || vote.Value == best && vote.Key == hostChoice)
                {
                    winner = vote.Key;
                    best = vote.Value;
                }
            BroadcastRelayChoiceClientRpc(round, winner);
        }

        [ClientRpc]
        private void BroadcastRelayChoiceClientRpc(int round, string optionId)
        {
            FindObjectOfType<PayloadMissionController>()?.ApplyPartyRelayChoice(round, optionId);
        }

        [ServerRpc]
        public void SelectMissionServerRpc(int missionId)
        {
            if (OwnerClientId != NetworkManager.ServerClientId ||
                SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene ||
                !MissionPlanetCatalog.IsValidId(missionId)) return;
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned) continue;
                avatar.selectedMission.Value = missionId;
                avatar.readyForDeparture.Value = 0;
            }
        }

        [ServerRpc]
        public void ToggleDepartureReadyServerRpc()
        {
            if (SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene ||
                !MissionPlanetCatalog.IsValidId(selectedMission.Value)) return;
            var button = HubDepartureFlow.Instance?.ReadyButton;
            // The same console volume validates local interaction and the remote avatar.
            // The server allows a small margin for the avatar's 10 Hz position updates.
            if (button == null || !button.Contains(transform.position, .8f))
                return;
            readyForDeparture.Value = readyForDeparture.Value == 0 ? 1 : 0;
        }

        public static void ResetHubMissionForAll()
        {
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned || !avatar.IsServer) continue;
                avatar.selectedMission.Value = 0;
                avatar.readyForDeparture.Value = 0;
            }
        }

        public static void RefreshPartySizeForAll()
        {
            var count = NetworkSession.Instance != null ? NetworkSession.Instance.PlayerCount : 0;
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
                if (avatar.IsSpawned && avatar.IsServer) avatar.partySize.Value = count;
        }

        private void Update()
        {
            if (IsServer && !IsOwner && combatHealth != null &&
                protectionUntil > 0f && Time.time >= protectionUntil)
            {
                protectionUntil = 0f;
                combatHealth.SetInvulnerable(this, false);
            }
            if (IsServer && !IsOwner && combatHealth != null &&
                shieldExpiresAt > 0f && Time.time >= shieldExpiresAt)
            {
                shieldExpiresAt = 0f;
                combatHealth.SetShield(0f);
            }
            if (!IsSpawned || !IsOwner) return;
            if (localActor == null) FindLocalActor();
            if (localActor == null || Time.unscaledTime < nextSendTime) return;
            nextSendTime = Time.unscaledTime + sendInterval;
            if (IsServer)
            {
                ApplyPose(localActor.position, localActor.rotation);
                if (MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name))
                    PublishMissionState();
            }
            else
            {
                var player = localActor.GetComponent<MissionPlayerController>();
                SendPoseServerRpc(localActor.position, localActor.rotation,
                    player != null ? (int)player.WeaponType : 0,
                    player != null && Input.GetKey(KeyCode.E),
                    player != null ? player.HealingCapacity : 2,
                    player != null ? player.RemainingShields : -1);
            }
        }

        [ServerRpc(Delivery = RpcDelivery.Unreliable)]
        private void SendPoseServerRpc(Vector3 position, Quaternion rotation, int weapon, bool held,
            int syringeCapacity, int shieldCount)
        {
            if (!Finite(position) || !Finite(rotation)) return;
            var now = Time.time;
            if (lastPoseAt > 0f &&
                (position - transform.position).sqrMagnitude >
                Mathf.Pow(2f + 25f * Mathf.Max(0f, now - lastPoseAt), 2f)) return;
            lastPoseAt = now;
            if (MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name))
            {
                EnsureHostCombatProxy();
                if (!combatWeaponLocked && weapon >= 0 && weapon <= (int)PlayerWeaponType.Revolver)
                {
                    ConfigureHostWeapon((PlayerWeaponType)weapon);
                    combatWeaponLocked = true;
                }
                interactionHeld = held;
                if (!shieldLoadoutLocked && shieldCount >= 0)
                {
                    serverShields = Mathf.Clamp(shieldCount, 0, 9);
                    shieldLoadoutLocked = true;
                }
                var capacity = Mathf.Clamp(syringeCapacity, 2, 4);
                if (capacity != serverSyringeCapacity)
                {
                    var used = serverSyringeCapacity - serverSyringes;
                    serverSyringeCapacity = capacity;
                    serverSyringes = Mathf.Max(0, capacity - used);
                }
            }
            ApplyPose(position, rotation);
        }

        private void PublishMissionState()
        {
            if (NetworkSession.Instance == null || NetworkSession.Instance.PlayerCount <= 1) return;
            var mission = FindObjectOfType<PayloadMissionController>();
            var waves = FindObjectOfType<PayloadWaveSpawner>();
            if (mission == null || waves == null || !mission.IsAuthority) return;
            var packet = MissionNetworkPacket.Capture(mission.Snapshot);
            packet.runId = NetworkSession.Instance.CurrentMissionRunId;
            packet.enemies = waves.CaptureNetworkEnemies();
            var sides = FindObjectOfType<SideMissionDirector>();
            if (sides != null)
            {
                packet.sideMissionStates = sides.CaptureNetworkStates();
                packet.sideMissionPositions = sides.CaptureNetworkObjectivePositions();
            }
            var fuel = FindObjectOfType<FuelDepotDirector>();
            if (fuel != null)
            {
                packet.fuelCellsCollected = fuel.CaptureNetworkCollected();
                packet.carriedFuelCell = fuel.CarryingIndex;
                packet.carriedFuelCellPosition = fuel.CarriedCellPosition;
            }
            var players = new List<NetworkPlayerHealthState>();
            foreach (var avatar in FindObjectsOfType<NetworkPlayerAvatar>())
            {
                if (!avatar.IsSpawned) continue;
                if (!avatar.IsOwner) avatar.EnsureHostCombatProxy();
                var health = avatar.IsOwner
                    ? localActor.GetComponent<ActorHealth>() : avatar.combatHealth;
                if (health == null) continue;
                players.Add(new NetworkPlayerHealthState
                {
                    clientId = (long)avatar.OwnerClientId,
                    health = health.CurrentHealth,
                    maximumHealth = health.MaxHealth,
                    shield = health.CurrentShield
                });
            }
            packet.players = players.ToArray();
            ReceiveMissionStateClientRpc(JsonUtility.ToJson(packet));
        }

        [ClientRpc]
        private void ReceiveMissionStateClientRpc(string json)
        {
            if (IsServer || !MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name)) return;
            var mission = FindObjectOfType<PayloadMissionController>();
            if (mission == null || mission.IsAuthority) return;
            var packet = JsonUtility.FromJson<MissionNetworkPacket>(json);
            if (packet == null || mission.RoutePlan == null) return;
            NetworkSession.Instance?.ApplyMissionRunId(packet.runId);
            FindObjectOfType<PayloadWaveSpawner>()?.ApplyNetworkEnemies(packet.enemies);
            FindObjectOfType<SideMissionDirector>()?.ApplyNetworkStates(
                packet.sideMissionStates, packet.sideMissionPositions);
            FindObjectOfType<FuelDepotDirector>()?.ApplyNetworkState(
                packet.fuelCellsCollected, packet.carriedFuelCell, packet.carriedFuelCellPosition);
            if (!mission.ApplySnapshot(packet.ToSnapshot())) return;
            if (!receivedMissionState)
            {
                receivedMissionState = true;
                Debug.Log("AD_NETWORK_MISSION_SYNC phase=" + packet.phase +
                    " enemies=" + (packet.enemies != null ? packet.enemies.Length : 0) +
                    " run=" + packet.runId);
            }
            var health = FindObjectOfType<MissionPlayerController>()?.GetComponent<ActorHealth>();
            if (health == null || packet.players == null) return;
            foreach (var player in packet.players)
                if (player.clientId == (long)NetworkManager.LocalClientId)
                {
                    health.ApplyNetworkSnapshot(player.health, player.maximumHealth);
                    if (!Mathf.Approximately(health.CurrentShield, player.shield))
                        health.SetShield(Mathf.Max(0f, player.shield));
                    break;
                }
        }

        [ServerRpc]
        public void RequestAttackServerRpc(Vector3 aimPoint, int weapon)
        {
            if (!MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name) ||
                !Finite(aimPoint) || weapon < 0 || weapon > (int)PlayerWeaponType.Revolver)
                return;
            EnsureHostCombatProxy();
            if (combatHealth == null || combatHealth.IsDead) return;
            if (!combatWeaponLocked || combatWeapon != (PlayerWeaponType)weapon) return;
            if (combatWeapon == PlayerWeaponType.Melee)
                combatMelee?.TryAttack(Time.time, aimPoint - transform.position);
            else
                combatRanged?.TryFire(aimPoint, Time.time);
        }

        [ServerRpc]
        public void RequestReloadServerRpc()
        {
            if (MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name))
                combatRanged?.TryReload(Time.time);
        }

        [ServerRpc]
        public void RequestHealServerRpc()
        {
            if (!MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name)) return;
            EnsureHostCombatProxy();
            if (combatHealth == null || combatHealth.IsDead ||
                combatHealth.CurrentHealth >= combatHealth.MaxHealth || serverSyringes <= 0) return;
            if (combatHealth.Heal(35f) <= 0f) return;
            serverSyringes--;
            combatHealth.SetInvulnerable(this, true);
            protectionUntil = Time.time + .5f;
        }

        [ServerRpc]
        public void RequestShieldServerRpc(int availableBeforeUse)
        {
            if (!MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name)) return;
            EnsureHostCombatProxy();
            if (!shieldLoadoutLocked && availableBeforeUse >= 0)
            {
                serverShields = Mathf.Clamp(availableBeforeUse, 0, 9);
                shieldLoadoutLocked = true;
            }
            if (combatHealth == null || combatHealth.IsDead || serverShields <= 0 ||
                combatHealth.CurrentShield > 0f || Time.time < shieldReadyAt) return;
            serverShields--;
            combatHealth.SetShield(45f);
            shieldExpiresAt = Time.time + 12f;
            shieldReadyAt = Time.time + 18f;
        }

        [ServerRpc]
        public void RequestInteractServerRpc()
        {
            if (!MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name)) return;
            EnsureHostCombatProxy();
            if (combatHealth == null || combatHealth.IsDead) return;
            FindObjectOfType<SideMissionDirector>()?.TryInteract(transform);
            FindObjectOfType<FuelDepotDirector>()?.TryInteract(transform);
        }

        [ServerRpc]
        public void RequestMissionServerRpc()
        {
            if (SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene) return;
            if (NetworkSession.Instance == null || !NetworkSession.Instance.CanStartSelectedMission)
                return;
            var portal = HubDepartureFlow.PortalCenter;
            if ((transform.position - new Vector3(portal.x, transform.position.y, portal.z)).sqrMagnitude > 12f)
                return;
            NetworkSession.Instance?.LoadSharedScene(
                MissionPlanetCatalog.ById(selectedMission.Value).SceneName);
        }

        [ServerRpc]
        public void RequestHubServerRpc()
        {
            if (OwnerClientId == NetworkManager.ServerClientId &&
                MissionPlanetCatalog.IsMissionScene(SceneManager.GetActiveScene().name))
                NetworkSession.Instance?.LoadSharedScene(GameSceneFlow.DepartureHubScene);
        }

        private void ApplyPose(Vector3 position, Quaternion rotation)
        {
            if (!Finite(position) || !Finite(rotation)) return;
            transform.SetPositionAndRotation(position, rotation);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            localActor = null;
            lastPoseAt = 0f;
            receivedMissionState = false;
            if (!MissionPlanetCatalog.IsMissionScene(scene.name))
            {
                interactionHeld = false;
                if (combatHealth != null) combatHealth.SetInvulnerable(this, false);
                protectionUntil = 0f;
                var collider = GetComponent<CapsuleCollider>();
                if (collider != null) collider.enabled = false;
            }
        }

        private void FindLocalActor()
        {
            if (!IsOwner) return;
            var sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == GameSceneFlow.DepartureHubScene)
            {
                var player = FindObjectOfType<HubPlayerController>();
                localActor = player != null ? player.transform : null;
            }
            else if (MissionPlanetCatalog.IsMissionScene(sceneName))
            {
                var player = FindObjectOfType<MissionPlayerController>();
                localActor = player != null ? player.transform : null;
            }
        }

        private void SetVisible(bool visible)
        {
            if (renderers == null) return;
            foreach (var part in renderers) part.enabled = visible;
        }

        private static bool Finite(Vector3 value) =>
            Finite(value.x) && Finite(value.y) && Finite(value.z);

        private static bool Finite(Quaternion value) =>
            Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

using System;
using System.Collections.Generic;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Gameplay.Support
{
    /// <summary>Each player owns a wallet and ability cooldowns. A network server can call TryUseAbility after validating the owner.</summary>
    public sealed class PlayerSupportController : MonoBehaviour
    {
        [SerializeField] private SupportAbilityDefinition[] abilities = SupportAbilityDefinition.CreateDefaults();
        private readonly Dictionary<string, float> nextReadyTimes = new Dictionary<string, float>();
        private readonly List<AutoTurret> turrets = new List<AutoTurret>();
        private readonly List<Material> shieldMaterials = new List<Material>();
        private PlayerTraitProfile profile;
        private PayloadMissionController mission;
        private SideMissionDirector sideMissions;
        private PayloadWaveSpawner waves;
        private ActorHealth health;
        private PlayerSupportWallet wallet;
        private PlayerMissionSupply supply;
        private Text hudText;
        private GameObject resultPanel;
        private int startingCredits;
        private string localRunId;
        private int sideRewardsEarned;
        private int remainingShields;
        private int usedTurrets;
        private int pendingTurrets;
        private int usedShields;
        private int cargoShieldEquipped;
        private int cargoShieldInstalled;
        private bool terminalRewardGranted;
        private bool fuelPackApplied;
        private bool preparedFuelPack;
        private bool cargoEquipmentInstalled;
        private bool rewardPending;
        private string rewardError;
        private GameObject shieldVisual;
        private GameObject cargoShieldVisual;
        private GameObject fuelPackVisual;
        private Material fuelPackMaterial;
        private float shieldExpiresAt;

        public PlayerSupportWallet Wallet => wallet;
        public int RemainingShields => remainingShields;
        public bool IsConfigured => wallet != null;
        public IReadOnlyList<SupportAbilityDefinition> Abilities => abilities;
        public int ActiveTurretCount
        {
            get { turrets.RemoveAll(turret => turret == null); return turrets.Count; }
        }

        private void Awake()
        {
            var catalog = Resources.Load<SupportAbilityCatalog>("SupportAbilityCatalog");
            if (catalog != null && catalog.Abilities != null)
                abilities = catalog.Abilities;
        }

        public void Configure(PlayerTraitProfile owner, PayloadMissionController payloadMission,
            SideMissionDirector objectives, PayloadWaveSpawner spawner,
            IPlayerSupportStore accountStore = null)
        {
            Unsubscribe();
            profile = owner;
            mission = payloadMission;
            sideMissions = objectives;
            waves = spawner;
            health = GetComponent<ActorHealth>();
            if (profile == null || !profile.IsLocalOwner || string.IsNullOrWhiteSpace(profile.AccountId)) return;
            wallet = new PlayerSupportWallet(profile.AccountId, accountStore ?? new ProfileSupportStore(profile));
            supply = new PlayerMissionSupply(profile.AccountId, new LocalPlayerMissionSupplyStore());
            startingCredits = wallet.Credits;
            localRunId = Guid.NewGuid().ToString("N");
            sideRewardsEarned = 0;
            profile.TakePreparedSupport(out var equippedTurrets, out remainingShields,
                out cargoShieldEquipped, out preparedFuelPack);
            usedTurrets = 0;
            pendingTurrets = equippedTurrets;
            cargoShieldInstalled = 0;
            usedShields = 0;
            cargoEquipmentInstalled = false;
            terminalRewardGranted = false;
            fuelPackApplied = false;
            if (mission != null) mission.PhaseChanged += OnMissionPhaseChanged;
            profile.Changed += OnProfileChanged;
            BuildHud();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (health != null && health.CurrentShield > 0f) health.SetShield(0f);
            foreach (var material in shieldMaterials)
                if (material != null) Destroy(material);
            if (fuelPackMaterial != null) Destroy(fuelPackMaterial);
        }

        private void Unsubscribe()
        {
            if (mission != null) mission.PhaseChanged -= OnMissionPhaseChanged;
            if (profile != null) profile.Changed -= OnProfileChanged;
        }

        private void OnProfileChanged() => wallet?.Reload();

        private void Update()
        {
            if (wallet == null) return;
            if (health != null && health.CurrentShield > 0f && Time.time >= shieldExpiresAt)
                health.SetShield(0f);
            if (shieldVisual != null) shieldVisual.SetActive(health != null && health.CurrentShield > 0f);
            if (shieldVisual != null && shieldVisual.activeSelf)
                shieldVisual.transform.Rotate(0f, Time.deltaTime * 40f, 0f, Space.Self);
            if (abilities != null && (MissionPauseMenu.Instance == null || !MissionPauseMenu.Instance.IsOpen))
                foreach (var ability in abilities)
                    if (ability != null && ability.key != KeyCode.None &&
                        ability.effect == SupportEffectKind.PersonalShield &&
                        Input.GetKeyDown(ability.key)) TryUseAbility(ability.id);
            if (rewardPending && resultPanel != null)
                UpdateResultDetails(mission != null ? mission.Snapshot.Phase : PayloadMissionPhase.Failed,
                    0, 0);
            RefreshHud();
        }

        public bool TryUseAbility(string id)
        {
            var ability = FindAbility(id);
            if (wallet == null || profile == null || !profile.IsLocalOwner || ability == null ||
                ability.effect != SupportEffectKind.PersonalShield ||
                health == null || health.IsDead || mission == null ||
                mission.Snapshot.Phase == PayloadMissionPhase.Completed ||
                mission.Snapshot.Phase == PayloadMissionPhase.Failed ||
                mission.Snapshot.Phase == PayloadMissionPhase.Escaped ||
                mission.Snapshot.IsRelayChoicePending ||
                nextReadyTimes.TryGetValue(id, out var readyAt) && Time.time < readyAt)
                return false;

            if (health.CurrentShield > 0f || remainingShields <= 0) return false;
            nextReadyTimes[id] = Time.time + Mathf.Max(0f, ability.cooldown);
            switch (ability.effect)
            {
                case SupportEffectKind.PersonalShield:
                    remainingShields--;
                    usedShields++;
                    health.SetShield(Mathf.Max(.1f, ability.power));
                    shieldExpiresAt = Time.time + Mathf.Max(.1f, ability.duration);
                    EnsureShieldVisual();
                    shieldVisual.SetActive(true);
                    NetworkSession.Instance?.ReportMissionShieldUse(remainingShields + 1);
                    break;
            }
            RefreshHud();
            return true;
        }

        public void SetAbilities(SupportAbilityDefinition[] definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in definitions)
                if (definition == null || string.IsNullOrWhiteSpace(definition.id) ||
                    definition.cost <= 0 || !Enum.IsDefined(typeof(SupportEffectKind), definition.effect) ||
                    !ids.Add(definition.id))
                    throw new ArgumentException("Ability IDs must be unique and costs positive.", nameof(definitions));
            abilities = (SupportAbilityDefinition[])definitions.Clone();
            RefreshHud();
        }

        private SupportAbilityDefinition FindAbility(string id)
        {
            if (abilities == null) return null;
            foreach (var ability in abilities)
                if (ability != null && string.Equals(ability.id, id, StringComparison.Ordinal)) return ability;
            return null;
        }

        private void SpawnTurret(SupportAbilityDefinition ability)
        {
            var turretObject = new GameObject("Auto Turret");
            turretObject.transform.SetParent(AutoTurret.CargoMountParent(mission.CargoTransform), false);
            turretObject.transform.localPosition = AutoTurret.CargoMountLocalPosition(ActiveTurretCount);
            turretObject.transform.localScale = Vector3.one * AutoTurret.CargoMountScale;
            var turret = turretObject.AddComponent<AutoTurret>();
            turret.Configure(profile.AccountId, waves, 3600f,
                Mathf.Max(.1f, ability.power));
            turrets.Add(turret);
        }

        private void EnsureCargoShieldVisual()
        {
            if (cargoShieldVisual != null || mission?.CargoTransform == null) return;
            cargoShieldVisual = new GameObject("Cargo Shield Upgrade", typeof(CargoShieldBubbleView));
            cargoShieldVisual.transform.SetParent(mission.CargoTransform, false);
            cargoShieldVisual.GetComponent<CargoShieldBubbleView>().Configure(mission.CargoHealth);
        }

        private void EnsureFuelPackVisual()
        {
            if (fuelPackVisual != null || mission?.CargoTransform == null) return;
            fuelPackVisual = new GameObject("Cargo Fuel Pack Upgrade");
            fuelPackVisual.transform.SetParent(mission.CargoTransform, false);
            fuelPackMaterial = new Material(Shader.Find("Standard"));
            fuelPackMaterial.color = new Color(.9f, .45f, .11f);
            for (var side = -1; side <= 1; side += 2)
            {
                var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tank.name = "Cargo Fuel Tank";
                tank.transform.SetParent(fuelPackVisual.transform, false);
                tank.transform.localPosition = new Vector3(side * .75f, 1.65f, -1f);
                tank.transform.localScale = new Vector3(.25f, .45f, .25f);
                tank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tank.GetComponent<Renderer>().sharedMaterial = fuelPackMaterial;
                Destroy(tank.GetComponent<Collider>());
            }
        }

        private void EnsureShieldVisual()
        {
            if (shieldVisual != null) return;
            shieldVisual = new GameObject("Personal Shield");
            shieldVisual.transform.SetParent(transform, false);
            for (var ring = 0; ring < 3; ring++)
            {
                var ringObject = new GameObject("Shield Ring " + ring, typeof(LineRenderer));
                ringObject.transform.SetParent(shieldVisual.transform, false);
                var line = ringObject.GetComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = 32;
                line.widthMultiplier = .045f;
                var material = new Material(Shader.Find("Sprites/Default"));
                line.material = material;
                shieldMaterials.Add(material);
                line.startColor = line.endColor = new Color(.15f, .8f, 1f, .85f);
                var height = .45f + ring * .5f;
                var radius = ring == 1 ? 1.05f : .85f;
                for (var index = 0; index < line.positionCount; index++)
                {
                    var angle = index * Mathf.PI * 2f / line.positionCount;
                    line.SetPosition(index, new Vector3(Mathf.Cos(angle) * radius, height,
                        Mathf.Sin(angle) * radius));
                }
            }
        }

        private void OnMissionPhaseChanged(PayloadMissionPhase previous, PayloadMissionPhase current)
        {
            if (previous == PayloadMissionPhase.Activating && current == PayloadMissionPhase.Escorting &&
                mission != null && mission.IsAuthority)
            {
                InstallPreparedCargoEquipment();
                if (!fuelPackApplied)
                {
                    fuelPackApplied = true;
                    if (mission.Snapshot.FuelRemaining < mission.Snapshot.FuelCapacity - .01f &&
                        (preparedFuelPack || supply != null && supply.TryConsume()))
                    {
                        preparedFuelPack = false;
                        mission.AddFuel(PlayerMissionSupply.FuelPackSeconds);
                    }
                }
            }
            if (terminalRewardGranted || current != PayloadMissionPhase.Completed &&
                current != PayloadMissionPhase.Failed && current != PayloadMissionPhase.Escaped) return;
            terminalRewardGranted = true;
            var completedObjectives = 0;
            if (sideMissions != null)
                for (var index = 0; index < sideMissions.Count; index++)
                    if (sideMissions.StateAt(index) == SideMissionState.Completed)
                        completedObjectives++;
            var reward = MissionRewardPolicy.Calculate(current, completedObjectives,
                mission != null ? mission.Snapshot.NormalizedProgress : 0f);
            var runId = NetworkSession.IsConnected
                ? NetworkSession.Instance.CurrentMissionRunId : null;
            if (string.IsNullOrEmpty(runId)) runId = localRunId;
            if (NetworkSession.IsConnected && NetworkSession.Instance != null &&
                !string.IsNullOrEmpty(NetworkSession.Instance.CurrentMissionRunId))
            {
                var sync = MissionRewardSync.Ensure();
                if (NetworkSession.Instance.IsHost)
                    sync.FinishRun(runId, (int)current, completedObjectives,
                        mission != null ? mission.Snapshot.NormalizedProgress : 0f);
                var terminalPhase = current;
                var breakdown = reward;
                rewardPending = true;
                sync.WaitForReward(runId, paid =>
                {
                    if (this == null) return;
                    wallet?.Reload();
                    rewardPending = false;
                    rewardError = paid < 0 ? MissionRewardSync.Status : null;
                    sideRewardsEarned = paid > 0 ? breakdown.Objectives : 0;
                    UpdateResultDetails(terminalPhase,
                        paid > 0 ? breakdown.Delivery : 0,
                        paid > 0 ? breakdown.Evacuation : 0);
                });
                sideRewardsEarned = 0;
                ShowResult(current, 0, 0);
                return;
            }
            var settled = profile != null && profile.SettleMissionReward(runId, reward.Total,
                current == PayloadMissionPhase.Completed);
            if (settled) wallet?.Reload();
            sideRewardsEarned = settled ? reward.Objectives : 0;
            ShowResult(current, settled ? reward.Delivery : 0,
                settled ? reward.Evacuation : 0);
        }

        private void InstallPreparedCargoEquipment()
        {
            if (cargoEquipmentInstalled || mission?.CargoTransform == null) return;
            cargoEquipmentInstalled = true;
            var turretDefinition = FindAbility("support.turret");
            for (var index = 0; index < pendingTurrets && turretDefinition != null; index++)
                SpawnTurret(turretDefinition);
            usedTurrets = ActiveTurretCount;
            pendingTurrets = 0;
            var cargoShieldDefinition = FindAbility("support.cargo_shield");
            if (cargoShieldEquipped > 0 && mission.CargoHealth != null &&
                cargoShieldDefinition != null)
            {
                mission.CargoHealth.SetShield(Mathf.Max(.1f, cargoShieldDefinition.power));
                EnsureCargoShieldVisual();
                cargoShieldInstalled = cargoShieldEquipped;
            }
        }

        private void ShowResult(PayloadMissionPhase phase, int completion, int evacuation)
        {
            var canvas = FindObjectOfType<MissionHud>()?.GetComponent<Canvas>();
            if (canvas == null || wallet == null || resultPanel != null) return;
            resultPanel = new GameObject("Mission Result", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            var rect = resultPanel.GetComponent<RectTransform>();
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(740f, 470f);
            resultPanel.GetComponent<Image>().color = new Color(.015f, .045f, .055f, .96f);
            resultPanel.GetComponent<Image>().raycastTarget = false;
            var title = phase == PayloadMissionPhase.Completed ? "배송 완료" :
                phase == PayloadMissionPhase.Escaped ? "화물 손실 · 승무원 탈출" : "임무 실패";
            var details = ResultDetails(completion, evacuation);
            MakeResultText(rect, "Result Title", title, 42,
                phase == PayloadMissionPhase.Completed ? new Color(.4f, 1f, .78f) :
                new Color(1f, .61f, .38f), new Vector2(0f, 172f), new Vector2(680f, 78f));
            MakeResultText(rect, "Reward Breakdown", details, 26, Color.white,
                new Vector2(0f, -35f), new Vector2(650f, 300f));
            rect.SetAsLastSibling();
        }

        private void UpdateResultDetails(PayloadMissionPhase phase, int completion, int evacuation)
        {
            if (resultPanel == null) { ShowResult(phase, completion, evacuation); return; }
            var label = resultPanel.transform.Find("Reward Breakdown")?.GetComponent<Text>();
            if (label != null) label.text = ResultDetails(completion, evacuation);
        }

        private string ResultDetails(int completion, int evacuation) =>
            "임무 보상                 +" + (rewardPending ? "확인 중" : completion + "C") + "\n" +
                "선택 임무                 +" + sideRewardsEarned + "C\n" +
                "탈출 보상                 +" + evacuation + "C\n" +
                "출격 지원 사용           포탑 " + usedTurrets + " · 개인 실드 " + usedShields +
                " · 화물 방어막 " + cargoShieldInstalled + "\n\n" +
                "출격 전 " + startingCredits + "C     →     현재 " + wallet.Credits + "C\n\n" +
                (rewardPending ? MissionRewardSync.Status + "\n" :
                    !string.IsNullOrEmpty(rewardError) ? rewardError + "\n" : string.Empty) +
                "ESC  ·  기지로 복귀";

        private static void MakeResultText(RectTransform parent, string name, string value,
            int fontSize, Color color, Vector2 position, Vector2 size)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = label.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.text = value;
        }

        private void BuildHud()
        {
            if (hudText != null) return;
            var canvas = FindObjectOfType<MissionHud>()?.GetComponent<Canvas>();
            if (canvas == null) return;
            var panel = new GameObject("Support Equipment HUD", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-16f, 18f);
            rect.sizeDelta = new Vector2(300f, 94f);
            var background = panel.GetComponent<Image>();
            background.color = new Color(.025f, .07f, .09f, .87f);
            background.raycastTarget = false;
            var label = new GameObject("Support Equipment Label", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text));
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(9f, 7f);
            labelRect.offsetMax = new Vector2(-8f, -6f);
            hudText = label.GetComponent<Text>();
            hudText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            hudText.fontSize = 15;
            hudText.color = new Color(.85f, .98f, 1f);
            hudText.alignment = TextAnchor.UpperLeft;
            hudText.raycastTarget = false;
            RefreshHud();
        }

        private void RefreshHud()
        {
            if (hudText == null || wallet == null) return;
            var content = "출격 지원 장비  ·  이번 임무 한정" +
                "\n화물 포탑 " + ActiveTurretCount + "기 · 방어막 " +
                Mathf.CeilToInt(mission?.CargoHealth?.CurrentShield ?? 0f);
            if (abilities != null)
                foreach (var ability in abilities)
                {
                    if (ability == null || ability.effect != SupportEffectKind.PersonalShield) continue;
                    var ready = nextReadyTimes.TryGetValue(ability.id, out var time)
                        ? Mathf.Max(0f, time - Time.time) : 0f;
                    var count = remainingShields;
                    var status = count <= 0 ? "소진" :
                        ready > 0f ? Mathf.CeilToInt(ready) + "초" : "준비";
                    content += "\n" + ability.key.ToString().Replace("Alpha", "") + " " +
                        ability.displayName + "  " + count + "개  ·  " + status;
                }
            hudText.text = content;
        }
    }
}

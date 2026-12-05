using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay.Payload;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Gameplay
{
    /// <summary>Local player's mission syringes. Capacity comes from that player's saved traits.</summary>
    public sealed class PlayerHealingController : MonoBehaviour
    {
        [SerializeField, Min(.1f)] private float healAmount = 35f;
        [SerializeField, Min(.1f)] private float protectionSeconds = .5f;
        private PlayerTraitProfile profile;
        private ActorHealth health;
        private PayloadMissionController mission;
        private SideMissionDirector sideMissions;
        private FuelDepotDirector fuelDepots;
        private Text hudText;
        private float protectionEndTime;
        private bool protectionActive;

        public int Capacity { get; private set; }
        public int Remaining { get; private set; }
        public bool IsProtected => protectionActive;
        public float HealAmount => healAmount;
        public float ProtectionSeconds => protectionSeconds;

        public void Configure(PlayerTraitProfile owner, ActorHealth actorHealth,
            PayloadMissionController payloadMission, SideMissionDirector objectives,
            FuelDepotDirector depots)
        {
            ClearProtection();
            Unsubscribe();
            profile = owner;
            health = actorHealth;
            mission = payloadMission;
            sideMissions = objectives;
            fuelDepots = depots;
            Capacity = profile != null ? profile.SyringeCapacity : 2;
            Remaining = Capacity;
            if (profile != null) profile.Changed += RefreshCapacity;
            if (sideMissions != null) sideMissions.ObjectiveCompleted += OnSideMissionCompleted;
            if (fuelDepots != null) fuelDepots.CellPickedUp += OnFuelCellPickedUp;
            BuildHud();
            RefreshHud();
        }

        private void OnDisable() => ClearProtection();

        private void OnDestroy()
        {
            ClearProtection();
            Unsubscribe();
        }

        private void ClearProtection()
        {
            if (health != null) health.SetInvulnerable(this, false);
            protectionActive = false;
        }

        private void Unsubscribe()
        {
            if (profile != null) profile.Changed -= RefreshCapacity;
            if (sideMissions != null) sideMissions.ObjectiveCompleted -= OnSideMissionCompleted;
            if (fuelDepots != null) fuelDepots.CellPickedUp -= OnFuelCellPickedUp;
        }

        public bool TryStartUse(float now)
        {
            if (!enabled || profile == null || !profile.IsLocalOwner || health == null ||
                health.IsDead || health.CurrentHealth >= health.MaxHealth - .01f ||
                Remaining <= 0 || protectionActive || float.IsNaN(now) || float.IsInfinity(now) ||
                mission != null && (mission.Snapshot.Phase == PayloadMissionPhase.Completed ||
                                    mission.Snapshot.Phase == PayloadMissionPhase.Failed ||
                                    mission.Snapshot.Phase == PayloadMissionPhase.Escaped))
                return false;
            if (health.Heal(healAmount) <= 0f) return false;
            Remaining--;
            protectionActive = true;
            protectionEndTime = now + protectionSeconds;
            health.SetInvulnerable(this, true);
            RefreshHud();
            return true;
        }

        public void Tick(float now)
        {
            if (!protectionActive || float.IsNaN(now) || float.IsInfinity(now)) return;
            if (health == null || health.IsDead)
            {
                ClearProtection();
                RefreshHud();
                return;
            }
            if (now < protectionEndTime) return;
            ClearProtection();
            RefreshHud();
        }

        public bool Refill()
        {
            if (profile == null || !profile.IsLocalOwner || Remaining >= Capacity) return false;
            Remaining++;
            RefreshHud();
            return true;
        }

        private void OnFuelCellPickedUp(int index, Transform collector)
        {
            if (collector == transform) Refill();
        }

        private void OnSideMissionCompleted(int index, SideMissionKind kind) => Refill();

        private void RefreshCapacity()
        {
            Capacity = profile != null ? profile.SyringeCapacity : 2;
            Remaining = Mathf.Min(Remaining, Capacity);
            RefreshHud();
        }

        private void Update()
        {
            if (hudText != null) RefreshHud();
        }

        private void BuildHud()
        {
            if (hudText != null || profile == null || !profile.IsLocalOwner) return;
            var canvas = FindObjectOfType<MissionHud>()?.GetComponent<Canvas>();
            if (canvas == null) return;
            var panel = new GameObject("Healing Syringe HUD", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(64f, 106f);
            rect.sizeDelta = new Vector2(620f, 38f);
            var image = panel.GetComponent<Image>();
            image.color = new Color(.015f, .08f, .085f, .9f);
            image.raycastTarget = false;
            var label = new GameObject("Syringe Count", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text));
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            hudText = label.GetComponent<Text>();
            hudText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            hudText.fontSize = 22;
            hudText.color = new Color(.64f, 1f, .85f);
            hudText.alignment = TextAnchor.MiddleCenter;
            hudText.raycastTarget = false;
        }

        private void RefreshHud()
        {
            if (hudText == null) return;
            hudText.text = protectionActive
                ? $"응급 주사 보호  ·  {Mathf.Max(0f, protectionEndTime - Time.time):0.0}초"
                : $"{PlayerInputBindings.DisplayName(PlayerAction.Heal)}  응급 주사  {Remaining}/{Capacity}  ·  즉시 체력 +{healAmount:0}";
        }
    }
}

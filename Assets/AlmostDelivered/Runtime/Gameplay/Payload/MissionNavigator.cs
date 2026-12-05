using System;
using System.Collections;
using System.Collections.Generic;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Gameplay.Payload
{
    [Serializable]
    public sealed class NavigatorLine
    {
        public string id;
        public string text;
        public int priority;
    }

    [Serializable]
    public sealed class NavigatorLineLibrary
    {
        public NavigatorLine[] lines;
    }

    /// <summary>Local, prerecorded corporate dispatch voice; never makes tactical decisions.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class MissionNavigator : MonoBehaviour
    {
        [SerializeField] private PayloadMissionController mission;
        [SerializeField] private PayloadWaveSpawner waves;
        [SerializeField] private SideMissionDirector sideMissions;
        [SerializeField] private Transform localPlayer;
        [SerializeField] private GameObject messagePanel;
        [SerializeField] private Text messageText;
        [SerializeField, Min(1f)] private float sideMissionNoticeRadius = 28f;
        [SerializeField, Range(.05f, .8f)] private float criticalHealthFraction = .35f;
        [SerializeField, Range(.2f, 1f)] private float recoveredHealthFraction = .7f;

        private readonly Dictionary<string, NavigatorLine> lines = new Dictionary<string, NavigatorLine>();
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        private readonly HashSet<int> noticedSideMissions = new HashSet<int>();
        private readonly List<NavigatorLine> pending = new List<NavigatorLine>();
        private AudioSource voice;
        private NavigatorLine current;
        private float currentEndsAt;
        private int observedCargoSection = -1;
        private bool cargoLowEpisodeActive;
        private int cargoLowEpisodeCount;
        private bool cargoSarcasmUsed;
        private bool warnedFuelEmpty;
        private ActorHealth playerHealth;
        private float lastPlayerHealth;
        private float lastPlayerMaximum;
        private int playerLowHitCount;
        private bool playerSarcasmUsed;

        public string CurrentCueId => current?.id;
        public string CurrentSubtitle => messageText != null ? messageText.text : null;
        public bool IsPlayingVoice => voice != null && voice.isPlaying;

        public void Configure(PayloadMissionController controller, PayloadWaveSpawner spawner,
            SideMissionDirector objectives, Transform player, GameObject panel, Text subtitle)
        {
            mission = controller;
            waves = spawner;
            sideMissions = objectives;
            localPlayer = player;
            messagePanel = panel;
            messageText = subtitle;
        }

        private void Awake()
        {
            voice = GetComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.volume = .9f;
            var asset = Resources.Load<TextAsset>("Navigator/lines");
            var library = asset != null ? JsonUtility.FromJson<NavigatorLineLibrary>(asset.text) : null;
            if (library?.lines != null)
                foreach (var line in library.lines)
                    if (line != null && !string.IsNullOrEmpty(line.id)) lines[line.id] = line;
            if (messagePanel != null) messagePanel.SetActive(false);
        }

        private IEnumerator Start()
        {
            if (mission != null) mission.PhaseChanged += OnPhaseChanged;
            if (waves != null) waves.WaveStarted += OnWaveStarted;
            if (localPlayer != null)
            {
                playerHealth = localPlayer.GetComponent<ActorHealth>();
                if (playerHealth != null)
                {
                    lastPlayerHealth = playerHealth.CurrentHealth;
                    lastPlayerMaximum = playerHealth.MaxHealth;
                    playerHealth.HealthChanged += OnPlayerHealthChanged;
                }
            }
            yield return new WaitForSeconds(.9f);
            if (mission == null) yield break;
            switch (mission.Snapshot.Phase)
            {
                case PayloadMissionPhase.Recovering:
                case PayloadMissionPhase.Activating:
                case PayloadMissionPhase.Deploying:
                    Announce("MissionStart");
                    break;
                case PayloadMissionPhase.Escorting:
                    Announce("CargoOnline");
                    break;
                case PayloadMissionPhase.EvacuationTravel:
                    Announce("Evacuate");
                    break;
            }
        }

        private void OnDestroy()
        {
            if (mission != null) mission.PhaseChanged -= OnPhaseChanged;
            if (waves != null) waves.WaveStarted -= OnWaveStarted;
            if (playerHealth != null) playerHealth.HealthChanged -= OnPlayerHealthChanged;
        }

        private void Update()
        {
            if (current != null && Time.unscaledTime >= currentEndsAt)
            {
                current = null;
                if (messagePanel != null) messagePanel.SetActive(false);
                if (pending.Count > 0)
                {
                    var best = 0;
                    for (var i = 1; i < pending.Count; i++)
                        if (pending[i].priority > pending[best].priority) best = i;
                    var next = pending[best];
                    pending.RemoveAt(best);
                    Play(next);
                }
            }
            if (mission == null) return;
            var state = mission.Snapshot;
            if (state.Phase == PayloadMissionPhase.Completed ||
                state.Phase == PayloadMissionPhase.Failed ||
                state.Phase == PayloadMissionPhase.EvacuationTravel ||
                state.Phase == PayloadMissionPhase.EvacuationDefense ||
                state.Phase == PayloadMissionPhase.Escaped) return;

            CheckCargoHealth(state);
            if (state.IsOutOfFuel && !warnedFuelEmpty && mission.HasActivatedCargo)
            {
                warnedFuelEmpty = true;
                Announce("FuelEmpty");
            }
            else if (!state.IsOutOfFuel) warnedFuelEmpty = false;

            if (sideMissions == null || localPlayer == null) return;
            for (var index = 0; index < sideMissions.Count; index++)
            {
                if (noticedSideMissions.Contains(index) ||
                    sideMissions.StateAt(index) != SideMissionState.Available) continue;
                var offset = sideMissions.PlacementAt(index).position - localPlayer.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > sideMissionNoticeRadius * sideMissionNoticeRadius) continue;
                noticedSideMissions.Add(index);
                Announce(sideMissions.PlacementAt(index).kind == SideMissionKind.Commander
                    ? "CommanderNearby" : "BonusNearby");
            }
        }

        private void OnPhaseChanged(PayloadMissionPhase previous, PayloadMissionPhase next)
        {
            if (next == PayloadMissionPhase.CheckpointDefense ||
                next == PayloadMissionPhase.FinalDefense)
                Announce("HeavyWave");
            else if (next == PayloadMissionPhase.Escorting &&
                (previous == PayloadMissionPhase.Activating || previous == PayloadMissionPhase.Recovering))
                Announce("CargoOnline");
            else if (next == PayloadMissionPhase.EvacuationTravel)
                Announce("Evacuate");
            else if (next == PayloadMissionPhase.EvacuationDefense)
                Announce("DefendExtraction");
        }

        private void OnWaveStarted(int waveId, IReadOnlyCollection<int> enemyIds)
        {
            if (waveId > PayloadWaveSpawner.RecoveryWaveId && enemyIds != null && enemyIds.Count > 0)
                Announce("HeavyWave");
        }

        private void CheckCargoHealth(PayloadMissionSnapshot state)
        {
            if (state.CargoMaximumHealth <= 0f || state.CargoHealth <= 0f) return;
            if (observedCargoSection != state.CargoDestructions)
            {
                observedCargoSection = state.CargoDestructions;
                cargoLowEpisodeActive = false;
            }
            var fraction = state.CargoHealth / state.CargoMaximumHealth;
            if (fraction >= recoveredHealthFraction) cargoLowEpisodeActive = false;
            if (fraction > criticalHealthFraction || cargoLowEpisodeActive) return;
            cargoLowEpisodeActive = true;
            cargoLowEpisodeCount++;
            if (cargoLowEpisodeCount >= 3 && !cargoSarcasmUsed)
            {
                cargoSarcasmUsed = true;
                Announce("CargoCriticalSarcasm");
            }
            else Announce("CargoCritical");
        }

        private void OnPlayerHealthChanged(float current, float maximum)
        {
            var damaged = Mathf.Approximately(maximum, lastPlayerMaximum) &&
                current < lastPlayerHealth - .001f;
            lastPlayerHealth = current;
            lastPlayerMaximum = maximum;
            if (maximum <= 0f) return;
            if (current / maximum >= recoveredHealthFraction) playerLowHitCount = 0;
            if (!damaged || current <= 0f || current / maximum > criticalHealthFraction ||
                mission == null || mission.Snapshot.Phase == PayloadMissionPhase.Completed ||
                mission.Snapshot.Phase == PayloadMissionPhase.Failed) return;
            playerLowHitCount++;
            if (playerLowHitCount == 1) Announce("PlayerCritical");
            else if (playerLowHitCount >= 3 && !playerSarcasmUsed)
            {
                playerSarcasmUsed = true;
                Announce("PlayerCriticalSarcasm");
            }
        }

        private void Announce(string id)
        {
            if (!lines.TryGetValue(id, out var line) || messageText == null || messagePanel == null) return;
            if (lastPlayed.TryGetValue(id, out var last) && Time.unscaledTime - last < 12f) return;
            if (current != null && current.id == id || pending.Exists(item => item.id == id)) return;
            if (current == null || Time.unscaledTime >= currentEndsAt || line.priority > current.priority)
            {
                Play(line);
                return;
            }
            if (pending.Count < 3) pending.Add(line);
        }

        private void Play(NavigatorLine line)
        {
            current = line;
            lastPlayed[line.id] = Time.unscaledTime;
            messageText.text = line.text;
            messagePanel.SetActive(true);
            voice.Stop();
            voice.clip = Resources.Load<AudioClip>("Navigator/" + line.id);
            if (voice.clip != null) voice.Play();
            currentEndsAt = Time.unscaledTime + Mathf.Max(2.8f,
                voice.clip != null ? voice.clip.length + .45f : line.text.Length * .12f);
        }
    }
}

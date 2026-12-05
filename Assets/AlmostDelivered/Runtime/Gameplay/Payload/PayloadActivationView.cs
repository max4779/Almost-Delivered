using UnityEngine;

namespace AlmostDelivered.Gameplay.Payload
{
    [RequireComponent(typeof(LineRenderer), typeof(AudioSource))]
    public sealed class PayloadActivationView : MonoBehaviour
    {
        private const int SegmentCount = 64;

        [SerializeField] private PayloadMissionController mission;
        [SerializeField] private LineRenderer ring;
        [SerializeField] private TextMesh label;
        [SerializeField] private AudioSource startupAudio;
        [SerializeField, Min(.1f)] private float baseRadius = 2.15f;
        private bool subscribed;
        private AudioClip runtimeStartupClip;

        public bool IsVisible => ring != null && ring.enabled;
        public TextMesh Label => label;

        public void Configure(PayloadMissionController missionController, Material material)
        {
            Unsubscribe();
            mission = missionController;
            if (mission != null) baseRadius = mission.CargoInteractionRadius;
            EnsureVisuals();
            if (material != null)
            {
                ring.sharedMaterial = material;
            }

            Subscribe();
            Refresh();
        }

        private void OnEnable()
        {
            EnsureVisuals();
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (startupAudio != null)
            {
                startupAudio.Stop();
            }
        }

        private void OnDestroy()
        {
            if (runtimeStartupClip != null)
            {
                Destroy(runtimeStartupClip);
            }
        }

        private void Update()
        {
            if (!IsVisible)
            {
                return;
            }

            DrawRing(baseRadius);
            if (Camera.main != null && label != null)
            {
                var direction = label.transform.position - Camera.main.transform.position;
                if (direction.sqrMagnitude > .0001f)
                {
                    label.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                }
            }
        }

        public void Refresh()
        {
            EnsureVisuals();
            var active = mission != null && mission.Snapshot.Phase == PayloadMissionPhase.Activating;
            var running = active && mission.Snapshot.IsActivationInputHeld;
            ring.enabled = active;
            label.gameObject.SetActive(active);
            RefreshAudio(running);
            if (!active)
            {
                return;
            }

            var progress = mission.Snapshot.ActivationProgress;
            var color = Color.Lerp(new Color(1f, .48f, .05f, .9f), new Color(.1f, .95f, 1f, .95f), progress);
            ring.startColor = color;
            ring.endColor = color;
            label.color = color;
            label.text = running
                ? $"CARGO STARTUP  {Mathf.RoundToInt(progress * 100f)}%"
                : $"HOLD E  {Mathf.RoundToInt(progress * 100f)}%";
        }

        private void RefreshAudio(bool active)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureAudio();
            if (active && !startupAudio.isPlaying)
            {
                startupAudio.Play();
            }
            else if (!active && startupAudio.isPlaying)
            {
                startupAudio.Stop();
            }
        }

        private void EnsureAudio()
        {
            ConfigureAudioSource();
            if (runtimeStartupClip == null)
            {
                runtimeStartupClip = CreateStartupClip();
                startupAudio.clip = runtimeStartupClip;
            }
        }

        private static AudioClip CreateStartupClip()
        {
            const int sampleRate = 22050;
            const float duration = 3.1f;
            var sampleCount = Mathf.RoundToInt(sampleRate * duration);
            var samples = new float[sampleCount];
            var random = new System.Random(4711);
            var strikes = new[] { .11f, .29f, .77f, 1.05f, 1.32f, 1.88f, 2.14f, 2.64f, 2.87f };
            var strikePitches = new[] { 760f, 1090f, 620f, 940f, 1240f, 690f, 1130f, 820f, 1480f };
            var strikeStrengths = new[] { .8f, .55f, .95f, .62f, .48f, .9f, .56f, .78f, .42f };
            var creakStarts = new[] { .43f, 1.48f, 2.32f };
            var creakLengths = new[] { .27f, .38f, .25f };
            var creakPitches = new[] { 610f, 790f, 950f };
            for (var index = 0; index < sampleCount; index++)
            {
                var time = index / (float)sampleRate;
                var noise = (float)random.NextDouble() * 2f - 1f;
                var motor = Mathf.Sin(time * Mathf.PI * 2f * (69f + time * 3f)) * .055f;
                var clank = 0f;
                for (var hit = 0; hit < strikes.Length; hit++)
                {
                    var elapsed = time - strikes[hit];
                    if (elapsed < 0f || elapsed > .19f) continue;
                    var decay = Mathf.Exp(-elapsed * (22f + hit % 3 * 4f));
                    var pitch = strikePitches[hit];
                    clank += strikeStrengths[hit] * decay *
                             (Mathf.Sin(elapsed * Mathf.PI * 2f * pitch) * .47f +
                              Mathf.Sin(elapsed * Mathf.PI * 2f * pitch * 1.61f) * .22f +
                              Mathf.Sin(elapsed * Mathf.PI * 2f * 185f) * .2f + noise * .12f);
                }
                var creak = 0f;
                for (var scrape = 0; scrape < creakStarts.Length; scrape++)
                {
                    var elapsed = time - creakStarts[scrape];
                    var length = creakLengths[scrape];
                    if (elapsed < 0f || elapsed >= length) continue;
                    var progress = elapsed / length;
                    var envelope = Mathf.Sin(progress * Mathf.PI);
                    envelope *= envelope;
                    var basePitch = creakPitches[scrape];
                    var chirp = Mathf.Sin(Mathf.PI * 2f *
                        (basePitch * elapsed + 310f * elapsed * elapsed));
                    var roughness = Mathf.Sin(Mathf.PI * 2f *
                        (basePitch * 1.38f * elapsed + 180f * elapsed * elapsed));
                    creak += envelope * (chirp * .25f + roughness * .13f + noise * .1f);
                }
                samples[index] = Mathf.Clamp(motor + clank * .74f + creak * .85f, -.92f, .92f);
            }

            var clip = AudioClip.Create("Cargo Assembly Clanks And Servos", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void EnsureVisuals()
        {
            if (ring == null)
            {
                ring = GetComponent<LineRenderer>();
            }

            ring.useWorldSpace = false;
            ring.loop = true;
            ring.startWidth = .18f;
            ring.endWidth = .18f;
            ring.numCornerVertices = 2;
            ring.numCapVertices = 2;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            DrawRing(baseRadius);

            if (label == null)
            {
                var labelObject = new GameObject("Activation Label", typeof(TextMesh));
                labelObject.transform.SetParent(transform, false);
                labelObject.transform.localPosition = Vector3.up * 2.8f;
                label = labelObject.GetComponent<TextMesh>();
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontSize = 48;
                label.characterSize = .095f;
                label.fontStyle = FontStyle.Bold;
            }

            ConfigureAudioSource();
        }

        private void ConfigureAudioSource()
        {
            if (startupAudio == null)
            {
                startupAudio = GetComponent<AudioSource>();
            }

            if (startupAudio == null)
            {
                return;
            }

            startupAudio.playOnAwake = false;
            startupAudio.loop = true;
            startupAudio.spatialBlend = .85f;
            startupAudio.volume = .38f;
            startupAudio.minDistance = 4f;
            startupAudio.maxDistance = 24f;
            startupAudio.rolloffMode = AudioRolloffMode.Linear;
        }

        private void DrawRing(float radius)
        {
            ring.positionCount = SegmentCount;
            for (var index = 0; index < SegmentCount; index++)
            {
                var angle = index * Mathf.PI * 2f / SegmentCount;
                ring.SetPosition(index, new Vector3(Mathf.Cos(angle) * radius, .12f, Mathf.Sin(angle) * radius));
            }
        }

        private void Subscribe()
        {
            if (subscribed || mission == null || !isActiveAndEnabled)
            {
                return;
            }

            mission.SnapshotChanged += HandleSnapshotChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribed && mission != null)
            {
                mission.SnapshotChanged -= HandleSnapshotChanged;
            }

            subscribed = false;
        }

        private void HandleSnapshotChanged(PayloadMissionSnapshot _)
        {
            Refresh();
        }
    }
}

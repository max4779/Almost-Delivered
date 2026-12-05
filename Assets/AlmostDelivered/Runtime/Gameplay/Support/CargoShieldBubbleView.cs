using AlmostDelivered.Gameplay.Payload;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlmostDelivered.Gameplay.Support
{
    /// <summary>Transparent cargo forcefield with a synthesized shield-break sound.</summary>
    public sealed class CargoShieldBubbleView : MonoBehaviour
    {
        private CargoIntegrity integrity;
        private GameObject bubble;
        private Material material;
        private AudioSource audioSource;
        private AudioClip breakClip;
        private float previousShield;
        private float hitPulse;
        private bool preview;
        public int BreakSoundCount { get; private set; }

        public void Configure(CargoIntegrity cargoHealth, bool isPreview = false)
        {
            if (integrity != null) integrity.Changed -= OnCargoChanged;
            integrity = cargoHealth;
            preview = isPreview;
            previousShield = integrity != null ? integrity.CurrentShield : 0f;
            BuildBubble();
            if (!preview && integrity != null)
            {
                integrity.Changed += OnCargoChanged;
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = .7f;
                audioSource.volume = .7f;
                audioSource.minDistance = 5f;
                audioSource.maxDistance = 42f;
                breakClip = CreateBreakClip();
            }
            if (bubble != null) bubble.SetActive(preview || previousShield > 0f);
        }

        private void BuildBubble()
        {
            if (bubble != null) return;
            bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = "Transparent Cargo Shield";
            bubble.transform.SetParent(transform, false);
            bubble.transform.localPosition = new Vector3(0f, 1.32f, 0f);
            bubble.transform.localScale = new Vector3(3.6f, 3.2f, 4.35f);
            var collider = bubble.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            var bubbleShader = Resources.Load<Shader>("CargoShieldBubble");
            var fallbackShader = Shader.Find("Standard");
            material = new Material(bubbleShader != null ? bubbleShader :
                fallbackShader != null ? fallbackShader : Shader.Find("Sprites/Default"));
            if (bubbleShader == null && fallbackShader != null)
            {
                material.SetFloat("_Mode", 2f);
                material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetFloat("_Glossiness", .92f);
                material.SetFloat("_Metallic", 0f);
            }
            if (bubbleShader == null)
                material.color = new Color(.48f, .85f, 1f, .12f);
            var renderer = bubble.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnCargoChanged(float current, float maximum, bool broken)
        {
            if (integrity == null) return;
            var shield = integrity.CurrentShield;
            if (shield < previousShield) hitPulse = 1f;
            if (previousShield > 0f && shield <= 0f && audioSource != null && breakClip != null)
            {
                BreakSoundCount++;
                audioSource.PlayOneShot(breakClip);
            }
            previousShield = shield;
            if (bubble != null) bubble.SetActive(shield > 0f);
        }

        private void Update()
        {
            if (bubble == null || !bubble.activeSelf || material == null) return;
            hitPulse = Mathf.MoveTowards(hitPulse, 0f, Time.deltaTime * 3f);
            var shimmer = .02f * Mathf.Sin(Time.time * 2.4f);
            if (material.HasProperty("_HitPulse"))
                material.SetFloat("_HitPulse", hitPulse);
            else
                material.color = new Color(.48f + shimmer, .85f, 1f,
                    .11f + shimmer + hitPulse * .12f);
            bubble.transform.Rotate(0f, Time.deltaTime * 4f, 0f, Space.Self);
        }

        private static AudioClip CreateBreakClip()
        {
            const int rate = 44100;
            var samples = new float[(int)(rate * .52f)];
            uint noiseState = 15731;
            for (var index = 0; index < samples.Length; index++)
            {
                var time = index / (float)rate;
                noiseState = noiseState * 1664525u + 1013904223u;
                var noise = ((noiseState >> 16) / 32768f - 1f);
                var crack = Mathf.Exp(-time * 22f) * noise * .36f;
                var chirp = Mathf.Sin(2f * Mathf.PI *
                    (1750f * time - 1350f * time * time)) *
                    Mathf.Exp(-time * 10f) * .42f;
                var low = Mathf.Sin(2f * Mathf.PI * 92f * time) *
                    Mathf.Exp(-time * 16f) * .22f;
                samples[index] = Mathf.Clamp((crack + chirp + low) *
                    Mathf.Min(1f, time * 250f), -1f, 1f);
            }
            var clip = AudioClip.Create("Original Cargo Shield Break", samples.Length,
                1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (integrity != null) integrity.Changed -= OnCargoChanged;
            if (material != null) Destroy(material);
            if (breakClip != null) Destroy(breakClip);
        }
    }
}

using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay.Payload;
using UnityEngine;

namespace AlmostDelivered.Presentation
{
    /// <summary>Short, local damage cue. It never changes collision or camera movement.</summary>
    public sealed class EnemyHitFeedback : MonoBehaviour
    {
        private ActorHealth health;
        private Renderer[] renderers;
        private Color[] baseColors;
        private MaterialPropertyBlock block;
        private ParticleSystem sparks;
        private AudioSource impactAudio;
        private bool armored;
        private static AudioClip softImpact;
        private static AudioClip shieldImpact;
        private float previousHealth;
        private float flashRemaining;

        public void Bind(MissionMobArchetype archetype)
        {
            armored = archetype == MissionMobArchetype.Shield;
            health = GetComponent<ActorHealth>();
            var visual = transform.Find("VisualRoot");
            renderers = visual != null ? visual.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            baseColors = new Color[renderers.Length];
            block = new MaterialPropertyBlock();
            for (var index = 0; index < renderers.Length; index++)
            {
                var renderer = renderers[index];
                var material = renderer.sharedMaterial;
                var materialColor = material != null && material.HasProperty("_Color")
                    ? material.color : Color.white;
                renderer.GetPropertyBlock(block);
                var tintedColor = block.GetColor("_Color");
                baseColors[index] = block.isEmpty || tintedColor == Color.clear
                    ? materialColor : tintedColor;
                block.Clear();
            }
            previousHealth = health != null ? health.CurrentHealth : 0f;
            var objectRoot = new GameObject("Hit Sparks");
            objectRoot.transform.SetParent(transform, false);
            objectRoot.transform.localPosition = Vector3.up * 1.1f;
            sparks = objectRoot.AddComponent<ParticleSystem>();
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = .22f;
            main.startSpeed = 2.7f;
            main.startSize = .08f;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = archetype == MissionMobArchetype.Shield
                ? new Color(1f, .72f, .18f) : new Color(.38f, .94f, 1f);
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .32f;
            impactAudio = gameObject.AddComponent<AudioSource>();
            impactAudio.playOnAwake = false;
            impactAudio.spatialBlend = 1f;
            impactAudio.maxDistance = 16f;
            impactAudio.volume = .25f;
            if (health != null) health.HealthChanged += OnHealthChanged;
        }

        private void OnDestroy()
        {
            if (health != null) health.HealthChanged -= OnHealthChanged;
        }

        private void OnHealthChanged(float current, float maximum)
        {
            if (current + .001f < previousHealth)
            {
                flashRemaining = .14f;
                if (sparks != null) sparks.Emit(current <= 0f ? 14 : 7);
                if (impactAudio != null)
                    impactAudio.PlayOneShot(armored
                        ? shieldImpact ?? (shieldImpact = CreateImpactClip(true))
                        : softImpact ?? (softImpact = CreateImpactClip(false)));
            }
            previousHealth = current;
        }

        private static AudioClip CreateImpactClip(bool metal)
        {
            const int rate = 22050;
            var length = metal ? 3300 : 2300;
            var data = new float[length];
            uint noise = metal ? 1799u : 971u;
            for (var index = 0; index < length; index++)
            {
                noise = 1664525u * noise + 1013904223u;
                var white = ((noise >> 16) / 32768f - 1f);
                var time = index / (float)rate;
                var decay = Mathf.Exp(-time * (metal ? 24f : 38f));
                var tone = Mathf.Sin(time * Mathf.PI * 2f * (metal ? 910f : 290f));
                data[index] = (white * (metal ? .31f : .58f) + tone * (metal ? .45f : .2f)) * decay;
            }
            var clip = AudioClip.Create(metal ? "Shield Impact" : "Enemy Impact", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void LateUpdate()
        {
            if (flashRemaining <= 0f) return;
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            var strength = flashRemaining / .14f;
            for (var index = 0; index < renderers.Length; index++)
            {
                var renderer = renderers[index];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor("_Color", Color.Lerp(baseColors[index], Color.white, strength * .85f));
                renderer.SetPropertyBlock(block);
            }
        }
    }
}

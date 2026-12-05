using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Payload
{
    /// <summary>Visual cargo modules that follow the route behind one mission payload.</summary>
    public sealed class CargoTrailerConvoy : MonoBehaviour
    {
        private const float ModuleSpacing = 2.7f;
        private const float LoadDuration = .55f;
        private static readonly Vector3 LoadedPosition = new Vector3(0f, .62f, 0f);

        private readonly List<Module> modules = new List<Module>();
        private PayloadMissionController mission;
        private Material hullMaterial;
        private Material trimMaterial;
        private Material glowMaterial;
        private AudioSource couplingAudio;
        private AudioClip couplingClip;

        public int AttachedCount => modules.Count;

        public void Configure(PayloadMissionController missionController)
        {
            mission = missionController;
            var visual = transform.Find("VisualRoot");
            hullMaterial = visual?.Find("BodyPivot/CargoHull")?.GetComponent<Renderer>()?.sharedMaterial;
            trimMaterial = visual?.Find("HoverShadow")?.GetComponent<Renderer>()?.sharedMaterial;
            glowMaterial = visual?.Find("BodyPivot/EnergyCore")?.GetComponent<Renderer>()?.sharedMaterial;
            RefreshPose();
        }

        public void Attach(GameObject recoveredCargo)
        {
            if (recoveredCargo == null || modules.Exists(module => module.load == recoveredCargo.transform))
                return;

            var root = new GameObject("Cargo Trailer " + (modules.Count + 1)).transform;
            root.SetParent(transform, false);
            Part("Hover Deck", PrimitiveType.Cube, root, new Vector3(0f, .72f, 0f),
                new Vector3(1.55f, .22f, 1.65f), hullMaterial);
            Part("Deck Rim Left", PrimitiveType.Cube, root, new Vector3(-.69f, .87f, 0f),
                new Vector3(.1f, .12f, 1.55f), trimMaterial);
            Part("Deck Rim Right", PrimitiveType.Cube, root, new Vector3(.69f, .87f, 0f),
                new Vector3(.1f, .12f, 1.55f), trimMaterial);
            Part("Front Coupler", PrimitiveType.Cube, root, new Vector3(0f, .75f, 1.18f),
                new Vector3(.24f, .17f, 1.2f), trimMaterial);
            Part("Coupler Light", PrimitiveType.Cube, root, new Vector3(0f, .83f, 1.23f),
                new Vector3(.1f, .04f, .46f), glowMaterial);
            for (var side = -1; side <= 1; side += 2)
            {
                for (var end = -1; end <= 1; end += 2)
                {
                    var position = new Vector3(side * .58f, .36f, end * .55f);
                    Part("Hover Pod", PrimitiveType.Cylinder, root, position,
                        new Vector3(.27f, .12f, .27f), hullMaterial);
                    Part("Hover Glow", PrimitiveType.Cylinder, root,
                        position + Vector3.down * .13f,
                        new Vector3(.25f, .025f, .25f), glowMaterial);
                }
            }

            var load = recoveredCargo.transform;
            load.SetParent(root, false);
            load.localPosition = LoadedPosition + Vector3.up * 1.2f;
            load.localRotation = Quaternion.identity;
            load.localScale = Vector3.one * .8f;
            foreach (var collider in recoveredCargo.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            modules.Add(new Module(root, load));
            RefreshPose();
            if (Application.isPlaying) PlayCouplingSound();
        }

        private void LateUpdate()
        {
            for (var index = 0; index < modules.Count; index++)
            {
                var module = modules[index];
                if (module.load == null) continue;
                module.loadElapsed = Mathf.Min(LoadDuration, module.loadElapsed + Time.deltaTime);
                var progress = Mathf.SmoothStep(0f, 1f, module.loadElapsed / LoadDuration);
                module.load.localPosition = LoadedPosition + Vector3.up * (1.2f * (1f - progress));
            }
            RefreshPose();
        }

        public void RefreshPose()
        {
            var route = mission != null ? mission.RoutePlan : null;
            var traveled = mission != null ? mission.Snapshot.RouteDistance : 0f;
            for (var index = 0; index < modules.Count; index++)
            {
                var root = modules[index].root;
                if (root == null) continue;
                var behind = traveled - ModuleSpacing * (index + 1);
                Vector3 position;
                Vector3 forward;
                if (route != null)
                {
                    forward = route.EvaluateDirection(Mathf.Max(0f, behind));
                    position = behind >= 0f
                        ? route.EvaluateDistance(behind)
                        : route.Points[0] + forward * behind;
                }
                else
                {
                    forward = transform.forward;
                    position = transform.position - forward * ModuleSpacing * (index + 1);
                }
                root.position = position + Vector3.up *
                    (Mathf.Sin(Time.time * 2f - index * .45f) * .07f);
                root.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        private void PlayCouplingSound()
        {
            if (couplingAudio == null)
            {
                couplingAudio = gameObject.AddComponent<AudioSource>();
                couplingAudio.playOnAwake = false;
                couplingAudio.spatialBlend = 1f;
                couplingAudio.maxDistance = 18f;
                couplingAudio.volume = .38f;
            }
            if (couplingClip == null)
            {
                const int sampleRate = 22050;
                var samples = new float[sampleRate / 4];
                uint noise = 3917u;
                for (var index = 0; index < samples.Length; index++)
                {
                    var time = index / (float)sampleRate;
                    noise = noise * 1664525u + 1013904223u;
                    var grit = ((noise >> 16) / 32768f - 1f) * .18f;
                    var low = Mathf.Sin(2f * Mathf.PI * (165f - time * 240f) * time);
                    samples[index] = (low * .65f + grit) * Mathf.Exp(-time * 19f);
                }
                couplingClip = AudioClip.Create("Cargo Coupling", samples.Length, 1, sampleRate, false);
                couplingClip.SetData(samples, 0);
            }
            couplingAudio.PlayOneShot(couplingClip);
        }

        private void OnDestroy()
        {
            if (couplingClip == null) return;
            if (Application.isPlaying) Destroy(couplingClip);
            else DestroyImmediate(couplingClip);
        }

        private static void Part(string name, PrimitiveType type, Transform parent,
            Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
        }

        private sealed class Module
        {
            public readonly Transform root;
            public readonly Transform load;
            public float loadElapsed;

            public Module(Transform root, Transform load)
            {
                this.root = root;
                this.load = load;
            }
        }
    }
}

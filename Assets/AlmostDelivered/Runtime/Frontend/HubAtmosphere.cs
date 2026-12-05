using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlmostDelivered.Frontend
{
    /// <summary>Visual-only contrast between a worn departure hub and cheerful corporate ads.</summary>
    public sealed class HubAtmosphere : MonoBehaviour
    {
        [SerializeField, Range(4f, 30f)] private float adChangeSeconds = 9f;

        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Light> adLights = new List<Light>();
        private readonly List<Material> adMaterials = new List<Material>();
        private Texture2D[] ads;
        private Light failingLamp;
        private int currentAdCycle = -1;

        public static void EnsureForScene()
        {
            var hub = GameObject.Find("Departure Hub");
            if (hub != null && hub.GetComponent<HubAtmosphere>() == null)
                hub.AddComponent<HubAtmosphere>();
        }

        private void Awake()
        {
            if (!Application.isPlaying || transform.Find("Generated Hub Atmosphere") != null)
                return;

            ads = new[]
            {
                Resources.Load<Texture2D>("Hub/Ad_WorkIsSweet"),
                Resources.Load<Texture2D>("Hub/Ad_DeliveryNeverStops")
            };
            ApplyDingyPalette();
            BuildEnvironment();
            SetAds(0);
        }

        private void Update()
        {
            if (adMaterials.Count == 0) return;
            var cycle = Mathf.FloorToInt(Time.unscaledTime / adChangeSeconds);
            if (cycle != currentAdCycle) SetAds(cycle);

            for (var i = 0; i < adLights.Count; i++)
                adLights[i].intensity = .54f + .055f * Mathf.Sin(Time.unscaledTime * 2.2f + i);
            if (failingLamp != null)
            {
                var noise = Mathf.PerlinNoise(Time.unscaledTime * 3.7f, 4.71f);
                failingLamp.intensity = noise < .33f ? .42f : .62f + noise * .16f;
            }
        }

        private void OnDestroy()
        {
            for (var i = 0; i < ownedMaterials.Count; i++)
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            for (var i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
        }

        private void ApplyDingyPalette()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.32f, .35f, .34f);
            var sun = GameObject.Find("Hub Directional Light")?.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = new Color(.85f, .89f, .87f);
                sun.intensity = .9f;
            }
            var camera = Camera.main;
            if (camera != null) camera.backgroundColor = new Color(.14f, .16f, .16f);

            var floor = Surface("Clean hub floor", new Color(.47f, .52f, .52f));
            var wall = Surface("Stained wall", new Color(.88f, .91f, .9f),
                Resources.Load<Texture2D>("Hub/IndustrialWall"), new Vector2(2.5f, 1.5f));
            var metal = Surface("Cold steel", new Color(.25f, .28f, .27f));
            var panel = Surface("Aged panels", new Color(.2f, .23f, .22f));
            var dark = Surface("Sooty metal", new Color(.09f, .11f, .11f));
            var gate = Surface("Faded gate marking", new Color(.41f, .29f, .15f));
            var equipment = Surface("Faded equipment marking", new Color(.16f, .34f, .34f));
            var terminal = Surface("Faded terminal marking", new Color(.29f, .21f, .36f));
            var crew = Surface("Faded crew marking", new Color(.2f, .33f, .24f));
            var palette = new Dictionary<string, Material>
            {
                { "Floor", floor }, { "Structure", metal }, { "Panel", panel },
                { "Dark", dark }, { "HubGateZone", gate },
                { "HubEquipmentZone", equipment }, { "HubTerminalZone", terminal },
                { "HubCrewZone", crew }
            };
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.sharedMaterial == null) continue;
                var sourceName = renderer.sharedMaterial.name;
                if (sourceName == "Floor") renderer.sharedMaterial = floor;
                else if (sourceName == "Structure" && renderer.gameObject.name.Contains("Wall"))
                    renderer.sharedMaterial = wall;
                else if (palette.TryGetValue(sourceName, out var replacement))
                    renderer.sharedMaterial = replacement;
            }
            foreach (var light in GetComponentsInChildren<Light>(true))
                if (light.name.Contains("Work Light")) light.intensity = .75f;
        }

        private void BuildEnvironment()
        {
            var generated = new GameObject("Generated Hub Atmosphere").transform;
            generated.SetParent(transform, false);
            var frame = Surface("TV black frame", new Color(.07f, .08f, .08f));
            var steel = Surface("Cable steel", new Color(.19f, .21f, .2f));
            var rust = Surface("Rust", new Color(.3f, .17f, .11f));
            var lampFace = Emissive("Sickly light", new Color(.55f, .57f, .37f));
            var signEdge = Emissive("Ad light edge", new Color(.93f, .5f, .25f));

            BuildTelevision(generated, "West Corporate Billboard", -10.45f, 3.7f, frame, signEdge, 0);

            // Service pipes, cable runs and floor wear sit around the usable stations.
            for (var i = 0; i < 3; i++)
            {
                Box("North service pipe " + i, generated,
                    new Vector3(0f, 6.05f - i * .18f, 10.28f),
                    new Vector3(30f, .075f, .09f), i == 1 ? rust : steel);
                Box("West conduit " + i, generated,
                    new Vector3(-15.34f, 3.9f + i * .22f, -2f),
                    new Vector3(.09f, .08f, 16f), i == 2 ? rust : steel);
                Box("East conduit " + i, generated,
                    new Vector3(15.34f, 3.9f + i * .22f, -2f),
                    new Vector3(.09f, .08f, 16f), steel);
            }
            foreach (var x in new[] { -14.7f, -5.75f, 5.75f, 14.7f })
                Box("Wall reinforcement", generated, new Vector3(x, 3.1f, 10.34f),
                    new Vector3(.16f, 5.9f, .12f), steel);

            BuildLamp(generated, "Failing service lamp", new Vector3(-6.5f, 5.75f, -4.5f),
                lampFace, true);
            BuildLamp(generated, "Back service lamp", new Vector3(6.5f, 5.75f, 3.2f),
                lampFace, false);
        }

        private void BuildTelevision(Transform parent, string name, float x, float y,
            Material frame, Material edge, int initialAd)
        {
            var display = new GameObject(name).transform;
            display.SetParent(parent, false);
            Box("Heavy wall mount", display, new Vector3(x, y, 10.35f),
                new Vector3(8.3f, 4.25f, .24f), frame);
            var adShader = Shader.Find("Unlit/Texture");
            var adMaterial = Own(new Material(adShader != null ? adShader : Shader.Find("Standard"))
            {
                name = name + " content",
                color = Color.white
            });
            if (ads != null && ads[initialAd] != null) adMaterial.mainTexture = ads[initialAd];
            adMaterials.Add(adMaterial);
            ScreenQuad("Animated corporate ad", display, new Vector3(x, y, 10.1f),
                new Vector2(7.76f, 3.68f), adMaterial);
            foreach (var side in new[] { -1f, 1f })
            {
                Box("Worn vertical bezel", display, new Vector3(x + side * 4.02f, y, 10.04f),
                    new Vector3(.22f, 4.16f, .15f), frame);
                Box("Monitor screw", display, new Vector3(x + side * 3.93f, y - 1.96f, 9.94f),
                    new Vector3(.09f, .09f, .04f), edge, false);
            }
            foreach (var side in new[] { -1f, 1f })
                Box("Worn horizontal bezel", display, new Vector3(x, y + side * 1.96f, 10.04f),
                    new Vector3(8.13f, .21f, .15f), frame);
            Box("Corporate power indicator", display, new Vector3(x + 3.7f, y - 2.05f, 9.93f),
                new Vector3(.18f, .08f, .06f), edge, false);
            var glow = new GameObject("Advertising spill light", typeof(Light));
            glow.transform.SetParent(display, false);
            glow.transform.position = new Vector3(x, y, 9.3f);
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = initialAd == 0 ? new Color(1f, .65f, .42f) :
                new Color(.45f, 1f, .88f);
            light.range = 6.8f;
            light.intensity = .54f;
            adLights.Add(light);
        }

        private void BuildLamp(Transform parent, string name, Vector3 position,
            Material face, bool failing)
        {
            var mount = new GameObject(name).transform;
            mount.SetParent(parent, false);
            var frame = Surface(name + " casing", new Color(.19f, .21f, .2f));
            Box("Ceiling bracket", mount, position + Vector3.up * .3f,
                new Vector3(1.7f, .38f, .45f), frame);
            Box("Frosted lamp", mount, position, new Vector3(1.4f, .08f, .24f), face, false);
            var glow = new GameObject("Dull pool of light", typeof(Light));
            glow.transform.SetParent(mount, false);
            glow.transform.position = position + Vector3.down * .35f;
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.79f, .83f, .62f);
            light.range = 6.5f;
            light.intensity = .68f;
            if (failing) failingLamp = light;
        }

        private void SetAds(int cycle)
        {
            currentAdCycle = cycle;
            if (ads == null || ads.Length < 2) return;
            for (var i = 0; i < adMaterials.Count; i++)
                if (ads[(cycle + i) % ads.Length] != null)
                    adMaterials[i].mainTexture = ads[(cycle + i) % ads.Length];
        }

        private Material Surface(string name, Color tint, Texture texture = null,
            Vector2? tiling = null)
        {
            var material = Own(new Material(Shader.Find("Standard")) { name = name, color = tint });
            material.SetFloat("_Metallic", .18f);
            material.SetFloat("_Glossiness", .22f);
            material.mainTexture = texture;
            if (tiling.HasValue) material.mainTextureScale = tiling.Value;
            return material;
        }

        private Material Emissive(string name, Color color)
        {
            var material = Surface(name, color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.4f);
            return material;
        }

        private Material Own(Material material)
        {
            ownedMaterials.Add(material);
            return material;
        }

        private void ScreenQuad(string name, Transform parent, Vector3 position,
            Vector2 size, Material material)
        {
            var screen = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            screen.transform.SetParent(parent, false);
            screen.transform.position = position;
            var halfWidth = size.x * .5f;
            var halfHeight = size.y * .5f;
            var mesh = new Mesh { name = "Upright advertising face" };
            mesh.vertices = new[]
            {
                new Vector3(-halfWidth, -halfHeight, 0f),
                new Vector3(halfWidth, -halfHeight, 0f),
                new Vector3(-halfWidth, halfHeight, 0f),
                new Vector3(halfWidth, halfHeight, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            ownedMeshes.Add(mesh);
            screen.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = screen.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position,
            Vector3 scale, Material material, bool castShadow = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            var renderer = box.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (!castShadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(box.GetComponent<Collider>());
            return box;
        }
    }
}

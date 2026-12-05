using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>A small, isolated 3D planet rendered only while the mission menu is open.</summary>
    public sealed class PlanetPreview3D : MonoBehaviour
    {
        private const int PreviewLayer = 30;
        private readonly List<Object> ownedAssets = new List<Object>();
        private GameObject rig;
        private Transform surface;
        private Transform weather;
        private Camera previewCamera;
        private RenderTexture previewTexture;
        private RawImage display;
        private float surfaceSpeed;
        private float weatherSpeed;

        public void Initialize(MissionPlanet planet, RawImage target)
        {
            if (rig != null) return;
            display = target;
            surfaceSpeed = planet.Id == MissionPlanetCatalog.QuarryWorld ? 3.8f : 5.4f;
            weatherSpeed = planet.Id == MissionPlanetCatalog.IcePortWorld ? 12f :
                planet.Id == MissionPlanetCatalog.QuarryWorld ? 8.5f : 7f;

            rig = new GameObject("Planet Preview Rig " + planet.Id);
            rig.transform.position = new Vector3(900f + planet.Id * 30f, -100f, 0f);
            var world = CreateSphere("Planet Surface", rig.transform, 2f);
            surface = world.transform;
            surface.localRotation = Quaternion.Euler(14f, 0f, -12f);
            var surfaceMaterial = new Material(Shader.Find("Standard"))
            {
                name = planet.Name + " surface",
                mainTexture = CreateTexture(planet, false)
            };
            surfaceMaterial.SetFloat("_Glossiness", .13f);
            ownedAssets.Add(surfaceMaterial);
            world.GetComponent<Renderer>().sharedMaterial = surfaceMaterial;

            var clouds = CreateSphere("Rotating Weather", rig.transform, 2.045f);
            weather = clouds.transform;
            weather.localRotation = Quaternion.Euler(-7f, 42f, 11f);
            var weatherShader = Shader.Find("Unlit/Transparent");
            var weatherMaterial = new Material(weatherShader != null
                ? weatherShader : Shader.Find("Sprites/Default"))
            {
                name = planet.Name + " weather",
                mainTexture = CreateTexture(planet, true)
            };
            ownedAssets.Add(weatherMaterial);
            clouds.GetComponent<Renderer>().sharedMaterial = weatherMaterial;

            var lamp = new GameObject("Planet Sun").AddComponent<Light>();
            lamp.transform.SetParent(rig.transform, false);
            lamp.transform.localPosition = new Vector3(-3f, 2.8f, -3.5f);
            lamp.type = LightType.Point;
            lamp.range = 12f;
            lamp.intensity = 3.1f;
            lamp.color = new Color(1f, .95f, .84f);
            lamp.cullingMask = 1 << PreviewLayer;
            lamp.shadows = LightShadows.None;

            previewTexture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
            {
                name = planet.Name + " preview",
                antiAliasing = 2
            };
            previewTexture.Create();
            var cameraObject = new GameObject("Planet Preview Camera");
            cameraObject.transform.SetParent(rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0f, -4.5f);
            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = 1.13f;
            previewCamera.nearClipPlane = .1f;
            previewCamera.farClipPlane = 10f;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = Color.clear;
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = true;
            previewCamera.targetTexture = previewTexture;
            previewCamera.enabled = isActiveAndEnabled;
            display.texture = previewTexture;
            display.color = Color.white;
        }

        private void OnEnable()
        {
            if (previewCamera != null) previewCamera.enabled = true;
        }

        private void OnDisable()
        {
            if (previewCamera != null) previewCamera.enabled = false;
        }

        private void Update()
        {
            if (surface == null || weather == null) return;
            surface.Rotate(Vector3.up, surfaceSpeed * Time.unscaledDeltaTime, Space.World);
            weather.Rotate(Vector3.up, weatherSpeed * Time.unscaledDeltaTime, Space.World);
        }

        private void OnDestroy()
        {
            if (display != null) display.texture = null;
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (previewTexture != null)
            {
                previewTexture.Release();
                Destroy(previewTexture);
            }
            if (rig != null) Destroy(rig);
            foreach (var asset in ownedAssets)
                if (asset != null) Destroy(asset);
        }

        private static GameObject CreateSphere(string name, Transform parent, float diameter)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.layer = PreviewLayer;
            sphere.transform.SetParent(parent, false);
            sphere.transform.localScale = Vector3.one * diameter;
            var collider = sphere.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            return sphere;
        }

        private Texture2D CreateTexture(MissionPlanet planet, bool cloudLayer)
        {
            const int width = 256;
            const int height = 128;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = planet.Name + (cloudLayer ? " weather map" : " surface map"),
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var u = (float)x / (width - 1);
                var v = (float)y / (height - 1);
                var angle = u * Mathf.PI * 2f;
                var seed = planet.Seed * .017f;
                var broad = Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 2.2f + 5f,
                    seed + Mathf.Sin(angle) * 2.2f + v * 4.4f + 13f);
                var detail = Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 5.8f + 29f,
                    seed + Mathf.Sin(angle) * 5.8f + v * 11f + 43f);
                var pattern = broad * .67f + detail * .33f;
                pixels[y * width + x] = cloudLayer
                    ? WeatherColor(planet.Id, pattern, v, angle)
                    : SurfaceColor(planet.Id, pattern, v, detail);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            ownedAssets.Add(texture);
            return texture;
        }

        private static Color SurfaceColor(int planetId, float pattern, float latitude,
            float detail)
        {
            if (planetId == MissionPlanetCatalog.QuarryWorld)
            {
                var rock = Color.Lerp(new Color(.23f, .08f, .07f),
                    new Color(.81f, .31f, .14f), Mathf.Clamp01((pattern - .26f) * 1.8f));
                return Color.Lerp(rock, new Color(.98f, .61f, .25f),
                    Mathf.Clamp01((detail - .68f) * 2.3f) * .47f);
            }
            if (planetId == MissionPlanetCatalog.IcePortWorld)
            {
                var ice = Color.Lerp(new Color(.075f, .20f, .31f),
                    new Color(.53f, .78f, .83f), Mathf.Clamp01((pattern - .3f) * 2f));
                return Color.Lerp(ice, new Color(.88f, .96f, .97f),
                    Mathf.Clamp01((Mathf.Abs(latitude - .5f) - .26f) * 3f));
            }
            var land = Color.Lerp(new Color(.045f, .21f, .24f),
                new Color(.19f, .48f, .28f), Mathf.Clamp01((pattern - .37f) * 3.2f));
            return Color.Lerp(land, new Color(.64f, .70f, .36f),
                Mathf.Clamp01((detail - .62f) * 1.8f) * .35f);
        }

        private static Color WeatherColor(int planetId, float pattern, float latitude,
            float angle)
        {
            var swirl = Mathf.Sin(latitude * 37f + Mathf.Sin(angle * 3f) * 2.7f);
            if (planetId == MissionPlanetCatalog.QuarryWorld)
                return new Color(.98f, .48f, .22f,
                    Mathf.Clamp01((pattern + swirl * .13f - .48f) * 1.7f) * .40f);
            if (planetId == MissionPlanetCatalog.IcePortWorld)
                return new Color(.87f, .97f, 1f,
                    Mathf.Clamp01((pattern + swirl * .18f - .45f) * 1.8f) * .52f);
            return new Color(.92f, .97f, .86f,
                Mathf.Clamp01((pattern + swirl * .10f - .53f) * 2f) * .30f);
        }
    }
}

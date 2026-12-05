using System;
using System.IO;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Gameplay.Support;
using AlmostDelivered.Presentation;
using AlmostDelivered.Presentation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlmostDelivered.Editor.Frontend
{
    /// <summary>Offscreen check of the mission cargo and its actual turret mounts.</summary>
    public static class CargoMountPreviewCapture
    {
        public static void Capture()
        {
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var prefab = LowPolyAssetFactory.LoadPrefab(VisualArchetype.Payload);
                if (prefab == null) throw new InvalidOperationException("Cargo visual prefab is missing.");
                var cargo = new GameObject("Cargo Preview");
                var visual = UnityEngine.Object.Instantiate(prefab, cargo.transform);
                visual.name = "VisualRoot";
                visual.transform.localScale = new Vector3(1.18f, 1f, 1.1f);
                var mounts = new GameObject[2];
                for (var index = 0; index < mounts.Length; index++)
                {
                    var mount = new GameObject("Cargo Turret Mount " + index, typeof(AutoTurret));
                    mount.transform.SetParent(AutoTurret.CargoMountParent(cargo.transform), false);
                    mount.transform.localPosition = AutoTurret.CargoMountLocalPosition(index);
                    mount.transform.localScale = Vector3.one * AutoTurret.CargoMountScale;
                    mount.GetComponent<AutoTurret>().Configure("preview", null, 600f, 1f);
                    mounts[index] = mount;
                }
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = new Vector3(0f, -.16f, 0f);
                floor.transform.localScale = new Vector3(7f, .3f, 7f);
                var floorMaterial = new Material(Shader.Find("Standard"));
                floorMaterial.color = new Color(.11f, .17f, .2f);
                floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
                var light = new GameObject("Key Light", typeof(Light)).GetComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.5f;
                light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
                var fill = new GameObject("Fill Light", typeof(Light)).GetComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = .55f;
                fill.color = new Color(.45f, .75f, 1f);
                fill.transform.rotation = Quaternion.Euler(35f, 125f, 0f);
                var camera = new GameObject("Offscreen Cargo Camera", typeof(Camera)).GetComponent<Camera>();
                camera.transform.position = new Vector3(4.3f, 3.35f, 5.1f);
                camera.transform.LookAt(new Vector3(0f, 1.2f, 0f));
                camera.orthographic = true;
                camera.orthographicSize = 2.4f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.025f, .048f, .057f);
                camera.enabled = false;
                var directory = Path.Combine(Application.dataPath, "../Library/CargoMountRender");
                Directory.CreateDirectory(directory);
                mounts[0].SetActive(false);
                mounts[1].SetActive(false);
                Save(camera, Path.Combine(directory, "cargo-only.png"));
                mounts[0].SetActive(true);
                Save(camera, Path.Combine(directory, "one-turret.png"));
                mounts[1].SetActive(true);
                Save(camera, Path.Combine(directory, "two-turrets.png"));
                camera.transform.position = new Vector3(0f, 6f, 2.8f);
                camera.transform.LookAt(new Vector3(0f, 1.25f, 0f));
                Save(camera, Path.Combine(directory, "two-turrets-top.png"));
                camera.transform.position = new Vector3(0f, 5.5f, -5.5f);
                camera.transform.LookAt(new Vector3(0f, 1.15f, 0f));
                Save(camera, Path.Combine(directory, "two-turrets-mission-view.png"));
                mounts[0].SetActive(false);
                mounts[1].SetActive(false);
                var convoy = cargo.AddComponent<CargoTrailerConvoy>();
                convoy.Configure(null);
                camera.transform.position = new Vector3(5.6f, 5.3f, -8.5f);
                camera.transform.LookAt(new Vector3(0f, 1f, -2.6f));
                camera.orthographicSize = 4.25f;
                var firstLoad = PreviewLoad("Bonus Cargo A", cargo.transform);
                convoy.Attach(firstLoad);
                firstLoad.transform.localPosition = new Vector3(0f, .62f, 0f);
                Save(camera, Path.Combine(directory, "cargo-one-trailer.png"));
                var secondLoad = PreviewLoad("Bonus Cargo B", cargo.transform);
                convoy.Attach(secondLoad);
                secondLoad.transform.localPosition = new Vector3(0f, .62f, 0f);
                Save(camera, Path.Combine(directory, "cargo-two-trailers.png"));
                Debug.Log("CARGO_MOUNT_RENDERED " + directory);
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static GameObject PreviewLoad(string name, Transform cargo)
        {
            var load = new GameObject(name);
            var shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shell.name = "Cargo Shell";
            shell.transform.SetParent(load.transform, false);
            shell.transform.localPosition = new Vector3(0f, .55f, 0f);
            shell.transform.localScale = new Vector3(1.25f, 1.1f, 1.25f);
            shell.GetComponent<Renderer>().sharedMaterial =
                cargo.Find("VisualRoot/HoverShadow")?.GetComponent<Renderer>()?.sharedMaterial;
            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "Cargo Core";
            core.transform.SetParent(load.transform, false);
            core.transform.localPosition = new Vector3(0f, .8f, -.65f);
            core.transform.localScale = new Vector3(.8f, .55f, .14f);
            core.GetComponent<Renderer>().sharedMaterial =
                cargo.Find("VisualRoot/BodyPivot/EnergyCore")?.GetComponent<Renderer>()?.sharedMaterial;
            return load;
        }

        private static void Save(Camera camera, string path)
        {
            var render = new RenderTexture(1280, 900, 24);
            var texture = new Texture2D(1280, 900, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = render;
                camera.Render();
                RenderTexture.active = render;
                texture.ReadPixels(new Rect(0, 0, 1280, 900), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }
    }
}

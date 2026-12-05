using System.IO;
using AlmostDelivered.Frontend;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlmostDelivered.Editor.Frontend
{
    /// <summary>Renders the saved hub without touching the visible Unity editor.</summary>
    public static class HubPreviewCapture
    {
        public static void Capture()
        {
            EditorSceneManager.OpenScene(FrontendSceneBuilder.DepartureHubScenePath);
            var camera = Camera.main;
            if (camera == null) throw new System.InvalidOperationException("Hub camera is missing.");
            var position = camera.transform.position;
            var size = camera.orthographicSize;
            var center = position + camera.transform.forward *
                (-position.y / camera.transform.forward.y);
            var directory = Path.Combine(Application.dataPath, "../Temp/HubRender");
            Directory.CreateDirectory(directory);
            try
            {
                Save(camera, Path.Combine(directory, "overview.png"));
                if (camera.orthographic)
                {
                    camera.orthographicSize = size * .55f;
                    foreach (var view in new[]
                    {
                        new { Name = "equipment", Target = new Vector3(11.5f, 0f, .8f) },
                        new { Name = "mission", Target = new Vector3(-10.7f, 0f, 1.2f) },
                        new { Name = "appearance", Target = new Vector3(-10f, 0f, -7.4f) }
                    })
                    {
                        camera.transform.position = position + view.Target - center;
                        Save(camera, Path.Combine(directory, view.Name + ".png"));
                    }
                }
                Debug.Log("HUB_RENDER_CAPTURED " + directory);
            }
            finally
            {
                camera.transform.position = position;
                camera.orthographicSize = size;
                camera.targetTexture = null;
            }
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        public static void CaptureEquipmentView()
        {
            EditorSceneManager.OpenScene(FrontendSceneBuilder.DepartureHubScenePath);
            var camera = Camera.main;
            if (camera == null) throw new System.InvalidOperationException("Hub camera is missing.");
            var originalPosition = camera.transform.position;
            var originalRotation = camera.transform.rotation;
            var originalSize = camera.orthographicSize;
            var directory = Path.Combine(Application.dataPath, "../Library/HubRender");
            Directory.CreateDirectory(directory);
            try
            {
                camera.transform.position = HubWeaponStation.ShopViewFocus + HubWeaponStation.ShopViewOffset;
                camera.transform.rotation = Quaternion.LookRotation(-HubWeaponStation.ShopViewOffset, Vector3.up);
                camera.orthographicSize = HubWeaponStation.ShopViewSize;
                Save(camera, Path.Combine(directory, "equipment-sign.png"));
                var bay = GameObject.Find("Departure Hub")?.transform.Find("Stations/Equipment Bay");
                if (bay != null)
                    foreach (var name in new[] { "장비 보관소", "Selected Weapon", "Weapon Selection Prompt" })
                    {
                        var label = bay.Find(name);
                        if (label != null) label.gameObject.SetActive(false);
                    }
                Save(camera, Path.Combine(directory, "equipment-front.png"));
                var station = Object.FindObjectOfType<HubWeaponStation>();
                var canvas = GameObject.Find("Hub Canvas")?.GetComponent<Canvas>();
                var overlay = canvas?.transform.Find("Weapon Selection Overlay");
                if (station == null || overlay == null)
                    throw new System.InvalidOperationException("Equipment menu is missing from the saved hub.");
                var layoutMethod = typeof(HubWeaponStation).GetMethod("LayoutWeaponMenu",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                layoutMethod.Invoke(station, null);
                overlay.gameObject.SetActive(true);
                var coverMethod = typeof(HubWeaponStation).GetMethod("SetHubHudCovered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                coverMethod.Invoke(station, new object[] { true });
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;
                Canvas.ForceUpdateCanvases();
                Save(camera, Path.Combine(directory, "equipment-menu.png"));
                Debug.Log("HUB_EQUIPMENT_VIEW_CAPTURED " + directory);
            }
            finally
            {
                camera.transform.position = originalPosition;
                camera.transform.rotation = originalRotation;
                camera.orthographicSize = originalSize;
            }
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        public static void CapturePlayerSightlines()
        {
            EditorSceneManager.OpenScene(FrontendSceneBuilder.DepartureHubScenePath);
            var camera = Camera.main;
            var follow = camera != null ? camera.GetComponent<QuarterViewCamera>() : null;
            if (camera == null || follow == null)
                throw new System.InvalidOperationException("Hub player camera is missing.");
            var directory = Path.Combine(Application.dataPath, "../Library/HubRender");
            Directory.CreateDirectory(directory);
            foreach (var view in new[]
            {
                new { Name = "south-cargo-player", Target = new Vector3(9f, 1f, -6.8f) },
                new { Name = "south-appearance-player", Target = new Vector3(-10f, 1f, -7.4f) },
                new { Name = "south-cargo-approach", Target = new Vector3(9f, 1f, -3.5f) },
                new { Name = "south-appearance-approach", Target = new Vector3(-10f, 1f, -3.5f) }
            })
            {
                var focus = view.Target + follow.FocusOffset;
                camera.transform.position = focus + follow.Offset;
                camera.transform.rotation = Quaternion.LookRotation(-follow.Offset, Vector3.up);
                Save(camera, Path.Combine(directory, view.Name + ".png"));
            }
            Debug.Log("HUB_PLAYER_SIGHTLINES_CAPTURED " + directory);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        public static void CaptureStationViews()
        {
            EditorSceneManager.OpenScene(FrontendSceneBuilder.DepartureHubScenePath);
            var camera = Camera.main;
            if (camera == null) throw new System.InvalidOperationException("Hub camera is missing.");
            var directory = Path.Combine(Application.dataPath, "../Library/HubRender");
            Directory.CreateDirectory(directory);
            foreach (var view in new[]
            {
                new { Name = "cargo", Focus = HubWeaponStation.CargoViewFocus,
                    Offset = HubWeaponStation.CargoViewOffset, Size = HubWeaponStation.CargoViewSize },
                new { Name = "mission", Focus = new Vector3(-11.5f, 1.9f, -2.25f),
                    Offset = new Vector3(7.5f, 3.1f, 0f), Size = 4.2f },
                new { Name = "cosmetic", Focus = new Vector3(-6.5f, 1.9f, -9f),
                    Offset = new Vector3(0f, 3.1f, 7.5f), Size = 4.2f }
            })
            {
                var root = GameObject.Find("Departure Hub")?.transform;
                var backdrop = view.Name == "cosmetic"
                    ? root?.Find("Stations/Appearance Workshop/Appearance Camera Backdrop") : null;
                if (backdrop != null) backdrop.gameObject.SetActive(true);
                var station = view.Name == "cargo" ? Object.FindObjectOfType<HubWeaponStation>() : null;
                camera.transform.position = view.Focus + view.Offset;
                camera.transform.rotation = Quaternion.LookRotation(-view.Offset, Vector3.up);
                camera.orthographicSize = view.Size;
                if (station != null)
                    Save(camera, Path.Combine(directory, "cargo-station-base.png"));
                station?.SetCargoInspectionView(true);
                station?.SetCargoCameraIsolation(camera, true);
                HubCargoLoadoutPreview worldCargo = null;
                if (station != null)
                {
                    var cargoMenu = GameObject.Find("Hub Canvas")?.transform
                        .Find("Cargo Preparation Overlay/Cargo Preparation Menu") as RectTransform;
                    worldCargo = station.GetComponent<HubCargoLoadoutPreview>();
                    if (worldCargo == null) worldCargo = station.gameObject.AddComponent<HubCargoLoadoutPreview>();
                    worldCargo.Configure(cargoMenu);
                    worldCargo.Refresh(2, 1, true, 1);
                    worldCargo.SetVisible(true);
                    worldCargo.SetWorldDisplay(true);
                }
                Save(camera, Path.Combine(directory, view.Name + "-front.png"));
                if (view.Name != "cargo")
                {
                    var ui = GameObject.Find("Hub Canvas")?.GetComponent<Canvas>();
                    var equipment = Object.FindObjectOfType<HubWeaponStation>();
                    Transform menu = null;
                    const System.Reflection.BindingFlags privateInstance =
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    if (view.Name == "mission")
                    {
                        var flow = Object.FindObjectOfType<HubDepartureFlow>();
                        typeof(HubDepartureFlow).GetMethod("BuildMissionSelection", privateInstance)?.Invoke(flow, null);
                        foreach (var previewCamera in Object.FindObjectsOfType<Camera>())
                            if (previewCamera.name == "Planet Preview Camera") previewCamera.Render();
                        menu = ui?.transform.Find("Mission Terminal Overlay");
                    }
                    else
                    {
                        var cosmetics = Object.FindObjectOfType<HubCosmeticStation>();
                        typeof(HubCosmeticStation).GetMethod("BuildMenu", privateInstance)?.Invoke(cosmetics, null);
                        var localPlayer = Object.FindObjectOfType<HubPlayerController>();
                        var profile = localPlayer?.GetComponent<PlayerTraitProfile>();
                        typeof(PlayerTraitProfile).GetField("isLocalOwner", privateInstance)
                            ?.SetValue(profile, true);
                        typeof(HubCosmeticStation).GetMethod("BuildPreview", privateInstance)
                            ?.Invoke(cosmetics, null);
                        cosmetics?.SetInspectionView(true);
                        menu = ui?.transform.Find("Cosmetic Overlay");
                    }
                    if (ui != null && menu != null)
                    {
                        menu.gameObject.SetActive(true);
                        equipment?.CoverHubHud();
                        ui.renderMode = RenderMode.ScreenSpaceCamera;
                        ui.worldCamera = camera;
                        ui.planeDistance = 2f;
                        Transform[] cosmeticUiParts = null;
                        int[] cosmeticUiLayers = null;
                        if (view.Name == "cosmetic")
                        {
                            cosmeticUiParts = ui.GetComponentsInChildren<Transform>(true);
                            cosmeticUiLayers = new int[cosmeticUiParts.Length];
                            for (var i = 0; i < cosmeticUiParts.Length; i++)
                            {
                                cosmeticUiLayers[i] = cosmeticUiParts[i].gameObject.layer;
                                cosmeticUiParts[i].gameObject.layer = 30;
                            }
                        }
                        Canvas.ForceUpdateCanvases();
                        Save(camera, Path.Combine(directory, view.Name + "-menu.png"));
                        if (view.Name == "cosmetic")
                        {
                            var cosmetics = Object.FindObjectOfType<HubCosmeticStation>();
                            cosmetics.SelectTab(HubCosmeticStation.CosmeticTab.Cargo);
                            Canvas.ForceUpdateCanvases();
                            Save(camera, Path.Combine(directory, "cosmetic-cargo-menu.png"));
                            cosmetics.SelectTab(HubCosmeticStation.CosmeticTab.Hub);
                            var hubPreview = GameObject.Find("Hub Full View Camera")?.GetComponent<Camera>();
                            hubPreview?.Render();
                            Canvas.ForceUpdateCanvases();
                            Save(camera, Path.Combine(directory, "cosmetic-hub-menu.png"));
                            for (var i = 0; i < cosmeticUiParts.Length; i++)
                                cosmeticUiParts[i].gameObject.layer = cosmeticUiLayers[i];
                            cosmetics.SetInspectionView(false);
                        }
                        menu.gameObject.SetActive(false);
                        equipment?.RestoreHubHud();
                        ui.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                    if (backdrop != null) backdrop.gameObject.SetActive(false);
                    continue;
                }
                var canvas = GameObject.Find("Hub Canvas")?.GetComponent<Canvas>();
                var overlay = canvas?.transform.Find("Cargo Preparation Overlay");
                if (station == null || overlay == null)
                {
                    station?.SetCargoInspectionView(false);
                    worldCargo?.SetWorldDisplay(false);
                    station?.SetCargoCameraIsolation(null, false);
                    if (backdrop != null) backdrop.gameObject.SetActive(false);
                    continue;
                }
                var layout = typeof(HubWeaponStation).GetMethod("BuildSupplyButton",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                layout.Invoke(station, null);
                overlay.gameObject.SetActive(true);
                var cover = typeof(HubWeaponStation).GetMethod("SetHubHudCovered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                cover.Invoke(station, new object[] { true });
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;
                var uiParts = canvas.GetComponentsInChildren<Transform>(true);
                var originalLayers = new int[uiParts.Length];
                for (var i = 0; i < uiParts.Length; i++)
                {
                    originalLayers[i] = uiParts[i].gameObject.layer;
                    uiParts[i].gameObject.layer = 29;
                }
                Canvas.ForceUpdateCanvases();
                Save(camera, Path.Combine(directory, "cargo-menu.png"));
                for (var i = 0; i < uiParts.Length; i++)
                    uiParts[i].gameObject.layer = originalLayers[i];
                overlay.gameObject.SetActive(false);
                cover.Invoke(station, new object[] { false });
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                station.SetCargoInspectionView(false);
                worldCargo?.SetVisible(false);
                worldCargo?.SetWorldDisplay(false);
                station.SetCargoCameraIsolation(null, false);
                if (backdrop != null) backdrop.gameObject.SetActive(false);
            }
            Debug.Log("HUB_STATION_VIEWS_CAPTURED " + directory);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        private static void Save(Camera camera, string path)
        {
            var render = new RenderTexture(1920, 1080, 24);
            var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = render;
                camera.Render();
                RenderTexture.active = render;
                texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(render);
            }
        }
    }
}

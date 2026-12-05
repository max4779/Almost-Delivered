using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay;
using AlmostDelivered.Presentation;
using AlmostDelivered.Presentation.Editor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlmostDelivered.Editor.Frontend
{
    public static class FrontendSceneBuilder
    {
        public const string FrontendScenePath = "Assets/AlmostDelivered/Scenes/Frontend.unity";
        public const string DepartureHubScenePath = "Assets/AlmostDelivered/Scenes/DepartureHub.unity";

        private const string CommanderScenePath = "Assets/AlmostDelivered/Scenes/CommanderAITest.unity";
        private const string FrontendFontPath = "Assets/AlmostDelivered/Art/Fonts/NotoSansCJKkr-Regular.otf";
        private const string MaterialRoot = "Assets/AlmostDelivered/Art/Materials/Frontend";
        private const string WeaponAudioRoot = "Assets/AlmostDelivered/Art/Audio/Weapons";
        private const string HubGuideText = "우측  출격 준비 버튼  ·  전원 준비\n중앙  텔레포트  ·  진입 시 출격\n" +
            "장비 보관소  ·  무기와 캐릭터 특성\n작전 단말기  ·  미션 선택\n" +
            "전투 준비실  ·  출격 장비\n서쪽  외형 정비실  ·  외형 변경";

        private static readonly Color StructureColor = new Color(.075f, .105f, .14f);
        private static readonly Color FloorColor = new Color(.47f, .52f, .52f);
        private static readonly Color PanelColor = new Color(.07f, .13f, .17f);
        private static readonly Color CyanColor = new Color(.08f, .8f, .9f);
        private static readonly Color AmberColor = new Color(1f, .55f, .08f);
        private static readonly Color HazardColor = new Color(.95f, .72f, .08f);
        private static readonly Vector3 CrewZoneCenter = new Vector3(9f, .025f, -6.8f);
        private static readonly Vector3 CrewZoneSize = new Vector3(7f, .008f, 5.5f);
        private static readonly Vector3 AppearanceZoneCenter = new Vector3(-10f, .025f, -7.4f);
        private static readonly Vector3 AppearanceZoneSize = new Vector3(7f, .008f, 5.3f);
        private static readonly Vector3 CargoStagingCenter = new Vector3(-9.2f, 0f, 6.8f);
        private const float ZoneFloorHeight = .025f;
        private const float ZoneFloorThickness = .008f;

        [MenuItem("Almost Delivered/Frontend/Build frontend and departure hub")]
        public static void BuildOrUpdateAll()
        {
            EnsureProjectFolders();
            LowPolyAssetFactory.CreateOrUpdateAll();
            var materials = CreateOrUpdateMaterials();
            BuildFrontend(materials);
            BuildDepartureHub(materials);
            MissionPrototypeSceneBuilder.BuildOrUpdate();
            RegisterBuildSettings();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(FrontendScenePath, OpenSceneMode.Single);
            if (!Application.isBatchMode)
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(FrontendScenePath);
            Debug.Log("FRONTEND_HUB_BUILT " + FrontendScenePath + " " + DepartureHubScenePath);
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                BuildOrUpdateAll();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Almost Delivered/Frontend/Add account screen to saved frontend")]
        public static void AddAccountScreenToSavedFrontend()
        {
            var scene = EditorSceneManager.OpenScene(FrontendScenePath, OpenSceneMode.Single);
            var controller = Object.FindObjectOfType<FrontendMenuController>();
            var background = GameObject.Find("Background");
            var menu = GameObject.Find("Menu Panel");
            if (controller == null || background == null || menu == null)
                throw new InvalidOperationException("Saved frontend is missing its menu or controller.");
            AddAccountUi(background.transform, menu.transform, controller);
            EditorSceneManager.SaveScene(scene);
            RegisterBuildSettings();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(FrontendScenePath);
            Debug.Log("FRONTEND_ACCOUNT_SCREEN_UPDATED");
        }

        /// <summary>Update saved hub stations without rebuilding unrelated generated assets.</summary>
        public static void AddTraitsToSavedScenesFromCommandLine()
        {
            try
            {
                var hubScene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hubPlayer = Object.FindObjectOfType<HubPlayerController>();
                var hubCanvas = Object.FindObjectOfType<HubGuideHud>();
                var weaponStation = Object.FindObjectOfType<HubWeaponStation>();
                var gate = Object.FindObjectOfType<HubDeploymentGate>();
                var hub = GameObject.Find("Departure Hub");
                if (hubPlayer == null || hubCanvas == null || weaponStation == null || gate == null || hub == null)
                    throw new InvalidOperationException("Saved departure hub is missing its player or UI.");
                if (hubPlayer.GetComponent<PlayerTraitProfile>() == null)
                    hubPlayer.gameObject.AddComponent<PlayerTraitProfile>();
                if (hubCanvas.GetComponent<HubTraitMenu>() == null)
                    hubCanvas.gameObject.AddComponent<HubTraitMenu>();
                PatchSavedHubLayout(hub.transform);
                var stations = hub.transform.Find("Stations");
                var crew = stations.Find("Crew Access Door");
                var terminal = stations.Find("Mission Terminal");
                var traitArea = crew.GetComponentInChildren<HubAreaStation>() ?? BuildCrewInteraction(crew);
                var terminalArea = terminal.GetComponentInChildren<HubAreaStation>() ?? BuildTerminalInteraction(terminal);
                DestroyCanvasChild(hubCanvas.transform, "Open Traits");
                DestroyCanvasChild(hubCanvas.transform, "Trait Status Panel");
                DestroyCanvasChild(hubCanvas.transform, "Trait Selection Overlay");
                DestroyCanvasChild(hubCanvas.transform, "Mission Terminal Overlay");
                BuildTraitMenu(hubCanvas.transform, weaponStation, traitArea);
                BuildMissionInfoPanel(hubCanvas.transform, terminalArea);
                var hint = hubCanvas.transform.Find("Interaction Hint Panel/Interaction Hint").GetComponent<Text>();
                var weapon = hubCanvas.transform.Find("Current Weapon Panel/Current Weapon").GetComponent<Text>();
                hubCanvas.Configure(weaponStation, gate, hint, weapon, traitArea, terminalArea);
                var guide = hubCanvas.transform.Find("Hub Station Guide/Station Guide").GetComponent<Text>();
                    guide.text = "우측  출격 준비 버튼  ·  전원 준비\n중앙  텔레포트  ·  진입 시 출격\n장비 보관소  ·  무기 선택\n" +
                    "작전 단말기  ·  미션 선택\n승무원 구역  ·  특성 관리";
                hubCanvas.transform.Find("Hub Title Panel/Hub Subtitle").GetComponent<Text>().text =
                    "미션 선택 → 전원 준비 → 텔레포트 출격";
                EditorSceneManager.SaveScene(hubScene);

                var missionScene = EditorSceneManager.OpenScene(MissionPrototypeSceneBuilder.ScenePath,
                    OpenSceneMode.Single);
                var missionPlayer = Object.FindObjectOfType<MissionPlayerController>();
                if (missionPlayer == null)
                    throw new InvalidOperationException("Saved mission is missing its player.");
                if (missionPlayer.GetComponent<PlayerTraitProfile>() == null)
                {
                    missionPlayer.gameObject.AddComponent<PlayerTraitProfile>();
                    EditorSceneManager.SaveScene(missionScene);
                }
                Debug.Log("HUB_TRAIT_TREE_AND_STATIONS_UPDATED");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Almost Delivered/Frontend/Update saved departure hub")]
        public static void PatchDepartureHubFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hub = GameObject.Find("Departure Hub");
                var layout = hub?.transform.Find("Layout");
                var terminal = hub?.transform.Find("Stations/Mission Terminal");
                var gate = hub?.transform.Find("Stations/Deployment Gate");
                if (hub == null || layout == null || terminal == null || gate == null)
                    throw new InvalidOperationException("Saved departure hub is incomplete.");

                if (hub.GetComponent<HubAtmosphere>() == null) hub.AddComponent<HubAtmosphere>();
                if (hub.GetComponent<HubDepartureFlow>() == null) hub.AddComponent<HubDepartureFlow>();
                RestoreHubZoneFloors(layout);
                foreach (var name in new[] { "Terminal Base", "Briefing Table", "Briefing Table Leg" })
                {
                    var old = terminal.Find(name);
                    if (old != null) old.gameObject.SetActive(false);
                }
                if (terminal.Find("Terminal Stand") == null)
                    VisualCube("Terminal Stand", terminal, new Vector3(-12.1f, 1.5f, 1.2f),
                        new Vector3(1.1f, 3f, 3.4f),
                        AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/Panel.mat"));
                var terminalPrompt = terminal.Find("Terminal Interaction Prompt")?.GetComponent<TextMesh>();
                if (terminalPrompt != null) terminalPrompt.text = "E  미션 선택";

                var trigger = gate.Find("Deployment Gate Trigger");
                var prompt = gate.Find("Deployment Prompt");
                var heading = gate.Find("미션 출격 게이트");
                if (trigger == null || prompt == null || heading == null)
                    throw new InvalidOperationException("Saved departure gate is incomplete.");
                foreach (Transform child in gate)
                    if (child != trigger && child != prompt && child != heading)
                        child.gameObject.SetActive(false);
                trigger.position = HubDepartureFlow.PortalTriggerCenter;
                trigger.GetComponent<BoxCollider>().size = HubDepartureFlow.PortalTriggerSize;
                prompt.position = new Vector3(HubDepartureFlow.ReadyButtonPosition.x, 2.7f, 7.1f);
                prompt.GetComponent<TextMesh>().text = "E  출격 준비";
                prompt.gameObject.SetActive(false);
                heading.position = new Vector3(0f, 10.55f, 8.13f);
                heading.GetComponent<TextMesh>().text = "텔레포트 출격";
                var previewMaterials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Structure", "Amber", "Panel", "Dark" })
                    previewMaterials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                UpdatePortalPreview(gate, previewMaterials);

                var canvas = GameObject.Find("Hub Canvas")?.transform;
                if (canvas != null) DestroyCanvasChild(canvas, "Player Stamina Bar");
                var cosmeticBay = hub.transform.Find("Stations/Appearance Workshop") ??
                    hub.transform.Find("Stations/Customization Bay");
                if (cosmeticBay == null)
                {
                    var cosmeticMaterials = new Dictionary<string, Material>();
                    foreach (var name in new[] { "Structure", "Panel", "Cyan", "Amber", "Dark" })
                        cosmeticMaterials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                    BuildCustomizationBay(hub.transform.Find("Stations"), cosmeticMaterials);
                }
                else
                {
                    cosmeticBay.name = "Appearance Workshop";
                    var oldHeading = cosmeticBay.Find("꾸미기 공간");
                    if (oldHeading != null)
                    {
                        oldHeading.name = "외형 정비실";
                        oldHeading.GetComponent<TextMesh>().text = "외형 정비실";
                    }
                    var stationPrompt = cosmeticBay.Find("Cosmetic Interaction Prompt")?.GetComponent<TextMesh>();
                    if (stationPrompt != null) stationPrompt.text = "E  외형 정비실";
                    RemoveOldDecorationGroups(cosmeticBay);
                }
                var guide = canvas?.Find("Hub Station Guide/Station Guide")?.GetComponent<Text>();
                if (guide != null)
                    guide.text = HubGuideText;
                var subtitle = canvas?.Find("Hub Title Panel/Hub Subtitle")?.GetComponent<Text>();
                if (subtitle != null) subtitle.text = "미션 선택 → 전원 준비 → 텔레포트 출격";
                var missionTitle = canvas?.Find("Mission Terminal Overlay/Mission Terminal Panel/Mission Terminal Title")
                    ?.GetComponent<Text>();
                if (missionTitle != null) missionTitle.text = "미션 선택";
                var stationMaterials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Panel", "Cyan" })
                    stationMaterials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                AddAttendantMaterials(stationMaterials);
                OpenRearStationSightlines(hub.transform.Find("Stations"), stationMaterials);
                OpenHubHudSightlines(canvas);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("HUB_DEPARTURE_FLOW_UPDATED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        /// <summary>Keep the saved editor preview in step with the runtime portal proportions.</summary>
        public static void ResizeSavedPortalFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var gate = GameObject.Find("Departure Hub")?.transform.Find("Stations/Deployment Gate");
                if (gate == null) throw new InvalidOperationException("Saved departure gate is missing.");
                var trigger = gate.Find("Deployment Gate Trigger");
                var prompt = gate.Find("Deployment Prompt");
                var heading = gate.Find("미션 출격 게이트");
                if (trigger == null || prompt == null || heading == null)
                    throw new InvalidOperationException("Saved departure gate is incomplete.");
                trigger.position = HubDepartureFlow.PortalTriggerCenter;
                trigger.GetComponent<BoxCollider>().size = HubDepartureFlow.PortalTriggerSize;
                prompt.position = new Vector3(HubDepartureFlow.ReadyButtonPosition.x, 2.7f, 7.1f);
                heading.position = new Vector3(0f, 10.55f, 8.13f);
                var materials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Structure", "Amber", "Panel", "Dark" })
                    materials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                UpdatePortalPreview(gate, materials);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("HUB_PORTAL_RESIZED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        [MenuItem("Almost Delivered/Frontend/Add station landmarks to saved hub")]
        public static void AddStationLandmarksToSavedHubFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hub = GameObject.Find("Departure Hub");
                if (hub == null || hub.transform.Find("Stations") == null)
                    throw new InvalidOperationException("Saved departure hub is incomplete.");
                var materials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Player", "Amber", "Cyan", "Hazard", "Panel", "Dark" })
                {
                    materials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                    if (materials[name] == null)
                        throw new InvalidOperationException("Missing hub material: " + name);
                }
                AddAttendantMaterials(materials);
                OpenRearStationSightlines(hub.transform.Find("Stations"), materials);
                BuildStationLandmarks(hub.transform, materials);
                OpenHubHudSightlines(GameObject.Find("Hub Canvas")?.transform);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("HUB_STATION_LANDMARKS_UPDATED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        [MenuItem("Almost Delivered/Frontend/Upgrade saved hub-wide themes")]
        public static void UpgradeSavedHubThemesFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hub = GameObject.Find("Departure Hub");
                var bay = hub?.transform.Find("Stations/Appearance Workshop");
                var station = bay?.GetComponentInChildren<HubCosmeticStation>(true);
                var preview = bay?.Find("Cargo Cosmetic Preview");
                var prompt = bay?.Find("Cosmetic Interaction Prompt")?.GetComponent<TextMesh>();
                if (hub == null || station == null || preview == null || prompt == null)
                    throw new InvalidOperationException("Saved hub appearance workshop is incomplete.");
                if (hub.GetComponent<HubThemeController>() == null)
                    hub.AddComponent<HubThemeController>();
                var materials = new Dictionary<string, Material>();
                AddThemeMaterials(materials);
                BuildBaseThemes(hub.transform, materials);
                RemoveOldDecorationGroups(bay);
                station.Configure(prompt, preview.gameObject);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("HUB_WIDE_THEMES_UPDATED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        [MenuItem("Almost Delivered/Frontend/Move saved hub cargo staging")]
        public static void MoveSavedHubCargoStagingFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var cargo = GameObject.Find("Departure Hub")?.transform.Find("Layout/Cargo Staging");
                if (cargo == null)
                    throw new InvalidOperationException("Saved hub cargo staging is missing.");
                PlaceCargoStaging(cargo);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("HUB_CARGO_STAGING_MOVED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        public static void AddSyringeTraitToSavedHubFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var canvas = GameObject.Find("Hub Canvas")?.transform;
                var station = Object.FindObjectsOfType<HubAreaStation>()
                    .FirstOrDefault(candidate => candidate.AreaType == HubAreaType.Traits);
                var weapons = Object.FindObjectOfType<HubWeaponStation>();
                if (canvas == null || station == null || weapons == null ||
                    canvas.GetComponent<HubTraitMenu>() == null)
                    throw new InvalidOperationException("Saved hub trait menu is incomplete.");
                DestroyCanvasChild(canvas, "Trait Status Panel");
                DestroyCanvasChild(canvas, "Trait Selection Overlay");
                BuildTraitMenu(canvas, weapons, station);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("HUB_SYRINGE_TRAIT_UPDATED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static void PatchSavedHubLayout(Transform hub)
        {
            var layout = hub.Find("Layout");
            RestoreHubZoneFloors(layout);
            for (var i = 0; i < 3; i++)
                SetZoneFloor(layout, "East Barrier " + i,
                    new Vector3(14.9f, .45f, -7f + i * 1.4f), new Vector3(.25f, .9f, 1.15f));
            var door = hub.Find("Stations/Crew Access Door");
            if (door == null) throw new InvalidOperationException("Saved hub is missing the crew area.");
            door.Find("Crew Door").position = new Vector3(9f, 2f, -10.15f);
            door.Find("Crew Door Light").position = new Vector3(9f, 4.45f, -9.9f);
            door.Find("승무원 구역").position = new Vector3(9f, 3.2f, -9.92f);
        }

        private static void RestoreHubZoneFloors(Transform layout)
        {
            SetZoneFloor(layout, "Gate Zone Floor", new Vector3(0f, ZoneFloorHeight, 8.2f),
                new Vector3(7f, ZoneFloorThickness, 3f));
            SetZoneFloor(layout, "Equipment Zone Floor", new Vector3(11.5f, ZoneFloorHeight, .8f),
                new Vector3(6.5f, ZoneFloorThickness, 7f));
            SetZoneFloor(layout, "Terminal Zone Floor", new Vector3(-10.7f, ZoneFloorHeight, 1.2f),
                new Vector3(7f, ZoneFloorThickness, 6f));
            SetZoneFloor(layout, "Crew Zone Floor", CrewZoneCenter, CrewZoneSize);
            var appearance = layout.Find("Appearance Zone Floor");
            if (appearance == null)
                appearance = VisualCube("Appearance Zone Floor", layout, AppearanceZoneCenter,
                    AppearanceZoneSize, AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/HubAppearanceZone.mat")).transform;
            else SetZoneFloor(layout, "Appearance Zone Floor", AppearanceZoneCenter, AppearanceZoneSize);
            foreach (Transform piece in layout)
            {
                if (piece.name.StartsWith("Floor Lane"))
                {
                    piece.gameObject.SetActive(false);
                    continue;
                }
                if (!piece.name.Contains("Zone Floor")) continue;
                var renderer = piece.GetComponent<Renderer>();
                if (renderer != null) renderer.enabled = false;
                var collider = piece.GetComponent<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
            }
            BuildPaintedStationZones(layout);
        }

        private static void BuildPaintedStationZones(Transform layout)
        {
            var old = layout.Find("Painted Station Zones");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var paint = Child(layout, "Painted Station Zones");
            PaintedZone(paint, "Equipment", new Vector2(11.5f, .8f), new Vector2(6.5f, 7f),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/Amber.mat"));
            PaintedZone(paint, "Mission", new Vector2(-10.7f, 1.2f), new Vector2(7f, 6f),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/Cyan.mat"));
            PaintedZone(paint, "Crew", new Vector2(CrewZoneCenter.x, CrewZoneCenter.z),
                new Vector2(CrewZoneSize.x, CrewZoneSize.z),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/Player.mat"));
            PaintedZone(paint, "Appearance", new Vector2(AppearanceZoneCenter.x, AppearanceZoneCenter.z),
                new Vector2(AppearanceZoneSize.x, AppearanceZoneSize.z),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/WorkerAppearance.mat"));
        }

        private static void PaintedZone(Transform paint, string name, Vector2 center, Vector2 size,
            Material accent)
        {
            var zone = Child(paint, name);
            const float height = .037f;
            const float thickness = .009f;
            const float line = .075f;
            const float cornerLength = 1.05f;
            var halfX = size.x * .5f - .2f;
            var halfZ = size.y * .5f - .2f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var x = center.x + sx * halfX;
                var z = center.y + sz * halfZ;
                VisualCube("Inlaid Corner X", zone,
                    new Vector3(x - sx * cornerLength * .5f, height, z),
                    new Vector3(cornerLength, thickness, line), accent);
                VisualCube("Inlaid Corner Z", zone,
                    new Vector3(x, height, z - sz * cornerLength * .5f),
                    new Vector3(line, thickness, cornerLength), accent);
            }
            // Short repeated marks show where the interaction area begins without a solid floor patch.
            for (var i = -2; i <= 2; i++)
                VisualCube("Approach Stitch", zone,
                    new Vector3(center.x + i * .66f, height, center.y - halfZ),
                    new Vector3(.34f, thickness, line), accent);
        }

        private static void SetZoneFloor(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            var part = parent != null ? parent.Find(name) : null;
            if (part == null) throw new InvalidOperationException("Saved hub is missing " + name);
            part.position = position;
            part.localScale = scale;
        }

        private static void DestroyCanvasChild(Transform canvas, string name)
        {
            var child = canvas.Find(name);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        private static void EnsureProjectFolders()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FrontendScenePath));
            Directory.CreateDirectory(MaterialRoot);
            AssetDatabase.Refresh();
        }

        private static Dictionary<string, Material> CreateOrUpdateMaterials()
        {
            var materials = new Dictionary<string, Material>
            {
                { "Structure", CreateOrUpdateMaterial("Structure", StructureColor, 0f, 0.28f) },
                { "Floor", CreateOrUpdateMaterial("Floor", FloorColor, 0f, 0.42f) },
                { "Panel", CreateOrUpdateMaterial("Panel", PanelColor, .1f, .36f) },
                { "Cyan", CreateOrUpdateMaterial("Cyan", CyanColor, .05f, .5f) },
                { "Amber", CreateOrUpdateMaterial("Amber", AmberColor, .05f, .48f) },
                { "Hazard", CreateOrUpdateMaterial("Hazard", HazardColor, 0f, .34f) },
                { "Dark", CreateOrUpdateMaterial("Dark", new Color(.025f, .035f, .05f), .1f, .3f) },
                { "Player", CreateOrUpdateMaterial("Player", new Color(.2f, .78f, .82f), .15f, .55f) },
                { "HubGateZone", CreateOrUpdateMaterial("HubGateZone", new Color(.32f, .19f, .07f), 0f, .36f) },
                { "HubEquipmentZone", CreateOrUpdateMaterial("HubEquipmentZone", new Color(.065f, .25f, .28f), 0f, .36f) },
                { "HubTerminalZone", CreateOrUpdateMaterial("HubTerminalZone", new Color(.22f, .13f, .32f), 0f, .36f) }
            };
            AddAttendantMaterials(materials);
            AddThemeMaterials(materials);
            return materials;
        }

        private static void AddAttendantMaterials(IDictionary<string, Material> materials)
        {
            materials["HubCrewZone"] = CreateOrUpdateMaterial("HubCrewZone",
                new Color(.27f, .51f, .36f), 0f, .36f);
            materials["HubAppearanceZone"] = CreateOrUpdateMaterial("HubAppearanceZone",
                new Color(.46f, .29f, .36f), 0f, .36f);
            materials["WorkerEquipment"] = CreateOrUpdateMaterial("WorkerEquipment",
                new Color(.96f, .55f, .25f), 0f, .68f);
            materials["WorkerMission"] = CreateOrUpdateMaterial("WorkerMission",
                new Color(.62f, .59f, .94f), 0f, .72f);
            materials["WorkerCrew"] = CreateOrUpdateMaterial("WorkerCrew",
                new Color(.39f, .87f, .65f), 0f, .68f);
            materials["WorkerAppearance"] = CreateOrUpdateMaterial("WorkerAppearance",
                new Color(1f, .56f, .69f), 0f, .75f);
            materials["WorkerCream"] = CreateOrUpdateMaterial("WorkerCream",
                new Color(1f, .91f, .72f), 0f, .62f);
            materials["WorkerFace"] = CreateOrUpdateMaterial("WorkerFace",
                new Color(.12f, .075f, .10f), 0f, .35f);
        }

        private static void AddThemeMaterials(IDictionary<string, Material> materials)
        {
            materials["ThemeCorporate"] = CreateOrUpdateMaterial("ThemeCorporate",
                new Color(.94f, .73f, .24f), .1f, .45f);
            materials["ThemeCorporatePanel"] = CreateOrUpdateMaterial("ThemeCorporatePanel",
                new Color(.35f, .42f, .42f), .1f, .4f);
            materials["ThemeNeonBlue"] = CreateOrUpdateMaterial("ThemeNeonBlue",
                new Color(.16f, .82f, 1f), .1f, .65f);
            materials["ThemeNeonPink"] = CreateOrUpdateMaterial("ThemeNeonPink",
                new Color(.94f, .27f, .66f), .1f, .65f);
            materials["ThemeNeonPanel"] = CreateOrUpdateMaterial("ThemeNeonPanel",
                new Color(.08f, .10f, .19f), .1f, .48f);
            materials["ThemeGardenLeaf"] = CreateOrUpdateMaterial("ThemeGardenLeaf",
                new Color(.32f, .60f, .38f), 0f, .35f);
            materials["ThemeGardenMoss"] = CreateOrUpdateMaterial("ThemeGardenMoss",
                new Color(.27f, .40f, .28f), 0f, .28f);
            materials["ThemeGardenStem"] = CreateOrUpdateMaterial("ThemeGardenStem",
                new Color(.25f, .38f, .22f), 0f, .28f);
            foreach (var name in new[] { "ThemeNeonBlue", "ThemeNeonPink" })
            {
                var material = materials[name];
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", material.color * .8f);
                EditorUtility.SetDirty(material);
            }
        }

        private static Material CreateOrUpdateMaterial(string name, Color color, float metallic, float smoothness)
        {
            var path = MaterialRoot + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildFrontend(IReadOnlyDictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Frontend");
            var controller = root.AddComponent<FrontendMenuController>();

            var cameraObject = new GameObject("Frontend Camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.tag = "MainCamera";
            var backgroundCamera = cameraObject.GetComponent<Camera>();
            backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
            backgroundCamera.backgroundColor = new Color(.018f, .03f, .045f);
            backgroundCamera.cullingMask = 0;
            backgroundCamera.depth = -10f;

            var canvasObject = new GameObject("Frontend Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var background = UiImage("Background", canvasObject.transform, new Color(.018f, .03f, .045f, 1f));
            Stretch(background.rectTransform);

            var leftAccent = UiImage("Cyan Accent", background.transform, new Color(CyanColor.r, CyanColor.g, CyanColor.b, .88f));
            Anchor(leftAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, .5f), new Vector2(10f, 0f), new Vector2(10f, 0f));
            var topBand = UiImage("Top Band", background.transform, new Color(.04f, .08f, .11f, .96f));
            Anchor(topBand.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 94f));

            var title = UiText("Title", background.transform, "ALMOST DELIVERED", 76, Color.white, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(.08f, .68f), new Vector2(.72f, .88f), new Vector2(0f, .5f), Vector2.zero, Vector2.zero);
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 34;
            title.resizeTextMaxSize = 76;

            var subtitle = UiText("Subtitle", background.transform, "화물을 준비하고, 승무원과 함께 출발하십시오.", 25, new Color(.68f, .78f, .84f), TextAnchor.UpperLeft);
            Anchor(subtitle.rectTransform, new Vector2(.083f, .62f), new Vector2(.66f, .7f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            var status = UiText("Status", background.transform, "OPERATIONS // STANDBY", 18, AmberColor, TextAnchor.MiddleLeft);
            Anchor(status.rectTransform, new Vector2(.083f, .9f), new Vector2(.5f, .96f), new Vector2(0f, .5f), Vector2.zero, Vector2.zero);

            var menuPanel = new GameObject("Menu Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            menuPanel.transform.SetParent(background.transform, false);
            var panelRect = menuPanel.GetComponent<RectTransform>();
            Anchor(panelRect, new Vector2(.08f, .17f), new Vector2(.42f, .55f), new Vector2(0f, .5f), Vector2.zero, Vector2.zero);
            menuPanel.GetComponent<Image>().color = new Color(.03f, .055f, .075f, .94f);
            var layout = menuPanel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 30, 30);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            menuPanel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var startButton = UiButton("Start Operation", menuPanel.transform, "작전 준비", CyanColor, true);
            UnityEventTools.AddPersistentListener(startButton.onClick, controller.StartGame);
            UiButton("Settings Placeholder", menuPanel.transform, "설정  ·  준비 중", new Color(.24f, .29f, .32f), false);
            var quitButton = UiButton("Quit Game", menuPanel.transform, "종료", new Color(.24f, .29f, .32f), true);
            UnityEventTools.AddPersistentListener(quitButton.onClick, controller.QuitGame);
            AddAccountUi(background.transform, menuPanel.transform, controller);

            var footer = UiText("Footer", background.transform, "QUARTER-VIEW CO-OP DEFENSE PROTOTYPE", 16, new Color(.38f, .52f, .58f), TextAnchor.MiddleLeft);
            Anchor(footer.rectTransform, new Vector2(.083f, .04f), new Vector2(.6f, .1f), new Vector2(0f, .5f), Vector2.zero, Vector2.zero);

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            EditorSceneManager.SaveScene(scene, FrontendScenePath);
        }

        private static void AddAccountUi(Transform background, Transform menu, FrontendMenuController controller)
        {
            var existingOverlay = background.Find("Account Overlay");
            if (existingOverlay != null)
            {
                var existingPanel = existingOverlay.Find("Account Panel") as RectTransform;
                if (existingPanel != null) existingPanel.sizeDelta = new Vector2(720f, 750f);
                return;
            }
            var account = controller.GetComponent<FrontendAccountPanel>() ??
                controller.gameObject.AddComponent<FrontendAccountPanel>();

            var status = UiText("Account Status", background,
                "게스트로 시작하거나 계정에 로그인하세요", 23,
                new Color(.64f, .83f, .87f), TextAnchor.MiddleLeft);
            Anchor(status.rectTransform, new Vector2(.083f, .56f), new Vector2(.55f, .62f),
                new Vector2(0f, .5f), Vector2.zero, Vector2.zero);

            var open = UiButton("Open Account", menu, "계정 로그인 / 등록", AmberColor, true);
            open.transform.SetSiblingIndex(1);
            UnityEventTools.AddPersistentListener(open.onClick, controller.OpenAccount);
            var logout = UiButton("Sign Out", menu, "로그아웃", new Color(.24f, .29f, .32f), true);
            logout.transform.SetSiblingIndex(2);
            UnityEventTools.AddPersistentListener(logout.onClick, account.SignOut);

            var overlay = UiImage("Account Overlay", background,
                new Color(.005f, .014f, .025f, .86f));
            Stretch(overlay.rectTransform);
            var panel = UiImage("Account Panel", overlay.transform,
                new Color(.035f, .07f, .095f, 1f));
            Anchor(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(720f, 750f));
            panel.rectTransform.sizeDelta = new Vector2(720f, 750f);

            var title = UiText("Account Title", panel.transform, "승무원 로그인", 46,
                Color.white, TextAnchor.MiddleCenter);
            Anchor(title.rectTransform, new Vector2(.08f, .82f), new Vector2(.92f, .94f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);

            var loginTab = UiButton("Login Tab", panel.transform, "로그인", CyanColor, true);
            Anchor(loginTab.GetComponent<RectTransform>(), new Vector2(.08f, .71f), new Vector2(.48f, .8f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UnityEventTools.AddPersistentListener(loginTab.onClick, account.OpenLogin);
            var registerTab = UiButton("Register Tab", panel.transform, "회원가입", new Color(.19f, .37f, .41f), true);
            Anchor(registerTab.GetComponent<RectTransform>(), new Vector2(.52f, .71f), new Vector2(.92f, .8f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UnityEventTools.AddPersistentListener(registerTab.onClick, account.OpenRegister);

            var emailLabel = UiText("Email Label", panel.transform, "이메일", 22,
                new Color(.7f, .82f, .87f), TextAnchor.MiddleLeft);
            Anchor(emailLabel.rectTransform, new Vector2(.09f, .63f), new Vector2(.91f, .69f),
                new Vector2(0f, .5f), Vector2.zero, Vector2.zero);
            var email = UiInput("Email Input", panel.transform, "name@example.com", false);
            Anchor(email.GetComponent<RectTransform>(), new Vector2(.08f, .54f), new Vector2(.92f, .63f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var passwordLabel = UiText("Password Label", panel.transform, "비밀번호", 22,
                new Color(.7f, .82f, .87f), TextAnchor.MiddleLeft);
            Anchor(passwordLabel.rectTransform, new Vector2(.09f, .47f), new Vector2(.91f, .53f),
                new Vector2(0f, .5f), Vector2.zero, Vector2.zero);
            var password = UiInput("Password Input", panel.transform, "10자 이상", true);
            Anchor(password.GetComponent<RectTransform>(), new Vector2(.08f, .38f), new Vector2(.92f, .47f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);

            var feedback = UiText("Account Feedback", panel.transform, "", 20,
                AmberColor, TextAnchor.MiddleCenter);
            Anchor(feedback.rectTransform, new Vector2(.08f, .29f), new Vector2(.92f, .37f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var submit = UiButton("Submit Account", panel.transform, "로그인하고 시작", CyanColor, true);
            Anchor(submit.GetComponent<RectTransform>(), new Vector2(.08f, .18f), new Vector2(.92f, .28f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UnityEventTools.AddPersistentListener(submit.onClick, account.Submit);
            var back = UiButton("Close Account", panel.transform, "돌아가기", new Color(.24f, .29f, .32f), true);
            Anchor(back.GetComponent<RectTransform>(), new Vector2(.08f, .06f), new Vector2(.92f, .16f),
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UnityEventTools.AddPersistentListener(back.onClick, account.Close);

            account.Configure(overlay.gameObject, email, password, title, feedback, status,
                submit.GetComponentInChildren<Text>(), submit, logout);
        }

        private static InputField UiInput(string name, Transform parent, string hint, bool password)
        {
            var image = UiImage(name, parent, new Color(.08f, .14f, .17f));
            var input = image.gameObject.AddComponent<InputField>();
            var value = UiText("Value", image.transform, "", 27, Color.white, TextAnchor.MiddleLeft);
            value.supportRichText = false;
            Anchor(value.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(-32f, -8f));
            var placeholder = UiText("Placeholder", image.transform, hint, 25,
                new Color(.46f, .57f, .62f), TextAnchor.MiddleLeft);
            Anchor(placeholder.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(-32f, -8f));
            input.textComponent = value;
            input.placeholder = placeholder;
            input.contentType = password ? InputField.ContentType.Password : InputField.ContentType.EmailAddress;
            input.characterLimit = password ? 128 : 254;
            return input;
        }

        private static void BuildDepartureHub(IReadOnlyDictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hub = new GameObject("Departure Hub");
            hub.AddComponent<HubAtmosphere>();
            hub.AddComponent<HubDepartureFlow>();
            hub.AddComponent<HubThemeController>();
            var collision = Child(hub.transform, "Collision");
            var layout = Child(hub.transform, "Layout");
            var stations = Child(hub.transform, "Stations");

            CollisionCube("Floor Collision", collision, new Vector3(0f, -.55f, 0f), new Vector3(32f, 1f, 22f));
            CollisionCube("North Wall Collision", collision, new Vector3(0f, 3f, 11f), new Vector3(32f, 7f, 1f));
            CollisionCube("South Wall Collision", collision, new Vector3(0f, 3f, -11f), new Vector3(32f, 7f, 1f));
            CollisionCube("West Wall Collision", collision, new Vector3(-16f, 3f, 0f), new Vector3(1f, 7f, 22f));
            CollisionCube("East Wall Collision", collision, new Vector3(16f, 3f, 0f), new Vector3(1f, 7f, 22f));

            VisualCube("Floor", layout, new Vector3(0f, -.04f, -3f), new Vector3(31.4f, .12f, 27.4f), materials["Floor"]);
            VisualCube("North Wall", layout, new Vector3(0f, 3f, 10.65f), new Vector3(31.4f, 6.8f, .25f), materials["Structure"]);
            VisualCube("West Wall", layout, new Vector3(-15.65f, 3f, 0f), new Vector3(.25f, 6.8f, 21.4f), materials["Structure"]);
            VisualCube("East Wall", layout, new Vector3(15.65f, 3f, 0f), new Vector3(.25f, 6.8f, 21.4f), materials["Structure"]);

            // Flat colored panels leave collision and walking height unchanged.
            VisualCube("Gate Zone Floor", layout, new Vector3(0f, ZoneFloorHeight, 8.2f),
                new Vector3(7f, ZoneFloorThickness, 3f), materials["HubGateZone"])
                .GetComponent<Renderer>().enabled = false;
            VisualCube("Equipment Zone Floor", layout, new Vector3(11.5f, ZoneFloorHeight, .8f),
                new Vector3(6.5f, ZoneFloorThickness, 7f), materials["HubEquipmentZone"]);
            VisualCube("Terminal Zone Floor", layout, new Vector3(-10.7f, ZoneFloorHeight, 1.2f),
                new Vector3(7f, ZoneFloorThickness, 6f), materials["HubTerminalZone"]);
            VisualCube("Crew Zone Floor", layout, CrewZoneCenter,
                CrewZoneSize, materials["HubCrewZone"]);
            VisualCube("Appearance Zone Floor", layout, AppearanceZoneCenter,
                AppearanceZoneSize, materials["HubAppearanceZone"]);
            RestoreHubZoneFloors(layout);

            BuildDeploymentGate(stations, materials);
            BuildMissionTerminal(stations, materials);
            BuildEquipmentBay(stations, materials);
            BuildCrewDoor(stations, materials);
            BuildCustomizationBay(stations, materials);
            BuildCargoAndDetails(layout, materials);
            BuildBaseThemes(hub.transform, materials);
            OpenRearStationSightlines(stations, materials);
            BuildStationLandmarks(hub.transform, materials);

            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 1f, -7.2f);
            var characterController = player.AddComponent<CharacterController>();
            characterController.height = 2f;
            characterController.radius = .45f;
            player.AddComponent<CombatTeam>().Team = CombatTeamId.Player;
            AttachVisual(player, VisualArchetype.Player);
            WeaponSettingsHierarchyBuilder.Attach(player.transform);
            var projectileTemplate = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            projectileTemplate.name = "Hub Projectile Template";
            projectileTemplate.transform.SetParent(hub.transform, false);
            projectileTemplate.transform.localScale = Vector3.one * .28f;
            projectileTemplate.GetComponent<Renderer>().sharedMaterial = materials["Cyan"];
            projectileTemplate.GetComponent<SphereCollider>().isTrigger = true;
            projectileTemplate.AddComponent<CombatProjectile>();
            projectileTemplate.SetActive(false);
            var rangedAttack = player.AddComponent<RangedAttackController>();
            var muzzle = PlayerWeaponLoadout.FindMuzzle(player, PlayerWeaponType.AutomaticRifle);
            rangedAttack.Configure(projectileTemplate, muzzle, 28f, .22f, 30f, 2.2f, 0f);
            PlayerWeaponLoadout.ConfigureFirearm(rangedAttack, PlayerWeaponType.AutomaticRifle);
            var meleeAttack = player.AddComponent<MeleeAttackController>();
            PlayerWeaponLoadout.ConfigureMelee(meleeAttack);
            player.AddComponent<MeleeSlashVfx>().ConfigureSound(
                AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudioRoot + "/MeleeSlash.wav"));
            player.AddComponent<HubPlayerController>();
            player.AddComponent<PlayerTraitProfile>();
            player.GetComponentInChildren<ProceduralPoseAnimator>().BindMotionSource(player.transform);
            player.AddComponent<GunfireFeedback>().Configure(rangedAttack, muzzle,
                AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudioRoot + "/AutomaticRifleShot.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudioRoot + "/RevolverShot.wav"), materials["Amber"]);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(QuarterViewCamera));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 9f;
            camera.backgroundColor = new Color(.025f, .04f, .055f);
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 120f;
            var follow = cameraObject.GetComponent<QuarterViewCamera>();
            follow.Target = player.transform;
            follow.Offset = new Vector3(0f, 16f, -16f);
            follow.FocusOffset = new Vector3(0f, 0f, 3f);
            follow.SnapToTarget();

            var keyLight = new GameObject("Hub Directional Light", typeof(Light));
            var directional = keyLight.GetComponent<Light>();
            directional.type = LightType.Directional;
            directional.color = new Color(.72f, .82f, .9f);
            directional.intensity = .62f;
            keyLight.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.11f, .14f, .18f);

            BuildHubUi(stations);

            EditorSceneManager.SaveScene(scene, DepartureHubScenePath);
        }

        private static void BuildDeploymentGate(Transform stations, IReadOnlyDictionary<string, Material> materials)
        {
            var gate = Child(stations, "Deployment Gate");
            UpdatePortalPreview(gate, materials);
            WorldLabel("미션 출격 게이트", gate, new Vector3(0f, 10.55f, 8.13f),
                42, AmberColor, TextAnchor.MiddleCenter);

            var prompt = WorldLabel("Deployment Prompt", gate,
                new Vector3(HubDepartureFlow.ReadyButtonPosition.x, 2.7f, 7.1f),
                34, CyanColor, TextAnchor.MiddleCenter);
            prompt.text = "E  출격 준비";
            prompt.gameObject.SetActive(false);

            var triggerObject = new GameObject("Deployment Gate Trigger", typeof(BoxCollider), typeof(HubDeploymentGate));
            triggerObject.transform.SetParent(gate, false);
            triggerObject.transform.position = HubDepartureFlow.PortalTriggerCenter;
            var trigger = triggerObject.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = HubDepartureFlow.PortalTriggerSize;
            triggerObject.GetComponent<HubDeploymentGate>().Configure(prompt.gameObject);
        }

        private static void UpdatePortalPreview(Transform gate, IReadOnlyDictionary<string, Material> materials)
        {
            var frame = gate.Find("Teleporter Frame Preview") ?? Child(gate, "Teleporter Frame Preview");
            for (var i = frame.childCount - 1; i >= 0; i--)
            {
                var child = frame.GetChild(i);
                if (child.name == "Portal Support" || child.name == "Portal Idle Light")
                    Object.DestroyImmediate(child.gameObject);
            }
            PreviewCube("Portal Bay Facade", frame, new Vector3(0f, 4.65f, 10.35f),
                new Vector3(10.2f, 9.3f, .3f), materials["Structure"]);
            PreviewCube("Portal Recess", frame, new Vector3(0f, 4.15f, 8.65f),
                new Vector3(6.75f, 7.7f, .08f), materials["Dark"]);
            foreach (var side in new[] { -1f, 1f })
            {
                var sideName = side < 0f ? "Left" : "Right";
                PreviewCube("Portal Support " + sideName, frame,
                    new Vector3(side * 3.85f, 4.5f, 8.32f),
                    new Vector3(1.05f, 9f, .7f), materials["Structure"]);
                PreviewCube("Portal Idle Light " + sideName, frame,
                    new Vector3(side * 3.85f, 4.45f, 7.92f),
                    new Vector3(.24f, 8.1f, .07f), materials["Amber"]);
            }
            PreviewCube("Portal Header", frame, new Vector3(0f, 8.8f, 8.32f),
                new Vector3(9.35f, 1.05f, .75f), materials["Structure"]);
            PreviewCube("Ready Console", frame,
                new Vector3(HubDepartureFlow.ReadyButtonPosition.x, .9f, 7.72f),
                new Vector3(.88f, 1.8f, .9f), materials["Panel"]);
            PreviewCube("Ready Button", frame, HubDepartureFlow.ReadyButtonPosition,
                new Vector3(.62f, .2f, .09f), materials["Amber"]);
            frame.gameObject.SetActive(true);
        }

        private static void PreviewCube(string name, Transform parent, Vector3 position,
            Vector3 scale, Material material)
        {
            var part = parent.Find(name);
            if (part == null) part = VisualCube(name, parent, position, scale, material).transform;
            part.position = position;
            part.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void BuildMissionTerminal(Transform stations, IReadOnlyDictionary<string, Material> materials)
        {
            var terminal = Child(stations, "Mission Terminal");
            BuildMissionTerminalVisual(terminal, materials);
            WorldLabel("작전 단말기", terminal, new Vector3(-11.42f, 3.62f, 1.2f), 34, CyanColor, TextAnchor.MiddleCenter, Quaternion.Euler(0f, -90f, 0f));
            BuildTerminalInteraction(terminal);
        }

        private static void BuildMissionTerminalVisual(Transform terminal,
            IReadOnlyDictionary<string, Material> m)
        {
            var old = terminal.Find("Mission Console Visual");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var legacy in new[] { "Terminal Stand", "Terminal Screen", "Terminal Base",
                "Briefing Table", "Briefing Table Leg" })
            {
                var part = terminal.Find(legacy);
                if (part != null) part.gameObject.SetActive(false);
            }
            var visual = Child(terminal, "Mission Console Visual");
            var displayLight = new GameObject("Mission Console Light", typeof(Light));
            displayLight.transform.SetParent(visual, false);
            displayLight.transform.position = new Vector3(-9.2f, 3.8f, 1.2f);
            displayLight.transform.LookAt(new Vector3(-11.8f, 2.1f, 1.2f));
            var beam = displayLight.GetComponent<Light>();
            beam.type = LightType.Spot;
            beam.spotAngle = 88f;
            beam.range = 8f;
            beam.intensity = 2.8f;
            beam.color = new Color(.7f, .91f, 1f);
            VisualCube("Machine Foot", visual, new Vector3(-12.25f, .16f, 1.2f),
                new Vector3(2.1f, .28f, 3.2f), m["Dark"]);
            VisualCube("Machine Core", visual, new Vector3(-12.78f, 1.5f, 1.2f),
                new Vector3(.95f, 2.8f, 2.75f), m["Panel"]);
            VisualCube("Display Housing", visual, new Vector3(-12.07f, 2.43f, 1.2f),
                new Vector3(.38f, 1.72f, 2.85f), m["Structure"]);
            VisualCube("Recessed Display", visual, new Vector3(-11.86f, 2.45f, 1.2f),
                new Vector3(.055f, 1.39f, 2.52f), m["Dark"]);
            foreach (var side in new[] { -1f, 1f })
            {
                VisualCube("Frame Rail", visual, new Vector3(-11.82f, 2.46f, 1.2f + side * 1.3f),
                    new Vector3(.12f, 1.68f, .12f), m["Cyan"]);
                VisualCube("Status Module", visual, new Vector3(-11.81f, 2.55f, 1.2f + side * .84f),
                    new Vector3(.06f, .64f, .32f), m["Cyan"]);
            }
            VisualCube("Signal Header", visual, new Vector3(-11.81f, 3.19f, 1.2f),
                new Vector3(.12f, .11f, 2.45f), m["Cyan"]);
            VisualCube("Route Plot", visual, new Vector3(-11.79f, 2.44f, 1.2f),
                new Vector3(.06f, .08f, 1.25f), m["Amber"]);
            for (var i = 0; i < 4; i++)
                VisualCube("Route Tick", visual, new Vector3(-11.76f, 2.04f + i * .25f, .94f + i * .17f),
                    new Vector3(.065f, .06f, .24f), i == 3 ? m["Amber"] : m["Cyan"]);
            VisualCube("Input Desk", visual, new Vector3(-11.47f, 1.16f, 1.2f),
                new Vector3(1.42f, .23f, 2.7f), m["Structure"]);
            VisualCube("Input Surface", visual, new Vector3(-11.46f, 1.29f, 1.2f),
                new Vector3(1.28f, .035f, 2.52f), m["Dark"]);
            VisualCube("Topographic Glass", visual, new Vector3(-11.43f, 1.32f, 1.35f),
                new Vector3(1.12f, .025f, 1.98f), m["Panel"]);
            for (var i = 0; i < 3; i++)
            {
                VisualCube("Map Route X", visual, new Vector3(-11.72f + i * .25f, 1.346f, .95f + i * .23f),
                    new Vector3(.32f, .022f, .055f), m["Cyan"]);
                VisualCube("Map Route Z", visual, new Vector3(-11.55f + i * .25f, 1.346f, 1.07f + i * .23f),
                    new Vector3(.055f, .022f, .24f), m["Cyan"]);
            }
            VisualCube("Destination Marker", visual, new Vector3(-11.06f, 1.36f, 1.63f),
                new Vector3(.16f, .03f, .16f), m["Amber"]);
            for (var i = 0; i < 4; i++)
                VisualCube("Physical Key", visual, new Vector3(-11.6f + i * .26f, 1.32f, .27f),
                    new Vector3(.13f, .035f, .13f), i == 3 ? m["Amber"] : m["Cyan"]);
            VisualCube("Emergency Lever", visual, new Vector3(-11.04f, 1.47f, 2.12f),
                new Vector3(.12f, .38f, .12f), m["Amber"]);
        }

        private static HubAreaStation BuildTerminalInteraction(Transform terminal)
        {
            var prompt = WorldLabel("Terminal Interaction Prompt", terminal,
                new Vector3(-10.7f, 1.55f, -1.4f), 32, CyanColor, TextAnchor.MiddleCenter);
            prompt.text = "E  미션 선택";
            var triggerObject = new GameObject("Mission Terminal Trigger", typeof(BoxCollider), typeof(HubAreaStation));
            triggerObject.transform.SetParent(terminal, false);
            triggerObject.transform.position = new Vector3(-10.7f, 1.5f, 1.2f);
            var trigger = triggerObject.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(7f, 3f, 6f);
            var station = triggerObject.GetComponent<HubAreaStation>();
            station.Configure(HubAreaType.MissionTerminal, prompt);
            return station;
        }

        private static HubAreaStation BuildCrewInteraction(Transform door)
        {
            var prompt = WorldLabel("Crew Trait Prompt", door,
                new Vector3(9f, 1.55f, -8.6f), 32, CyanColor, TextAnchor.MiddleCenter);
            prompt.text = "E  화물 출격 장비";
            prompt.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var triggerObject = new GameObject("Crew Trait Trigger", typeof(BoxCollider), typeof(HubAreaStation));
            triggerObject.transform.SetParent(door, false);
            triggerObject.transform.position = new Vector3(9f, 1.5f, -6.8f);
            var trigger = triggerObject.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(7f, 3f, 5.5f);
            var station = triggerObject.GetComponent<HubAreaStation>();
            station.Configure(HubAreaType.CargoPreparation, prompt);
            return station;
        }

        private static void BuildEquipmentBay(Transform stations, IReadOnlyDictionary<string, Material> materials)
        {
            var bay = Child(stations, "Equipment Bay");
            BuildEquipmentShopVisual(bay, materials);
            WorldLabel("장비 보관소", bay, new Vector3(14.36f, 4.25f, .8f), 36, AmberColor, TextAnchor.MiddleCenter, Quaternion.Euler(0f, 90f, 0f));
            var selection = WorldLabel("Selected Weapon", bay, new Vector3(13.72f, 3.7f, .8f), 31,
                CyanColor, TextAnchor.MiddleCenter, Quaternion.Euler(0f, 90f, 0f));
            var prompt = WorldLabel("Weapon Selection Prompt", bay, new Vector3(12.4f, 2.55f, .8f), 34,
                AmberColor, TextAnchor.MiddleCenter, Quaternion.Euler(0f, 90f, 0f));
            prompt.text = "E  무기와 특성";
            var triggerObject = new GameObject("Weapon Station Trigger", typeof(BoxCollider), typeof(HubWeaponStation));
            triggerObject.transform.SetParent(bay, false);
            triggerObject.transform.position = new Vector3(11.5f, 1.5f, .8f);
            var trigger = triggerObject.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(6.5f, 3f, 7f);
            triggerObject.GetComponent<HubWeaponStation>().Configure(prompt, selection);
        }

        private static void BuildEquipmentShopVisual(Transform bay,
            IReadOnlyDictionary<string, Material> m)
        {
            var old = bay.Find("Weapon Shop Visual");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var legacy in new[] { "Equipment Backboard", "Equipment Rack", "Equipment Counter" })
                foreach (Transform child in bay)
                    if (child.name == legacy) child.gameObject.SetActive(false);
            var shop = Child(bay, "Weapon Shop Visual");
            var displayLight = new GameObject("Equipment Display Light", typeof(Light));
            displayLight.transform.SetParent(shop, false);
            displayLight.transform.position = new Vector3(10.8f, 3.8f, .8f);
            var spot = displayLight.GetComponent<Light>();
            spot.type = LightType.Spot;
            spot.transform.LookAt(new Vector3(14f, 1.8f, .8f));
            spot.spotAngle = 95f;
            spot.range = 11f;
            spot.intensity = 3.4f;
            spot.color = new Color(1f, .84f, .63f);
            VisualCube("Pegboard", shop, new Vector3(14.73f, 2.2f, .8f),
                new Vector3(.24f, 3.65f, 6.4f), m["Dark"]);
            VisualCube("Counter Base", shop, new Vector3(11.96f, .55f, .8f),
                new Vector3(.7f, 1.1f, 5.2f), m["Structure"]);
            VisualCube("Counter Top", shop, new Vector3(11.96f, 1.15f, .8f),
                new Vector3(1.06f, .14f, 5.4f), m["Panel"]);
            VisualCube("Counter Edge", shop, new Vector3(11.38f, 1.16f, .8f),
                new Vector3(.09f, .16f, 5.4f), m["Amber"]);
            for (var i = 0; i < 3; i++)
            {
                var z = -1.25f + i * 2.05f;
                VisualCube("Weapon Rack Plate", shop, new Vector3(14.54f, 2.04f, z),
                    new Vector3(.18f, 1.6f, 1.78f), m["Panel"]);
                VisualCube("Rack Lamp", shop, new Vector3(14.27f, 3.08f, z),
                    new Vector3(.14f, .09f, 1.4f), m["Cyan"]);
            }
            VisualCube("Rifle Stock", shop, new Vector3(14.28f, 2.24f, -1.86f),
                new Vector3(.32f, .36f, .22f), m["Dark"]);
            VisualCube("Rifle Receiver", shop, new Vector3(14.25f, 2.24f, -1.39f),
                new Vector3(.38f, .31f, .75f), m["Amber"]);
            VisualCube("Rifle Barrel", shop, new Vector3(14.25f, 2.28f, -.82f),
                new Vector3(.22f, .14f, .73f), m["Structure"]);
            VisualCube("Rifle Magazine", shop, new Vector3(14.24f, 1.93f, -1.28f),
                new Vector3(.2f, .37f, .23f), m["Dark"]);
            VisualCube("Rifle Sight", shop, new Vector3(14.23f, 2.46f, -1.12f),
                new Vector3(.22f, .09f, .34f), m["Cyan"]);
            VisualCube("Revolver Frame", shop, new Vector3(14.25f, 2.31f, .58f),
                new Vector3(.34f, .27f, .55f), m["Structure"]);
            Part("Revolver Cylinder", shop, PrimitiveType.Cylinder,
                new Vector3(14.23f, 2.31f, .88f), new Vector3(.37f, .13f, .37f),
                m["Amber"], new Vector3(0f, 0f, 90f));
            VisualCube("Revolver Barrel", shop, new Vector3(14.24f, 2.32f, 1.24f),
                new Vector3(.21f, .16f, .54f), m["Structure"]);
            VisualCube("Revolver Grip", shop, new Vector3(14.24f, 1.98f, .46f),
                new Vector3(.23f, .49f, .23f), m["Dark"]);
            VisualCube("Sword Blade", shop, new Vector3(14.25f, 2.38f, 2.85f),
                new Vector3(.18f, .95f, .21f), m["Cyan"]);
            VisualCube("Sword Guard", shop, new Vector3(14.25f, 1.86f, 2.85f),
                new Vector3(.21f, .12f, .67f), m["Amber"]);
            VisualCube("Sword Grip", shop, new Vector3(14.25f, 1.57f, 2.85f),
                new Vector3(.17f, .48f, .16f), m["Structure"]);
            VisualCube("Scanned Parts Tray", shop, new Vector3(11.88f, 1.25f, -1.25f),
                new Vector3(.55f, .07f, .65f), m["Dark"]);
            VisualCube("Credit Scanner", shop, new Vector3(11.91f, 1.29f, 2.55f),
                new Vector3(.42f, .14f, .5f), m["Cyan"]);
            VisualCube("Counter Revolver Barrel", shop, new Vector3(11.91f, 1.28f, -.98f),
                new Vector3(.19f, .09f, .63f), m["Structure"]);
            VisualCube("Counter Revolver Cylinder", shop, new Vector3(11.91f, 1.32f, -1.37f),
                new Vector3(.35f, .16f, .3f), m["Amber"]);
            VisualCube("Counter Revolver Grip", shop, new Vector3(12.08f, 1.28f, -1.55f),
                new Vector3(.34f, .09f, .15f), m["Dark"]);
            VisualCube("Counter Rifle Barrel", shop, new Vector3(11.92f, 1.29f, 1.27f),
                new Vector3(.13f, .1f, 1.15f), m["Structure"]);
            VisualCube("Counter Rifle Body", shop, new Vector3(11.92f, 1.34f, .47f),
                new Vector3(.36f, .17f, .62f), m["Amber"]);
            VisualCube("Counter Rifle Stock", shop, new Vector3(12.06f, 1.28f, -.05f),
                new Vector3(.3f, .09f, .48f), m["Dark"]);
            for (var i = 0; i < 3; i++)
                VisualCube("Ammo Cell", shop, new Vector3(11.66f, 1.31f, 1.76f + i * .16f),
                    new Vector3(.12f, .1f, .08f), m["Cyan"]);
        }

        private static void BuildCrewDoor(Transform stations, IReadOnlyDictionary<string, Material> materials)
        {
            var door = Child(stations, "Crew Access Door");
            VisualCube("Crew Door", door, new Vector3(9f, 2f, -10.15f), new Vector3(4f, 4f, .35f), materials["Panel"]);
            VisualCube("Crew Door Light", door, new Vector3(9f, 4.45f, -9.9f), new Vector3(2f, .18f, .12f), materials["Cyan"]);
            var heading = WorldLabel("승무원 구역", door, new Vector3(9f, 3.2f, -9.92f),
                28, CyanColor, TextAnchor.MiddleCenter);
            heading.text = "전투 준비실";
            BuildCrewInteraction(door);
            BuildCargoServiceVisual(door, materials);
        }

        private static void BuildCargoServiceVisual(Transform door,
            IReadOnlyDictionary<string, Material> materials)
        {
            var previous = door.Find("Cargo Service Visual");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            var root = Child(door, "Cargo Service Visual");
            VisualCube("Service Rail Left", root, new Vector3(6.7f, 1.1f, -9.5f),
                new Vector3(.18f, 2.2f, 2f), materials["Structure"]);
            VisualCube("Service Rail Right", root, new Vector3(11.3f, 1.1f, -9.5f),
                new Vector3(.18f, 2.2f, 2f), materials["Structure"]);
            VisualCube("Service Floor", root, new Vector3(9f, .13f, -8.95f),
                new Vector3(5f, .26f, 2.8f), materials["Dark"]);
            VisualCube("Service Back Light", root, new Vector3(9f, 3.6f, -9.9f),
                new Vector3(4.7f, .12f, .13f), materials["Cyan"]);
            WorldLabel("Cargo Service Header", root, new Vector3(9f, 3.95f, -9.82f),
                34, CyanColor, TextAnchor.MiddleCenter)
                .text = "전투 준비실";
            var sample = Child(root, "Cargo Service Sample");
            sample.position = new Vector3(9f, .3f, -8.9f);
            sample.rotation = Quaternion.Euler(0f, 180f, 0f);
            sample.localScale = Vector3.one * .7f;
            LowPolyAssetFactory.InstantiateVisual(sample.gameObject, VisualArchetype.Payload);
            VisualCube("Turret Service Mount", root, new Vector3(9f, 2.35f, -8.9f),
                new Vector3(.65f, .14f, .65f), materials["Amber"]);
            var lightObject = new GameObject("Cargo Service Light", typeof(Light));
            lightObject.transform.SetParent(root, false);
            lightObject.transform.position = new Vector3(9f, 4f, -6.8f);
            lightObject.transform.LookAt(new Vector3(9f, 1.4f, -9f));
            var lamp = lightObject.GetComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.spotAngle = 85f;
            lamp.range = 10f;
            lamp.intensity = 2.7f;
            lamp.color = new Color(.68f, .91f, 1f);
        }

        private static void BuildCustomizationBay(Transform stations, IReadOnlyDictionary<string, Material> materials)
        {
            var bay = Child(stations, "Appearance Workshop");
            VisualCube("Display Backboard", bay, new Vector3(-10f, 4.42f, -10.25f),
                new Vector3(7.6f, .4f, .3f), materials["Panel"]);
            VisualCube("Display Light", bay, new Vector3(-10f, 4.35f, -10f),
                new Vector3(6f, .15f, .15f), materials["Cyan"]);
            BuildAppearanceCameraBackdrop(bay, materials);
            WorldLabel("외형 정비실", bay, new Vector3(-10f, 4.02f, -10.62f),
                40, CyanColor, TextAnchor.MiddleCenter);
            VisualCube("Cargo Display Plinth", bay, new Vector3(-10.2f, .25f, -8.9f),
                new Vector3(3.7f, .35f, 2.8f), materials["Dark"]);
            var preview = new GameObject("Cargo Cosmetic Preview");
            preview.transform.SetParent(bay, false);
            preview.transform.position = new Vector3(-10.2f, .3f, -8.9f);
            preview.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
            preview.transform.localScale = Vector3.one * .78f;
            LowPolyAssetFactory.InstantiateVisual(preview, VisualArchetype.Payload);
            BuildAppearanceWorkshopSet(bay, materials);

            var prompt = WorldLabel("Cosmetic Interaction Prompt", bay,
                new Vector3(-7.7f, 2.1f, -8.3f), 32, CyanColor, TextAnchor.MiddleCenter);
            prompt.text = "E  외형 정비실";
            prompt.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var triggerObject = new GameObject("Cosmetic Station Trigger", typeof(BoxCollider), typeof(HubCosmeticStation));
            triggerObject.transform.SetParent(bay, false);
            triggerObject.transform.position = new Vector3(-10f, 1.5f, -7.4f);
            var trigger = triggerObject.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(7f, 3f, 5.3f);
            triggerObject.GetComponent<HubCosmeticStation>().Configure(prompt, preview);
        }

        private static void BuildAppearanceCameraBackdrop(Transform bay,
            IReadOnlyDictionary<string, Material> materials)
        {
            var old = bay.Find("Appearance Camera Backdrop");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var backdrop = Child(bay, "Appearance Camera Backdrop");
            VisualCube("Workshop Wall", backdrop, new Vector3(-10f, 3.7f, -10.12f),
                new Vector3(7.5f, 7.4f, .16f), materials["Panel"]);
            VisualCube("Workshop Wall Light", backdrop, new Vector3(-10f, 4.5f, -9.99f),
                new Vector3(6.3f, .12f, .14f), materials["Cyan"]);
            WorldLabel("Workshop Camera Sign", backdrop, new Vector3(-10f, 3.95f, -9.98f),
                32, CyanColor, TextAnchor.MiddleCenter, Quaternion.Euler(0f, 180f, 0f))
                .text = "외형 정비실";
            var lightObject = new GameObject("Workshop Camera Light", typeof(Light));
            lightObject.transform.SetParent(backdrop, false);
            lightObject.transform.position = new Vector3(-10f, 4.1f, -5.6f);
            lightObject.transform.LookAt(new Vector3(-10f, 1.5f, -8f));
            var lamp = lightObject.GetComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.spotAngle = 105f;
            lamp.range = 10f;
            lamp.intensity = 2.5f;
            lamp.color = new Color(.76f, .91f, 1f);
            backdrop.gameObject.SetActive(false);
        }

        private static void BuildAppearanceWorkshopSet(Transform bay,
            IReadOnlyDictionary<string, Material> materials)
        {
            if (bay == null) return;
            var old = bay.Find("Appearance Workshop Set");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Child(bay, "Appearance Workshop Set");
            var pink = materials["WorkerAppearance"];
            var cream = materials["WorkerCream"];
            VisualCube("Showroom Wall Inset", root, new Vector3(-10f, 4.43f, -9.94f),
                new Vector3(7.2f, .35f, .12f), materials["Dark"]);
            VisualCube("Showroom Header", root, new Vector3(-10f, 4.67f, -9.75f),
                new Vector3(7.4f, .31f, .32f), materials["Structure"]);
            VisualCube("Showroom Pink Stripe", root, new Vector3(-10f, 4.49f, -9.57f),
                new Vector3(6.75f, .08f, .08f), pink);
            foreach (var x in new[] { -13.38f, -6.62f })
            {
                VisualCube("Showroom Side Post", root, new Vector3(x, 2.3f, -9.52f),
                    new Vector3(.32f, 4.2f, .42f), materials["Structure"]);
                VisualCube("Showroom Side Glow", root, new Vector3(x, 2.3f, -9.27f),
                    new Vector3(.07f, 3.78f, .06f), pink);
            }
            VisualCube("Swatch Board", root, new Vector3(-10.8f, 3.13f, -9.78f),
                new Vector3(3.5f, 1.15f, .13f), materials["Panel"]);
            var swatches = new[] { pink, materials["Cyan"], materials["Amber"], cream };
            for (var i = 0; i < swatches.Length; i++)
            {
                VisualCube("Material Sample " + i, root,
                    new Vector3(-12.07f + i * .85f, 3.18f, -9.67f),
                    new Vector3(.61f, .79f, .06f), swatches[i]);
                VisualCube("Sample Footer " + i, root,
                    new Vector3(-12.07f + i * .85f, 2.72f, -9.6f),
                    new Vector3(.64f, .05f, .05f), materials["Cyan"]);
            }
            VisualCube("Cargo Turntable Base", root, new Vector3(-10.75f, .23f, -8.73f),
                new Vector3(3.2f, .34f, 2.9f), materials["Structure"]);
            VisualCube("Cargo Turntable Rim", root, new Vector3(-10.75f, .43f, -8.73f),
                new Vector3(3.07f, .07f, 2.77f), pink);
            VisualCube("Cargo Turntable Top", root, new Vector3(-10.75f, .49f, -8.73f),
                new Vector3(2.78f, .08f, 2.48f), materials["Dark"]);
            foreach (var x in new[] { -12.12f, -9.38f })
                VisualCube("Display Edge Light", root, new Vector3(x, .55f, -8.73f),
                    new Vector3(.06f, .04f, 2.55f), materials["Cyan"]);
            VisualCube("Stylist Counter Body", root, new Vector3(-7.78f, .78f, -7.69f),
                new Vector3(2.12f, 1.36f, .8f), materials["Panel"]);
            VisualCube("Stylist Counter Top", root, new Vector3(-7.78f, 1.49f, -7.69f),
                new Vector3(2.34f, .1f, 1.02f), materials["Structure"]);
            VisualCube("Stylist Counter Accent", root, new Vector3(-7.78f, .88f, -7.26f),
                new Vector3(1.65f, .1f, .06f), pink);
            for (var i = 0; i < 3; i++)
                VisualCube("Counter Color Chip " + i, root,
                    new Vector3(-8.3f + i * .52f, 1.57f, -7.51f),
                    new Vector3(.32f, .025f, .36f), swatches[i]);
            var preview = bay.Find("Cargo Cosmetic Preview");
            if (preview != null)
            {
                preview.position = new Vector3(-10.75f, .53f, -8.73f);
                preview.rotation = Quaternion.Euler(0f, 180f, 0f);
                preview.localScale = Vector3.one * .77f;
            }
            var stylist = bay.parent.parent.Find("Station Landmarks/Appearance Attendant");
            if (stylist != null)
            {
                stylist.position = new Vector3(-7.78f, 0f, -9.1f);
                stylist.rotation = Quaternion.identity;
                stylist.localScale = Vector3.one * 1.04f;
            }
            WorkLight("Showroom Cargo Light", root, new Vector3(-10.75f, 4.2f, -7.5f),
                new Color(1f, .72f, .87f));
        }

        private static void RemoveOldDecorationGroups(Transform bay)
        {
            foreach (var groupName in new[] { "Standard Decoration", "Neon Decoration", "Garden Decoration" })
            {
                var group = bay.Find(groupName);
                if (group != null) Object.DestroyImmediate(group.gameObject);
            }
        }

        private static void BuildCargoAndDetails(Transform layout, IReadOnlyDictionary<string, Material> materials)
        {
            var cargo = Child(layout, "Cargo Staging");
            VisualCube("Cargo Pallet", cargo, CargoStagingCenter + new Vector3(0f, .18f, 0f),
                new Vector3(3.5f, .35f, 2.4f), materials["Dark"]);
            VisualCube("Cargo Crate A", cargo, CargoStagingCenter + new Vector3(-.7f, .85f, -.2f),
                new Vector3(1.4f, 1.35f, 1.4f), materials["Amber"]);
            VisualCube("Cargo Crate B", cargo, CargoStagingCenter + new Vector3(.9f, .65f, .1f),
                new Vector3(1.2f, .95f, 1.2f), materials["Panel"]);
            PlaceCargoStaging(cargo);

            for (var i = 0; i < 3; i++)
            {
                VisualCube("West Pipe " + i, layout, new Vector3(-15.2f, 4.8f - i * .55f, -5.5f), new Vector3(.35f, .35f, 7.5f), materials[i == 1 ? "Cyan" : "Dark"]);
                VisualCube("East Barrier " + i, layout, new Vector3(14.9f, .45f, -7f + i * 1.4f),
                    new Vector3(.25f, .9f, 1.15f), materials[i == 1 ? "Hazard" : "Structure"]);
            }

            WorkLight("West Work Light", layout, new Vector3(-13.5f, 4.8f, -4.5f), AmberColor);
            WorkLight("East Work Light", layout, new Vector3(12.8f, 4.8f, -4.5f), CyanColor);
        }

        private static void PlaceCargoStaging(Transform cargo)
        {
            var pallet = cargo.Find("Cargo Pallet");
            var crateA = cargo.Find("Cargo Crate A");
            var crateB = cargo.Find("Cargo Crate B");
            if (pallet == null || crateA == null || crateB == null)
                throw new InvalidOperationException("Hub cargo staging is incomplete.");
            pallet.position = CargoStagingCenter + new Vector3(0f, .18f, 0f);
            crateA.position = CargoStagingCenter + new Vector3(-.7f, .85f, -.2f);
            crateB.position = CargoStagingCenter + new Vector3(.9f, .65f, .1f);

            var collision = cargo.Find("Cargo Staging Collision");
            if (collision == null)
            {
                CollisionCube("Cargo Staging Collision", cargo,
                    CargoStagingCenter + new Vector3(0f, .9f, 0f), new Vector3(3.5f, 1.8f, 2.4f));
            }
            else
            {
                collision.position = CargoStagingCenter + new Vector3(0f, .9f, 0f);
                collision.localScale = new Vector3(3.5f, 1.8f, 2.4f);
                collision.GetComponent<BoxCollider>().isTrigger = false;
            }
        }

        private static void BuildBaseThemes(Transform hub, IReadOnlyDictionary<string, Material> materials)
        {
            var old = hub.Find("Base Themes");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Child(hub, "Base Themes");
            var corporate = Child(root, "Corporate Theme");
            var neon = Child(root, "Neon Theme");
            var garden = Child(root, "Garden Theme");

            foreach (var side in new[] { -1f, 1f })
            {
                VisualCube("Corporate Side Wall Skin", corporate,
                    new Vector3(side * 15.48f, 3.2f, -.3f),
                    new Vector3(.1f, 5.7f, 20f), materials["ThemeCorporatePanel"]);
                VisualCube("Neon Side Wall Skin", neon,
                    new Vector3(side * 15.48f, 3.2f, -.3f),
                    new Vector3(.1f, 5.7f, 20f), materials["ThemeNeonPanel"]);
                VisualCube("Garden Side Living Wall", garden,
                    new Vector3(side * 15.48f, 3.2f, -.3f),
                    new Vector3(.1f, 5.7f, 20f), materials["ThemeGardenMoss"]);
            }
            foreach (var x in new[] { -10f, 10f })
            {
                VisualCube("Corporate North Wall Skin", corporate,
                    new Vector3(x, 3.2f, 10.36f),
                    new Vector3(9f, 5.7f, .1f), materials["ThemeCorporatePanel"]);
                VisualCube("Neon North Wall Skin", neon,
                    new Vector3(x, 3.2f, 10.36f),
                    new Vector3(9f, 5.7f, .1f), materials["ThemeNeonPanel"]);
                VisualCube("Garden North Living Wall", garden,
                    new Vector3(x, 3.2f, 10.36f),
                    new Vector3(9f, 5.7f, .1f), materials["ThemeGardenMoss"]);
            }

            foreach (var x in new[] { -3.5f, 3.5f })
                VisualCube("Corporate Aisle Border", corporate,
                    new Vector3(x, .047f, -.5f), new Vector3(.13f, .025f, 18f),
                    materials["ThemeCorporate"]);
            foreach (var z in new[] { -8f, -2f, 4f, 8f })
                VisualCube("Corporate Floor Bar", corporate,
                    new Vector3(0f, .049f, z), new Vector3(7.1f, .025f, .12f),
                    materials["ThemeCorporate"]);
            foreach (var x in new[] { -10f, 10f })
                VisualCube("Corporate North Wall Band", corporate,
                    new Vector3(x, 5.35f, 10.24f), new Vector3(9f, .25f, .12f),
                    materials["ThemeCorporate"]);
            foreach (var side in new[] { -1f, 1f })
            foreach (var z in new[] { -8f, -3f, 2f, 7f })
                VisualCube("Corporate Wall Rib", corporate,
                    new Vector3(side * 15.35f, 3.1f, z), new Vector3(.12f, 5.4f, .18f),
                    materials["ThemeCorporate"]);

            for (var x = -12f; x <= 12f; x += 4f)
                VisualCube("Neon Floor Lane", neon, new Vector3(x, .05f, -.5f),
                    new Vector3(.07f, .025f, 18f),
                    materials[x % 8f == 0f ? "ThemeNeonPink" : "ThemeNeonBlue"]);
            for (var z = -8f; z <= 8f; z += 4f)
                VisualCube("Neon Floor Crossbar", neon, new Vector3(0f, .051f, z),
                    new Vector3(28f, .025f, .07f),
                    materials[z % 8f == 0f ? "ThemeNeonPink" : "ThemeNeonBlue"]);
            foreach (var x in new[] { -10f, 10f })
                VisualCube("Neon North Wall Ribbon", neon,
                    new Vector3(x, 5.4f, 10.22f), new Vector3(9f, .15f, .15f),
                    materials["ThemeNeonPink"]);
            foreach (var side in new[] { -1f, 1f })
            foreach (var z in new[] { -8f, -4f, 0f, 4f, 8f })
                VisualCube("Neon Wall Beacon", neon,
                    new Vector3(side * 15.35f, 3.2f, z), new Vector3(.14f, 5f, .16f),
                    materials[side < 0f ? "ThemeNeonBlue" : "ThemeNeonPink"]);

            var mossPatches = new[]
            {
                new Vector3(-13f, .043f, -8.4f), new Vector3(-10.7f, .043f, -9.1f),
                new Vector3(-14f, .043f, -2.6f), new Vector3(-12.8f, .043f, 4.5f),
                new Vector3(-7f, .043f, 8f), new Vector3(6.5f, .043f, 8.2f),
                new Vector3(13.1f, .043f, 5.1f), new Vector3(14f, .043f, -2.8f),
                new Vector3(12.5f, .043f, -8.7f), new Vector3(7.8f, .043f, -9.2f)
            };
            for (var i = 0; i < mossPatches.Length; i++)
            {
                var point = mossPatches[i];
                FloorDisc("Garden Moss Cluster A", garden, point,
                    1.25f + (i % 3) * .3f, materials["ThemeGardenMoss"]);
                FloorDisc("Garden Moss Cluster B", garden,
                    point + new Vector3(.36f, .002f, .22f),
                    .92f + (i % 2) * .25f, materials["ThemeGardenMoss"]);
            }
            foreach (var side in new[] { -1f, 1f })
            foreach (var z in new[] { -8f, -3f, 2f, 7f })
            {
                var x = side * 13.9f;
                VisualCube("Garden Planter", garden, new Vector3(x, .31f, z),
                    new Vector3(1.15f, .55f, 1.2f), materials["ThemeGardenStem"]);
                for (var offset = -1; offset <= 1; offset++)
                {
                    VisualCube("Garden Stalk", garden,
                        new Vector3(x + offset * .26f, 1.05f, z),
                        new Vector3(.09f, 1.25f, .09f), materials["ThemeGardenStem"]);
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    leaf.name = "Garden Canopy";
                    leaf.transform.SetParent(garden, false);
                    leaf.transform.position = new Vector3(x + offset * .26f, 1.72f, z);
                    leaf.transform.localScale = new Vector3(.5f, .28f, .47f);
                    leaf.GetComponent<Renderer>().sharedMaterial = materials["ThemeGardenLeaf"];
                    Object.DestroyImmediate(leaf.GetComponent<Collider>());
                }
                VisualCube("Garden Wall Vine", garden,
                    new Vector3(side * 15.35f, 3f, z), new Vector3(.13f, 4.8f, .16f),
                    materials["ThemeGardenLeaf"]);
            }
            foreach (var x in new[] { -12f, -8f, 8f, 12f })
                VisualCube("Garden North Wall Vine", garden,
                    new Vector3(x, 3.4f, 10.2f), new Vector3(.18f, 5.5f, .14f),
                    materials["ThemeGardenLeaf"]);

            corporate.gameObject.SetActive(true);
            neon.gameObject.SetActive(false);
            garden.gameObject.SetActive(false);
        }

        private static void OpenRearStationSightlines(Transform stations,
            IReadOnlyDictionary<string, Material> materials)
        {
            var crew = stations.Find("Crew Access Door");
            var appearance = stations.Find("Appearance Workshop");
            if (crew == null || appearance == null)
                throw new InvalidOperationException("Saved hub is missing a rear station.");
            var crewDoor = crew.Find("Crew Door");
            if (crewDoor != null) crewDoor.gameObject.SetActive(false);
            var crewHeading = crew.Find("승무원 구역");
            if (crewHeading != null) crewHeading.gameObject.SetActive(false);
            var backboard = appearance.Find("Display Backboard");
            if (backboard != null) backboard.gameObject.SetActive(false);
            var appearanceHeading = appearance.Find("외형 정비실");
            if (appearanceHeading != null) appearanceHeading.gameObject.SetActive(false);
            foreach (var frameName in new[]
            {
                "Crew Open Frame Left", "Crew Open Frame Right", "Crew Open Frame Header",
                "Display Open Frame Left", "Display Open Frame Right", "Display Open Frame Header"
            })
            {
                var frame = crew.Find(frameName) ?? appearance.Find(frameName);
                if (frame != null) Object.DestroyImmediate(frame.gameObject);
            }
            var layout = stations.parent.Find("Layout");
            if (layout != null)
            {
                if (materials.TryGetValue("HubCrewZone", out var crewMaterial))
                    layout.Find("Crew Zone Floor").GetComponent<Renderer>().sharedMaterial = crewMaterial;
                if (materials.TryGetValue("HubAppearanceZone", out var appearanceMaterial))
                    layout.Find("Appearance Zone Floor").GetComponent<Renderer>().sharedMaterial = appearanceMaterial;
            }
            var preview = appearance.Find("Cargo Cosmetic Preview");
            if (preview != null)
            {
                preview.position = new Vector3(-10.75f, .53f, -8.73f);
                preview.rotation = Quaternion.Euler(0f, 180f, 0f);
                preview.localScale = Vector3.one * .77f;
                foreach (var child in preview.GetComponentsInChildren<Transform>(true))
                    if (child.name == "HoverShadow") child.gameObject.SetActive(false);
            }
            var plinth = appearance.Find("Cargo Display Plinth");
            if (plinth != null) plinth.gameObject.SetActive(false);

            if (crew.Find("Crew Work Light") == null)
                WorkLight("Crew Work Light", crew, new Vector3(9f, 4.3f, -7.2f),
                    new Color(.52f, 1f, .78f));
            if (appearance.Find("Appearance Work Light") == null)
                WorkLight("Appearance Work Light", appearance,
                    new Vector3(-10f, 4.3f, -7.2f), new Color(1f, .65f, .78f));
        }

        private static void OpenHubHudSightlines(Transform canvas)
        {
            if (canvas == null) return;
            var guide = canvas.Find("Hub Station Guide");
            if (guide != null) guide.gameObject.SetActive(false);
            var titlePanel = canvas.Find("Hub Title Panel")?.GetComponent<RectTransform>();
            if (titlePanel != null)
            {
                PlaceRect(titlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f, -24f), new Vector2(750f, 90f));
                var title = titlePanel.Find("Hub Title")?.GetComponent<Text>();
                if (title != null) title.gameObject.SetActive(false);
                var subtitle = titlePanel.Find("Hub Subtitle")?.GetComponent<Text>();
                if (subtitle != null)
                {
                    subtitle.text = "출발 기지  ·  미션 선택 → 전원 준비 → 텔레포트 출격";
                    subtitle.fontSize = 30;
                    PlaceRect(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(24f, -18f), new Vector2(700f, 52f));
                }
            }
            var traitStatus = canvas.Find("Trait Status Panel")?.GetComponent<RectTransform>();
            if (traitStatus != null)
                PlaceRect(traitStatus, new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-24f, 24f), new Vector2(430f, 76f));
        }

        private static void BuildStationLandmarks(Transform hub, IReadOnlyDictionary<string, Material> materials)
        {
            var old = hub.Find("Station Landmarks");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var landmarks = Child(hub, "Station Landmarks");

            var vendor = Child(landmarks, "Equipment Attendant");
            vendor.position = new Vector3(13.3f, 0f, 2.55f);
            vendor.rotation = Quaternion.Euler(0f, -125f, 0f);
            vendor.localScale = Vector3.one * 1.14f;
            BuildEquipmentAttendant(vendor, materials);
            var scannerPivot = Child(vendor, "Vendor Scanner Pivot");
            scannerPivot.localPosition = new Vector3(.39f, 1.47f, .02f);
            foreach (var name in new[] { "Vendor Scanner Arm", "Vendor Scanner", "Vendor Scanner Lens" })
                vendor.Find(name).SetParent(scannerPivot, true);
            vendor.gameObject.AddComponent<HubAttendantIdle>().Configure(0f, .9f, scannerPivot);

            var stylist = Child(landmarks, "Appearance Attendant");
            stylist.position = new Vector3(-7.78f, 0f, -9.1f);
            stylist.rotation = Quaternion.identity;
            stylist.localScale = Vector3.one * 1.04f;
            BuildAppearanceAttendant(stylist, materials);
            var brushPivot = Child(stylist, "Stylist Brush Pivot");
            brushPivot.localPosition = new Vector3(-.34f, 1.51f, .04f);
            foreach (var name in new[] { "Stylist Brush Arm", "Stylist Brush", "Stylist Brush Tip" })
                stylist.Find(name).SetParent(brushPivot, true);
            stylist.gameObject.AddComponent<HubAttendantIdle>().Configure(2.3f, 1.12f, brushPivot);
            foreach (var renderer in landmarks.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        [MenuItem("Almost Delivered/Frontend/Refresh hub presentation")]
        public static void RefreshSavedHubAttendantsFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hub = GameObject.Find("Departure Hub");
                if (hub == null) throw new InvalidOperationException("Saved hub is missing.");
                var materials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Player", "Amber", "Cyan", "Hazard", "Panel",
                    "Dark", "Structure" })
                    materials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                AddAttendantMaterials(materials);
                RestoreHubZoneFloors(hub.transform.Find("Layout"));
                BuildMissionTerminalVisual(hub.transform.Find("Stations/Mission Terminal"), materials);
                var missionHeading = hub.transform.Find("Stations/Mission Terminal/작전 단말기");
                if (missionHeading != null) missionHeading.rotation = Quaternion.Euler(0f, -90f, 0f);
                BuildEquipmentShopVisual(hub.transform.Find("Stations/Equipment Bay"), materials);
                BuildStationLandmarks(hub.transform, materials);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("HUB_PRESENTATION_REFRESHED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        [MenuItem("Almost Delivered/Frontend/Refresh hub station roles")]
        public static void RefreshSavedHubStationRolesFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(DepartureHubScenePath, OpenSceneMode.Single);
                var hub = GameObject.Find("Departure Hub");
                var canvas = GameObject.Find("Hub Canvas")?.transform;
                var weapons = Object.FindObjectOfType<HubWeaponStation>();
                var cargoArea = hub?.transform.Find("Stations/Crew Access Door/Crew Trait Trigger")
                    ?.GetComponent<HubAreaStation>();
                var terminalArea = hub?.transform.Find("Stations/Mission Terminal/Mission Terminal Trigger")
                    ?.GetComponent<HubAreaStation>();
                if (hub == null || canvas == null || weapons == null || cargoArea == null ||
                    terminalArea == null) throw new InvalidOperationException("Saved hub stations are incomplete.");
                var crew = hub.transform.Find("Stations/Crew Access Door");
                var heading = crew.Find("승무원 구역")?.GetComponent<TextMesh>();
                if (heading != null)
                {
                    heading.text = "전투 준비실";
                    heading.transform.rotation = Quaternion.identity;
                }
                var cargoPrompt = crew.Find("Crew Trait Prompt")?.GetComponent<TextMesh>();
                if (cargoPrompt == null) throw new InvalidOperationException("Cargo station prompt is missing.");
                cargoPrompt.text = "E  화물 출격 장비";
                cargoPrompt.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                cargoArea.Configure(HubAreaType.CargoPreparation, cargoPrompt);
                var weaponPrompt = hub.transform.Find("Stations/Equipment Bay/Weapon Selection Prompt")
                    ?.GetComponent<TextMesh>();
                if (weaponPrompt != null) weaponPrompt.text = "E  무기와 특성";
                var equipmentBay = hub.transform.Find("Stations/Equipment Bay");
                foreach (var label in equipmentBay.GetComponentsInChildren<TextMesh>(true))
                    if (label.name == "장비 보관소" || label.name == "Selected Weapon" ||
                        label.name == "Weapon Selection Prompt")
                    {
                        label.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (label.name == "Selected Weapon")
                            label.transform.position = new Vector3(13.72f, 3.7f, .8f);
                    }
                var materials = new Dictionary<string, Material>();
                foreach (var name in new[] { "Structure", "Dark", "Cyan", "Amber", "Panel",
                    "WorkerAppearance", "WorkerCream" })
                    materials[name] = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + name + ".mat");
                BuildCargoServiceVisual(crew, materials);
                var appearance = hub.transform.Find("Stations/Appearance Workshop");
                var backboard = appearance?.Find("Display Backboard");
                if (backboard != null)
                {
                    backboard.position = new Vector3(-10f, 4.42f, -10.25f);
                    backboard.localScale = new Vector3(7.6f, .4f, .3f);
                }
                var appearanceHeading = appearance?.Find("외형 정비실");
                if (appearanceHeading != null)
                {
                    appearanceHeading.position = new Vector3(-10f, 4.02f, -10.62f);
                    appearanceHeading.rotation = Quaternion.identity;
                    appearanceHeading.gameObject.SetActive(true);
                }
                BuildAppearanceCameraBackdrop(appearance, materials);
                BuildAppearanceWorkshopSet(appearance, materials);
                var appearancePrompt = appearance?.Find("Cosmetic Interaction Prompt");
                if (appearancePrompt != null)
                    appearancePrompt.rotation = Quaternion.Euler(0f, 180f, 0f);
                BuildMissionTerminalVisual(hub.transform.Find("Stations/Mission Terminal"), materials);
                var missionStation = hub.transform.Find("Stations/Mission Terminal");
                foreach (var label in missionStation.GetComponentsInChildren<TextMesh>(true))
                    if (label.text == "작전 단말기" || label.name == "작전 단말기")
                    {
                        label.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                        label.transform.position = new Vector3(-11.42f, 3.62f, 1.2f);
                    }
                DestroyCanvasChild(canvas, "Cargo Preparation Overlay");
                BuildCargoPreparationMenu(canvas, weapons, cargoArea);
                foreach (var button in canvas.GetComponentsInChildren<Button>(true))
                    if (button.name == "Close Weapon Menu" || button.name == "Close Traits" ||
                        button.name == "Close Mission Terminal")
                    {
                        var label = button.GetComponentInChildren<Text>(true);
                        if (label != null) label.text = "← 뒤로가기";
                    }
                canvas.GetComponent<HubTraitMenu>()?.BindStation(null);
                var guide = canvas.Find("Hub Station Guide/Station Guide")?.GetComponent<Text>();
                if (guide != null) guide.text = HubGuideText;
                var hud = canvas.GetComponent<HubGuideHud>();
                var hint = canvas.Find("Interaction Hint Panel/Interaction Hint")?.GetComponent<Text>();
                var current = canvas.Find("Current Weapon Panel/Current Weapon")?.GetComponent<Text>();
                var gate = hub.GetComponentInChildren<HubDeploymentGate>();
                if (hud != null) hud.Configure(weapons, gate, hint, current, cargoArea, terminalArea);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("HUB_STATION_ROLES_REFRESHED");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static void FloorBar(string name, Transform parent, Vector3 position, Vector3 scale,
            float angle, Material material)
        {
            var bar = VisualCube(name, parent, position, scale, material);
            bar.transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        private static void FloorDisc(string name, Transform parent, Vector3 position,
            float diameter, Material material)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            disc.transform.SetParent(parent, false);
            disc.transform.position = position;
            disc.transform.localScale = new Vector3(diameter, .012f, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(disc.GetComponent<Collider>());
        }

        private static void StationAttendant(Transform parent, string name, Vector3 position,
            string sign, Material accent, IReadOnlyDictionary<string, Material> materials,
            Action<Transform, IReadOnlyDictionary<string, Material>> buildModel)
        {
            var attendant = Child(parent, name);
            attendant.position = position;
            attendant.rotation = Quaternion.Euler(0f, 180f, 0f);
            attendant.localScale = Vector3.one * 1.2f;
            buildModel(attendant, materials);
            VisualCube("Station Sign Back", parent, position + new Vector3(0f, 4.05f, .77f),
                new Vector3(3.5f, 1.05f, .12f), materials["Panel"]);
            VisualCube("Station Sign Accent", parent, position + new Vector3(0f, 4.61f, .7f),
                new Vector3(3.5f, .12f, .13f), accent);
            var label = WorldLabel(name + " Sign", parent,
                position + new Vector3(0f, 4.06f, .68f), 28,
                Color.white, TextAnchor.MiddleCenter);
            label.text = sign;
        }

        private static void BuildEquipmentAttendant(Transform root,
            IReadOnlyDictionary<string, Material> m)
        {
            Part("Vendor Coat", root, PrimitiveType.Capsule, new Vector3(0f, 1.08f, 0f),
                new Vector3(.76f, .86f, .63f), m["WorkerEquipment"]);
            Part("Vendor Apron", root, PrimitiveType.Cube, new Vector3(0f, .95f, .36f),
                new Vector3(.52f, .85f, .12f), m["Panel"]);
            Part("Vendor Collar", root, PrimitiveType.Cylinder, new Vector3(0f, 1.7f, .02f),
                new Vector3(.44f, .15f, .44f), m["Dark"]);
            Part("Vendor Head", root, PrimitiveType.Sphere, new Vector3(-.07f, 1.98f, .05f),
                new Vector3(.57f, .53f, .51f), m["WorkerCream"]);
            Part("Vendor Cap Crown", root, PrimitiveType.Cylinder, new Vector3(-.07f, 2.25f, -.04f),
                new Vector3(.53f, .09f, .5f), m["Panel"]);
            Part("Vendor Cap Brim", root, PrimitiveType.Cube, new Vector3(-.07f, 2.21f, .3f),
                new Vector3(.69f, .07f, .3f), m["Amber"]);
            Part("Vendor Left Leg", root, PrimitiveType.Capsule,
                new Vector3(-.23f, .39f, -.12f), new Vector3(.27f, .42f, .29f), m["Dark"]);
            Part("Vendor Right Leg", root, PrimitiveType.Capsule,
                new Vector3(.26f, .41f, .12f), new Vector3(.28f, .43f, .3f), m["Dark"]);
            Part("Vendor Counter Shoulder", root, PrimitiveType.Sphere,
                new Vector3(-.38f, 1.45f, .12f), new Vector3(.35f, .34f, .35f), m["WorkerEquipment"]);
            Part("Vendor Counter Arm", root, PrimitiveType.Capsule,
                new Vector3(-.45f, 1.18f, .48f), new Vector3(.3f, .46f, .3f),
                m["WorkerEquipment"], new Vector3(38f, 0f, -19f));
            Part("Vendor Scanner Shoulder", root, PrimitiveType.Sphere,
                new Vector3(.39f, 1.47f, .02f), new Vector3(.34f, .35f, .34f), m["WorkerEquipment"]);
            Part("Vendor Scanner Arm", root, PrimitiveType.Capsule,
                new Vector3(.52f, 1.36f, .31f), new Vector3(.28f, .48f, .27f),
                m["WorkerEquipment"], new Vector3(22f, 0f, 28f));
            Part("Vendor Scanner", root, PrimitiveType.Cube,
                new Vector3(.57f, 1.18f, .62f), new Vector3(.24f, .22f, .42f), m["Panel"]);
            Part("Vendor Scanner Lens", root, PrimitiveType.Cube,
                new Vector3(.57f, 1.19f, .85f), new Vector3(.17f, .1f, .06f), m["Cyan"]);
            Part("Vendor Eye Left", root, PrimitiveType.Sphere,
                new Vector3(-.22f, 2.04f, .31f), new Vector3(.065f, .07f, .04f), m["WorkerFace"]);
            Part("Vendor Eye Right", root, PrimitiveType.Sphere,
                new Vector3(.08f, 2.06f, .31f), new Vector3(.065f, .07f, .04f), m["WorkerFace"]);
            Part("Vendor Mouth", root, PrimitiveType.Cube,
                new Vector3(-.02f, 1.82f, .31f), new Vector3(.2f, .035f, .025f), m["WorkerFace"]);
        }

        private static void BuildMissionAttendant(Transform root,
            IReadOnlyDictionary<string, Material> m)
        {
            Part("Navigator Coat", root, PrimitiveType.Capsule, new Vector3(0f, 1.18f, 0f),
                new Vector3(.46f, .93f, .41f), m["WorkerMission"]);
            Part("Navigator Head", root, PrimitiveType.Sphere, new Vector3(0f, 2.17f, .04f),
                new Vector3(.55f, .51f, .5f), m["WorkerCream"]);
            foreach (var side in new[] { -1f, 1f })
            {
                Part("Navigator Boot", root, PrimitiveType.Capsule,
                    new Vector3(side * .2f, .3f, 0f), new Vector3(.21f, .34f, .22f), m["Dark"]);
                Part("Navigator Shoulder", root, PrimitiveType.Sphere,
                    new Vector3(side * .3f, 1.56f, .04f),
                    new Vector3(.3f, .35f, .3f), m["WorkerMission"]);
                Part("Navigator Sleeve", root, PrimitiveType.Capsule,
                    new Vector3(side * .42f, 1.27f, .1f), new Vector3(.22f, .5f, .22f),
                    m["WorkerMission"], new Vector3(0f, 0f, side * 11f));
                Part("Navigator Earset", root, PrimitiveType.Sphere,
                    new Vector3(side * .29f, 2.17f, .02f), new Vector3(.15f, .19f, .16f), m["Cyan"]);
            }
            Part("Navigator Antenna", root, PrimitiveType.Cylinder,
                new Vector3(0f, 2.58f, -.06f), new Vector3(.055f, .23f, .055f), m["Panel"]);
            Part("Navigator Beacon", root, PrimitiveType.Sphere,
                new Vector3(0f, 2.83f, -.06f), new Vector3(.2f, .2f, .2f), m["Cyan"]);
            Part("Navigator Tablet", root, PrimitiveType.Cube,
                new Vector3(0f, 1.35f, .29f), new Vector3(1.05f, .69f, .11f), m["Panel"]);
            Part("Navigator Screen", root, PrimitiveType.Cube,
                new Vector3(0f, 1.35f, .36f), new Vector3(.87f, .49f, .03f), m["Cyan"]);
            Face(root, 2.2f, .24f, .18f, m["WorkerFace"]);
        }

        private static void BuildCrewAttendant(Transform root,
            IReadOnlyDictionary<string, Material> m)
        {
            Part("Quartermaster Body", root, PrimitiveType.Sphere, new Vector3(0f, 1.04f, 0f),
                new Vector3(.93f, .91f, .7f), m["WorkerCrew"]);
            Part("Quartermaster Head", root, PrimitiveType.Sphere, new Vector3(0f, 1.64f, .03f),
                new Vector3(.57f, .55f, .54f), m["WorkerCream"]);
            foreach (var side in new[] { -1f, 1f })
            {
                Part("Quartermaster Foot", root, PrimitiveType.Capsule,
                    new Vector3(side * .3f, .35f, 0f), new Vector3(.28f, .34f, .27f), m["Dark"]);
                Part("Quartermaster Sleeve", root, PrimitiveType.Sphere,
                    new Vector3(side * .43f, 1.2f, .04f),
                    new Vector3(.38f, .45f, .32f), m["WorkerCrew"]);
                Part("Quartermaster Mitten", root, PrimitiveType.Sphere,
                    new Vector3(side * .63f, 1.1f, .13f), new Vector3(.31f, .34f, .3f), m["WorkerCream"]);
            }
            Part("Quartermaster Cap", root, PrimitiveType.Cylinder,
                new Vector3(0f, 1.96f, -.02f), new Vector3(.62f, .1f, .58f), m["WorkerCrew"]);
            Part("Quartermaster Badge Vertical", root, PrimitiveType.Cube,
                new Vector3(0f, 1.14f, .36f), new Vector3(.17f, .53f, .05f), m["WorkerCream"]);
            Part("Quartermaster Badge Horizontal", root, PrimitiveType.Cube,
                new Vector3(0f, 1.14f, .39f), new Vector3(.51f, .16f, .05f), m["WorkerCream"]);
            Part("Quartermaster Clipboard", root, PrimitiveType.Cube,
                new Vector3(-.75f, .94f, .28f), new Vector3(.52f, .64f, .08f), m["Panel"]);
            Face(root, 1.67f, .24f, .2f, m["WorkerFace"]);
        }

        private static void BuildAppearanceAttendant(Transform root,
            IReadOnlyDictionary<string, Material> m)
        {
            Part("Stylist Apron", root, PrimitiveType.Capsule, new Vector3(0f, 1.08f, 0f),
                new Vector3(.62f, .82f, .52f), m["WorkerAppearance"]);
            Part("Stylist Head", root, PrimitiveType.Sphere, new Vector3(-.08f, 1.96f, .04f),
                new Vector3(.59f, .56f, .55f), m["WorkerCream"]);
            Part("Stylist Left Shoe", root, PrimitiveType.Capsule,
                new Vector3(-.24f, .33f, -.1f), new Vector3(.26f, .35f, .26f), m["Dark"]);
            Part("Stylist Right Shoe", root, PrimitiveType.Capsule,
                new Vector3(.25f, .35f, .14f), new Vector3(.26f, .37f, .26f), m["Dark"]);
            Part("Stylist Palette Shoulder", root, PrimitiveType.Sphere,
                new Vector3(.35f, 1.48f, .03f), new Vector3(.32f, .34f, .3f), m["WorkerAppearance"]);
            Part("Stylist Palette Arm", root, PrimitiveType.Capsule,
                new Vector3(.47f, 1.2f, .25f), new Vector3(.26f, .48f, .26f),
                m["WorkerAppearance"], new Vector3(27f, 0f, 16f));
            Part("Stylist Brush Shoulder", root, PrimitiveType.Sphere,
                new Vector3(-.34f, 1.51f, .04f), new Vector3(.32f, .34f, .31f), m["WorkerAppearance"]);
            Part("Stylist Brush Arm", root, PrimitiveType.Capsule,
                new Vector3(-.48f, 1.54f, .21f), new Vector3(.25f, .48f, .25f),
                m["WorkerAppearance"], new Vector3(-25f, 0f, -33f));
            Part("Stylist Brush", root, PrimitiveType.Cylinder,
                new Vector3(-.65f, 1.91f, .36f), new Vector3(.045f, .35f, .045f), m["Panel"]);
            Part("Stylist Brush Tip", root, PrimitiveType.Sphere,
                new Vector3(-.65f, 2.22f, .36f), new Vector3(.11f, .13f, .1f), m["Cyan"]);
            Part("Stylist Hair Sweep", root, PrimitiveType.Sphere,
                new Vector3(-.26f, 2.32f, 0f), new Vector3(.42f, .25f, .39f), m["WorkerAppearance"]);
            Part("Stylist Hair Curl", root, PrimitiveType.Sphere,
                new Vector3(-.35f, 2.16f, .04f), new Vector3(.24f, .37f, .28f), m["WorkerAppearance"]);
            Part("Stylist Scarf", root, PrimitiveType.Cylinder,
                new Vector3(0f, 1.62f, 0f), new Vector3(.54f, .12f, .48f), m["Cyan"]);
            Part("Stylist Palette", root, PrimitiveType.Cylinder,
                new Vector3(.59f, 1.03f, .27f), new Vector3(.36f, .06f, .4f),
                m["Panel"], new Vector3(90f, 0f, 0f));
            Part("Stylist Paint A", root, PrimitiveType.Sphere,
                new Vector3(.48f, 1.13f, .35f), new Vector3(.11f, .11f, .05f), m["Amber"]);
            Part("Stylist Paint B", root, PrimitiveType.Sphere,
                new Vector3(.72f, 1.07f, .35f), new Vector3(.11f, .11f, .05f), m["Cyan"]);
            Part("Stylist Eye Left", root, PrimitiveType.Sphere,
                new Vector3(-.25f, 1.99f, .32f), new Vector3(.06f, .08f, .04f), m["WorkerFace"]);
            Part("Stylist Eye Right", root, PrimitiveType.Sphere,
                new Vector3(.1f, 2.01f, .32f), new Vector3(.06f, .08f, .04f), m["WorkerFace"]);
            Part("Stylist Smile", root, PrimitiveType.Cube,
                new Vector3(-.03f, 1.8f, .34f), new Vector3(.17f, .035f, .025f), m["WorkerFace"]);
        }

        private static void Face(Transform root, float y, float z, float spacing, Material material)
        {
            foreach (var side in new[] { -1f, 1f })
                Part("Face Eye", root, PrimitiveType.Sphere,
                    new Vector3(side * spacing, y, z), new Vector3(.07f, .085f, .04f), material);
            Part("Face Smile", root, PrimitiveType.Sphere,
                new Vector3(0f, y - .2f, z - .02f), new Vector3(.16f, .035f, .025f), material);
        }

        private static GameObject Part(string name, Transform parent, PrimitiveType primitive,
            Vector3 position, Vector3 scale, Material material, Vector3 rotation = default)
        {
            var part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(rotation);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        private static void BuildHubUi(Transform stations)
        {
            var station = stations.GetComponentInChildren<HubWeaponStation>();
            var gate = stations.GetComponentInChildren<HubDeploymentGate>();
            var traitArea = stations.Find("Crew Access Door/Crew Trait Trigger").GetComponent<HubAreaStation>();
            var terminalArea = stations.Find("Mission Terminal/Mission Terminal Trigger").GetComponent<HubAreaStation>();
            var canvasObject = new GameObject("Hub Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(HubGuideHud), typeof(HubTraitMenu));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var titlePanel = UiImage("Hub Title Panel", canvasObject.transform, new Color(.02f, .045f, .065f, .92f));
            PlaceRect(titlePanel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -24f), new Vector2(590f, 150f));
            var title = UiText("Hub Title", titlePanel.transform, "출발 기지", 46, Color.white, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            PlaceRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -16f), new Vector2(540f, 65f));
            var subtitle = UiText("Hub Subtitle", titlePanel.transform,
                "미션 선택 → 전원 준비 → 텔레포트 출격", 29,
                new Color(.7f, .85f, .9f), TextAnchor.MiddleLeft);
            PlaceRect(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -83f), new Vector2(540f, 50f));

            var weaponPanel = UiImage("Current Weapon Panel", canvasObject.transform,
                new Color(.02f, .045f, .065f, .92f));
            PlaceRect(weaponPanel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(430f, 105f));
            var currentWeapon = UiText("Current Weapon", weaponPanel.transform, "현재 무기  ·  자동소총", 32,
                CyanColor, TextAnchor.MiddleCenter);
            Stretch(currentWeapon.rectTransform);

            var mapPanel = UiImage("Hub Station Guide", canvasObject.transform,
                new Color(.02f, .045f, .065f, .92f));
            PlaceRect(mapPanel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 225f), new Vector2(630f, 245f));
            var stationGuide = UiText("Station Guide", mapPanel.transform,
                HubGuideText,
                27, Color.white, TextAnchor.MiddleLeft);
            PlaceRect(stationGuide.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(22f, 18f), new Vector2(590f, 205f));

            var hintPanel = UiImage("Interaction Hint Panel", canvasObject.transform,
                new Color(.02f, .07f, .09f, .96f));
            PlaceRect(hintPanel.rectTransform, new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(0f, 24f), new Vector2(780f, 86f));
            var hint = UiText("Interaction Hint", hintPanel.transform, string.Empty, 28,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(hint.rectTransform);
            var playerAttack = Object.FindObjectOfType<HubPlayerController>().GetComponent<RangedAttackController>();
            AmmoHudBuilder.Build(canvasObject.transform, playerAttack, LoadFrontendFont());

            var overlay = UiImage("Weapon Selection Overlay", canvasObject.transform,
                new Color(.005f, .015f, .025f, .82f));
            Stretch(overlay.rectTransform);
            var menu = UiImage("Weapon Selection Menu", overlay.transform,
                new Color(.035f, .075f, .1f, 1f));
            PlaceRect(menu.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(1100f, 660f));
            var menuTitle = UiText("Weapon Menu Title", menu.transform, "무기 선택", 54,
                Color.white, TextAnchor.MiddleCenter);
            menuTitle.fontStyle = FontStyle.Bold;
            PlaceRect(menuTitle.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -24f), new Vector2(1000f, 72f));
            var menuDescription = UiText("Weapon Menu Description", menu.transform,
                "카드를 클릭하면 무기가 바뀝니다. 출격 전에 자유롭게 다시 고를 수 있습니다.", 27,
                new Color(.72f, .83f, .88f), TextAnchor.MiddleCenter);
            PlaceRect(menuDescription.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -105f), new Vector2(1000f, 54f));

            var rangedCard = UiImage("Automatic Rifle Card", menu.transform, new Color(.08f, .42f, .48f));
            PlaceRect(rangedCard.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-350f, -10f), new Vector2(320f, 270f));
            var rangedButton = rangedCard.gameObject.AddComponent<Button>();
            rangedButton.targetGraphic = rangedCard;
            var rangedText = UiText("Ranged Card Label", rangedCard.transform,
                "자동소총\n\n20발 · 빠른 연사\n낮은 피해", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(rangedText.rectTransform);
            UnityEventTools.AddPersistentListener(rangedButton.onClick, station.SelectAutomaticRifle);

            var revolverCard = UiImage("Revolver Card", menu.transform, new Color(.2f, .15f, .09f));
            PlaceRect(revolverCard.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0f, -10f), new Vector2(320f, 270f));
            var revolverButton = revolverCard.gameObject.AddComponent<Button>();
            revolverButton.targetGraphic = revolverCard;
            var revolverText = UiText("Revolver Card Label", revolverCard.transform,
                "리볼버\n\n6발 · 강한 한 발\n느린 장전", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(revolverText.rectTransform);
            UnityEventTools.AddPersistentListener(revolverButton.onClick, station.SelectRevolver);

            var meleeCard = UiImage("Melee Weapon Card", menu.transform, new Color(.19f, .14f, .09f));
            PlaceRect(meleeCard.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(350f, -10f), new Vector2(320f, 270f));
            var meleeButton = meleeCard.gameObject.AddComponent<Button>();
            meleeButton.targetGraphic = meleeCard;
            var meleeText = UiText("Melee Card Label", meleeCard.transform,
                "근접 무기\n\n넓은 범위를\n빠르게 베기", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(meleeText.rectTransform);
            UnityEventTools.AddPersistentListener(meleeButton.onClick, station.SelectMelee);

            var menuSelection = UiText("Menu Current Weapon", menu.transform, string.Empty, 31,
                CyanColor, TextAnchor.MiddleCenter);
            PlaceRect(menuSelection.rectTransform, new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(0f, 113f), new Vector2(880f, 50f));
            var closeButton = UiButton("Close Weapon Menu", menu.transform, "← 뒤로가기", CyanColor, true);
            PlaceRect(closeButton.GetComponent<RectTransform>(), new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(0f, 25f), new Vector2(280f, 65f));
            UnityEventTools.AddPersistentListener(closeButton.onClick, station.CloseMenu);

            station.ConfigureMenu(overlay.gameObject, menuSelection, rangedCard, revolverCard, meleeCard);
            BuildCargoPreparationMenu(canvasObject.transform, station, traitArea);
            BuildTraitMenu(canvasObject.transform, station, traitArea);
            BuildMissionInfoPanel(canvasObject.transform, terminalArea);
            canvasObject.GetComponent<HubGuideHud>().Configure(station, gate, hint, currentWeapon,
                traitArea, terminalArea);
            OpenHubHudSightlines(canvasObject.transform);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static void BuildCargoPreparationMenu(Transform canvas, HubWeaponStation weaponStation,
            HubAreaStation cargoArea)
        {
            var overlay = UiImage("Cargo Preparation Overlay", canvas,
                new Color(.005f, .015f, .025f, .13f));
            Stretch(overlay.rectTransform);
            var panel = UiImage("Cargo Preparation Menu", overlay.transform,
                new Color(.025f, .055f, .075f, 1f));
            var rect = panel.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, .5f);
            rect.anchoredPosition = new Vector2(22f, 0f);
            rect.sizeDelta = new Vector2(850f, -44f);
            var title = UiText("Cargo Preparation Title", panel.transform, "전투 준비실", 40,
                Color.white, TextAnchor.MiddleCenter);
            PlaceRect(title.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0f, 445f), new Vector2(470f, 60f));
            var close = UiButton("Close Cargo Preparation", panel.transform, "← 뒤로가기", CyanColor, true);
            PlaceRect(close.GetComponent<RectTransform>(), new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(285f, 445f), new Vector2(205f, 58f));
            UnityEventTools.AddPersistentListener(close.onClick, cargoArea.Close);
            var description = UiText("Cargo Preparation Description", panel.transform,
                "이번 임무의 화물 포탑 · 방어막 · 연료를 준비합니다.", 25,
                new Color(.72f, .84f, .87f), TextAnchor.MiddleCenter);
            PlaceRect(description.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0f, 351f), new Vector2(780f, 60f));
            var detail = UiText("Cargo Preparation Detail", panel.transform,
                "장착할 수량을 선택한 뒤 아래에서 일괄 구매하세요.\n오른쪽 3D 화물을 드래그하면 돌려볼 수 있습니다.",
                23, Color.white, TextAnchor.MiddleCenter);
            PlaceRect(detail.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0f, 255f), new Vector2(780f, 90f));
            weaponStation.ConfigureCargoMenu(overlay.gameObject);
            cargoArea.BindCargoStation(weaponStation);
        }

        private static void BuildTraitMenu(Transform canvas, HubWeaponStation weaponStation,
            HubAreaStation traitArea)
        {
            var localPlayer = Object.FindObjectOfType<HubPlayerController>();
            var traitMenu = canvas.GetComponent<HubTraitMenu>();
            var statusPanel = UiImage("Trait Status Panel", canvas, new Color(.02f, .045f, .065f, .92f));
            PlaceRect(statusPanel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(430f, 76f));
            var entryLabel = UiText("Trait Status", statusPanel.transform, string.Empty, 28,
                CyanColor, TextAnchor.MiddleCenter);
            Stretch(entryLabel.rectTransform);

            var overlay = UiImage("Trait Selection Overlay", canvas, new Color(.005f, .015f, .025f, .86f));
            Stretch(overlay.rectTransform);
            var menu = UiImage("Trait Selection Menu", overlay.transform, new Color(.035f, .075f, .1f, 1f));
            PlaceRect(menu.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(1200f, 820f));
            var title = UiText("Trait Menu Title", menu.transform, "캐릭터 특성", 52,
                Color.white, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            PlaceRect(title.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -18f), new Vector2(1050f, 65f));
            var summary = UiText("Trait Progress Summary", menu.transform, string.Empty, 25,
                CyanColor, TextAnchor.MiddleCenter);
            PlaceRect(summary.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -86f), new Vector2(1050f, 75f));

            var labels = new Text[PlayerTraitCatalog.All.Count];
            var buttons = new Button[PlayerTraitCatalog.All.Count];
            var cards = new Image[PlayerTraitCatalog.All.Count];
            var links = new Image[3];
            var categoryNames = new[] { "전투", "생존", "호위" };
            for (var branch = 0; branch < 3; branch++)
            {
                var x = (branch - 1) * 370f;
                var heading = UiText("Trait Branch " + categoryNames[branch], menu.transform,
                    categoryNames[branch], 30, CyanColor, TextAnchor.MiddleCenter);
                heading.fontStyle = FontStyle.Bold;
                PlaceRect(heading.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2(x, 262f), new Vector2(300f, 42f));
                links[branch] = UiImage("Trait Link " + categoryNames[branch], menu.transform,
                    new Color(.3f, .34f, .38f, 1f));
                PlaceRect(links[branch].rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2(x, -25f), new Vector2(8f, 42f));
                var arrow = UiText("Trait Direction " + categoryNames[branch], menu.transform,
                    "▲", 30, CyanColor, TextAnchor.MiddleCenter);
                PlaceRect(arrow.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2(x, -3f), new Vector2(50f, 40f));
            }
            for (var i = 0; i < PlayerTraitCatalog.All.Count; i++)
            {
                var card = UiImage("Trait Card " + PlayerTraitCatalog.All[i].Id, menu.transform,
                    new Color(.07f, .15f, .19f, 1f));
                cards[i] = card;
                var definition = PlayerTraitCatalog.All[i];
                var column = (int)definition.Category;
                var survival = definition.Category == PlayerTraitCategory.Survival;
                var y = survival ? definition.Id == "survival.armor" ? -183f :
                    definition.Id == "survival.syringe_pocket" ? -10f : 163f :
                    definition.RequiredTraitId == null ? -160f : 105f;
                PlaceRect(card.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2((column - 1) * 370f, y),
                    new Vector2(340f, survival ? 150f : 230f));
                labels[i] = UiText("Trait Description", card.transform, string.Empty,
                    survival ? 21 : 26,
                    Color.white, TextAnchor.MiddleCenter);
                PlaceRect(labels[i].rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2(0f, survival ? 24f : 36f),
                    new Vector2(312f, survival ? 95f : 145f));
                buttons[i] = UiButton("Invest Trait", card.transform, "+1 포인트", CyanColor, true);
                PlaceRect(buttons[i].GetComponent<RectTransform>(), new Vector2(.5f, 0f),
                    new Vector2(.5f, 0f), new Vector2(0f, survival ? 8f : 14f),
                    new Vector2(290f, survival ? 40f : 55f));
                switch (i)
                {
                    case 0: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest0); break;
                    case 1: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest1); break;
                    case 2: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest2); break;
                    case 3: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest3); break;
                    case 4: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest4); break;
                    case 5: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest5); break;
                    case 6: UnityEventTools.AddPersistentListener(buttons[i].onClick, traitMenu.Invest6); break;
                }
            }

            var reset = UiButton("Reset Traits", menu.transform, "특성 재분배", AmberColor, true);
            PlaceRect(reset.GetComponent<RectTransform>(), new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(-170f, 24f), new Vector2(310f, 62f));
            UnityEventTools.AddPersistentListener(reset.onClick, traitMenu.ResetTraits);
            var close = UiButton("Close Traits", menu.transform, "← 뒤로가기", CyanColor, true);
            PlaceRect(close.GetComponent<RectTransform>(), new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(170f, 24f), new Vector2(310f, 62f));
            UnityEventTools.AddPersistentListener(close.onClick, traitMenu.Close);
            traitMenu.Configure(localPlayer, weaponStation, overlay.gameObject, entryLabel,
                summary, labels, buttons, cards, links);
            traitMenu.BindStation(null);
        }

        private static void BuildMissionInfoPanel(Transform canvas, HubAreaStation terminalArea)
        {
            var overlay = UiImage("Mission Terminal Overlay", canvas,
                new Color(.005f, .015f, .025f, .84f));
            Stretch(overlay.rectTransform);
            var panel = UiImage("Mission Terminal Panel", overlay.transform,
                new Color(.035f, .075f, .1f, 1f));
            PlaceRect(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(900f, 540f));
            var title = UiText("Mission Terminal Title", panel.transform, "미션 선택", 48,
                Color.white, TextAnchor.MiddleCenter);
            PlaceRect(title.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -32f), new Vector2(780f, 72f));
            var body = UiText("Mission Terminal Briefing", panel.transform,
                "실종된 화물을 회수하고 기동하세요.\n중계 지점에서 보급품을 확보하며 최종 회수 지점까지 호위합니다.",
                29, new Color(.78f, .88f, .92f), TextAnchor.MiddleCenter);
            PlaceRect(body.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0f, 10f), new Vector2(780f, 225f));
            var close = UiButton("Close Mission Terminal", panel.transform, "← 뒤로가기", CyanColor, true);
            PlaceRect(close.GetComponent<RectTransform>(), new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(0f, 28f), new Vector2(280f, 66f));
            UnityEventTools.AddPersistentListener(close.onClick, terminalArea.Close);
            terminalArea.BindInformationPanel(overlay.gameObject);
        }

        internal static void RegisterBuildSettings()
        {
            var ordered = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(FrontendScenePath, true),
                new EditorBuildSettingsScene(DepartureHubScenePath, true),
                new EditorBuildSettingsScene(MissionPrototypeSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene("Assets/AlmostDelivered/Scenes/MissionRedQuarry.unity", true),
                new EditorBuildSettingsScene("Assets/AlmostDelivered/Scenes/MissionIcePort.unity", true)
            };

            ordered.AddRange(EditorBuildSettings.scenes.Where(scene =>
                scene.path != FrontendScenePath
                && scene.path != DepartureHubScenePath
                && scene.path != MissionPrototypeSceneBuilder.ScenePath
                && scene.path != "Assets/AlmostDelivered/Scenes/MissionRedQuarry.unity"
                && scene.path != "Assets/AlmostDelivered/Scenes/MissionIcePort.unity"
                && scene.path != CommanderScenePath));

            if (File.Exists(CommanderScenePath))
            {
                ordered.Add(new EditorBuildSettingsScene(CommanderScenePath, true));
            }

            EditorBuildSettings.scenes = ordered.ToArray();
        }

        private static void AttachVisual(GameObject actor, VisualArchetype archetype)
        {
            var visual = LowPolyAssetFactory.InstantiateVisual(actor, archetype);
            visual.transform.localPosition = Vector3.down;
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private static void CollisionCube(string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().enabled = false;
        }

        private static GameObject VisualCube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            return cube;
        }

        private static void WorkLight(string name, Transform parent, Vector3 position, Color color)
        {
            var lightObject = new GameObject(name, typeof(Light));
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.position = position;
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = .45f;
            light.range = 5.5f;
        }

        private static TextMesh WorldLabel(string name, Transform parent, Vector3 position, int fontSize, Color color, TextAnchor anchor, Quaternion? rotation = null)
        {
            var labelObject = new GameObject(name, typeof(TextMesh));
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.position = position;
            labelObject.transform.rotation = rotation ?? Quaternion.identity;
            var label = labelObject.GetComponent<TextMesh>();
            label.text = name;
            label.font = LoadFrontendFont();
            label.fontSize = fontSize;
            label.characterSize = .09f;
            label.color = color;
            label.anchor = anchor;
            label.alignment = TextAlignment.Center;
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            return label;
        }

        private static void PlaceRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static Image UiImage(string name, Transform parent, Color color)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text UiText(string name, Transform parent, string value, int fontSize, Color color, TextAnchor alignment)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textObject.transform.SetParent(parent, false);
            var text = textObject.GetComponent<Text>();
            text.text = value;
            text.font = LoadFrontendFont();
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static Font LoadFrontendFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FrontendFontPath);
            if (font == null)
            {
                throw new InvalidOperationException("Missing bundled frontend font at " + FrontendFontPath);
            }

            return font;
        }

        private static Button UiButton(string name, Transform parent, string label, Color color, bool interactable)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);
            buttonObject.GetComponent<Image>().color = color;
            var button = buttonObject.GetComponent<Button>();
            button.interactable = interactable;
            button.targetGraphic = buttonObject.GetComponent<Image>();
            var colors = button.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, .22f);
            colors.pressedColor = Color.Lerp(color, Color.black, .2f);
            colors.disabledColor = new Color(.16f, .19f, .21f, .72f);
            button.colors = colors;
            var layout = buttonObject.GetComponent<LayoutElement>();
            layout.preferredHeight = 72f;
            layout.minHeight = 58f;

            var text = UiText("Label", buttonObject.transform, label, 26, Color.white, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}

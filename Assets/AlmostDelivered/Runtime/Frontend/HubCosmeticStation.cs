using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    [RequireComponent(typeof(Collider))]
    public sealed class HubCosmeticStation : MonoBehaviour
    {
        public enum CosmeticTab { Player, Cargo, Hub }

        [SerializeField] private TextMesh prompt;
        [SerializeField] private GameObject cargoPreview;

        private readonly List<ButtonEntry> buttons = new List<ButtonEntry>();
        private HubPlayerController occupant;
        private GameObject overlay;
        private CosmeticLoadout loadout;
        private CosmeticTab activeTab;
        private readonly GameObject[] tabPanels = new GameObject[3];
        private readonly Image[] tabButtons = new Image[3];
        private GameObject viewport;
        private GameObject previewDragArea;
        private Text previewHint;
        private RawImage previewImage;
        private GameObject previewStage;
        private GameObject previewFloor;
        private Material previewFloorMaterial;
        private GameObject playerPreview;
        private GameObject payloadPreview;
        private Camera previewCamera;
        private RenderTexture previewTexture;
        private Camera hubPreviewCamera;
        private RenderTexture hubPreviewTexture;
        private QuarterViewCamera stationCamera;
        private GameObject cameraBackdrop;
        private HubWeaponStation hudStation;
        private Camera isolatedCamera;
        private int previousCullingMask;
        private CameraClearFlags previousClearFlags;
        private Color previousBackground;
        private Transform appearanceAttendant;
        private bool attendantWasActive;
        private readonly List<Renderer> hiddenPlayerRenderers = new List<Renderer>();
        private readonly List<bool> playerRendererStates = new List<bool>();

        private sealed class ButtonEntry
        {
            public CosmeticCategory Category;
            public CosmeticOption Option;
            public Image Background;
            public Text Label;
        }

        public static HubCosmeticStation Instance { get; private set; }
        public bool IsMenuOpen => overlay != null && overlay.activeSelf;
        public CosmeticTab ActiveTab => activeTab;
        public bool CanInteract
        {
            get
            {
                if (occupant == null || occupant.GetComponent<PlayerTraitProfile>()?.IsLocalOwner != true)
                    return false;
                var bounds = GetComponent<Collider>().bounds;
                var position = occupant.transform.position;
                return position.x >= bounds.min.x && position.x <= bounds.max.x &&
                       position.z >= bounds.min.z && position.z <= bounds.max.z;
            }
        }

        public void Configure(TextMesh hint, GameObject preview)
        {
            prompt = hint;
            cargoPreview = preview;
            GetComponent<Collider>().isTrigger = true;
            if (prompt != null) prompt.gameObject.SetActive(false);
        }

        private void Awake() => Instance = this;

        private void Start()
        {
            loadout = CosmeticProfileStore.Load(LocalPlayerAccount.CurrentAccountId);
            RefreshAppearance();
            BuildMenu();
            BuildPreview();
        }

        private void Update()
        {
            if (prompt != null && prompt.gameObject.activeSelf != CanInteract)
                prompt.gameObject.SetActive(CanInteract);
            if (IsMenuOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
            else if (CanInteract && !occupant.IsInputLocked && Input.GetKeyDown(KeyCode.E)) Open();
        }

        public bool Open()
        {
            if (!CanInteract || occupant.IsInputLocked || overlay == null) return false;
            if (previewStage == null) BuildPreview();
            overlay.SetActive(true);
            if (hudStation == null) hudStation = FindObjectOfType<HubWeaponStation>();
            hudStation?.CoverHubHud();
            if (cameraBackdrop == null)
                cameraBackdrop = transform.parent?.Find("Appearance Camera Backdrop")?.gameObject;
            if (cameraBackdrop != null) cameraBackdrop.SetActive(true);
            if (stationCamera == null && Camera.main != null)
                stationCamera = Camera.main.GetComponent<QuarterViewCamera>();
            SetInspectionView(true);
            stationCamera?.ShowStationView(new Vector3(-6.5f, 1.9f, -9f),
                new Vector3(0f, 3.1f, 7.5f), 4.2f);
            SelectTab(activeTab);
            occupant.SetInputLocked(true);
            RefreshButtons();
            return true;
        }

        public void Close()
        {
            if (overlay != null) overlay.SetActive(false);
            hudStation?.RestoreHubHud();
            if (cameraBackdrop != null) cameraBackdrop.SetActive(false);
            SetInspectionView(false);
            stationCamera?.HideStationView();
            if (previewCamera != null) previewCamera.enabled = false;
            if (hubPreviewCamera != null) hubPreviewCamera.enabled = false;
            if (occupant != null) occupant.SetInputLocked(false);
        }

        public bool Equip(CosmeticCategory category, string id)
        {
            if (!CosmeticProfileStore.Equip(LocalPlayerAccount.CurrentAccountId, loadout, category, id))
                return false;
            RefreshAppearance();
            RefreshButtons();
            return true;
        }

        private void RefreshAppearance()
        {
            if (loadout == null) return;
            if (occupant != null) CosmeticVisuals.ApplyCharacter(occupant.gameObject, loadout);
            CosmeticVisuals.ApplyCargo(cargoPreview, loadout);
            CosmeticVisuals.ApplyCharacter(playerPreview, loadout);
            CosmeticVisuals.ApplyCargo(payloadPreview, loadout);
            GetComponentInParent<HubThemeController>()?.Apply(loadout.hubDecorationId);
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<HubPlayerController>();
            if (player == null || player.GetComponent<PlayerTraitProfile>()?.IsLocalOwner != true) return;
            occupant = player;
            RefreshAppearance();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<HubPlayerController>() != occupant) return;
            Close();
            occupant = null;
            if (prompt != null) prompt.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            Close();
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            SetInspectionView(false);
            if (previewStage != null) Destroy(previewStage);
            if (previewFloorMaterial != null) Destroy(previewFloorMaterial);
            if (previewCamera != null) Destroy(previewCamera.gameObject);
            if (hubPreviewCamera != null) Destroy(hubPreviewCamera.gameObject);
            if (previewTexture != null)
            {
                previewTexture.Release();
                Destroy(previewTexture);
            }
            if (hubPreviewTexture != null)
            {
                hubPreviewTexture.Release();
                Destroy(hubPreviewTexture);
            }
        }

        public void SelectTab(CosmeticTab tab)
        {
            activeTab = tab;
            for (var i = 0; i < tabPanels.Length; i++)
            {
                if (tabPanels[i] != null) tabPanels[i].SetActive(i == (int)tab);
                if (tabButtons[i] != null)
                    tabButtons[i].color = i == (int)tab
                        ? new Color(.23f, .43f, .47f)
                        : new Color(.09f, .16f, .19f);
            }
            if (viewport != null) viewport.SetActive(tab == CosmeticTab.Hub);
            if (previewDragArea != null) previewDragArea.SetActive(tab != CosmeticTab.Hub);
            if (previewHint != null)
                previewHint.text = tab == CosmeticTab.Hub
                    ? "기지 전체를 위에서 보는 미리보기"
                    : "모델을 드래그해서 회전";
            if (previewImage != null)
            {
                previewImage.texture = tab == CosmeticTab.Hub ? hubPreviewTexture : previewTexture;
                previewImage.color = previewImage.texture != null
                    ? Color.white : new Color(.025f, .045f, .055f);
            }
            if (playerPreview != null) playerPreview.SetActive(tab == CosmeticTab.Player);
            if (payloadPreview != null) payloadPreview.SetActive(tab == CosmeticTab.Cargo);
            if (previewFloor != null) previewFloor.SetActive(tab != CosmeticTab.Hub);
            if (previewCamera != null) previewCamera.enabled = false;
            if (hubPreviewCamera != null) hubPreviewCamera.enabled = IsMenuOpen && tab == CosmeticTab.Hub;
        }

        public void RotatePreview(float horizontalDelta)
        {
            if (!IsMenuOpen || activeTab == CosmeticTab.Hub) return;
            var target = activeTab == CosmeticTab.Player ? playerPreview : payloadPreview;
            if (target != null) target.transform.Rotate(Vector3.up, -horizontalDelta * .6f, Space.World);
        }

        private void BuildMenu()
        {
            var canvas = GameObject.Find("Hub Canvas");
            if (canvas == null) return;
            var font = canvas.GetComponentInChildren<Text>(true)?.font;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            overlay = Image("Cosmetic Overlay", canvas.transform, new Color(.01f, .02f, .03f, .13f)).gameObject;
            Stretch(overlay.GetComponent<RectTransform>());
            var panel = Image("Cosmetic Panel", overlay.transform, new Color(.025f, .055f, .075f, 1f));
            panel.rectTransform.anchorMin = new Vector2(0f, 0f);
            panel.rectTransform.anchorMax = new Vector2(0f, 1f);
            panel.rectTransform.pivot = new Vector2(0f, .5f);
            panel.rectTransform.anchoredPosition = new Vector2(22f, 0f);
            panel.rectTransform.sizeDelta = new Vector2(850f, -44f);
            var subtitle = Label("<size=40><color=#FFFFFF>외형 정비실</color></size>\n" +
                "선택한 외형은 계정별로 저장됩니다", panel.transform, font, 24,
                new Color(.72f, .84f, .87f));
            Place(subtitle.rectTransform, new Vector2(0f, 342f), new Vector2(780f, 108f));

            var tabNames = new[] { "플레이어", "화물", "기지" };
            for (var i = 0; i < tabNames.Length; i++)
            {
                var index = i;
                var tab = Image(tabNames[i] + " Tab", panel.transform, new Color(.09f, .16f, .19f));
                Place(tab.rectTransform, new Vector2(-260f + i * 260f, 245f), new Vector2(240f, 60f));
                tabButtons[i] = tab;
                tab.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectTab((CosmeticTab)index));
                var tabLabel = Label(tabNames[i], tab.transform, font, 29, Color.white);
                Stretch(tabLabel.rectTransform);
            }

            var frame = Image("3D Preview Frame", overlay.transform, new Color(.025f, .045f, .055f));
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = frame.rectTransform.pivot =
                new Vector2(1f, 0f);
            frame.rectTransform.anchoredPosition = new Vector2(-72f, 95f);
            frame.rectTransform.sizeDelta = new Vector2(660f, 660f);
            var preview = new GameObject("3D Preview", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(RawImage), typeof(CosmeticPreviewDrag));
            preview.transform.SetParent(frame.transform, false);
            Stretch(preview.GetComponent<RectTransform>());
            preview.GetComponent<CosmeticPreviewDrag>().Configure(this);
            previewImage = preview.GetComponent<RawImage>();
            viewport = frame.gameObject;
            var rotateHint = Label("모델을 드래그해서 회전", frame.transform, font, 19,
                new Color(.7f, .82f, .85f));
            Place(rotateHint.rectTransform, new Vector2(0f, -300f), new Vector2(620f, 36f));
            previewHint = rotateHint;

            tabPanels[(int)CosmeticTab.Player] = ContentPanel("Player Appearance Tab", panel.transform);
            AddOptionGroup(tabPanels[(int)CosmeticTab.Player].transform, font,
                CosmeticCategory.CharacterColor, "몸 색상", 170f);
            AddOptionGroup(tabPanels[(int)CosmeticTab.Player].transform, font,
                CosmeticCategory.CharacterPattern, "몸 무늬", -30f);

            tabPanels[(int)CosmeticTab.Cargo] = ContentPanel("Cargo Appearance Tab", panel.transform);
            AddOptionGroup(tabPanels[(int)CosmeticTab.Cargo].transform, font,
                CosmeticCategory.CargoColor, "화물 색상", 170f);
            AddOptionGroup(tabPanels[(int)CosmeticTab.Cargo].transform, font,
                CosmeticCategory.CargoPattern, "화물 무늬", -30f);

            tabPanels[(int)CosmeticTab.Hub] = ContentPanel("Hub Appearance Tab", panel.transform);
            var hubDescription = Label("벽 · 바닥 · 조명과 기지 전체 장식이 함께 바뀝니다",
                tabPanels[(int)CosmeticTab.Hub].transform, font, 27, Color.white);
            Place(hubDescription.rectTransform, new Vector2(0f, 170f), new Vector2(780f, 55f));
            AddOptionGroup(tabPanels[(int)CosmeticTab.Hub].transform, font,
                CosmeticCategory.HubDecoration, "기지 전체 테마", 65f);

            var close = Image("뒤로가기", panel.transform, new Color(.16f, .25f, .29f));
            Place(close.rectTransform, new Vector2(285f, 445f), new Vector2(205f, 58f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var closeText = Label("← 뒤로가기", close.transform, font, 26, Color.white);
            Stretch(closeText.rectTransform);
            var drag = Image("World Model Drag Area", overlay.transform, new Color(0f, 0f, 0f, 0f));
            drag.rectTransform.anchorMin = new Vector2(.46f, 0f);
            drag.rectTransform.anchorMax = Vector2.one;
            drag.rectTransform.offsetMin = drag.rectTransform.offsetMax = Vector2.zero;
            drag.gameObject.AddComponent<CosmeticPreviewDrag>().Configure(this);
            previewDragArea = drag.gameObject;
            overlay.SetActive(false);
            SelectTab(CosmeticTab.Player);
            RefreshButtons();
        }

        private void BuildPreview()
        {
            if (viewport == null) return;
            HubPlayerController localPlayer = null;
            foreach (var candidate in FindObjectsOfType<HubPlayerController>())
                if (candidate.GetComponent<PlayerTraitProfile>()?.IsLocalOwner == true)
                {
                    localPlayer = candidate;
                    break;
                }
            var characterSource = localPlayer != null ? localPlayer.transform.Find("VisualRoot") : null;
            var cargoSource = cargoPreview != null ? cargoPreview.transform.Find("VisualRoot") : null;
            if (characterSource == null || cargoSource == null) return;

            previewStage = new GameObject("Cosmetic Preview Stage");
            previewStage.transform.position = new Vector3(-10.2f, .2f, -9f);
            playerPreview = CreatePreviewModel("Player 3D Preview", characterSource);
            payloadPreview = CreatePreviewModel("Cargo 3D Preview", cargoSource);
            playerPreview.transform.localScale = Vector3.one * 1.35f;
            playerPreview.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            payloadPreview.transform.localScale = Vector3.one * 1.55f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Appearance Preview Floor";
            previewFloor = floor;
            floor.transform.SetParent(previewStage.transform, false);
            floor.transform.localPosition = new Vector3(0f, -.15f, 0f);
            floor.transform.localScale = new Vector3(5.3f, .2f, 3.8f);
            if (Application.isPlaying) Destroy(floor.GetComponent<Collider>());
            else DestroyImmediate(floor.GetComponent<Collider>());
            previewFloorMaterial = new Material(Shader.Find("Standard"));
            previewFloorMaterial.color = new Color(.11f, .2f, .23f);
            floor.GetComponent<Renderer>().sharedMaterial = previewFloorMaterial;
            var lightObject = new GameObject("Cosmetic Preview Light", typeof(Light));
            lightObject.transform.SetParent(previewStage.transform, false);
            lightObject.transform.localPosition = new Vector3(2f, 4f, 3f);
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = 2f;
            light.cullingMask = 1 << 30;
            SetPreviewLayer(previewStage.transform);

            previewTexture = new RenderTexture(640, 640, 16, RenderTextureFormat.ARGB32)
            {
                name = "Cosmetic 3D Preview",
                hideFlags = HideFlags.DontSave
            };
            previewTexture.Create();
            var cameraObject = new GameObject("Cosmetic Preview Camera", typeof(Camera));
            previewCamera = cameraObject.GetComponent<Camera>();
            previewCamera.transform.position = previewStage.transform.position + new Vector3(3f, 2.9f, 5.5f);
            previewCamera.transform.LookAt(previewStage.transform.position + new Vector3(0f, 1.1f, 0f));
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = 2.15f;
            previewCamera.nearClipPlane = .1f;
            previewCamera.farClipPlane = 30f;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(.025f, .045f, .055f);
            previewCamera.cullingMask = 1 << 30;
            previewCamera.targetTexture = previewTexture;
            previewCamera.enabled = false;
            hubPreviewTexture = new RenderTexture(640, 640, 16, RenderTextureFormat.ARGB32)
            {
                name = "Hub Full View Preview",
                hideFlags = HideFlags.DontSave
            };
            hubPreviewTexture.Create();
            var hubCameraObject = new GameObject("Hub Full View Camera", typeof(Camera));
            hubPreviewCamera = hubCameraObject.GetComponent<Camera>();
            hubPreviewCamera.transform.position = new Vector3(0f, 38f, 0f);
            hubPreviewCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            hubPreviewCamera.orthographic = true;
            hubPreviewCamera.orthographicSize = 18f;
            hubPreviewCamera.nearClipPlane = .1f;
            hubPreviewCamera.farClipPlane = 70f;
            hubPreviewCamera.clearFlags = CameraClearFlags.SolidColor;
            hubPreviewCamera.backgroundColor = new Color(.025f, .045f, .055f);
            hubPreviewCamera.cullingMask = ~(1 << 30);
            hubPreviewCamera.targetTexture = hubPreviewTexture;
            hubPreviewCamera.enabled = false;
            RefreshAppearance();
            SelectTab(activeTab);
        }

        public void SetInspectionView(bool active)
        {
            if (active)
            {
                var camera = Camera.main;
                if (camera == null || isolatedCamera != null) return;
                isolatedCamera = camera;
                previousCullingMask = camera.cullingMask;
                previousClearFlags = camera.clearFlags;
                previousBackground = camera.backgroundColor;
                camera.cullingMask = 1 << 30;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.045f, .08f, .1f);
                appearanceAttendant = GameObject.Find("Departure Hub")?.transform
                    .Find("Station Landmarks/Appearance Attendant");
                if (appearanceAttendant != null)
                {
                    attendantWasActive = appearanceAttendant.gameObject.activeSelf;
                    appearanceAttendant.gameObject.SetActive(false);
                }
                hiddenPlayerRenderers.Clear();
                playerRendererStates.Clear();
                if (occupant != null)
                    foreach (var renderer in occupant.GetComponentsInChildren<Renderer>(true))
                    {
                        hiddenPlayerRenderers.Add(renderer);
                        playerRendererStates.Add(renderer.enabled);
                        renderer.enabled = false;
                    }
                return;
            }
            if (isolatedCamera != null)
            {
                isolatedCamera.cullingMask = previousCullingMask;
                isolatedCamera.clearFlags = previousClearFlags;
                isolatedCamera.backgroundColor = previousBackground;
                isolatedCamera = null;
            }
            if (appearanceAttendant != null)
                appearanceAttendant.gameObject.SetActive(attendantWasActive);
            appearanceAttendant = null;
            for (var i = 0; i < hiddenPlayerRenderers.Count; i++)
                if (hiddenPlayerRenderers[i] != null)
                    hiddenPlayerRenderers[i].enabled = playerRendererStates[i];
            hiddenPlayerRenderers.Clear();
            playerRendererStates.Clear();
        }

        private GameObject CreatePreviewModel(string name, Transform source)
        {
            var actor = new GameObject(name);
            actor.transform.SetParent(previewStage.transform, false);
            var visual = Instantiate(source.gameObject, actor.transform);
            visual.name = "VisualRoot";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            SetPreviewLayer(actor.transform);
            return actor;
        }

        private static void SetPreviewLayer(Transform root)
        {
            root.gameObject.layer = 30;
            foreach (Transform child in root) SetPreviewLayer(child);
        }

        private static GameObject ContentPanel(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), new Vector2(0f, -25f), new Vector2(800f, 550f));
            return go;
        }

        private void AddOptionGroup(Transform parent, Font font, CosmeticCategory category,
            string heading, float y, bool wide = false)
        {
            var title = Label(heading, parent, font, 27, new Color(.92f, .75f, .38f));
            Place(title.rectTransform, new Vector2(0f, y),
                new Vector2(780f, 55f));
            var options = CosmeticCatalog.Options(category);
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                var swatch = category == CosmeticCategory.CharacterColor || category == CosmeticCategory.CargoColor;
                var background = Image(option.Id, parent,
                    swatch ? Color.Lerp(option.Tint, new Color(.08f, .12f, .15f), .5f) : new Color(.11f, .18f, .22f));
                var x = -260f + (i % 3) * 260f;
                Place(background.rectTransform,
                    new Vector2(x, y - 75f - (i / 3) * 76f),
                    new Vector2(235f, 67f));
                var button = background.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                var chosenCategory = category;
                var chosenId = option.Id;
                button.onClick.AddListener(() => Equip(chosenCategory, chosenId));
                var label = Label(option.Name, background.transform, font, wide ? 24 : 21, Color.white);
                Stretch(label.rectTransform);
                buttons.Add(new ButtonEntry
                {
                    Category = category, Option = option, Background = background, Label = label
                });
            }
        }

        private void RefreshButtons()
        {
            if (loadout == null) return;
            foreach (var entry in buttons)
            {
                var selected = loadout.Get(entry.Category) == entry.Option.Id;
                entry.Background.color = selected ? new Color(.27f, .47f, .48f) :
                    entry.Category == CosmeticCategory.CharacterColor || entry.Category == CosmeticCategory.CargoColor
                        ? Color.Lerp(entry.Option.Tint, new Color(.08f, .12f, .15f), .5f)
                        : new Color(.11f, .18f, .22f);
                entry.Label.text = selected ? "✓  " + entry.Option.Name : entry.Option.Name;
            }
        }

        private static Image Image(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text Label(string value, Transform parent, Font font, int size, Color color)
        {
            var go = new GameObject(value, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.text = value;
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            return label;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    public sealed class CosmeticPreviewDrag : MonoBehaviour, IDragHandler
    {
        private HubCosmeticStation station;

        public void Configure(HubCosmeticStation owner) => station = owner;

        public void OnDrag(PointerEventData eventData)
        {
            if (station != null) station.RotatePreview(eventData.delta.x);
        }
    }
}

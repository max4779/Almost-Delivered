using System.Collections.Generic;
using AlmostDelivered.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Mission selection, party readiness and the hub teleporter's local presentation.</summary>
    public sealed class HubDepartureFlow : MonoBehaviour
    {
        public const int CargoRecoveryMission = 1;
        public static readonly Vector3 PortalCenter = new Vector3(0f, 1.5f, 8.2f);
        public static readonly Vector3 PortalTriggerCenter = new Vector3(0f, 4.05f, 8.2f);
        public static readonly Vector3 PortalTriggerSize = new Vector3(6.7f, 8.1f, 1.45f);
        public static readonly Vector3 ReadyButtonPosition = new Vector3(5.4f, 1.78f, 7.09f);
        public static HubDepartureFlow Instance { get; private set; }

        private readonly List<Material> materials = new List<Material>();
        private HubPlayerController localPlayer;
        private HubAreaStation missionTerminal;
        private TextMesh readyPrompt;
        private TextMesh portalStatus;
        private Text selectionStatus;
        private Text briefingText;
        private readonly List<RawImage> planetImages = new List<RawImage>();
        private readonly List<Image> planetGlows = new List<Image>();
        private readonly List<Sprite> planetSprites = new List<Sprite>();
        private readonly List<Texture2D> planetTextures = new List<Texture2D>();
        private AudioSource navigatorVoice;
        private int previewPlanetId = MissionPlanetCatalog.CivicWorld;
        private Material portalTrim;
        private Material buttonLight;
        private GameObject energyField;
        private HubReadyButton readyButton;
        private int soloMission;
        private bool soloReady;

        public int SelectedMissionId => NetworkSession.IsConnected
            ? NetworkSession.Instance.SelectedMissionId : soloMission;
        public int PartySize => NetworkSession.IsConnected ? NetworkSession.Instance.PartySize : 1;
        public int ReadyCount => NetworkSession.IsConnected ? NetworkSession.Instance.ReadyCount :
            (soloReady ? 1 : 0);
        public bool IsLocalReady => NetworkSession.IsConnected
            ? NetworkSession.Instance.IsLocalReady : soloReady;
        public bool IsOpen => MissionPlanetCatalog.IsValidId(SelectedMissionId) &&
            PartySize > 0 && ReadyCount == PartySize;
        public HubReadyButton ReadyButton => readyButton;
        public HubPlayerController LocalPlayer => localPlayer;
        public bool IsAtReadyButton => readyButton != null && readyButton.CanInteract(localPlayer);

        public static void EnsureForScene()
        {
            var hub = GameObject.Find("Departure Hub");
            if (hub != null && hub.GetComponent<HubDepartureFlow>() == null)
                hub.AddComponent<HubDepartureFlow>();
        }

        private void Awake()
        {
            if (!Application.isPlaying) return;
            Instance = this;
            CleanHubFloor();
            ReplaceTerminalPlatform();
            BuildTeleporter();
            BuildMissionSelection();
            UpdateHubGuide();
        }

        private void Update()
        {
            if (localPlayer == null) localPlayer = FindObjectOfType<HubPlayerController>();
            if (readyPrompt != null)
            {
                readyPrompt.gameObject.SetActive(IsAtReadyButton);
                readyPrompt.text = SelectedMissionId == 0 ? "먼저 미션을 선택하세요" :
                    IsLocalReady ? "E  준비 취소" : "E  출격 준비";
            }
            if (portalStatus != null)
                portalStatus.text = SelectedMissionId == 0 ? "임무 미선택" :
                    IsOpen ? "텔레포트 개방" : $"승무원 준비  {ReadyCount}/{PartySize}";
            if (selectionStatus != null)
                selectionStatus.text = MissionPlanetCatalog.IsValidId(SelectedMissionId)
                    ? "출격 대상  ·  " + MissionPlanetCatalog.ById(SelectedMissionId).Name
                    : "출격 대상이 선택되지 않았습니다";
            if (energyField != null && energyField.activeSelf != IsOpen)
                energyField.SetActive(IsOpen);
            if (portalTrim != null)
                SetGlow(portalTrim, IsOpen ? Color.Lerp(new Color(.18f, .58f, .8f),
                    new Color(.48f, 1f, 1f), .5f + .5f * Mathf.Sin(Time.time * 4f)) :
                    new Color(1f, .55f, .18f));
            if (buttonLight != null)
                SetGlow(buttonLight, IsLocalReady ? new Color(.25f, 1f, .56f) :
                    new Color(1f, .64f, .16f));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var material in materials)
                if (material != null) Destroy(material);
            foreach (var sprite in planetSprites)
                if (sprite != null) Destroy(sprite);
            foreach (var texture in planetTextures)
                if (texture != null) Destroy(texture);
        }

        public void SelectCargoRecovery()
        {
            SelectPlanetMission(MissionPlanetCatalog.CivicWorld);
        }

        public void SelectPlanetMission(int missionId)
        {
            if (!MissionPlanetCatalog.IsValidId(missionId)) return;
            if (NetworkSession.IsConnected)
                NetworkSession.Instance.SelectMission(missionId);
            else
            {
                soloMission = missionId;
                soloReady = false;
            }
            missionTerminal?.Close();
        }

        public void PreviewPlanet(int missionId)
        {
            if (!MissionPlanetCatalog.IsValidId(missionId)) return;
            previewPlanetId = missionId;
            var planet = MissionPlanetCatalog.ById(missionId);
            if (briefingText != null)
                briefingText.text = "배송 관제  //  " + planet.ZoneName + "\n" +
                    planet.Briefing;
            for (var i = 0; i < planetImages.Count; i++)
            {
                var selected = i + 1 == missionId;
                planetImages[i].color = selected ? Color.white : new Color(.76f, .76f, .76f, 1f);
                planetGlows[i].color = selected
                    ? planet.Color * .65f : MissionPlanetCatalog.ById(i + 1).Color * .18f;
            }
            if (navigatorVoice == null) return;
            navigatorVoice.Stop();
            navigatorVoice.clip = Resources.Load<AudioClip>("Navigator/MissionStart");
            if (navigatorVoice.clip != null) navigatorVoice.Play();
        }

        public void ToggleLocalReady()
        {
            if (SelectedMissionId == 0 || !IsAtReadyButton || localPlayer.IsInputLocked) return;
            if (NetworkSession.IsConnected) NetworkSession.Instance.ToggleLocalReady();
            else soloReady = !soloReady;
        }

        private void CleanHubFloor()
        {
            var layout = transform.Find("Layout");
            if (layout == null) return;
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
            }
        }

        private void ReplaceTerminalPlatform()
        {
            var terminal = transform.Find("Stations/Mission Terminal");
            if (terminal == null) return;
            foreach (var name in new[] { "Terminal Base", "Briefing Table", "Briefing Table Leg" })
            {
                var old = terminal.Find(name);
                if (old != null) old.gameObject.SetActive(false);
            }
            if (terminal.Find("Terminal Stand") == null)
            {
                var stand = PlainMaterial("Upright console", new Color(.23f, .27f, .27f));
                Box("Terminal Stand", terminal, new Vector3(-12.1f, 1.5f, 1.2f),
                    new Vector3(1.1f, 3f, 3.4f), stand);
            }
            var prompt = terminal.Find("Terminal Interaction Prompt")?.GetComponent<TextMesh>();
            if (prompt != null) prompt.text = "E  미션 선택";
        }

        private void BuildTeleporter()
        {
            var root = transform.Find("Stations/Deployment Gate");
            if (root == null) return;
            var trigger = root.Find("Deployment Gate Trigger");
            var prompt = root.Find("Deployment Prompt");
            var heading = root.Find("미션 출격 게이트");
            foreach (Transform child in root)
                if (child != trigger && child != prompt && child != heading)
                    child.gameObject.SetActive(false);

            if (trigger != null)
            {
                trigger.position = PortalTriggerCenter;
                var collider = trigger.GetComponent<BoxCollider>();
                if (collider != null) collider.size = PortalTriggerSize;
                var gate = trigger.GetComponent<HubDeploymentGate>();
                if (gate != null)
                {
                    gate.Configure(null);
                    gate.BindFlow(this);
                }
            }
            readyPrompt = prompt != null ? prompt.GetComponent<TextMesh>() : null;
            if (readyPrompt != null)
            {
                readyPrompt.transform.position = new Vector3(ReadyButtonPosition.x, 2.7f, 7.1f);
                readyPrompt.gameObject.SetActive(false);
            }
            if (heading != null)
            {
                portalStatus = heading.GetComponent<TextMesh>();
                heading.position = new Vector3(0f, 10.55f, 8.13f);
            }

            var shell = PlainMaterial("Teleporter shell", new Color(.17f, .21f, .22f));
            var edge = PlainMaterial("Teleporter edge", new Color(.06f, .09f, .1f));
            portalTrim = GlowingMaterial("Teleporter power", new Color(1f, .55f, .18f));
            buttonLight = GlowingMaterial("Crew ready button", new Color(1f, .64f, .16f));
            var machine = new GameObject("Central Teleporter").transform;
            machine.SetParent(root, false);
            Box("Portal bay facade", machine, new Vector3(0f, 4.65f, 10.35f),
                new Vector3(10.2f, 9.3f, .3f), shell);
            Box("Portal recess", machine, new Vector3(0f, 4.15f, 8.65f),
                new Vector3(6.75f, 7.7f, .08f), edge);
            foreach (var x in new[] { -3.85f, 3.85f })
            {
                Box("Portal support", machine, new Vector3(x, 4.5f, 8.32f),
                    new Vector3(1.05f, 9f, .7f), shell);
                Box("Portal light strip", machine, new Vector3(x, 4.45f, 7.92f),
                    new Vector3(.24f, 8.1f, .07f), portalTrim);
            }
            Box("Portal header", machine, new Vector3(0f, 8.8f, 8.32f),
                new Vector3(9.35f, 1.05f, .75f), shell);
            Box("Portal header light", machine, new Vector3(0f, 8.2f, 7.9f),
                new Vector3(7.4f, .24f, .07f), portalTrim);
            Box("Portal base trim", machine, new Vector3(0f, .05f, 8.08f),
                new Vector3(7.5f, .06f, .66f), edge);

            var fieldMaterial = new Material(Shader.Find("Sprites/Default"))
                { name = "Active teleport field" };
            materials.Add(fieldMaterial);
            energyField = Box("Teleport energy field", machine, new Vector3(0f, 4.1f, 8.25f),
                new Vector3(6.3f, 7.6f, 1f), fieldMaterial);
            energyField.AddComponent<PortalFieldRipple>();
            energyField.SetActive(false);

            Box("Ready console base", machine, new Vector3(ReadyButtonPosition.x, .83f, 7.72f),
                new Vector3(.88f, 1.65f, .9f), shell);
            Box("Ready console top", machine, new Vector3(ReadyButtonPosition.x, 1.76f, 7.45f),
                new Vector3(1.1f, .36f, .6f), edge);
            var buttonAssembly = new GameObject("Ready Button Assembly").transform;
            buttonAssembly.SetParent(machine, false);
            buttonAssembly.position = ReadyButtonPosition;
            Box("Right side ready button", buttonAssembly, ReadyButtonPosition,
                new Vector3(.62f, .2f, .09f), buttonLight);
            var area = buttonAssembly.gameObject.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.center = new Vector3(0f, -.5f, .2f);
            area.size = new Vector3(2.8f, 2.3f, 3f);
            readyButton = buttonAssembly.gameObject.AddComponent<HubReadyButton>();
            readyButton.Bind(this);
        }

        private void BuildMissionSelection()
        {
            foreach (var station in FindObjectsOfType<HubAreaStation>())
                if (station.AreaType == HubAreaType.MissionTerminal) missionTerminal = station;
            var overlay = GameObject.Find("Hub Canvas")?.transform.Find("Mission Terminal Overlay");
            var panel = overlay?.Find("Mission Terminal Panel");
            if (panel == null) return;
            overlay.GetComponent<Image>().color = new Color(.005f, .015f, .025f, .13f);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, .5f);
            panelRect.anchoredPosition = new Vector2(22f, 0f);
            panelRect.sizeDelta = new Vector2(850f, -44f);
            var title = panel.Find("Mission Terminal Title")?.GetComponent<Text>();
            if (title != null)
            {
                title.text = "화물 운송 계약";
                title.fontSize = 39;
                title.rectTransform.anchorMin = title.rectTransform.anchorMax =
                    title.rectTransform.pivot = new Vector2(.5f, .5f);
                title.rectTransform.anchoredPosition = new Vector2(-65f, 445f);
            }
            briefingText = panel.Find("Mission Terminal Briefing")?.GetComponent<Text>();
            var font = briefingText != null ? briefingText.font :
                Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (briefingText != null)
            {
                var rect = briefingText.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(0f, -171f);
                rect.sizeDelta = new Vector2(770f, 190f);
                briefingText.fontSize = 24;
                briefingText.alignment = TextAnchor.MiddleLeft;
            }
            var close = panel.Find("Close Mission Terminal")?.GetComponent<RectTransform>();
            if (close != null)
            {
                close.anchorMin = close.anchorMax = close.pivot = new Vector2(.5f, .5f);
                close.anchoredPosition = new Vector2(300f, 445f);
                close.sizeDelta = new Vector2(175f, 58f);
            }

            var starMap = new GameObject("Planet Star Map", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            starMap.transform.SetParent(panel, false);
            var mapRect = starMap.GetComponent<RectTransform>();
            mapRect.anchorMin = mapRect.anchorMax = new Vector2(.5f, .5f);
            mapRect.anchoredPosition = new Vector2(0f, 134f);
            mapRect.sizeDelta = new Vector2(780f, 270f);
            var mapBackground = starMap.GetComponent<Image>();
            mapBackground.color = new Color(.012f, .025f, .052f, .98f);
            mapBackground.raycastTarget = false;
            var stars = new System.Random(3907);
            for (var i = 0; i < 54; i++)
            {
                var star = new GameObject("Star", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                star.transform.SetParent(starMap.transform, false);
                var rect = star.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(stars.Next(-370, 370), stars.Next(-116, 116));
                rect.sizeDelta = Vector2.one * (i % 9 == 0 ? 3f : 1.5f);
                var image = star.GetComponent<Image>();
                image.color = new Color(.7f, .85f, 1f, i % 4 == 0 ? .7f : .32f);
                image.raycastTarget = false;
            }
            foreach (var planet in MissionPlanetCatalog.All)
            {
                var index = planet.Id - 1;
                var glow = new GameObject("Planet Glow " + planet.Id, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                glow.transform.SetParent(starMap.transform, false);
                var glowRect = glow.GetComponent<RectTransform>();
                glowRect.anchorMin = glowRect.anchorMax = new Vector2(.5f, .5f);
                glowRect.anchoredPosition = new Vector2((index - 1) * 245f, 25f);
                glowRect.sizeDelta = new Vector2(140f, 140f);
                var glowImage = glow.GetComponent<Image>();
                glowImage.sprite = CreatePlanetGlowSprite();
                glowImage.raycastTarget = false;
                planetGlows.Add(glowImage);
                var planetObject = new GameObject("Planet " + planet.Id, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(RawImage), typeof(Button));
                planetObject.transform.SetParent(starMap.transform, false);
                var rect = planetObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2((index - 1) * 245f, 25f);
                rect.sizeDelta = new Vector2(112f, 112f);
                var image = planetObject.GetComponent<RawImage>();
                planetImages.Add(image);
                var button = planetObject.GetComponent<Button>();
                button.targetGraphic = image;
                planetObject.AddComponent<PlanetPreview3D>().Initialize(planet, image);
                var selectedId = planet.Id;
                button.onClick.AddListener(() => PreviewPlanet(selectedId));

                var label = new GameObject("Planet Label " + planet.Id,
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(starMap.transform, false);
                label.font = font;
                label.fontSize = 25;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                label.text = planet.Name + "\n" + planet.ZoneName;
                label.raycastTarget = false;
                var labelRect = label.rectTransform;
                labelRect.anchorMin = labelRect.anchorMax = new Vector2(.5f, .5f);
                labelRect.anchoredPosition = new Vector2((index - 1) * 245f, -87f);
                labelRect.sizeDelta = new Vector2(225f, 70f);
            }

            var confirm = new GameObject("Confirm Planet Mission", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            confirm.transform.SetParent(panel, false);
            var confirmRect = confirm.GetComponent<RectTransform>();
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(.5f, .5f);
            confirmRect.anchoredPosition = new Vector2(0f, -344f);
            confirmRect.sizeDelta = new Vector2(360f, 64f);
            var confirmImage = confirm.GetComponent<Image>();
            confirmImage.color = new Color(.13f, .39f, .43f);
            var confirmButton = confirm.GetComponent<Button>();
            confirmButton.targetGraphic = confirmImage;
            confirmButton.onClick.AddListener(() => SelectPlanetMission(previewPlanetId));
            var confirmText = new GameObject("Confirm Label", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            confirmText.transform.SetParent(confirm.transform, false);
            confirmText.font = font;
            confirmText.fontSize = 27;
            confirmText.color = Color.white;
            confirmText.alignment = TextAnchor.MiddleCenter;
            confirmText.text = "이 행성의 계약 선택";
            confirmText.raycastTarget = false;
            var confirmLabelRect = confirmText.rectTransform;
            confirmLabelRect.anchorMin = Vector2.zero;
            confirmLabelRect.anchorMax = Vector2.one;
            confirmLabelRect.offsetMin = confirmLabelRect.offsetMax = Vector2.zero;

            selectionStatus = new GameObject("Selected Mission Status", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            selectionStatus.transform.SetParent(panel, false);
            selectionStatus.font = font;
            selectionStatus.fontSize = 25;
            selectionStatus.color = new Color(.47f, .92f, .93f);
            selectionStatus.alignment = TextAnchor.MiddleCenter;
            var statusRect = selectionStatus.rectTransform;
            statusRect.anchorMin = statusRect.anchorMax = new Vector2(.5f, .5f);
            statusRect.sizeDelta = new Vector2(700f, 36f);
            statusRect.anchoredPosition = new Vector2(0f, -420f);
            PreviewPlanet(MissionPlanetCatalog.CivicWorld);
            navigatorVoice = gameObject.AddComponent<AudioSource>();
            navigatorVoice.playOnAwake = false;
            navigatorVoice.spatialBlend = 0f;
            navigatorVoice.volume = .85f;
        }

        private Sprite CreatePlanetGlowSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x - 63.5f) / 63.5f;
                var dy = (y - 63.5f) / 63.5f;
                var radius = Mathf.Sqrt(dx * dx + dy * dy);
                var glow = Mathf.Exp(-radius * radius * 3.6f) * .4f;
                pixels[y * size + x] = new Color(1f, 1f, 1f,
                    Mathf.Clamp01((1f - radius) * 8f) * glow);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(.5f, .5f), 100f);
            planetTextures.Add(texture);
            planetSprites.Add(sprite);
            return sprite;
        }

        private void UpdateHubGuide()
        {
            var canvas = GameObject.Find("Hub Canvas")?.transform;
            if (canvas == null) return;
            var guide = canvas.Find("Hub Station Guide/Station Guide")?.GetComponent<Text>();
            if (guide != null)
                guide.text = "우측  출격 준비 버튼  ·  전원 준비\n중앙  텔레포트  ·  진입 시 출격\n" +
                    "장비 보관소  ·  무기와 캐릭터 특성\n작전 단말기  ·  미션 선택\n" +
                    "전투 준비실  ·  출격 장비";
            var subtitle = canvas.Find("Hub Title Panel/Hub Subtitle")?.GetComponent<Text>();
            if (subtitle != null) subtitle.text = "출발 기지  ·  미션 선택 → 전원 준비 → 텔레포트 출격";
            var title = canvas.Find("Mission Terminal Overlay/Mission Terminal Panel/Mission Terminal Title")
                ?.GetComponent<Text>();
            if (title != null) title.text = "행성 선택  //  화물 운송 계약";
        }

        private Material PlainMaterial(string name, Color color)
        {
            var material = new Material(Shader.Find("Standard")) { name = name, color = color };
            materials.Add(material);
            return material;
        }

        private Material GlowingMaterial(string name, Color color)
        {
            var material = PlainMaterial(name, color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.2f);
            return material;
        }

        private static void SetGlow(Material material, Color color)
        {
            material.color = color;
            material.SetColor("_EmissionColor", color * 1.2f);
        }

        private static GameObject Box(string name, Transform parent, Vector3 position,
            Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            Destroy(box.GetComponent<Collider>());
            return box;
        }

    }
}

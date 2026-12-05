using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Title navigation. A new room enters the hub immediately.</summary>
    public sealed class FrontendHomeScreen : MonoBehaviour
    {
        private static readonly Color Navy = new Color(.018f, .034f, .052f);
        private static readonly Color Panel = new Color(.035f, .068f, .087f, .97f);
        private static readonly Color Cyan = new Color(.26f, .86f, .91f);
        private static readonly Color Pale = new Color(.75f, .86f, .88f);
        private static readonly Color Muted = new Color(.43f, .59f, .64f);
        private static readonly Color Amber = new Color(1f, .72f, .36f);
        private static readonly string[] CrosshairNames = { "청록", "흰색", "노랑", "분홍" };
        private static readonly Color[] CrosshairColors =
        {
            new Color(.27f, .94f, 1f), Color.white, new Color(1f, .82f, .27f),
            new Color(1f, .45f, .6f)
        };

        private FrontendMenuController controller;
        private FrontendAccountPanel account;
        private Font font;
        private GameObject home;
        private GameObject settings;
        private GameObject audioSettings;
        private GameObject displaySettings;
        private GameObject keySettings;
        private KeyBindingSettingsView keyBindingView;
        private GameObject credits;
        private GameObject accountOverlay;
        private Text accountLabel;
        private Text homeNotice;
        private Text volumeValue;
        private DisplaySettingsView displaySettingsView;
        private Text crosshairValue;
        private Texture2D titleShade;
        private Texture2D cargoGlowTexture;
        private GameObject cargoEasterEgg;
        private int cargoTapCount;
        private float lastCargoTapAt;
        private float easterEggUntil;

        private void OnDestroy()
        {
            if (titleShade != null) Destroy(titleShade);
            if (cargoGlowTexture != null) Destroy(cargoGlowTexture);
        }

        private void Start()
        {
            controller = GetComponent<FrontendMenuController>();
            account = GetComponent<FrontendAccountPanel>();
            var background = transform.Find("Frontend Canvas/Background");
            if (background == null)
            {
                Debug.LogError("Frontend home screen requires Frontend Canvas/Background.", this);
                return;
            }

            var sample = background.GetComponentInChildren<Text>(true);
            font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            accountOverlay = background.Find("Account Overlay")?.gameObject;
            foreach (Transform child in background)
                if (child.gameObject != accountOverlay) child.gameObject.SetActive(false);

            if (PlayerPrefs.HasKey("AlmostDelivered.MasterVolume.v1"))
                AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("AlmostDelivered.MasterVolume.v1"));
            DisplayModeSettings.ApplySaved();

            home = BuildHome(background);
            settings = BuildSubpage(background, "설정", "설정할 항목을 선택하세요", out var settingsBody);
            BuildSettings(settingsBody);
            audioSettings = BuildSubpage(background, "음량", "게임 소리 조절", out var audioBody);
            BuildAudioSettings(audioBody);
            ConfigureSettingsBack(audioSettings);
            displaySettings = BuildSubpage(background, "화면", "화면 모드와 조준점", out var displayBody);
            BuildDisplaySettings(displayBody);
            ConfigureSettingsBack(displaySettings);
            keySettings = BuildSubpage(background, "조작 키", "키 버튼을 누르고 원하는 키를 입력하세요", out var keyBody);
            keyBindingView = KeyBindingSettingsView.Create(keyBody, font,
                Vector2.zero, new Vector2(580f, 300f));
            ConfigureSettingsBack(keySettings);
            credits = BuildSubpage(background, "크레딧", "ALMOST DELIVERED  /  DEVELOPMENT BUILD", out var creditsBody);
            BuildCredits(creditsBody);
            if (accountOverlay != null) accountOverlay.transform.SetAsLastSibling();
            RefreshSettings();
            Show(home);
            StartTitleMusic();
        }

        private void StartTitleMusic()
        {
            var clip = Resources.Load<AudioClip>("Frontend/TitleTheme");
            if (clip == null)
            {
                Debug.LogWarning("Frontend title theme is missing from Resources/Frontend.", this);
                return;
            }

            var music = gameObject.AddComponent<AudioSource>();
            music.clip = clip;
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = .72f;
            music.Play();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (keyBindingView != null && keyBindingView.ConsumesEscape) return;
                if (accountOverlay != null && accountOverlay.activeSelf) account?.Close();
                else if (cargoEasterEgg != null && cargoEasterEgg.activeSelf)
                    cargoEasterEgg.SetActive(false);
                else if (keySettings != null && keySettings.activeSelf ||
                         audioSettings != null && audioSettings.activeSelf ||
                         displaySettings != null && displaySettings.activeSelf) Show(settings);
                else Show(home);
            }
            if (cargoEasterEgg != null && cargoEasterEgg.activeSelf &&
                Time.unscaledTime >= easterEggUntil)
                cargoEasterEgg.SetActive(false);
            RefreshAccount();
        }

        public void ShowNotice(string message)
        {
            if (homeNotice != null) homeNotice.text = message;
        }

        public void OpenSettings() => Show(settings);
        public void OpenCredits() => Show(credits);

        private void Show(GameObject page)
        {
            if (home == null) return;
            home.SetActive(page == home);
            settings.SetActive(page == settings);
            if (audioSettings != null) audioSettings.SetActive(page == audioSettings);
            if (displaySettings != null) displaySettings.SetActive(page == displaySettings);
            if (keySettings != null) keySettings.SetActive(page == keySettings);
            credits.SetActive(page == credits);
            if (page != home && cargoEasterEgg != null) cargoEasterEgg.SetActive(false);
            cargoTapCount = 0;
            RefreshSettings();
            RefreshAccount();
        }

        private void ConfigureSettingsBack(GameObject page)
        {
            var back = page.transform.Find("Back")?.GetComponent<Button>();
            if (back == null) return;
            back.onClick.RemoveAllListeners();
            back.onClick.AddListener(() => Show(settings));
        }

        private GameObject BuildHome(Transform parent)
        {
            var root = Image("Title Home", parent, Navy).gameObject;
            Stretch(root.GetComponent<RectTransform>());
            root.AddComponent<RectMask2D>();
            var scene = BuildAnimatedScene(root.transform, false);
            AddTitleShade(root.transform);
            var cargoHotspot = Image("Cargo Easter Egg Hotspot", scene,
                new Color(1f, 1f, 1f, 0f));
            cargoHotspot.raycastTarget = true;
            Box(cargoHotspot.rectTransform, .70f, .32f, .97f, .69f);
            var hotspotButton = cargoHotspot.gameObject.AddComponent<Button>();
            hotspotButton.targetGraphic = cargoHotspot;
            hotspotButton.navigation = new Navigation { mode = Navigation.Mode.None };
            hotspotButton.onClick.AddListener(OnCargoTapped);
            Label("Contract", root.transform, "화물 실종 신고 접수", 21, Amber,
                TextAnchor.MiddleLeft, .075f, .89f, .43f, .945f);
            var title = Label("Game Title", root.transform, "ALMOST\nDELIVERED", 94, Color.white,
                TextAnchor.MiddleLeft, .073f, .67f, .46f, .89f);
            title.fontStyle = FontStyle.Bold;
            Label("Tagline", root.transform, "화물은 실종됐습니다.\n배송 예정은 변경되지 않았습니다.", 26, Pale,
                TextAnchor.MiddleLeft, .076f, .56f, .44f, .66f);

            TitleButton("Create Lobby", root.transform, "01", "로비 만들기", "기지에서 팀원 초대",
                .075f, .375f, .4f, .49f, true, controller.StartHostedGame);
            homeNotice = Label("Room Notice", root.transform, "", 19, Amber,
                TextAnchor.MiddleLeft, .075f, .495f, .55f, .54f);
            TitleButton("Settings", root.transform, "02", "설정", "",
                .075f, .285f, .4f, .37f, false, OpenSettings);
            TitleButton("Credits", root.transform, "03", "크레딧", "",
                .075f, .195f, .4f, .28f, false, OpenCredits);
            TitleButton("Account", root.transform, "", "계정", "",
                .075f, .075f, .19f, .145f, false, () => account?.OpenLogin());
            TitleButton("Quit", root.transform, "", "종료", "",
                .205f, .075f, .32f, .145f, false, controller.QuitGame);
            accountLabel = Label("Account Badge", root.transform, "", 17, Pale,
                TextAnchor.MiddleLeft, .075f, .032f, .4f, .07f);
            BuildCargoEasterEgg(root.transform);
            return root;
        }

        private Transform BuildAnimatedScene(Transform parent, bool subdued)
        {
            var scene = new GameObject("Animated Title Scene", typeof(RectTransform),
                typeof(AspectRatioFitter));
            scene.transform.SetParent(parent, false);
            Stretch(scene.GetComponent<RectTransform>());
            var fit = scene.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1672f / 941f;

            var background = Resources.Load<Texture2D>("Frontend/TitleSceneBackground");
            if (background == null)
                background = Resources.Load<Texture2D>("Frontend/TitleKeyArtYokan");
            var backdrop = AddSceneLayer("Ruined Planet Background", scene.transform, background);
            Stretch(backdrop.rectTransform);
            if (subdued) backdrop.color = new Color(.7f, .74f, .78f, .7f);

            var cargoTexture = Resources.Load<Texture2D>("Frontend/TitleCargo");
            var characterTexture = Resources.Load<Texture2D>("Frontend/TitleYokanCharacter");
            if (cargoTexture == null || characterTexture == null)
            {
                Debug.LogWarning("Animated title layers are missing from Resources/Frontend.", this);
                return scene.transform;
            }

            var glow = subdued ? null : AddCargoGlow(scene.transform);
            var cargo = AddSceneLayer("Hovering Cargo", scene.transform, cargoTexture);
            Box(cargo.rectTransform, .68f, .35f, .99f, .625f);

            var character = AddSceneLayer("Yokan Crew", scene.transform, characterTexture);
            Box(character.rectTransform, .565f, .14f, .70f, .39f);
            if (subdued)
            {
                cargo.color = new Color(.7f, .74f, .78f, .65f);
                character.color = cargo.color;
            }
            scene.AddComponent<FrontendTitleMotion>().Configure(cargo.rectTransform,
                glow, subdued ? null : AddDust(scene.transform));
            return scene.transform;
        }

        private static RawImage AddSceneLayer(string name, Transform parent, Texture2D texture)
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            layer.transform.SetParent(parent, false);
            var image = layer.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private RawImage AddCargoGlow(Transform parent)
        {
            cargoGlowTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            cargoGlowTexture.wrapMode = TextureWrapMode.Clamp;
            cargoGlowTexture.filterMode = FilterMode.Bilinear;
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                    var alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2f);
                    cargoGlowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            cargoGlowTexture.Apply();
            var glow = new GameObject("Cargo Beacon Glow", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RawImage));
            glow.transform.SetParent(parent, false);
            var image = glow.GetComponent<RawImage>();
            image.texture = cargoGlowTexture;
            image.raycastTarget = false;
            Box(image.rectTransform, .69f, .26f, .98f, .65f);
            return image;
        }

        private Image[] AddDust(Transform parent)
        {
            var motes = new Image[22];
            for (var i = 0; i < motes.Length; i++)
            {
                var x = .43f + Mathf.Repeat(i * .6180339f + .17f, 1f) * .55f;
                var y = .08f + Mathf.Repeat(i * .7548777f + .21f, 1f) * .84f;
                var mote = Image("Ambient Dust " + i, parent, new Color(.72f, .88f, .89f, .1f));
                mote.rectTransform.anchorMin = new Vector2(x, y);
                mote.rectTransform.anchorMax = new Vector2(x, y);
                var size = i % 6 == 0 ? 3f : 1.5f;
                mote.rectTransform.sizeDelta = new Vector2(size, size);
                motes[i] = mote;
            }
            return motes;
        }

        private void BuildCargoEasterEgg(Transform parent)
        {
            var panel = Image("Cargo Dispatch Memo", parent, new Color(.025f, .042f, .048f, .95f));
            Box(panel.rectTransform, .59f, .72f, .94f, .91f);
            panel.raycastTarget = true;
            var dismiss = panel.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = panel;
            dismiss.onClick.AddListener(() => panel.gameObject.SetActive(false));
            var strip = Image("Memo Signal", panel.transform, Amber);
            Box(strip.rectTransform, 0f, 0f, 0f, 1f, 5f);
            Label("Memo Heading", panel.transform, "자동 배송 보고서  /  비공개", 17, Amber,
                TextAnchor.MiddleLeft, .07f, .68f, .95f, .94f);
            Label("Memo Body", panel.transform,
                "지연 사유: 화물 실종\n조치: 배송 담당자 재배정 완료\n예상 도착: 곧.",
                21, Color.white, TextAnchor.MiddleLeft, .07f, .1f, .95f, .7f);
            cargoEasterEgg = panel.gameObject;
            cargoEasterEgg.SetActive(false);
        }

        private void OnCargoTapped()
        {
            if (Time.unscaledTime - lastCargoTapAt > 4f) cargoTapCount = 0;
            lastCargoTapAt = Time.unscaledTime;
            if (++cargoTapCount < 3) return;
            cargoTapCount = 0;
            cargoEasterEgg.SetActive(true);
            easterEggUntil = Time.unscaledTime + 8f;
        }

        private void AddTitleShade(Transform parent)
        {
            titleShade = new Texture2D(128, 1, TextureFormat.RGBA32, false);
            titleShade.wrapMode = TextureWrapMode.Clamp;
            titleShade.filterMode = FilterMode.Bilinear;
            for (var x = 0; x < titleShade.width; x++)
            {
                var fade = 1f - x / (float)(titleShade.width - 1);
                titleShade.SetPixel(x, 0, new Color(0f, 0f, 0f, .47f * fade * fade));
            }
            titleShade.Apply();
            var shade = new GameObject("Title Shade", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            shade.transform.SetParent(parent, false);
            Stretch(shade.GetComponent<RectTransform>());
            var image = shade.GetComponent<RawImage>();
            image.texture = titleShade;
            image.raycastTarget = false;
        }

        private Button TitleButton(string name, Transform parent, string number, string title, string detail,
            float x0, float y0, float x1, float y1, bool primary, UnityEngine.Events.UnityAction action)
        {
            var image = Image(name, parent, Color.white);
            image.raycastTarget = true;
            Box(image.rectTransform, x0, y0, x1, y1);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = primary ? new Color(.06f, .07f, .07f, .66f) : new Color(0f, 0f, 0f, .05f);
            colors.highlightedColor = new Color(.36f, .2f, .08f, .7f);
            colors.pressedColor = new Color(.55f, .28f, .09f, .8f);
            button.colors = colors;
            button.onClick.AddListener(action);
            if (primary)
            {
                var signal = Image("Signal Bar", image.transform, Amber);
                Box(signal.rectTransform, 0f, .16f, 0f, .84f, 5f);
            }
            if (number.Length > 0)
                Label("Number", image.transform, number, 17, Amber, TextAnchor.MiddleLeft,
                    .035f, .14f, .13f, .9f);
            Label("Button Label", image.transform, title, primary ? 31 : 26,
                primary ? Color.white : Pale, TextAnchor.MiddleLeft,
                number.Length > 0 ? .15f : .04f, detail.Length > 0 ? .36f : .1f, .94f,
                detail.Length > 0 ? .9f : .9f);
            if (detail.Length > 0)
                Label("Button Detail", image.transform, detail, 17, Amber,
                    TextAnchor.MiddleLeft, .15f, .05f, .94f, .4f);
            if (!primary)
            {
                var divider = Image("Divider", image.transform, new Color(1f, 1f, 1f, .19f));
                Box(divider.rectTransform, 0f, 0f, 1f, 0f, 0f, 1f);
            }
            return button;
        }

        private GameObject BuildSubpage(Transform parent, string title, string subtitle, out Transform body)
        {
            var root = Image(title + " Page", parent, Navy).gameObject;
            Stretch(root.GetComponent<RectTransform>());
            root.AddComponent<RectMask2D>();
            BuildAnimatedScene(root.transform, true);
            var shade = Image("Subpage Shade", root.transform, new Color(.01f, .025f, .03f, .8f));
            Stretch(shade.rectTransform);
            var side = Image("Side Signal", root.transform, Cyan);
            Box(side.rectTransform, 0f, 0f, 0f, 1f, 0f, 8f);
            Label("Section", root.transform, "ALMOST DELIVERED  /  OPERATIONS", 20, Amber,
                TextAnchor.MiddleLeft, .075f, .91f, .75f, .96f);
            var heading = Label("Page Title", root.transform, title, 72, Color.white,
                TextAnchor.MiddleLeft, .075f, .79f, .8f, .91f);
            heading.fontStyle = FontStyle.Bold;
            Label("Page Subtitle", root.transform, subtitle, 24, Pale,
                TextAnchor.MiddleLeft, .078f, .73f, .8f, .8f);
            var line = Image("Divider", root.transform, new Color(.16f, .43f, .46f));
            Box(line.rectTransform, .075f, .71f, .925f, .713f);
            var content = Image("Content", root.transform, new Color(.025f, .04f, .045f, .82f));
            Box(content.rectTransform, .075f, .17f, .925f, .68f);
            body = content.transform;
            MenuButton("Back", root.transform, "뒤로", "ESC", Panel,
                .075f, .055f, .25f, .135f, () => Show(home));
            return root;
        }

        private void BuildSettings(Transform parent)
        {
            MenuButton("Audio Category", parent, "음량", "마스터 음량", Panel,
                .08f, .69f, .92f, .9f, () => Show(audioSettings));
            MenuButton("Display Category", parent, "화면", "화면 모드 · 조준점", Panel,
                .08f, .4f, .92f, .61f, () => Show(displaySettings));
            MenuButton("Controls Category", parent, "키 설정", "달리기 · 구르기 · 응급 주사", Panel,
                .08f, .11f, .92f, .32f, () => Show(keySettings));
        }

        private void BuildAudioSettings(Transform parent)
        {
            Label("Audio Heading", parent, "마스터 음량", 28, Color.white,
                TextAnchor.MiddleLeft, .045f, .6f, .42f, .8f);
            MenuButton("Volume Down", parent, "−", "", Panel,
                .48f, .6f, .59f, .78f, () => ChangeVolume(-.1f));
            volumeValue = Label("Volume Value", parent, "", 25, Cyan,
                TextAnchor.MiddleCenter, .59f, .6f, .76f, .78f);
            MenuButton("Volume Up", parent, "+", "", Panel,
                .76f, .6f, .87f, .78f, () => ChangeVolume(.1f));
        }

        private void BuildDisplaySettings(Transform parent)
        {
            displaySettingsView = DisplaySettingsView.Create(parent, font,
                new Vector2(0f, 65f), new Vector2(660f, 330f));

            Label("Crosshair Heading", parent, "조준점 색", 25, Color.white,
                TextAnchor.MiddleLeft, .08f, .07f, .42f, .22f);
            var crosshair = MenuButton("Crosshair Color", parent, "", "", Panel,
                .48f, .06f, .92f, .22f, CycleCrosshair);
            crosshairValue = crosshair.GetComponentInChildren<Text>();
        }

        private void BuildCredits(Transform parent)
        {
            Label("Credit Project", parent, "ALMOST DELIVERED", 40, Cyan,
                TextAnchor.MiddleLeft, .05f, .73f, .9f, .9f);
            Label("Credit Creator", parent, "기획 · 개발     max4779", 28, Color.white,
                TextAnchor.MiddleLeft, .05f, .52f, .9f, .68f);
            Label("Credit Description", parent,
                "화물은 반드시 배달됩니다. 담당 승무원은 교체될 수 있습니다.", 24, Pale,
                TextAnchor.MiddleLeft, .05f, .3f, .92f, .48f);
            Label("Credit Build", parent, "DEVELOPMENT BUILD", 19, Muted,
                TextAnchor.MiddleLeft, .05f, .11f, .9f, .25f);
        }

        private void ChangeVolume(float amount)
        {
            AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + amount) * 10f) / 10f);
            PlayerPrefs.SetFloat("AlmostDelivered.MasterVolume.v1", AudioListener.volume);
            PlayerPrefs.Save();
            RefreshSettings();
        }

        private void CycleCrosshair()
        {
            var current = CrosshairColorSettings.GetColor();
            var index = 0;
            for (var i = 0; i < CrosshairColors.Length; i++)
                if (ColorDistance(current, CrosshairColors[i]) < .01f) index = i + 1;
            CrosshairColorSettings.SetColor(CrosshairColors[index % CrosshairColors.Length]);
            RefreshSettings();
        }

        private static float ColorDistance(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private void RefreshSettings()
        {
            if (volumeValue != null) volumeValue.text = Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
            if (crosshairValue == null) return;
            var current = CrosshairColorSettings.GetColor();
            crosshairValue.text = "사용자 색";
            for (var i = 0; i < CrosshairColors.Length; i++)
                if (ColorDistance(current, CrosshairColors[i]) < .01f)
                    crosshairValue.text = CrosshairNames[i];
            crosshairValue.color = current;
        }

        private void RefreshAccount()
        {
            if (accountLabel == null) return;
            accountLabel.text = FrontendAccountSession.IsSignedIn ? "계정 연결됨" : "게스트로 시작할 수 있습니다";
        }

        private static Image Image(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color,
            TextAnchor alignment, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(13, size / 2);
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            Box(label.rectTransform, x0, y0, x1, y1);
            return label;
        }

        private Button MenuButton(string name, Transform parent, string title, string sub, Color background,
            float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            var image = Image(name, parent, background);
            image.raycastTarget = true;
            Box(image.rectTransform, x0, y0, x1, y1);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(.77f, .98f, 1f);
            colors.pressedColor = new Color(.55f, .87f, .9f);
            button.colors = colors;
            button.onClick.AddListener(action);
            var textColor = background == Cyan ? Navy : Color.white;
            Label("Button Label", image.transform, title, 28, textColor,
                TextAnchor.MiddleLeft, .07f, sub.Length == 0 ? .12f : .37f, .94f, sub.Length == 0 ? .88f : .93f);
            if (sub.Length > 0)
                Label("Button Detail", image.transform, sub, 17, background == Cyan ? Navy : Muted,
                    TextAnchor.MiddleLeft, .072f, .08f, .94f, .39f);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Box(RectTransform rect, float x0, float y0, float x1, float y1,
            float width = 0f, float height = 0f)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(width, height);
        }
    }
}

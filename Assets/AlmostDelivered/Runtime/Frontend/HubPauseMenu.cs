using AlmostDelivered.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Hub escape menu. Party actions remain available until the mission starts.</summary>
    public sealed class HubPauseMenu : MonoBehaviour
    {
        private static readonly Color Background = new Color(.018f, .035f, .047f, .96f);
        private static readonly Color ButtonColor = new Color(.1f, .19f, .23f);
        private static readonly Color Accent = new Color(.28f, .82f, .86f);

        private HubPlayerController player;
        private GameObject overlay;
        private GameObject mainPanel;
        private GameObject partyPanel;
        private GameObject joinPanel;
        private GameObject settingsPanel;
        private GameObject audioPanel;
        private GameObject displayPanel;
        private GameObject controlsPanel;
        private InputField codeInput;
        private Text roomCodeLabel;
        private Text partyCountLabel;
        private Text partyStatus;
        private Text joinStatus;
        private Text volumeLabel;
        private DisplaySettingsView displaySettingsView;
        private Button copyButton;
        private Font font;
        private KeyBindingSettingsView keyBindings;
        private int openedFrame = -1;
        private int escapeHandledFrame = -1;

        public static HubPauseMenu Instance { get; private set; }
        public bool IsOpen => overlay != null && overlay.activeSelf;
        public bool HandledEscapeThisFrame => escapeHandledFrame == Time.frameCount;

        public static HubPauseMenu EnsureForScene(HubPlayerController localPlayer)
        {
            var canvas = GameObject.Find("Hub Canvas");
            if (canvas == null) return null;
            var menu = canvas.GetComponent<HubPauseMenu>() ?? canvas.AddComponent<HubPauseMenu>();
            menu.Configure(localPlayer);
            return menu;
        }

        private void Awake() => Instance = this;

        private void Configure(HubPlayerController localPlayer)
        {
            player = localPlayer;
            if (overlay != null) return;
            font = GetComponentInChildren<Text>(true)?.font ??
                Resources.GetBuiltinResource<Font>("Arial.ttf");
            BuildUi();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Time.frameCount != openedFrame && Input.GetKeyDown(KeyCode.Escape))
            {
                if (keyBindings != null && keyBindings.ConsumesEscape) return;
                escapeHandledFrame = Time.frameCount;
                if (joinPanel.activeSelf) ShowParty();
                else if (partyPanel.activeSelf) ShowMain();
                else if (audioPanel.activeSelf || displayPanel.activeSelf || controlsPanel.activeSelf)
                    ShowSettings();
                else if (settingsPanel.activeSelf) ShowMain();
                else Close();
            }
            var session = NetworkSession.Instance;
            if (partyPanel.activeSelf)
            {
                var count = session != null && NetworkSession.IsConnected ? session.PartySize : 1;
                partyCountLabel.text = $"현재 승무원  {count}/{NetworkSession.MaxPartySize}";
                roomCodeLabel.text = session != null && !string.IsNullOrEmpty(session.RoomCode)
                    ? session.RoomCode : "방 코드 없음";
                copyButton.interactable = session != null && !string.IsNullOrEmpty(session.RoomCode);
            }
            if (joinPanel.activeSelf && session != null)
                joinStatus.text = session.Status;
        }

        public bool Open()
        {
            if (overlay == null || player == null || player.IsInputLocked) return false;
            overlay.SetActive(true);
            openedFrame = Time.frameCount;
            escapeHandledFrame = openedFrame;
            player.SetInputLocked(true);
            ShowMain();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            overlay.SetActive(false);
            if (player != null) player.SetInputLocked(false);
        }

        public void ShowParty()
        {
            Show(partyPanel);
            if (partyStatus != null) partyStatus.text = "코드를 공유하면 기지에서 합류할 수 있습니다";
        }

        public void ShowJoin()
        {
            Show(joinPanel);
            codeInput.text = string.Empty;
            joinStatus.text = "받은 방 코드를 입력하세요";
            codeInput.ActivateInputField();
        }

        public void CopyRoomCode()
        {
            var code = NetworkSession.Instance?.RoomCode;
            if (string.IsNullOrEmpty(code))
            {
                partyStatus.text = "복사할 방 코드가 없습니다";
                return;
            }
            GUIUtility.systemCopyBuffer = code;
            partyStatus.text = "방 코드를 복사했습니다";
        }

        public void JoinRoom()
        {
            var session = NetworkSession.Ensure();
            session.BeginJoinRoomCode(codeInput.text);
            joinStatus.text = session.Status;
        }

        private void ShowMain() => Show(mainPanel);

        private void ShowSettings() => Show(settingsPanel);

        private void ShowAudio()
        {
            Show(audioPanel);
            RefreshSettings();
        }

        private void ShowDisplay()
        {
            Show(displayPanel);
            displaySettingsView.RefreshFromSaved();
        }

        private void Show(GameObject panel)
        {
            if (mainPanel != null) mainPanel.SetActive(panel == mainPanel);
            if (partyPanel != null) partyPanel.SetActive(panel == partyPanel);
            if (joinPanel != null) joinPanel.SetActive(panel == joinPanel);
            if (settingsPanel != null) settingsPanel.SetActive(panel == settingsPanel);
            if (audioPanel != null) audioPanel.SetActive(panel == audioPanel);
            if (displayPanel != null) displayPanel.SetActive(panel == displayPanel);
            if (controlsPanel != null) controlsPanel.SetActive(panel == controlsPanel);
        }

        private void OnDisable()
        {
            if (player != null && IsOpen) player.SetInputLocked(false);
            if (Instance == this) Instance = null;
        }

        private void BuildUi()
        {
            overlay = Panel("Hub Pause Overlay", transform, new Color(0f, .012f, .018f, .82f),
                Vector2.zero, new Vector2(1920f, 1080f)).gameObject;
            Stretch(overlay.GetComponent<RectTransform>());
            mainPanel = Panel("Pause Main", overlay.transform, Background,
                Vector2.zero, new Vector2(650f, 670f)).gameObject;
            Heading(mainPanel.transform, "일시정지", 260f);
            ActionButton("Resume", mainPanel.transform, "계속하기", 130f, Close);
            ActionButton("Hub Settings", mainPanel.transform, "설정", 35f, ShowSettings);
            ActionButton("Party Button", mainPanel.transform, "파티", -60f, ShowParty);
            ActionButton("Return To Title", mainPanel.transform, "시작 화면으로", -170f,
                () => { Close(); GameSceneFlow.LoadFrontend(); });
            ActionButton("Quit Game", mainPanel.transform, "게임 종료", -265f,
                () => { Close(); GameSceneFlow.QuitGame(); });

            partyPanel = Panel("Party Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(780f, 680f)).gameObject;
            Heading(partyPanel.transform, "파티", 265f);
            partyCountLabel = Label("Party Count", partyPanel.transform, "현재 승무원  1/4", 27,
                Color.white, new Vector2(0f, 182f), new Vector2(660f, 50f));
            roomCodeLabel = Label("Room Code", partyPanel.transform, "", 34, Accent,
                new Vector2(0f, 105f), new Vector2(660f, 68f));
            ActionButton("Join Room Code", partyPanel.transform, "참가하기", 8f, ShowJoin);
            copyButton = ActionButton("Copy Room Code", partyPanel.transform,
                "방 코드 복사하기", -82f, CopyRoomCode);
            partyStatus = Label("Party Status", partyPanel.transform,
                "코드를 공유하면 기지에서 합류할 수 있습니다", 21, Color.white,
                new Vector2(0f, -162f), new Vector2(680f, 54f));
            Label("Party Scope", partyPanel.transform,
                "현재 코드는 같은 네트워크용입니다 · 임무 중 합류 불가", 19, Accent,
                new Vector2(0f, -210f), new Vector2(690f, 42f));
            ActionButton("Party Back", partyPanel.transform, "뒤로", -275f, ShowMain);

            joinPanel = Panel("Join Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(780f, 610f)).gameObject;
            Heading(joinPanel.transform, "방 코드로 참가", 225f);
            Label("Join Instruction", joinPanel.transform, "친구가 보낸 코드를 입력하세요", 25,
                Color.white, new Vector2(0f, 148f), new Vector2(680f, 50f));
            var inputBackground = Panel("Room Code Input", joinPanel.transform,
                new Color(.08f, .15f, .18f), new Vector2(0f, 45f), new Vector2(620f, 78f));
            inputBackground.raycastTarget = true;
            codeInput = inputBackground.gameObject.AddComponent<InputField>();
            codeInput.characterLimit = 32;
            codeInput.textComponent = Label("Input Text", inputBackground.transform, "", 30,
                Color.white, Vector2.zero, new Vector2(580f, 67f));
            codeInput.placeholder = Label("Placeholder", inputBackground.transform,
                "AD-XXXX-XXXX-XXXX", 28, new Color(.48f, .63f, .67f),
                Vector2.zero, new Vector2(580f, 67f));
            ActionButton("Join Confirm", joinPanel.transform, "이 방으로 이동", -55f, JoinRoom);
            joinStatus = Label("Join Status", joinPanel.transform, "", 21, Accent,
                new Vector2(0f, -128f), new Vector2(680f, 55f));
            ActionButton("Join Back", joinPanel.transform, "뒤로", -218f, ShowParty);

            settingsPanel = Panel("Settings Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(760f, 700f)).gameObject;
            Heading(settingsPanel.transform, "설정", 270f);
            ActionButton("Audio Category", settingsPanel.transform, "음량", 145f, ShowAudio, 600f);
            ActionButton("Display Category", settingsPanel.transform, "화면", 35f, ShowDisplay, 600f);
            ActionButton("Controls Category", settingsPanel.transform, "키 설정", -75f,
                () => Show(controlsPanel), 600f);
            ActionButton("Settings Back", settingsPanel.transform, "뒤로", -250f, ShowMain, 600f);

            audioPanel = Panel("Audio Settings Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(760f, 620f)).gameObject;
            Heading(audioPanel.transform, "음량", 240f);
            volumeLabel = Label("Volume", audioPanel.transform, "", 26, Color.white,
                new Vector2(0f, 115f), new Vector2(650f, 54f));
            ActionButton("Volume Down", audioPanel.transform, "음량 −", 20f,
                () => ChangeVolume(-.1f), 250f, -145f);
            ActionButton("Volume Up", audioPanel.transform, "음량 +", 20f,
                () => ChangeVolume(.1f), 250f, 145f);
            ActionButton("Audio Back", audioPanel.transform, "뒤로", -235f, ShowSettings, 600f);

            displayPanel = Panel("Display Settings Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(760f, 740f)).gameObject;
            Heading(displayPanel.transform, "화면", 290f);
            displaySettingsView = DisplaySettingsView.Create(displayPanel.transform, font,
                new Vector2(0f, 5f), new Vector2(660f, 330f));
            ActionButton("Display Back", displayPanel.transform, "뒤로", -285f, ShowSettings, 600f);

            controlsPanel = Panel("Controls Settings Panel", overlay.transform, Background,
                Vector2.zero, new Vector2(760f, 700f)).gameObject;
            Heading(controlsPanel.transform, "키 설정", 270f);
            keyBindings = KeyBindingSettingsView.Create(controlsPanel.transform, font,
                new Vector2(0f, -5f), new Vector2(620f, 320f));
            ActionButton("Controls Back", controlsPanel.transform, "뒤로", -255f, ShowSettings, 600f);
            overlay.SetActive(false);
        }

        private void ChangeVolume(float amount)
        {
            AudioListener.volume = Mathf.Clamp01(AudioListener.volume + amount);
            PlayerPrefs.SetFloat("AlmostDelivered.MasterVolume.v1", AudioListener.volume);
            PlayerPrefs.Save();
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            if (volumeLabel != null) volumeLabel.text = "마스터 음량  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
        }

        private void Heading(Transform parent, string value, float y)
        {
            var text = Label(value, parent, value, 48, Color.white,
                new Vector2(0f, y), new Vector2(590f, 75f));
            text.fontStyle = FontStyle.Bold;
        }

        private Button ActionButton(string name, Transform parent, string value, float y,
            UnityEngine.Events.UnityAction action, float width = 500f, float x = 0f)
        {
            var image = Panel(name, parent, ButtonColor, new Vector2(x, y), new Vector2(width, 70f));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            var text = Label("Label", image.transform, value, 27, Color.white,
                Vector2.zero, new Vector2(width - 20f, 64f));
            text.raycastTarget = false;
            return button;
        }

        private Image Panel(string name, Transform parent, Color color, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            Place(image.rectTransform, position, size);
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color,
            Vector2 position, Vector2 dimensions)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(15, size / 2);
            text.resizeTextMaxSize = size;
            Place(text.rectTransform, position, dimensions);
            return text;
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
}

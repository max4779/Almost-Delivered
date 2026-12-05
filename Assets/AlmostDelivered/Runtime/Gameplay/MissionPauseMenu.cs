using AlmostDelivered.Frontend;
using AlmostDelivered.Networking;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlmostDelivered.Gameplay
{
    /// <summary>Mission ESC menu. Solo play pauses; co-op players keep their own input lock.</summary>
    public sealed class MissionPauseMenu : MonoBehaviour
    {
        private GameObject overlay;
        private GameObject mainPanel;
        private GameObject settingsPanel;
        private GameObject audioPanel;
        private GameObject displayPanel;
        private GameObject controlsPanel;
        private KeyBindingSettingsView keyBindings;
        private Text volumeLabel;
        private DisplaySettingsView displaySettingsView;
        private Font font;
        private int openedFrame = -1;
        private int escapeHandledFrame = -1;
        private bool pausedSimulation;

        public static MissionPauseMenu Instance { get; private set; }
        public bool IsOpen => overlay != null && overlay.activeSelf;
        public bool HandledEscapeThisFrame => escapeHandledFrame == Time.frameCount;

        public static MissionPauseMenu EnsureForScene()
        {
            var canvas = FindObjectOfType<MissionHud>()?.GetComponent<Canvas>();
            if (canvas == null) return null;
            if (EventSystem.current == null)
                new GameObject("Mission Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            var menu = canvas.GetComponent<MissionPauseMenu>() ?? canvas.gameObject.AddComponent<MissionPauseMenu>();
            if (menu.overlay == null) menu.Build();
            return menu;
        }

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            RestoreSimulation();
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (overlay == null) return;
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
            openedFrame = escapeHandledFrame = Time.frameCount;
            if (!pausedSimulation && (!NetworkSession.IsConnected || NetworkSession.Instance.PartySize <= 1))
            {
                MissionSimulationPause.Acquire(this);
                pausedSimulation = true;
            }
            ShowMain();
        }

        public void Close()
        {
            if (overlay != null) overlay.SetActive(false);
            RestoreSimulation();
        }

        private void RestoreSimulation()
        {
            if (!pausedSimulation) return;
            MissionSimulationPause.Release(this);
            pausedSimulation = false;
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame || !Input.GetKeyDown(KeyCode.Escape)) return;
            if (keyBindings != null && keyBindings.ConsumesEscape) return;
            escapeHandledFrame = Time.frameCount;
            if (audioPanel.activeSelf || displayPanel.activeSelf || controlsPanel.activeSelf)
                ShowSettings();
            else if (settingsPanel.activeSelf) ShowMain();
            else Close();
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
            mainPanel.SetActive(panel == mainPanel);
            settingsPanel.SetActive(panel == settingsPanel);
            audioPanel.SetActive(panel == audioPanel);
            displayPanel.SetActive(panel == displayPanel);
            controlsPanel.SetActive(panel == controlsPanel);
        }

        private void Build()
        {
            font = GetComponentInChildren<Text>(true)?.font ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            overlay = Panel("Mission Pause Overlay", transform, new Color(0f, .012f, .018f, .83f),
                Vector2.zero, new Vector2(1920f, 1080f)).gameObject;
            var rect = overlay.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            mainPanel = Panel("Mission Pause Main", overlay.transform,
                new Color(.02f, .04f, .05f, .97f), Vector2.zero, new Vector2(650f, 510f)).gameObject;
            Label("Pause Title", mainPanel.transform, "임무 메뉴", 46, 185f, 600f);
            Button("Resume Mission", mainPanel.transform, "게임 재개", 75f, Close);
            Button("Mission Settings", mainPanel.transform, "설정", -20f, ShowSettings);
            Button("Forfeit Mission", mainPanel.transform, "미션 포기", -125f, ForfeitMission);

            settingsPanel = Panel("Mission Settings Panel", overlay.transform,
                new Color(.02f, .04f, .05f, .97f), Vector2.zero, new Vector2(760f, 700f)).gameObject;
            Label("Settings Title", settingsPanel.transform, "설정", 46, 270f, 680f);
            Button("Audio Category", settingsPanel.transform, "음량", 145f, ShowAudio, 0f, 600f);
            Button("Display Category", settingsPanel.transform, "화면", 35f, ShowDisplay, 0f, 600f);
            Button("Controls Category", settingsPanel.transform, "키 설정", -75f,
                () => Show(controlsPanel), 0f, 600f);
            Button("Settings Back", settingsPanel.transform, "뒤로", -250f, ShowMain, 0f, 600f);

            audioPanel = Panel("Mission Audio Panel", overlay.transform,
                new Color(.02f, .04f, .05f, .97f), Vector2.zero, new Vector2(760f, 620f)).gameObject;
            Label("Audio Title", audioPanel.transform, "음량", 46, 240f, 680f);
            volumeLabel = Label("Master Volume", audioPanel.transform, "", 27, 115f, 650f);
            Button("Volume Down", audioPanel.transform, "음량 −", 20f,
                () => ChangeVolume(-.1f), -145f, 250f);
            Button("Volume Up", audioPanel.transform, "음량 +", 20f,
                () => ChangeVolume(.1f), 145f, 250f);
            Button("Audio Back", audioPanel.transform, "뒤로", -235f, ShowSettings, 0f, 600f);

            displayPanel = Panel("Mission Display Panel", overlay.transform,
                new Color(.02f, .04f, .05f, .97f), Vector2.zero, new Vector2(760f, 740f)).gameObject;
            Label("Display Title", displayPanel.transform, "화면", 46, 290f, 680f);
            displaySettingsView = DisplaySettingsView.Create(displayPanel.transform, font,
                new Vector2(0f, 5f), new Vector2(660f, 330f));
            Button("Display Back", displayPanel.transform, "뒤로", -285f, ShowSettings, 0f, 600f);

            controlsPanel = Panel("Mission Controls Panel", overlay.transform,
                new Color(.02f, .04f, .05f, .97f), Vector2.zero, new Vector2(760f, 700f)).gameObject;
            Label("Controls Title", controlsPanel.transform, "키 설정", 46, 270f, 680f);
            keyBindings = KeyBindingSettingsView.Create(controlsPanel.transform, font,
                new Vector2(0f, -5f), new Vector2(620f, 320f));
            Button("Controls Back", controlsPanel.transform, "뒤로", -255f, ShowSettings, 0f, 600f);
            overlay.SetActive(false);
        }

        private void ForfeitMission()
        {
            Close();
            GameSceneFlow.LoadDepartureHub();
        }

        private void ChangeVolume(float delta)
        {
            AudioListener.volume = Mathf.Clamp01(AudioListener.volume + delta);
            PlayerPrefs.SetFloat("AlmostDelivered.MasterVolume.v1", AudioListener.volume);
            PlayerPrefs.Save();
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            volumeLabel.text = "마스터 음량  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
        }

        private UnityEngine.UI.Button Button(string name, Transform parent, string value, float y,
            UnityEngine.Events.UnityAction onClick, float x = 0f, float width = 500f)
        {
            var image = Panel(name, parent, new Color(.1f, .19f, .23f),
                new Vector2(x, y), new Vector2(width, 70f));
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Label("Label", image.transform, value, 27, 0f, width - 20f).raycastTarget = false;
            return button;
        }

        private Text Label(string name, Transform parent, string value, int size, float y, float width)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), new Vector2(0f, y), new Vector2(width, 60f));
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.text = value;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private static Image Panel(string name, Transform parent, Color color,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), position, size);
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}

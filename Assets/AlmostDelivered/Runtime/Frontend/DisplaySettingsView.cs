using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Common dropdown controls for display mode and resolution.</summary>
    public sealed class DisplaySettingsView : MonoBehaviour
    {
        private Font font;
        private Text currentLabel;
        private Dropdown modeDropdown;
        private Dropdown resolutionDropdown;
        private Text status;
        private List<Vector2Int> resolutions;

        public static DisplaySettingsView Create(Transform parent, Font sharedFont,
            Vector2 position, Vector2 size)
        {
            var root = new GameObject("Display Selectors", typeof(RectTransform), typeof(DisplaySettingsView));
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            Place(rect, position, size);
            var view = root.GetComponent<DisplaySettingsView>();
            view.Build(sharedFont);
            return view;
        }

        private void OnEnable()
        {
            if (modeDropdown != null) RefreshFromSaved();
        }

        private void Update()
        {
            if (currentLabel != null) RefreshCurrentLabel();
        }

        public void RefreshFromSaved()
        {
            resolutions = DisplayModeSettings.AvailableResolutions();
            modeDropdown.SetValueWithoutNotify((int)DisplayModeSettings.Selected);
            modeDropdown.RefreshShownValue();
            var labels = new List<string>(resolutions.Count);
            foreach (var resolution in resolutions)
                labels.Add(resolution.x + " × " + resolution.y);
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(labels);
            var index = resolutions.IndexOf(DisplayModeSettings.SelectedResolution);
            resolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
            resolutionDropdown.RefreshShownValue();
            RefreshCurrentLabel();
            status.text = "선택 후 적용을 누르세요";
        }

        private void Build(Font sharedFont)
        {
            font = sharedFont != null ? sharedFont : Resources.GetBuiltinResource<Font>("Arial.ttf");
            currentLabel = Label("Current Display Setting", "", new Vector2(0f, 135f),
                new Vector2(650f, 40f), 21, TextAnchor.MiddleCenter);
            Label("Display Mode Heading", "화면 모드", new Vector2(-245f, 65f),
                new Vector2(155f, 54f), 25, TextAnchor.MiddleLeft);
            modeDropdown = MakeDropdown("Mode Dropdown", 65f);
            modeDropdown.AddOptions(new List<string>
            {
                DisplayModeSettings.DisplayName(GameDisplayMode.Borderless),
                DisplayModeSettings.DisplayName(GameDisplayMode.Windowed),
                DisplayModeSettings.DisplayName(GameDisplayMode.Fullscreen)
            });
            Label("Resolution Heading", "해상도", new Vector2(-245f, -15f),
                new Vector2(155f, 54f), 25, TextAnchor.MiddleLeft);
            resolutionDropdown = MakeDropdown("Resolution Dropdown", -15f);
            MakeButton("Apply Display", "적용", new Vector2(0f, -96f),
                new Vector2(310f, 58f), Apply);
            status = Label("Display Status", "", new Vector2(0f, -145f),
                new Vector2(650f, 34f), 19, TextAnchor.MiddleCenter);
            modeDropdown.onValueChanged.AddListener(_ => MarkPending());
            resolutionDropdown.onValueChanged.AddListener(_ => MarkPending());
            RefreshFromSaved();
        }

        private Dropdown MakeDropdown(string name, float y)
        {
            var go = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(transform, false);
            Place(go.GetComponent<RectTransform>(), new Vector2(86f, y), new Vector2(370f, 58f));
            var dropdown = go.GetComponent<Dropdown>();
            dropdown.ClearOptions();
            var image = go.GetComponent<Image>();
            image.type = Image.Type.Simple;
            image.color = new Color(.12f, .24f, .28f, 1f);
            dropdown.captionText.font = font;
            dropdown.captionText.fontSize = 23;
            dropdown.captionText.color = Color.white;
            dropdown.captionText.resizeTextForBestFit = true;
            dropdown.captionText.resizeTextMinSize = 16;
            dropdown.captionText.resizeTextMaxSize = 23;
            dropdown.itemText.font = font;
            dropdown.itemText.fontSize = 21;
            dropdown.itemText.color = Color.white;
            dropdown.itemText.resizeTextForBestFit = true;
            dropdown.itemText.resizeTextMinSize = 16;
            dropdown.itemText.resizeTextMaxSize = 21;
            var template = dropdown.template;
            template.sizeDelta = new Vector2(0f, 210f);
            var templateImage = template.GetComponent<Image>();
            templateImage.type = Image.Type.Simple;
            templateImage.color = new Color(.04f, .11f, .14f, 1f);
            var viewportImage = template.Find("Viewport").GetComponent<Image>();
            viewportImage.type = Image.Type.Simple;
            viewportImage.color = Color.white;
            var item = template.Find("Viewport/Content/Item") as RectTransform;
            item.sizeDelta = new Vector2(0f, 42f);
            var itemBackground = item.Find("Item Background").GetComponent<Image>();
            itemBackground.color = new Color(.1f, .2f, .24f, 1f);
            template.Find("Viewport/Content/Item/Item Checkmark").GetComponent<Image>().color =
                new Color(.35f, .9f, .95f, 1f);
            var arrow = go.transform.Find("Arrow").GetComponent<Image>();
            arrow.enabled = false;
            Label("Dropdown Arrow", "▼", new Vector2(160f, 0f), new Vector2(40f, 45f),
                20, TextAnchor.MiddleCenter, go.transform);
            return dropdown;
        }

        private void MarkPending()
        {
            status.text = "변경 사항을 적용하려면 적용을 누르세요";
        }

        private void Apply()
        {
            if (resolutions == null || resolutions.Count == 0) return;
            DisplayModeSettings.SaveSelection((GameDisplayMode)modeDropdown.value,
                resolutions[resolutionDropdown.value]);
            RefreshCurrentLabel();
            status.text = Application.isEditor
                ? "선택값 저장됨 · 실행 파일에서 적용하세요"
                : "화면 설정을 적용했습니다";
        }

        private void RefreshCurrentLabel()
        {
            currentLabel.text = "현재 실행: " +
                DisplayModeSettings.DisplayName(DisplayModeSettings.FromUnityMode(Screen.fullScreenMode)) +
                "  ·  " + Screen.width + " × " + Screen.height;
        }

        private Button MakeButton(string name, string value, Vector2 position, Vector2 size,
            UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            Place(go.GetComponent<RectTransform>(), position, size);
            var image = go.GetComponent<Image>();
            image.color = new Color(.12f, .24f, .28f, 1f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            Label("Value", value, Vector2.zero, size - new Vector2(10f, 4f),
                23, TextAnchor.MiddleCenter, go.transform);
            return button;
        }

        private Text Label(string name, string value, Vector2 position, Vector2 size,
            int fontSize, TextAnchor alignment, Transform owner = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(owner != null ? owner : transform, false);
            Place(go.GetComponent<RectTransform>(), position, size);
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.text = value;
            label.alignment = alignment;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = fontSize;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Reusable keyboard binding editor for title, hub and mission settings.</summary>
    public sealed class KeyBindingSettingsView : MonoBehaviour
    {
        private static readonly PlayerAction[] Actions =
            { PlayerAction.Sprint, PlayerAction.Roll, PlayerAction.Heal };
        private static readonly string[] Names = { "달리기", "구르기", "응급 주사" };
        private readonly Text[] keyLabels = new Text[3];
        private Text status;
        private PlayerAction? awaiting;
        private int captureFrame;
        private int cancelledFrame = -1;
        private Font font;

        public bool IsCapturing => awaiting.HasValue;
        public bool ConsumesEscape => IsCapturing || cancelledFrame == Time.frameCount;

        public static KeyBindingSettingsView Create(Transform parent, Font sharedFont,
            Vector2 position, Vector2 size)
        {
            var root = new GameObject("Key Bindings", typeof(RectTransform), typeof(KeyBindingSettingsView));
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var view = root.GetComponent<KeyBindingSettingsView>();
            view.Build(sharedFont);
            return view;
        }

        public void CancelCapture()
        {
            awaiting = null;
            if (status != null) status.text = "키 버튼을 누른 뒤 새 키를 입력하세요";
            Refresh();
        }

        private void OnDisable() => CancelCapture();

        private void Build(Font sharedFont)
        {
            font = sharedFont != null ? sharedFont : Resources.GetBuiltinResource<Font>("Arial.ttf");
            var rect = (RectTransform)transform;
            var width = rect.sizeDelta.x;
            MakeText("Key Heading", "조작 키", new Vector2(-width * .25f, 116f),
                new Vector2(width * .45f, 40f), 27, TextAnchor.MiddleLeft);
            for (var i = 0; i < Actions.Length; i++)
            {
                var index = i;
                var y = 60f - i * 63f;
                MakeText(Names[i], Names[i], new Vector2(-width * .25f, y),
                    new Vector2(width * .42f, 45f), 24, TextAnchor.MiddleLeft);
                var buttonObject = new GameObject(Names[i] + " Key", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(transform, false);
                Place(buttonObject.GetComponent<RectTransform>(),
                    new Vector2(width * .22f, y), new Vector2(width * .43f, 48f));
                var image = buttonObject.GetComponent<Image>();
                image.color = new Color(.13f, .27f, .31f, 1f);
                var button = buttonObject.GetComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => BeginCapture(Actions[index]));
                keyLabels[i] = MakeText("Key Value", "", Vector2.zero,
                    new Vector2(width * .4f, 43f), 23, TextAnchor.MiddleCenter,
                    buttonObject.transform);
            }
            status = MakeText("Key Status", "", new Vector2(0f, -130f),
                new Vector2(width, 38f), 18, TextAnchor.MiddleCenter);
            CancelCapture();
        }

        private void BeginCapture(PlayerAction action)
        {
            awaiting = action;
            captureFrame = Time.frameCount;
            status.text = Names[Array.IndexOf(Actions, action)] + " : 새 키 입력 · ESC 취소";
            Refresh();
        }

        private void Update()
        {
            if (!awaiting.HasValue || Time.frameCount == captureFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                cancelledFrame = Time.frameCount;
                CancelCapture();
                return;
            }
            if (!Input.anyKeyDown) return;
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.None || (int)key >= (int)KeyCode.Mouse0 || !Input.GetKeyDown(key))
                    continue;
                if (PlayerInputBindings.TrySetKey(awaiting.Value, key))
                {
                    CancelCapture();
                    status.text = "키 설정을 저장했습니다";
                }
                else status.text = "사용 중이거나 예약된 키입니다. 다른 키를 누르세요";
                return;
            }
        }

        private void Refresh()
        {
            for (var i = 0; i < Actions.Length; i++)
                if (keyLabels[i] != null)
                    keyLabels[i].text = awaiting == Actions[i] ? "입력 대기..." :
                        PlayerInputBindings.DisplayName(Actions[i]);
        }

        private Text MakeText(string name, string value, Vector2 position, Vector2 size,
            int fontSize, TextAnchor alignment, Transform owner = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(owner != null ? owner : transform, false);
            Place(go.GetComponent<RectTransform>(), position, size);
            var label = go.GetComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.alignment = alignment;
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

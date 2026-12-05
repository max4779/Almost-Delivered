using AlmostDelivered.Gameplay.Support;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Isolated 3D cargo loadout preview shown on the hub equipment screen.</summary>
    public sealed class HubCargoLoadoutPreview : MonoBehaviour
    {
        private const int PreviewLayer = 29;
        private GameObject stage;
        private GameObject cargo;
        private GameObject previewPanel;
        private readonly GameObject[] mounts = new GameObject[2];
        private GameObject shieldShell;
        private GameObject personalShieldStand;
        private GameObject fuelPack;
        private Material fuelMaterial;
        private Camera previewCamera;
        private RenderTexture texture;
        private Text countLabel;
        private bool visible;

        public void Configure(RectTransform menu)
        {
            if (menu == null || stage != null) return;
            var source = GameObject.Find("Cargo Cosmetic Preview")?.transform.Find("VisualRoot");
            if (source == null) return;
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var panel = new GameObject("Cargo Loadout Preview", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(menu.parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-24f, 24f);
            rect.sizeDelta = new Vector2(500f, 335f);
            panel.GetComponent<Image>().color = new Color(.018f, .04f, .055f, .92f);
            previewPanel = panel;

            var heading = Label("Cargo Preview Heading", panel.transform, font,
                "화물 출격 구성", 26, TextAnchor.MiddleCenter);
            Place(heading.rectTransform, new Vector2(0f, 144f), new Vector2(480f, 40f));
            var viewport = new GameObject("Rotatable Cargo", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(RawImage), typeof(HubCargoPreviewDrag));
            viewport.transform.SetParent(panel.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            Place(viewportRect, new Vector2(0f, 15f), new Vector2(470f, 215f));
            viewport.GetComponent<HubCargoPreviewDrag>().Configure(this);
            countLabel = Label("Cargo Preview Count", panel.transform, font,
                string.Empty, 20, TextAnchor.MiddleCenter);
            Place(countLabel.rectTransform, new Vector2(0f, -118f), new Vector2(480f, 34f));
            var hint = Label("Cargo Preview Hint", panel.transform, font,
                "드래그해서 회전 · 이번 임무의 화물 장비", 18,
                TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0f, -148f), new Vector2(480f, 30f));

            stage = new GameObject("Cargo Loadout Preview Stage");
            stage.transform.position = new Vector3(11000f, 0f, 11000f);
            cargo = new GameObject("Cargo Preview Model");
            cargo.transform.SetParent(stage.transform, false);
            var visual = Instantiate(source.gameObject, cargo.transform);
            visual.name = "VisualRoot";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(1.18f, 1f, 1.1f);
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            for (var index = 0; index < mounts.Length; index++)
            {
                var mount = new GameObject("Cargo Turret Mount " + index, typeof(AutoTurret));
                mount.transform.SetParent(AutoTurret.CargoMountParent(cargo.transform), false);
                mount.transform.localPosition = AutoTurret.CargoMountLocalPosition(index);
                mount.transform.localScale = Vector3.one * AutoTurret.CargoMountScale;
                var turret = mount.GetComponent<AutoTurret>();
                turret.Configure("preview", null, 600f, 1f);
                turret.enabled = false;
                mounts[index] = mount;
            }
            shieldShell = new GameObject("Cargo Shield Preview", typeof(CargoShieldBubbleView));
            shieldShell.transform.SetParent(cargo.transform, false);
            shieldShell.GetComponent<CargoShieldBubbleView>().Configure(null, true);
            personalShieldStand = new GameObject("Personal Shield Preview",
                typeof(CargoShieldBubbleView));
            personalShieldStand.transform.SetParent(stage.transform, false);
            personalShieldStand.transform.localPosition = new Vector3(-2.55f, .1f, 0f);
            personalShieldStand.transform.localScale = Vector3.one * .45f;
            personalShieldStand.GetComponent<CargoShieldBubbleView>().Configure(null, true);
            var playerSource = GameObject.Find("Player")?.transform.Find("VisualRoot");
            if (playerSource != null)
            {
                var personalFigure = Instantiate(playerSource.gameObject,
                    personalShieldStand.transform);
                personalFigure.name = "Personal Shield Figure";
                personalFigure.transform.localPosition = Vector3.zero;
                personalFigure.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                personalFigure.transform.localScale = Vector3.one;
                foreach (var behaviour in personalFigure.GetComponentsInChildren<MonoBehaviour>(true))
                    behaviour.enabled = false;
                foreach (var collider in personalFigure.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
            }
            fuelPack = new GameObject("Fuel Pack Preview");
            fuelPack.transform.SetParent(cargo.transform, false);
            fuelMaterial = new Material(Shader.Find("Standard"));
            fuelMaterial.color = new Color(.9f, .45f, .11f);
            for (var side = -1; side <= 1; side += 2)
            {
                var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tank.name = "Fuel Tank";
                tank.transform.SetParent(fuelPack.transform, false);
                tank.transform.localPosition = new Vector3(side * .75f, 1.65f, -1f);
                tank.transform.localScale = new Vector3(.25f, .45f, .25f);
                tank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tank.GetComponent<Renderer>().sharedMaterial = fuelMaterial;
                var collider = tank.GetComponent<Collider>();
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            SetLayer(stage.transform, PreviewLayer);
            var lamp = new GameObject("Cargo Preview Light", typeof(Light));
            lamp.transform.SetParent(stage.transform, false);
            lamp.transform.localPosition = new Vector3(2f, 5f, 3f);
            var light = lamp.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 15f;
            light.intensity = 2.2f;
            light.cullingMask = 1 << PreviewLayer;

            texture = new RenderTexture(800, 400, 16, RenderTextureFormat.ARGB32)
            {
                name = "Cargo Loadout Render",
                hideFlags = HideFlags.DontSave
            };
            texture.Create();
            var cameraObject = new GameObject("Cargo Loadout Camera", typeof(Camera));
            previewCamera = cameraObject.GetComponent<Camera>();
            previewCamera.transform.position = stage.transform.position + new Vector3(4.6f, 3.5f, 5.8f);
            previewCamera.transform.LookAt(stage.transform.position + new Vector3(0f, 1.55f, 0f));
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = 2.7f;
            previewCamera.nearClipPlane = .1f;
            previewCamera.farClipPlane = 30f;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(.023f, .05f, .063f);
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.targetTexture = texture;
            previewCamera.enabled = false;
            viewport.GetComponent<RawImage>().texture = texture;
            Refresh(0, 0, false);
            previewPanel.SetActive(false);

            var dragArea = new GameObject("World Cargo Rotation Area", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(HubCargoPreviewDrag));
            dragArea.transform.SetParent(menu.parent, false);
            var dragRect = dragArea.GetComponent<RectTransform>();
            dragRect.anchorMin = new Vector2(.5f, 0f);
            dragRect.anchorMax = Vector2.one;
            dragRect.offsetMin = dragRect.offsetMax = Vector2.zero;
            dragArea.GetComponent<Image>().color = Color.clear;
            dragArea.GetComponent<HubCargoPreviewDrag>().Configure(this);
        }

        public void SetWorldDisplay(bool show)
        {
            if (stage == null) return;
            stage.transform.position = show
                ? new Vector3(9f, .42f, -8.9f)
                : new Vector3(11000f, 0f, 11000f);
            cargo.transform.localScale = Vector3.one * (show ? 1.17f : 1f);
            if (show) cargo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayer(stage.transform, PreviewLayer);
            if (previewPanel != null) previewPanel.SetActive(false);
        }

        public void Refresh(int preparedTurrets, int preparedCargoShields, bool preparedFuelPack)
            => Refresh(preparedTurrets, preparedCargoShields, preparedFuelPack, 0);

        public void Refresh(int preparedTurrets, int preparedCargoShields, bool preparedFuelPack,
            int preparedPersonalShields)
        {
            for (var index = 0; index < mounts.Length; index++)
                if (mounts[index] != null) mounts[index].SetActive(index < preparedTurrets);
            if (shieldShell != null) shieldShell.SetActive(preparedCargoShields > 0);
            if (fuelPack != null) fuelPack.SetActive(preparedFuelPack);
            if (personalShieldStand != null) personalShieldStand.SetActive(preparedPersonalShields > 0);
            if (countLabel != null)
                countLabel.text = $"화물 포탑 {preparedTurrets}/2  ·  방어막 {preparedCargoShields}/1" +
                    (preparedFuelPack ? "  ·  연료 팩 장착" : string.Empty);
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (previewCamera != null) previewCamera.enabled = false;
        }

        public void Rotate(float horizontalDelta)
        {
            if (visible && cargo != null)
                cargo.transform.Rotate(Vector3.up, -horizontalDelta * .6f, Space.World);
        }

        private void OnDestroy()
        {
            if (previewCamera != null) Destroy(previewCamera.gameObject);
            if (stage != null) Destroy(stage);
            if (fuelMaterial != null) Destroy(fuelMaterial);
            if (texture == null) return;
            texture.Release();
            Destroy(texture);
        }

        private static Text Label(string name, Transform parent, Font font, string value,
            int size, TextAnchor alignment)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.alignment = alignment;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetLayer(Transform parent, int layer)
        {
            parent.gameObject.layer = layer;
            foreach (Transform child in parent) SetLayer(child, layer);
        }
    }

    public sealed class HubCargoPreviewDrag : MonoBehaviour, IDragHandler
    {
        private HubCargoLoadoutPreview owner;
        public void Configure(HubCargoLoadoutPreview preview) => owner = preview;
        public void OnDrag(PointerEventData eventData) => owner?.Rotate(eventData.delta.x);
    }
}

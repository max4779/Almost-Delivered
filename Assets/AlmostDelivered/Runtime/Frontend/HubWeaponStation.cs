using AlmostDelivered.Gameplay.Support;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    [RequireComponent(typeof(Collider))]
    public sealed class HubWeaponStation : MonoBehaviour
    {
        [SerializeField] private TextMesh prompt;
        [SerializeField] private TextMesh selectionLabel;
        [SerializeField] private GameObject selectionPanel;
        [SerializeField] private Text menuSelection;
        [SerializeField] private Image rangedCard;
        [SerializeField] private Image revolverCard;
        [SerializeField] private Image meleeCard;
        [SerializeField] private GameObject cargoPanel;
        private HubPlayerController occupant;
        private HubPlayerController cargoOccupant;
        private PlayerSupportWallet wallet;
        private PlayerTraitProfile profile;
        private Button supplyButton;
        private Button supplyMinusButton;
        private Text supplyButtonText;
        private readonly Button[] supportButtons = new Button[3];
        private readonly Button[] supportMinusButtons = new Button[3];
        private readonly Text[] supportLabels = new Text[3];
        private SupportAbilityDefinition[] supportDefinitions;
        private HubCargoLoadoutPreview cargoPreview;
        private Camera cargoInspectionCamera;
        private int cargoPreviousCullingMask;
        private CameraClearFlags cargoPreviousClearFlags;
        private Color cargoPreviousBackground;
        private Button purchaseButton;
        private Text purchaseButtonText;
        private int pendingTurrets;
        private int pendingShields;
        private int pendingCargoShields;
        private bool pendingFuelPack;
        private QuarterViewCamera stationCamera;
        private GameObject shopSign;
        private GameObject[] coveredHud;
        private bool[] coveredHudWasVisible;
        public static readonly Vector3 ShopViewFocus = new Vector3(13.1f, 1.9f, 3.5f);
        public static readonly Vector3 ShopViewOffset = new Vector3(-7.5f, 3.1f, 0f);
        public const float ShopViewSize = 3.9f;
        public static readonly Vector3 CargoViewFocus = new Vector3(11.9f, 1.7f, -8.9f);
        public static readonly Vector3 CargoViewOffset = new Vector3(0f, 3.1f, 7.5f);
        public const float CargoViewSize = 4.2f;

        public bool CanSelect
        {
            get
            {
                if (occupant == null) return false;
                var area = GetComponent<Collider>().bounds;
                var position = occupant.transform.position;
                return position.x >= area.min.x && position.x <= area.max.x &&
                       position.z >= area.min.z && position.z <= area.max.z;
            }
        }
        public bool IsMenuOpen => selectionPanel != null && selectionPanel.activeSelf;
        public bool IsCargoMenuOpen => cargoPanel != null && cargoPanel.activeSelf;

        public void Configure(TextMesh promptText, TextMesh currentSelection)
        {
            prompt = promptText;
            selectionLabel = currentSelection;
            Refresh();
        }

        public void ConfigureMenu(GameObject panel, Text currentSelection, Image rangedImage, Image revolverImage, Image meleeImage)
        {
            selectionPanel = panel;
            menuSelection = currentSelection;
            rangedCard = rangedImage;
            revolverCard = revolverImage;
            meleeCard = meleeImage;
            LayoutWeaponMenu();
            CloseMenu();
            Refresh();
        }

        public void ConfigureCargoMenu(GameObject panel)
        {
            cargoPanel = panel;
            BuildSupplyButton();
            CloseCargoMenu();
        }

        public void ConfigureMenu(GameObject panel, Text currentSelection, Image rangedImage, Image meleeImage) =>
            ConfigureMenu(panel, currentSelection, rangedImage, null, meleeImage);

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            LayoutWeaponMenu();
            BuildSupplyButton();
            Refresh();
        }

        private void Start()
        {
            BuildSupplyButton();
            var menu = cargoPanel != null
                ? cargoPanel.transform.Find("Cargo Preparation Menu") as RectTransform : null;
            if (menu == null) return;
            cargoPreview = GetComponent<HubCargoLoadoutPreview>();
            if (cargoPreview == null) cargoPreview = gameObject.AddComponent<HubCargoLoadoutPreview>();
            cargoPreview.Configure(menu);
            cargoPreview.Refresh(profile?.Progress?.preparedTurrets ?? 0,
                profile?.Progress?.preparedCargoShields ?? 0,
                profile?.Progress?.preparedFuelPack ?? false);
        }

        private void Update()
        {
            if (prompt != null && prompt.gameObject.activeSelf != (CanSelect && !IsMenuOpen))
                prompt.gameObject.SetActive(CanSelect && !IsMenuOpen);
            if (IsMenuOpen && Input.GetKeyDown(KeyCode.Escape))
                CloseMenu();
            else if (CanSelect && occupant != null && !occupant.IsInputLocked &&
                     !IsMenuOpen && Input.GetKeyDown(KeyCode.E))
                OpenMenu();
        }

        public bool OpenMenu()
        {
            if (!CanSelect || selectionPanel == null || IsMenuOpen) return false;
            profile = occupant.GetComponent<PlayerTraitProfile>();
            var accountId = profile?.AccountId;
            if (string.IsNullOrWhiteSpace(accountId)) return false;
            wallet = new PlayerSupportWallet(accountId, new ProfileSupportStore(profile));
            profile.Changed += OnProfileChanged;
            selectionPanel.SetActive(true);
            selectionPanel.transform.SetAsLastSibling();
            SetHubHudCovered(true);
            if (stationCamera == null && Camera.main != null)
                stationCamera = Camera.main.GetComponent<QuarterViewCamera>();
            stationCamera?.ShowStationView(ShopViewFocus, ShopViewOffset, ShopViewSize);
            if (shopSign == null && transform.parent != null)
                shopSign = transform.parent.Find("장비 보관소")?.gameObject;
            if (shopSign != null) shopSign.SetActive(false);
            if (selectionLabel != null) selectionLabel.gameObject.SetActive(false);
            occupant.SetInputLocked(true);
            Refresh();
            return true;
        }

        public void CloseMenu()
        {
            if (profile != null) profile.Changed -= OnProfileChanged;
            stationCamera?.HideStationView();
            if (shopSign != null) shopSign.SetActive(true);
            if (selectionLabel != null) selectionLabel.gameObject.SetActive(true);
            profile = null;
            if (selectionPanel != null) selectionPanel.SetActive(false);
            SetHubHudCovered(false);
            if (occupant != null) occupant.SetInputLocked(false);
            Refresh();
        }

        public bool Select(PlayerWeaponType weapon)
        {
            if (!CanSelect || !IsMenuOpen) return false;
            PlayerWeaponLoadout.Select(weapon);
            occupant.SetWeaponType(weapon);
            Refresh();
            return true;
        }

        public void SelectRanged() => Select(PlayerWeaponType.Ranged);
        public void SelectAutomaticRifle() => Select(PlayerWeaponType.AutomaticRifle);
        public void SelectRevolver() => Select(PlayerWeaponType.Revolver);
        public void SelectMelee() => Select(PlayerWeaponType.Melee);

        public void OpenTraitMenu()
        {
            if (!IsMenuOpen || occupant == null) return;
            var traitMenu = selectionPanel.GetComponentInParent<HubTraitMenu>();
            CloseMenu();
            traitMenu?.Open();
        }

        public void ShowTraitView()
        {
            SetHubHudCovered(true);
            if (stationCamera == null && Camera.main != null)
                stationCamera = Camera.main.GetComponent<QuarterViewCamera>();
            stationCamera?.ShowStationView(ShopViewFocus, ShopViewOffset, ShopViewSize);
            if (shopSign != null) shopSign.SetActive(false);
            if (selectionLabel != null) selectionLabel.gameObject.SetActive(false);
        }

        public void HideTraitView()
        {
            stationCamera?.HideStationView();
            if (shopSign != null) shopSign.SetActive(true);
            if (selectionLabel != null) selectionLabel.gameObject.SetActive(true);
            SetHubHudCovered(false);
        }

        public void CoverHubHud() => SetHubHudCovered(true);
        public void RestoreHubHud() => SetHubHudCovered(false);

        public bool OpenCargoMenu(HubPlayerController player)
        {
            if (player == null || player.IsInputLocked || cargoPanel == null || IsCargoMenuOpen ||
                player.GetComponent<PlayerTraitProfile>()?.IsLocalOwner != true) return false;
            var localProfile = player.GetComponent<PlayerTraitProfile>();
            if (string.IsNullOrWhiteSpace(localProfile.AccountId)) return false;
            cargoOccupant = player;
            profile = localProfile;
            wallet = new PlayerSupportWallet(profile.AccountId, new ProfileSupportStore(profile));
            pendingTurrets = pendingShields = pendingCargoShields = 0;
            pendingFuelPack = false;
            profile.Changed += OnProfileChanged;
            cargoPanel.SetActive(true);
            SetCargoInspectionView(true);
            cargoPreview?.SetWorldDisplay(true);
            cargoPanel.transform.SetAsLastSibling();
            SetHubHudCovered(true);
            cargoPreview?.SetVisible(true);
            if (stationCamera == null && Camera.main != null)
                stationCamera = Camera.main.GetComponent<QuarterViewCamera>();
            SetCargoCameraIsolation(Camera.main, true);
            stationCamera?.ShowStationView(CargoViewFocus, CargoViewOffset, CargoViewSize);
            cargoOccupant.SetInputLocked(true);
            Refresh();
            return true;
        }

        public void CloseCargoMenu()
        {
            if (!IsCargoMenuOpen) return;
            if (profile != null) profile.Changed -= OnProfileChanged;
            pendingTurrets = pendingShields = pendingCargoShields = 0;
            pendingFuelPack = false;
            cargoPreview?.SetVisible(false);
            cargoPreview?.SetWorldDisplay(false);
            SetCargoCameraIsolation(null, false);
            cargoPanel.SetActive(false);
            SetCargoInspectionView(false);
            stationCamera?.HideStationView();
            SetHubHudCovered(false);
            if (cargoOccupant != null) cargoOccupant.SetInputLocked(false);
            cargoOccupant = null;
            profile = null;
            Refresh();
        }

        public void SetCargoInspectionView(bool active)
        {
            var service = GameObject.Find("Departure Hub")?.transform
                .Find("Stations/Crew Access Door/Cargo Service Visual");
            if (service == null) return;
            var wallLight = service.parent.Find("Crew Door Light");
            if (wallLight != null) wallLight.gameObject.SetActive(!active);
            foreach (Transform child in service)
                if (child.name != "Service Floor" && child.name != "Cargo Service Light")
                    child.gameObject.SetActive(!active);
            var sample = service.Find("Cargo Service Sample");
            if (sample != null) sample.localScale = Vector3.one * .7f;
            var floor = service.Find("Service Floor");
            if (floor != null)
            {
                floor.gameObject.layer = active ? 29 : 0;
                floor.localScale = active ? new Vector3(8f, .26f, 3.8f)
                    : new Vector3(5f, .26f, 2.8f);
            }
        }

        public void SetCargoCameraIsolation(Camera camera, bool active)
        {
            if (active)
            {
                if (camera == null || cargoInspectionCamera != null) return;
                cargoInspectionCamera = camera;
                cargoPreviousCullingMask = camera.cullingMask;
                cargoPreviousClearFlags = camera.clearFlags;
                cargoPreviousBackground = camera.backgroundColor;
                camera.cullingMask = 1 << 29;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.055f, .105f, .13f);
                return;
            }
            if (cargoInspectionCamera == null) return;
            cargoInspectionCamera.cullingMask = cargoPreviousCullingMask;
            cargoInspectionCamera.clearFlags = cargoPreviousClearFlags;
            cargoInspectionCamera.backgroundColor = cargoPreviousBackground;
            cargoInspectionCamera = null;
        }

        public bool BuyFuelPack()
        {
            return AdjustFuelPack(pendingFuelPack ? -1 : 1);
        }

        public bool AdjustFuelPack(int delta)
        {
            if (!IsCargoMenuOpen || cargoOccupant == null || profile == null ||
                profile.Progress.preparedFuelPack || delta == 0) return false;
            var next = delta > 0;
            if (next == pendingFuelPack) return false;
            pendingFuelPack = next;
            Refresh();
            return true;
        }

        public bool ToggleSupport(string id) => AdjustSupport(id, 1);

        public bool AdjustSupport(string id, int delta)
        {
            if (!IsCargoMenuOpen || cargoOccupant == null || profile == null ||
                supportDefinitions == null || delta == 0)
                return false;
            foreach (var definition in supportDefinitions)
            {
                if (definition == null || definition.id != id) continue;
                switch (definition.effect)
                {
                    case SupportEffectKind.AutoTurret:
                        var turrets = Mathf.Clamp(pendingTurrets + delta, 0,
                            2 - profile.Progress.preparedTurrets);
                        if (turrets == pendingTurrets) return false;
                        pendingTurrets = turrets;
                        break;
                    case SupportEffectKind.PersonalShield:
                        var shields = Mathf.Clamp(pendingShields + delta, 0,
                            9 - profile.Progress.preparedShields);
                        if (shields == pendingShields) return false;
                        pendingShields = shields;
                        break;
                    case SupportEffectKind.CargoShield:
                        var cargoShields = Mathf.Clamp(pendingCargoShields + delta, 0,
                            1 - profile.Progress.preparedCargoShields);
                        if (cargoShields == pendingCargoShields) return false;
                        pendingCargoShields = cargoShields;
                        break;
                }
                Refresh();
                return true;
            }
            return false;
        }

        public bool BuyCurrentUpgrades()
        {
            if (!IsCargoMenuOpen || cargoOccupant == null || profile == null || supportDefinitions == null)
                return false;
            var turretCost = CostOf(SupportEffectKind.AutoTurret);
            var shieldCost = CostOf(SupportEffectKind.PersonalShield);
            var cargoShieldCost = CostOf(SupportEffectKind.CargoShield);
            if (!profile.TryBuySupportBatch(pendingTurrets, pendingShields, pendingCargoShields,
                    pendingFuelPack, turretCost, shieldCost, cargoShieldCost,
                    PlayerMissionSupply.FuelPackCost)) return false;
            pendingTurrets = pendingShields = pendingCargoShields = 0;
            pendingFuelPack = false;
            Refresh();
            return true;
        }

        private int CostOf(SupportEffectKind kind)
        {
            if (supportDefinitions == null) return 0;
            foreach (var definition in supportDefinitions)
                if (definition != null && definition.effect == kind) return definition.cost;
            return 0;
        }

        private void OnProfileChanged()
        {
            wallet?.Reload();
            Refresh();
        }

        private void SetHubHudCovered(bool covered)
        {
            if (selectionPanel == null || selectionPanel.transform.parent == null) return;
            if (covered)
            {
                var canvas = selectionPanel.transform.parent;
                var names = new[] { "Hub Title Panel", "Current Weapon Panel", "Hub Station Guide",
                    "Interaction Hint Panel", "Trait Status Panel", "Revolver Ammo",
                    "Automatic Rifle Ammo" };
                coveredHud = new GameObject[names.Length];
                coveredHudWasVisible = new bool[names.Length];
                for (var index = 0; index < names.Length; index++)
                {
                    coveredHud[index] = canvas.Find(names[index])?.gameObject;
                    if (coveredHud[index] == null) continue;
                    coveredHudWasVisible[index] = coveredHud[index].activeSelf;
                    coveredHud[index].SetActive(false);
                }
            }
            else if (coveredHud != null)
            {
                for (var index = 0; index < coveredHud.Length; index++)
                    if (coveredHud[index] != null) coveredHud[index].SetActive(coveredHudWasVisible[index]);
                coveredHud = null;
                coveredHudWasVisible = null;
            }
        }

        private void LayoutWeaponMenu()
        {
            if (selectionPanel == null || rangedCard == null) return;
            var menu = rangedCard.transform.parent;
            var menuRect = menu.GetComponent<RectTransform>();
            menuRect.anchorMin = new Vector2(0f, 0f);
            menuRect.anchorMax = new Vector2(0f, 1f);
            menuRect.pivot = new Vector2(0f, .5f);
            menuRect.anchoredPosition = new Vector2(22f, 0f);
            menuRect.sizeDelta = new Vector2(850f, -44f);
            menu.GetComponent<Image>().color = new Color(.025f, .055f, .075f, 1f);
            selectionPanel.GetComponent<Image>().color = new Color(.005f, .015f, .025f, .13f);
            var header = menu.Find("Weapon Menu Title")?.GetComponent<RectTransform>();
            if (header != null)
            {
                header.anchorMin = header.anchorMax = header.pivot = new Vector2(.5f, .5f);
                header.anchoredPosition = new Vector2(0f, 445f);
                var headerText = header.GetComponent<Text>();
                headerText.text = "장비 보관소";
                headerText.fontSize = 39;
                headerText.fontStyle = FontStyle.Normal;
                header.SetAsLastSibling();
            }
            var description = menu.Find("Weapon Menu Description")?.GetComponent<RectTransform>();
            if (description != null)
            {
                description.anchorMin = description.anchorMax = description.pivot = new Vector2(.5f, .5f);
                description.anchoredPosition = new Vector2(0f, 389f);
                description.sizeDelta = new Vector2(780f, 50f);
                description.GetComponent<Text>().fontSize = 23;
            }
            var cardNames = new[] { "Automatic Rifle Card", "Revolver Card", "Melee Weapon Card" };
            for (var index = 0; index < cardNames.Length; index++)
            {
                var card = menu.Find(cardNames[index])?.GetComponent<RectTransform>();
                if (card == null) continue;
                card.anchoredPosition = new Vector2(-257f + 257f * index, 130f);
                card.sizeDelta = new Vector2(240f, 260f);
                var cardLabel = card.GetComponentInChildren<Text>();
                if (cardLabel != null) cardLabel.fontSize = 28;
            }
            var current = menu.Find("Menu Current Weapon")?.GetComponent<RectTransform>();
            if (current != null)
            {
                current.anchorMin = current.anchorMax = current.pivot = new Vector2(.5f, .5f);
                current.anchoredPosition = new Vector2(0f, -70f);
                current.sizeDelta = new Vector2(790f, 48f);
            }
            var close = menu.Find("Close Weapon Menu")?.GetComponent<RectTransform>();
            if (close != null)
            {
                close.anchorMin = close.anchorMax = close.pivot = new Vector2(.5f, .5f);
                close.anchoredPosition = new Vector2(285f, 444f);
                close.sizeDelta = new Vector2(205f, 58f);
            }
            foreach (Transform child in menu)
                if (child.name.StartsWith("Support Purchase") || child.name == "Fuel Pack Purchase" ||
                    child.name == "Buy Current Upgrades") child.gameObject.SetActive(false);
            var traitButton = menu.Find("Open Player Traits")?.GetComponent<Button>();
            if (traitButton == null)
            {
                var root = new GameObject("Open Player Traits", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                root.transform.SetParent(menu, false);
                traitButton = root.GetComponent<Button>();
            }
            var traitRect = traitButton.GetComponent<RectTransform>();
            traitRect.anchorMin = traitRect.anchorMax = traitRect.pivot = new Vector2(.5f, .5f);
            traitRect.anchoredPosition = new Vector2(0f, -255f);
            traitRect.sizeDelta = new Vector2(780f, 100f);
            traitButton.GetComponent<Image>().color = new Color(.12f, .42f, .39f, 1f);
            traitButton.onClick.RemoveAllListeners();
            traitButton.onClick.AddListener(OpenTraitMenu);
            var traitLabel = traitButton.transform.Find("Open Player Traits Label")?.GetComponent<Text>();
            if (traitLabel == null)
            {
                traitLabel = new GameObject("Open Player Traits Label", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                traitLabel.transform.SetParent(traitButton.transform, false);
            }
            traitLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            traitLabel.text = "캐릭터 특성 관리  →";
            traitLabel.fontSize = 32;
            traitLabel.color = Color.white;
            traitLabel.alignment = TextAnchor.MiddleCenter;
            traitLabel.raycastTarget = false;
            traitLabel.rectTransform.anchorMin = Vector2.zero;
            traitLabel.rectTransform.anchorMax = Vector2.one;
            traitLabel.rectTransform.offsetMin = traitLabel.rectTransform.offsetMax = Vector2.zero;
            if (menuSelection != null)
                menuSelection.rectTransform.anchoredPosition = new Vector2(0f, -70f);
        }

        private void BuildSupplyButton()
        {
            if (cargoPanel == null || supplyButton != null) return;
            var menu = cargoPanel.transform.Find("Cargo Preparation Menu");
            if (menu == null) return;
            supportDefinitions = Resources.Load<SupportAbilityCatalog>("SupportAbilityCatalog")?.Abilities ??
                SupportAbilityDefinition.CreateDefaults();
            var title = menu.Find("Support Purchase Title")?.GetComponent<Text>();
            if (title == null)
            {
                title = new GameObject("Support Purchase Title", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                title.transform.SetParent(menu, false);
            }
            title.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            title.fontSize = 25;
            title.color = Color.white;
            title.alignment = TextAnchor.MiddleCenter;
            title.text = "출격 업그레이드 · 장착 구성을 고른 뒤 한 번에 구매";
            var titleRect = title.rectTransform;
            titleRect.anchorMin = titleRect.anchorMax = new Vector2(.5f, .5f);
            titleRect.anchoredPosition = new Vector2(0f, 95f);
            titleRect.sizeDelta = new Vector2(800f, 40f);
            for (var index = 0; index < supportButtons.Length && index < supportDefinitions.Length; index++)
            {
                var definition = supportDefinitions[index];
                if (definition == null) continue;
                var item = menu.Find("Support Purchase " + definition.id)?.gameObject;
                if (item == null)
                {
                    item = new GameObject("Support Purchase " + definition.id,
                        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                    item.transform.SetParent(menu, false);
                }
                var itemRect = item.GetComponent<RectTransform>();
                itemRect.anchorMin = itemRect.anchorMax = new Vector2(.5f, .5f);
                itemRect.anchoredPosition = new Vector2(0f, 17f - index * 77f);
                itemRect.sizeDelta = new Vector2(780f, 62f);
                var purchaseImage = item.GetComponent<Image>();
                purchaseImage.color = new Color(.12f, .29f, .34f, 1f);
                item.GetComponent<Button>().enabled = false;
                var id = definition.id;
                supportMinusButtons[index] = QuantityButton(item.transform, "Decrease", "−",
                    new Vector2(270f, 0f), () => AdjustSupport(id, -1));
                supportButtons[index] = QuantityButton(item.transform, "Increase", "+",
                    new Vector2(348f, 0f), () => AdjustSupport(id, 1));
                var purchaseLabel = item.transform.Find("Support Purchase Label")?.GetComponent<Text>();
                if (purchaseLabel == null)
                {
                    purchaseLabel = new GameObject("Support Purchase Label", typeof(RectTransform),
                        typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                    purchaseLabel.transform.SetParent(item.transform, false);
                }
                purchaseLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                purchaseLabel.fontSize = 24;
                purchaseLabel.color = Color.white;
                purchaseLabel.alignment = TextAnchor.MiddleLeft;
                purchaseLabel.raycastTarget = false;
                purchaseLabel.rectTransform.anchorMin = purchaseLabel.rectTransform.anchorMax =
                    new Vector2(.5f, .5f);
                purchaseLabel.rectTransform.anchoredPosition = new Vector2(-92f, 0f);
                purchaseLabel.rectTransform.sizeDelta = new Vector2(560f, 54f);
                supportLabels[index] = purchaseLabel;
            }
            var objectRoot = menu.Find("Fuel Pack Purchase")?.gameObject;
            if (objectRoot == null)
                objectRoot = new GameObject("Fuel Pack Purchase", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rect = objectRoot.GetComponent<RectTransform>();
            rect.SetParent(menu, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0f, -214f);
            rect.sizeDelta = new Vector2(780f, 62f);
            var image = objectRoot.GetComponent<Image>();
            image.color = new Color(.13f, .26f, .21f, 1f);
            objectRoot.GetComponent<Button>().enabled = false;
            supplyMinusButton = QuantityButton(rect, "Decrease Fuel", "−",
                new Vector2(270f, 0f), () => AdjustFuelPack(-1));
            supplyButton = QuantityButton(rect, "Increase Fuel", "+",
                new Vector2(348f, 0f), () => AdjustFuelPack(1));
            var label = rect.Find("Fuel Pack Label")?.gameObject;
            if (label == null)
                label = new GameObject("Fuel Pack Label", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text));
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(.5f, .5f);
            labelRect.anchoredPosition = new Vector2(-92f, 0f);
            labelRect.sizeDelta = new Vector2(560f, 54f);
            supplyButtonText = label.GetComponent<Text>();
            supplyButtonText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            supplyButtonText.fontSize = 25;
            supplyButtonText.alignment = TextAnchor.MiddleLeft;
            supplyButtonText.color = Color.white;
            supplyButtonText.raycastTarget = false;
            var purchaseRoot = menu.Find("Buy Current Upgrades")?.gameObject;
            if (purchaseRoot == null)
            {
                purchaseRoot = new GameObject("Buy Current Upgrades", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                purchaseRoot.transform.SetParent(menu, false);
            }
            var purchaseRect = purchaseRoot.GetComponent<RectTransform>();
            purchaseRect.anchorMin = purchaseRect.anchorMax = new Vector2(.5f, 0f);
            purchaseRect.pivot = new Vector2(.5f, 0f);
            purchaseRect.anchoredPosition = new Vector2(0f, 30f);
            purchaseRect.sizeDelta = new Vector2(780f, 68f);
            purchaseRoot.GetComponent<Image>().color = new Color(.12f, .51f, .43f, 1f);
            purchaseButton = purchaseRoot.GetComponent<Button>();
            purchaseButton.targetGraphic = purchaseRoot.GetComponent<Image>();
            purchaseButton.onClick.RemoveAllListeners();
            purchaseButton.onClick.AddListener(() => BuyCurrentUpgrades());
            purchaseButtonText = purchaseRoot.transform.Find("Buy Current Upgrades Label")?.GetComponent<Text>();
            if (purchaseButtonText == null)
            {
                purchaseButtonText = new GameObject("Buy Current Upgrades Label",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                purchaseButtonText.transform.SetParent(purchaseRoot.transform, false);
            }
            purchaseButtonText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            purchaseButtonText.fontSize = 29;
            purchaseButtonText.alignment = TextAnchor.MiddleCenter;
            purchaseButtonText.color = Color.white;
            purchaseButtonText.raycastTarget = false;
            purchaseButtonText.rectTransform.anchorMin = Vector2.zero;
            purchaseButtonText.rectTransform.anchorMax = Vector2.one;
            purchaseButtonText.rectTransform.offsetMin = purchaseButtonText.rectTransform.offsetMax = Vector2.zero;
        }

        private static Button QuantityButton(Transform row, string name, string caption,
            Vector2 position, System.Action action)
        {
            var root = row.Find(name)?.gameObject;
            if (root == null)
            {
                root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image), typeof(Button));
                root.transform.SetParent(row, false);
            }
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(66f, 54f);
            var image = root.GetComponent<Image>();
            image.color = new Color(.16f, .43f, .49f, 1f);
            var button = root.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => action());
            var label = root.transform.Find("Quantity Label")?.GetComponent<Text>();
            if (label == null)
            {
                label = new GameObject("Quantity Label", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(root.transform, false);
            }
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 34;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = caption;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<HubPlayerController>();
            if (player == null || player.GetComponent<PlayerTraitProfile>()?.IsLocalOwner != true) return;
            occupant = player;
            Refresh();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<HubPlayerController>() != occupant) return;
            CloseMenu();
            occupant = null;
            Refresh();
        }

        private void OnDisable()
        {
            CloseMenu();
            CloseCargoMenu();
        }

        private void Refresh()
        {
            if (prompt != null) prompt.gameObject.SetActive(CanSelect && !IsMenuOpen);
            if (selectionLabel != null)
                selectionLabel.text = "장착: " + PlayerWeaponLoadout.DisplayName(PlayerWeaponLoadout.Selected);
            if (menuSelection != null)
                menuSelection.text = "현재 장착: " + PlayerWeaponLoadout.DisplayName(PlayerWeaponLoadout.Selected) +
                    (wallet != null ? "    |    보유 " + wallet.Credits + "C" : string.Empty);
            if (supplyButton != null)
            {
                var owned = profile?.Progress?.preparedFuelPack == true;
                supplyButton.interactable = profile != null && !owned && !pendingFuelPack;
                if (supplyMinusButton != null)
                    supplyMinusButton.interactable = profile != null && pendingFuelPack;
                if (supplyButtonText != null)
                    supplyButtonText.text = "연료 팩 +80초 · " + PlayerMissionSupply.FuelPackCost +
                        "C · 준비 " + (owned || pendingFuelPack ? 1 : 0) + "/1";
            }
            for (var index = 0; index < supportButtons.Length; index++)
            {
                var button = supportButtons[index];
                if (button == null || supportDefinitions == null || index >= supportDefinitions.Length)
                    continue;
                var ability = supportDefinitions[index];
                var count = ability.effect == SupportEffectKind.AutoTurret
                    ? profile?.Progress?.preparedTurrets ?? 0
                    : ability.effect == SupportEffectKind.CargoShield
                        ? profile?.Progress?.preparedCargoShields ?? 0
                        : profile?.Progress?.preparedShields ?? 0;
                var planned = ability.effect == SupportEffectKind.AutoTurret ? pendingTurrets :
                    ability.effect == SupportEffectKind.CargoShield ? pendingCargoShields : pendingShields;
                var maximum = ability.effect == SupportEffectKind.AutoTurret ? 2 :
                    ability.effect == SupportEffectKind.CargoShield ? 1 : 9;
                button.interactable = profile != null && count + planned < maximum;
                if (supportMinusButtons[index] != null)
                    supportMinusButtons[index].interactable = profile != null && planned > 0;
                supportLabels[index].text = ability.displayName + " · " + ability.cost +
                    "C · 준비 " + (count + planned) + "/" + maximum;
            }
            var total = pendingTurrets * CostOf(SupportEffectKind.AutoTurret) +
                pendingShields * CostOf(SupportEffectKind.PersonalShield) +
                pendingCargoShields * CostOf(SupportEffectKind.CargoShield) +
                (pendingFuelPack ? PlayerMissionSupply.FuelPackCost : 0);
            if (purchaseButton != null)
                purchaseButton.interactable = profile != null && total > 0 &&
                    wallet != null && wallet.Credits >= total;
            if (purchaseButtonText != null)
                purchaseButtonText.text = total > 0
                    ? "현재 업그레이드 구매  ·  " + total + "C"
                    : "현재 업그레이드 구매  ·  장비를 먼저 선택";
            cargoPreview?.Refresh((profile?.Progress?.preparedTurrets ?? 0) + pendingTurrets,
                (profile?.Progress?.preparedCargoShields ?? 0) + pendingCargoShields,
                (profile?.Progress?.preparedFuelPack ?? false) || pendingFuelPack,
                (profile?.Progress?.preparedShields ?? 0) + pendingShields);
            if (rangedCard != null)
                rangedCard.color = PlayerWeaponLoadout.Selected == PlayerWeaponType.Ranged
                    ? new Color(.08f, .42f, .48f, 1f) : new Color(.08f, .15f, .2f, 1f);
            if (revolverCard != null)
                revolverCard.color = PlayerWeaponLoadout.Selected == PlayerWeaponType.Revolver
                    ? new Color(.46f, .29f, .09f, 1f) : new Color(.2f, .15f, .09f, 1f);
            if (meleeCard != null)
                meleeCard.color = PlayerWeaponLoadout.Selected == PlayerWeaponType.Melee
                    ? new Color(.43f, .27f, .08f, 1f) : new Color(.19f, .14f, .09f, 1f);
        }
    }
}

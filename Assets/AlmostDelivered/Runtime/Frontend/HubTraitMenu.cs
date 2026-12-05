using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Only the local hub player can edit its own account's trait allocation.</summary>
    public sealed class HubTraitMenu : MonoBehaviour
    {
        [SerializeField] private HubPlayerController player;
        [SerializeField] private PlayerTraitProfile profile;
        [SerializeField] private HubWeaponStation weaponStation;
        [SerializeField] private HubAreaStation traitStation;
        [SerializeField] private GameObject overlay;
        [SerializeField] private Text entryLabel;
        [SerializeField] private Text summary;
        [SerializeField] private Text[] traitLabels;
        [SerializeField] private Button[] investButtons;
        [SerializeField] private Image[] traitCards;
        [SerializeField] private Image[] branchLinks;
        private Text[] milestoneLabels;
        private Image[] milestoneCards;
        private GameObject milestonePopup;
        private string lastRemoteStatus;

        public bool IsOpen => overlay != null && overlay.activeSelf;

        public void Configure(HubPlayerController localPlayer, HubWeaponStation station,
            GameObject panel, Text entry, Text progressSummary, Text[] labels, Button[] buttons,
            Image[] cards, Image[] links)
        {
            player = localPlayer;
            profile = localPlayer != null ? localPlayer.GetComponent<PlayerTraitProfile>() : null;
            weaponStation = station;
            overlay = panel;
            entryLabel = entry;
            summary = progressSummary;
            traitLabels = labels;
            investButtons = buttons;
            traitCards = cards;
            branchLinks = links;
            ExpandLayout();
            BuildMilestoneBadges();
            if (overlay != null) overlay.SetActive(false);
            Refresh();
        }

        public void BindStation(HubAreaStation station) => traitStation = station;

        private void Start()
        {
            ExpandLayout();
            BuildMilestoneBadges();
            if (profile == null && player != null) profile = player.GetComponent<PlayerTraitProfile>();
            profile?.EnsureLocalAccount();
            if (profile != null) profile.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (profile != null) profile.Changed -= Refresh;
            Close();
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                if (milestonePopup != null && milestonePopup.activeSelf)
                    milestonePopup.SetActive(false);
                else Close();
            }
            if (IsOpen && lastRemoteStatus != RemoteTraitSync.Status) Refresh();
        }

        public void Open()
        {
            if (profile == null || !profile.IsLocalOwner ||
                weaponStation == null || !weaponStation.CanSelect ||
                (weaponStation != null && weaponStation.IsMenuOpen)) return;
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
            weaponStation.ShowTraitView();
            player.SetInputLocked(true);
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (milestonePopup != null) milestonePopup.SetActive(false);
            overlay.SetActive(false);
            weaponStation?.HideTraitView();
            if (player != null) player.SetInputLocked(false);
        }

        public void Invest0() => Invest(0);
        public void Invest1() => Invest(1);
        public void Invest2() => Invest(2);
        public void Invest3() => Invest(3);
        public void Invest4() => Invest(4);
        public void Invest5() => Invest(5);
        public void Invest6() => Invest(6);

        public void ResetTraits()
        {
            if (profile != null && profile.ResetInHub()) Refresh();
        }

        public void Refresh()
        {
            lastRemoteStatus = RemoteTraitSync.Status;
            var progress = profile != null ? profile.Progress : null;
            var level = progress != null ? progress.level : 1;
            var available = progress != null ? progress.AvailablePoints : 0;
            if (entryLabel != null) entryLabel.text = $"특성  ·  Lv.{level}  ·  {available}P";
            if (summary != null)
                summary.text = $"레벨 {level}  ·  사용 가능 {available}P / 총 {PlayerTraitCatalog.TotalPointLimit}P\n" +
                    RemoteTraitSync.Status;
            if (milestoneLabels != null)
                for (var i = 0; i < milestoneLabels.Length; i++)
                {
                    var milestone = PlayerMilestoneCatalog.All[i];
                    var unlocked = level >= milestone.Level;
                    milestoneLabels[i].text = $"Lv.{milestone.Level}  {milestone.Name}\n{milestone.Description}";
                    milestoneCards[i].color = unlocked
                        ? new Color(.15f, .42f, .32f, 1f)
                        : new Color(.1f, .12f, .15f, 1f);
                    milestoneLabels[i].color = unlocked ? Color.white :
                        new Color(.58f, .65f, .68f, 1f);
                }
            if (traitLabels == null) return;
            if (branchLinks != null)
                foreach (var link in branchLinks)
                    if (link != null) link.color = new Color(.3f, .34f, .38f, 1f);
            for (var i = 0; i < PlayerTraitCatalog.All.Count && i < traitLabels.Length; i++)
            {
                var definition = PlayerTraitCatalog.All[i];
                var category = definition.Category == PlayerTraitCategory.Combat ? "전투" :
                    definition.Category == PlayerTraitCategory.Survival ? "생존" : "호위";
                var rank = progress != null ? progress.Rank(definition.Id) : 0;
                var unlocked = definition.RequiredTraitId == null ||
                    (progress != null && progress.Rank(definition.RequiredTraitId) >= definition.RequiredRank);
                if (traitLabels[i] != null)
                    traitLabels[i].text = $"{category}  /  {definition.Name}\n{definition.Description}\n" +
                        (unlocked ? $"{rank}/{definition.MaxRank} 랭크" :
                            $"잠김  ·  아래 특성 {definition.RequiredRank}단계 필요");
                if (investButtons != null && i < investButtons.Length && investButtons[i] != null)
                    investButtons[i].interactable = progress != null && progress.CanInvest(definition.Id);
                if (traitCards != null && i < traitCards.Length && traitCards[i] != null)
                    traitCards[i].color = unlocked ? new Color(.07f, .15f, .19f, 1f) :
                        new Color(.07f, .075f, .09f, 1f);
                var branch = (int)definition.Category;
                if (definition.RequiredTraitId != null && unlocked &&
                    branchLinks != null && branch < branchLinks.Length && branchLinks[branch] != null)
                    branchLinks[branch].color = new Color(.12f, .88f, .78f, 1f);
            }
        }

        private void Invest(int index)
        {
            if (!IsOpen || profile == null || index < 0 || index >= PlayerTraitCatalog.All.Count) return;
            profile.TryInvest(PlayerTraitCatalog.All[index].Id);
        }

        public void OpenMilestones()
        {
            if (!IsOpen || milestonePopup == null) return;
            Refresh();
            milestonePopup.SetActive(true);
        }

        private void ExpandLayout()
        {
            var menu = overlay?.transform.Find("Trait Selection Menu");
            if (menu == null) return;
            var rect = menu.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var title = menu.Find("Trait Menu Title")?.GetComponent<RectTransform>();
            if (title != null)
            {
                title.anchorMin = title.anchorMax = title.pivot = new Vector2(.5f, .5f);
                title.anchoredPosition = new Vector2(0f, 455f);
                title.GetComponent<Text>().fontSize = 42;
                title.GetComponent<Text>().fontStyle = FontStyle.Normal;
                title.SetAsLastSibling();
            }
            var summaryRect = menu.Find("Trait Progress Summary")?.GetComponent<RectTransform>();
            if (summaryRect != null) summaryRect.anchoredPosition = new Vector2(0f, -140f);
            for (var branch = 0; branch < 3; branch++)
            {
                var name = branch == 0 ? "전투" : branch == 1 ? "생존" : "호위";
                foreach (var prefix in new[] { "Trait Branch ", "Trait Link ", "Trait Direction " })
                {
                    var item = menu.Find(prefix + name)?.GetComponent<RectTransform>();
                    if (item != null)
                        item.anchoredPosition = new Vector2((branch - 1) * 510f,
                            item.anchoredPosition.y);
                }
            }
            if (traitCards == null) return;
            foreach (var card in traitCards)
            {
                if (card == null) continue;
                var cardRect = card.rectTransform;
                var column = cardRect.anchoredPosition.x < -1f ? 0 :
                    cardRect.anchoredPosition.x > 1f ? 2 : 1;
                cardRect.anchoredPosition = new Vector2((column - 1) * 510f,
                    cardRect.anchoredPosition.y);
                cardRect.sizeDelta = new Vector2(390f, cardRect.sizeDelta.y);
            }
        }

        private void BuildMilestoneBadges()
        {
            var menu = overlay?.transform.Find("Trait Selection Menu");
            if (menu == null || milestoneLabels != null) return;
            var reset = menu.Find("Reset Traits")?.GetComponent<RectTransform>();
            var close = menu.Find("Close Traits")?.GetComponent<RectTransform>();
            if (reset != null) reset.anchoredPosition = new Vector2(-340f, 24f);
            if (close != null) close.anchoredPosition = new Vector2(340f, 24f);
            var open = menu.Find("Open Milestones")?.GetComponent<Button>();
            if (open == null)
            {
                var openObject = new GameObject("Open Milestones", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                openObject.transform.SetParent(menu, false);
                var rect = openObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
                rect.pivot = new Vector2(.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 24f);
                rect.sizeDelta = new Vector2(310f, 62f);
                openObject.GetComponent<Image>().color = new Color(.17f, .37f, .3f);
                open = openObject.GetComponent<Button>();
                var label = new GameObject("Open Milestones Label", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(openObject.transform, false);
                label.font = summary != null ? summary.font :
                    Resources.GetBuiltinResource<Font>("Arial.ttf");
                label.fontSize = 26;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.text = "5레벨 보너스 보기";
            }
            var openRect = open.GetComponent<RectTransform>();
            openRect.pivot = new Vector2(.5f, 0f);
            openRect.anchoredPosition = new Vector2(0f, 24f);
            open.onClick.AddListener(OpenMilestones);
            milestonePopup = overlay.transform.Find("Milestone Popup")?.gameObject;
            if (milestonePopup == null)
            {
                milestonePopup = new GameObject("Milestone Popup", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                milestonePopup.transform.SetParent(overlay.transform, false);
            }
            var popupRect = milestonePopup.GetComponent<RectTransform>();
            popupRect.anchorMin = popupRect.anchorMax = new Vector2(.5f, .5f);
            popupRect.anchoredPosition = Vector2.zero;
            popupRect.sizeDelta = new Vector2(1050f, 590f);
            milestonePopup.GetComponent<Image>().color = new Color(.035f, .075f, .1f, 1f);
            var count = PlayerMilestoneCatalog.All.Count;
            milestoneLabels = new Text[count];
            milestoneCards = new Image[count];
            for (var i = 0; i < count; i++)
            {
                var milestone = PlayerMilestoneCatalog.All[i];
                var oldCard = menu.Find("Milestone Lv." + milestone.Level);
                if (oldCard != null) oldCard.SetParent(milestonePopup.transform, false);
                var card = milestonePopup.transform.Find("Milestone Lv." + milestone.Level)?.gameObject;
                if (card == null)
                {
                    card = new GameObject("Milestone Lv." + milestone.Level,
                        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    card.transform.SetParent(milestonePopup.transform, false);
                }
                var rect = card.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2((i % 2 == 0 ? -1f : 1f) * 245f,
                    i < 2 ? 90f : -95f);
                rect.sizeDelta = new Vector2(455f, 150f);
                milestoneCards[i] = card.GetComponent<Image>();
                var label = card.transform.Find("Milestone Label")?.GetComponent<Text>();
                if (label == null)
                {
                    label = new GameObject("Milestone Label", typeof(RectTransform),
                        typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                    label.transform.SetParent(card.transform, false);
                }
                label.font = summary != null ? summary.font :
                    Resources.GetBuiltinResource<Font>("Arial.ttf");
                label.fontSize = 26;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                milestoneLabels[i] = label;
            }
            var popupClose = milestonePopup.transform.Find("Close Milestones")?.GetComponent<Button>();
            if (popupClose == null)
            {
                var closeObject = new GameObject("Close Milestones", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                closeObject.transform.SetParent(milestonePopup.transform, false);
                var rect = closeObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(0f, -250f);
                rect.sizeDelta = new Vector2(300f, 56f);
                closeObject.GetComponent<Image>().color = new Color(.1f, .5f, .6f);
                popupClose = closeObject.GetComponent<Button>();
                var label = new GameObject("Close Milestones Label", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(closeObject.transform, false);
                label.font = summary != null ? summary.font :
                    Resources.GetBuiltinResource<Font>("Arial.ttf");
                label.fontSize = 25;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                label.text = "특성 나무로 돌아가기";
                label.raycastTarget = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            }
            popupClose.onClick.AddListener(() => milestonePopup.SetActive(false));
            milestonePopup.SetActive(false);
        }
    }
}

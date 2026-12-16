using System.Text;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using BusinessEmpire.Missions;
using BusinessEmpire.Suppliers;
using BusinessEmpire.World;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Day-loop HUD: clock + store status, the guide / mission panel, the "Open the store"
    /// button, the end-of-day summary with Sleep, and the Continue / New Game start menu.
    /// </summary>
    public class GameFlowHUD : MonoBehaviour
    {
        [Header("Always on")]
        [SerializeField] Text clockText;
        [SerializeField] Text missionTitle;
        [SerializeField] Text missionBody;
        [SerializeField] Button openButton;

        [Header("Day summary")]
        [SerializeField] GameObject summaryPanel;
        [SerializeField] Text summaryText;
        [SerializeField] Button sleepButton;

        [Header("Start menu")]
        [SerializeField] GameObject startMenu;
        [SerializeField] Button continueButton;
        [SerializeField] Text continueLabel;
        [SerializeField] Button newGameButton;
        [SerializeField] Text newGameLabel;

        GameClock clock;
        GuideManager guide;
        MissionManager missions;
        DayFlowController flow;
        TravelService travel;
        Button driveHomeButton;
        bool confirmNewGame;
        StoreInventory inventory;
        SupplierOrderService supplier;

        // Compact, foldable mission panel + start-of-game shortcuts (keep the main screen clear)
        public const string MissionsCollapsedKey = "HUD.MissionsCollapsed";
        RectTransform missionPanel;
        Text collapseArrow;
        bool collapsed;
        Button skipUnloadButton, fastStockButton;
        const float PanelWidth = 520f, PanelHeight = 220f, CollapsedHeight = 52f;
        bool hasSave;
        float refreshTimer;

        void Awake()
        {
            clock = FindAnyObjectByType<GameClock>();
            guide = FindAnyObjectByType<GuideManager>();
            missions = FindAnyObjectByType<MissionManager>();
            flow = FindAnyObjectByType<DayFlowController>();
            travel = FindAnyObjectByType<TravelService>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            SetupMissionPanel();

            openButton.onClick.AddListener(() => clock?.OpenStore());
            sleepButton.onClick.AddListener(() => flow?.SleepAtHome());
            SetupSummaryButtons();
            continueButton.onClick.AddListener(() => flow?.Continue());
            newGameButton.onClick.AddListener(OnNewGame);
            summaryPanel.SetActive(false);
        }

        void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.25f;
            RefreshClock();
            RefreshMissions();
            RefreshMissionsUi();
            RefreshShortcuts();
        }

        // ---------------- compact mission panel ----------------

        void SetupMissionPanel()
        {
            missionPanel = missionTitle.transform.parent as RectTransform;
            if (missionPanel == null) return;
            missionPanel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            var titleRt = missionTitle.rectTransform;
            titleRt.anchoredPosition = new Vector2(14f, -8f);
            titleRt.sizeDelta = new Vector2(PanelWidth - 70f, 38f);
            missionTitle.fontSize = 24;
            missionTitle.resizeTextForBestFit = false;
            missionTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            var bodyRt = missionBody.rectTransform;
            bodyRt.anchoredPosition = new Vector2(14f, -48f);
            bodyRt.sizeDelta = new Vector2(PanelWidth - 28f, PanelHeight - 56f);
            missionBody.fontSize = 21;
            missionBody.verticalOverflow = VerticalWrapMode.Truncate;

            // the whole title bar folds / unfolds the panel
            var bar = new GameObject("CollapseToggle", typeof(RectTransform), typeof(Image), typeof(Button));
            bar.transform.SetParent(missionPanel, false);
            var br = (RectTransform)bar.transform;
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(1f, 1f);
            br.pivot = new Vector2(0.5f, 1f);
            br.anchoredPosition = Vector2.zero;
            br.sizeDelta = new Vector2(0f, CollapsedHeight);
            bar.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // invisible, just catches taps
            bar.GetComponent<Button>().onClick.AddListener(() => SetCollapsed(!collapsed));
            collapseArrow = NewText(br, "Arrow", "", 24, TextAnchor.MiddleRight);
            var ar = collapseArrow.rectTransform;
            ar.anchorMin = Vector2.zero;
            ar.anchorMax = Vector2.one;
            ar.offsetMin = Vector2.zero;
            ar.offsetMax = new Vector2(-14f, 0f);

            skipUnloadButton = ShortcutButton("SkipUnloadButton", "Skip unloading", () =>
            {
                int n = StoreShortcuts.UnloadTruckToStorage(supplier);
                if (n > 0) Debug.Log($"[Shortcuts] Moved {n} cases from the truck to storage.");
            });
            fastStockButton = ShortcutButton("FastStockButton", "Fast stock", () =>
            {
                int n = StoreShortcuts.StockAllShelves(inventory);
                if (n > 0) Debug.Log($"[Shortcuts] Put {n} items on the shelves.");
            });
            SetCollapsed(PlayerPrefs.GetInt(MissionsCollapsedKey, 0) == 1);
            BuildMissionsButton();
        }

        // ---------------- Missions button + pop-up (keeps the main screen clear) ----------------

        RectTransform missionsButton, missionsModal;
        Text missionsSub, modalTitle, modalBody;
        GameObject badge;
        string seenTitle;

        void BuildMissionsButton()
        {
            if (missionPanel == null) return;
            missionPanel.gameObject.SetActive(false);   // the old box: its texts still feed the pop-up

            var go = new GameObject("MissionsButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            missionsButton = (RectTransform)go.transform;
            missionsButton.anchorMin = missionsButton.anchorMax = new Vector2(0f, 1f);
            missionsButton.pivot = new Vector2(0f, 1f);
            missionsButton.anchoredPosition = new Vector2(20f, -122f);
            missionsButton.sizeDelta = new Vector2(250f, 72f);
            var img = go.GetComponent<Image>();
            img.sprite = UiIcons.Rounded; img.type = Image.Type.Sliced;
            img.color = new Color(0.06f, 0.08f, 0.12f, 0.82f);
            go.GetComponent<Button>().onClick.AddListener(() => ShowMissions(true));

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(missionsButton, false);
            var ir = (RectTransform)icon.transform;
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(12f, 0f); ir.sizeDelta = new Vector2(50f, 50f);
            icon.GetComponent<Image>().sprite = UiIcons.Get("Missions");
            icon.GetComponent<Image>().raycastTarget = false;

            var t = NewText(missionsButton, "Label", "Missions", 28, TextAnchor.UpperLeft);
            t.fontStyle = FontStyle.Bold;
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(72f, 0f); t.rectTransform.offsetMax = new Vector2(-8f, -8f);
            missionsSub = NewText(missionsButton, "Sub", "", 20, TextAnchor.LowerLeft);
            missionsSub.color = new Color(1f, 0.84f, 0.4f);
            missionsSub.rectTransform.anchorMin = Vector2.zero; missionsSub.rectTransform.anchorMax = Vector2.one;
            missionsSub.rectTransform.offsetMin = new Vector2(72f, 8f); missionsSub.rectTransform.offsetMax = new Vector2(-8f, 0f);

            // red dot: something new since you last looked
            badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(missionsButton, false);
            var br = (RectTransform)badge.transform;
            br.anchorMin = br.anchorMax = new Vector2(1f, 1f);
            br.anchoredPosition = new Vector2(-6f, -6f); br.sizeDelta = new Vector2(22f, 22f);
            var bi = badge.GetComponent<Image>();
            bi.sprite = UiIcons.Rounded; bi.color = new Color(0.95f, 0.25f, 0.25f); bi.raycastTarget = false;

            // shortcut buttons (Skip unloading / Fast stock) sit under the Missions button
            foreach (var b in new[] { skipUnloadButton, fastStockButton })
                if (b != null) ((RectTransform)b.transform).anchoredPosition = new Vector2(20f, -204f);
        }

        void BuildMissionsModal()
        {
            var dim = new GameObject("MissionsModal", typeof(RectTransform), typeof(Image), typeof(Button));
            dim.transform.SetParent(transform, false);
            missionsModal = (RectTransform)dim.transform;
            missionsModal.anchorMin = Vector2.zero; missionsModal.anchorMax = Vector2.one;
            missionsModal.offsetMin = missionsModal.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            dim.GetComponent<Button>().onClick.AddListener(() => ShowMissions(false));

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(missionsModal, false);
            var cr = (RectTransform)card.transform;
            cr.sizeDelta = new Vector2(1040f, 640f);
            var ci = card.GetComponent<Image>();
            ci.sprite = UiIcons.Rounded; ci.type = Image.Type.Sliced; ci.color = new Color(0.07f, 0.09f, 0.13f, 0.97f);
            card.GetComponent<Button>().transition = Selectable.Transition.None; // taps on the card don't close it

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(cr, false);
            var ir = (RectTransform)icon.transform;
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 1f); ir.pivot = new Vector2(0f, 1f);
            ir.anchoredPosition = new Vector2(34f, -28f); ir.sizeDelta = new Vector2(64f, 64f);
            icon.GetComponent<Image>().sprite = UiIcons.Get("Missions");

            var head = NewText(cr, "Heading", "Missions", 44, TextAnchor.MiddleLeft);
            head.fontStyle = FontStyle.Bold;
            Place(head.rectTransform, 112f, 28f, 700f, 64f);

            var close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            close.transform.SetParent(cr, false);
            var clr = (RectTransform)close.transform;
            clr.anchorMin = clr.anchorMax = new Vector2(1f, 1f); clr.pivot = new Vector2(1f, 1f);
            clr.anchoredPosition = new Vector2(-28f, -28f); clr.sizeDelta = new Vector2(72f, 64f);
            var cli = close.GetComponent<Image>(); cli.sprite = UiIcons.Rounded; cli.type = Image.Type.Sliced; cli.color = new Color(0.3f, 0.32f, 0.38f);
            close.GetComponent<Button>().onClick.AddListener(() => ShowMissions(false));
            var x = NewText(clr, "X", "X", 32, TextAnchor.MiddleCenter);
            x.fontStyle = FontStyle.Bold;
            x.rectTransform.anchorMin = Vector2.zero; x.rectTransform.anchorMax = Vector2.one;
            x.rectTransform.offsetMin = x.rectTransform.offsetMax = Vector2.zero;

            modalTitle = NewText(cr, "Title", "", 34, TextAnchor.UpperLeft);
            modalTitle.fontStyle = FontStyle.Bold;
            modalTitle.color = new Color(1f, 0.84f, 0.3f);
            modalTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(modalTitle.rectTransform, 40f, 120f, 960f, 50f);
            modalBody = NewText(cr, "Body", "", 30, TextAnchor.UpperLeft);
            modalBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            modalBody.verticalOverflow = VerticalWrapMode.Truncate;
            modalBody.lineSpacing = 1.15f;
            Place(modalBody.rectTransform, 40f, 184f, 960f, 420f);
            missionsModal.gameObject.SetActive(false);
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        void ShowMissions(bool show)
        {
            if (show && missionsModal == null) BuildMissionsModal();
            if (missionsModal == null) return;
            missionsModal.gameObject.SetActive(show);
            missionsModal.SetAsLastSibling();
            if (show) { seenTitle = missionTitle.text; RefreshMissionsUi(); }
        }

        void RefreshMissionsUi()
        {
            if (missionsButton == null) return;
            bool menus = summaryPanel.activeSelf || startMenu.activeSelf;
            missionsButton.gameObject.SetActive(!menus);
            if (missionsSub != null)
            {
                if (guide != null && !guide.IsDone) missionsSub.text = $"First day {(int)guide.Step + 1}/{(int)GuideStep.Done}";
                else if (missions != null && missions.Missions.Count > 0)
                {
                    int done = 0;
                    foreach (var m in missions.Missions) if (m.Completed) done++;
                    missionsSub.text = $"{done}/{missions.Missions.Count} done today";
                }
                else missionsSub.text = clock != null ? $"Day {clock.Day}" : string.Empty;
            }
            if (badge != null) badge.SetActive(missionTitle.text != seenTitle && (missionsModal == null || !missionsModal.gameObject.activeSelf));
            if (missionsModal != null && missionsModal.gameObject.activeSelf)
            {
                seenTitle = missionTitle.text;
                modalTitle.text = missionTitle.text;
                modalBody.text = missionBody.text;
            }
        }

        void SetCollapsed(bool value)
        {
            collapsed = value;
            PlayerPrefs.SetInt(MissionsCollapsedKey, value ? 1 : 0);
            if (missionPanel == null) return;
            missionPanel.sizeDelta = new Vector2(PanelWidth, value ? CollapsedHeight : PanelHeight);
            missionBody.gameObject.SetActive(!value);
            collapseArrow.text = value ? "\u25BC" : "\u25B2";
            float y = missionsButton != null ? -204f : missionPanel.anchoredPosition.y - missionPanel.sizeDelta.y - 10f;
            foreach (var b in new[] { skipUnloadButton, fastStockButton })
                if (b != null) ((RectTransform)b.transform).anchoredPosition = new Vector2(missionPanel.anchoredPosition.x, y);
        }

        Button ShortcutButton(string name, string label, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(260f, 64f);
            var img = go.GetComponent<Image>();
            img.sprite = openButton.image != null ? openButton.image.sprite : null;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.95f, 0.6f, 0.15f, 0.95f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            var t = NewText(rt, "Label", label + "  >>", 24, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            var tr = t.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            go.SetActive(false);
            return go.GetComponent<Button>();
        }

        Text NewText(RectTransform parent, string name, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = missionTitle.font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Shortcut buttons only show during the first-day steps they belong to.</summary>
        void RefreshShortcuts()
        {
            if (skipUnloadButton == null) return;
            bool menus = summaryPanel.activeSelf || startMenu.activeSelf;
            bool guiding = guide != null && !guide.IsDone && !menus;
            skipUnloadButton.gameObject.SetActive(guiding && guide.Step == GuideStep.UnloadTruck && StoreShortcuts.AnyBoxOnTruck());
            fastStockButton.gameObject.SetActive(guiding && guide.Step == GuideStep.StockShelves && StoreShortcuts.AnyBoxInStorageFor(inventory));
        }

        void RefreshClock()
        {
            if (clock == null) return;
            string status = clock.IsStoreOpen ? "<color=#7CFC7C>OPEN</color>"
                          : clock.HasOpenedToday ? "<color=#FF9A6A>CLOSED - last customers</color>"
                          : "<color=#FFD27A>CLOSED</color>";
            clockText.text = $"Day {clock.Day}   {clock.TimeText}   {status}";

            bool guideAllowsOpening = guide == null || guide.Step >= GuideStep.OpenStore;
            bool atStore = travel == null || !travel.HasPoint(TravelDestination.GroceryStore) || travel.IsPlayerAt(TravelDestination.GroceryStore);
            openButton.gameObject.SetActive(clock.CanOpen && guideAllowsOpening && atStore && !summaryPanel.activeSelf && !startMenu.activeSelf);
        }

        void RefreshMissions()
        {
            if (clock != null && clock.IsDayOver && !summaryPanel.activeSelf)
            {
                missionTitle.text = "Day over - time to go home";
                missionBody.text = "Drive home and sleep in your bed to start tomorrow.\nIn a hurry? Phone > Map > Home.";
                return;
            }
            if (clock != null && !clock.HasOpenedToday && travel != null && travel.HasPoint(TravelDestination.GroceryStore)
                && !travel.IsPlayerAt(TravelDestination.GroceryStore) && (guide == null || guide.IsDone))
            {
                missionTitle.text = $"Good morning - Day {clock.Day}";
                missionBody.text = $"Drive to your store and open it ({travel.DistanceTo(TravelDestination.GroceryStore):0} m away).\n" +
                                   (travel.HasVisited(TravelDestination.GroceryStore) ? "Or use Phone > Map to fast travel." : "Walk up to your car and press Drive.");
                return;
            }
            if (guide != null && !guide.IsDone)
            {
                missionTitle.text = $"First day  {(int)guide.Step + 1}/{(int)GuideStep.Done}:  {guide.Title}";
                missionBody.text = guide.Hint;
                return;
            }
            missionTitle.text = "Today's missions";
            if (missions == null || missions.Missions.Count == 0)
            {
                missionBody.text = guide != null && guide.IsDone && clock != null && clock.Day == 1
                    ? "Great first day! Daily missions start tomorrow."
                    : "No missions today.";
                return;
            }
            var sb = new StringBuilder();
            foreach (var m in missions.Missions)
            {
                string colour = m.Completed ? "#7CFC7C" : m.Failed ? "#FF8080" : "#FFFFFF";
                sb.Append($"<color={colour}>- {MissionManager.Describe(m)}</color>\n");
            }
            missionBody.text = sb.ToString();
        }

        // ---------------- day summary ----------------

        public void ShowDaySummary(DailyReport r, MissionManager dayMissions)
        {
            var sb = new StringBuilder();
            sb.Append($"<size=44><b>Day {r.Day} closed</b></size>\n\n");
            sb.Append($"Customers served   {r.SalesCount}      Missed sales   {r.MissedSales}\n");
            sb.Append($"Revenue   {Money.Format(r.RevenueCents)}   (cash {Money.Format(r.CashCents)} · card {Money.Format(r.CardCents)} · NFC {Money.Format(r.NfcCents)})\n");
            sb.Append($"Cost of goods   -{Money.Format(r.CostOfGoodsCents)}\n");
            sb.Append($"Gross profit   {Money.Format(r.GrossProfitCents)}\n");
            if (r.OtherIncomeCents > 0) sb.Append($"Mission rewards   +{Money.Format(r.OtherIncomeCents)}\n");
            sb.Append($"Rent -{Money.Format(r.RentCents)}   Electricity -{Money.Format(r.ElectricityCents)}   Salaries -{Money.Format(r.SalariesCents)}");
            if (r.HiringFeesCents > 0) sb.Append($"   Hiring fees -{Money.Format(r.HiringFeesCents)}");
            sb.Append('\n');
            if (r.Thefts > 0 || r.ThievesCaught > 0)
                sb.Append($"Shoplifting   <color=#FF8080>-{Money.Format(r.TheftLossCents)}</color> ({r.Thefts} got away, {r.ThievesCaught} caught)\n");
            if (r.TillWaitCount > 0) sb.Append($"Average wait at the till   {r.AverageTillWaitSeconds:0} s\n");
            if (r.SuppliedToRestaurantCents > 0) sb.Append($"Supplies sold to your restaurant   {Money.Format(r.SuppliedToRestaurantCents)} (profit {Money.Format(r.SuppliedToRestaurantCents - r.SuppliedCostCents)})\n");
            string colour = r.NetProfitCents >= 0 ? "#7CFC7C" : "#FF8080";
            sb.Append($"\n<size=40><b>Net profit   <color={colour}>{Money.Format(r.NetProfitCents)}</color></b></size>\n");
            sb.Append($"Stock bought today   {Money.Format(r.StockPurchasesCents)}\n");
            sb.Append($"Balance   <b>{Money.Format(r.ClosingBalanceCents)}</b>\n");

            var restaurant = FindAnyObjectByType<BusinessEmpire.Restaurants.RestaurantBusiness>();
            var rd = restaurant != null && restaurant.Owned && restaurant.Ledger != null ? restaurant.Ledger.LastDay : null;
            if (rd != null && rd.Day == r.Day)
            {
                string rc = rd.NetProfitCents >= 0 ? "#7CFC7C" : "#FF8080";
                sb.Append($"\n<b>{restaurant.DisplayName}</b>   {rd.Diners} guests ({rd.LeftUnhappy} left unhappy)   revenue {Money.Format(rd.RevenueCents)}   net <color={rc}>{Money.Format(rd.NetProfitCents)}</color>\n");
                long empire = r.NetProfitCents + rd.NetProfitCents;
                sb.Append($"<b>Empire net profit   <color={(empire >= 0 ? "#7CFC7C" : "#FF8080")}>{Money.Format(empire)}</color></b>\n");
            }

            if (dayMissions != null && dayMissions.Missions.Count > 0)
            {
                sb.Append("\n<b>Missions</b>\n");
                foreach (var m in dayMissions.Missions)
                    sb.Append(m.Completed ? $"<color=#7CFC7C>Done</color>  {m.Title}  +{Money.Format(m.RewardCents)}\n" : $"<color=#FF8080>Missed</color>  {m.Title}\n");
            }
            summaryText.text = sb.ToString();
            summaryPanel.SetActive(true);
        }

        public void HideDaySummary() => summaryPanel.SetActive(false);

        /// <summary>Two choices under the day summary: sleep now (fast travel home) or drive home yourself.</summary>
        void SetupSummaryButtons()
        {
            if (summaryText != null) summaryText.fontSize = 27; // room for the restaurant lines (M9)
            var sleepRect = (RectTransform)sleepButton.transform;
            sleepRect.sizeDelta = new Vector2(500f, 100f);
            sleepRect.anchoredPosition = new Vector2(-265f, 80f);
            var sleepLabel = sleepButton.GetComponentInChildren<Text>();
            if (sleepLabel != null) sleepLabel.text = "Go home & sleep";

            driveHomeButton = Instantiate(sleepButton, sleepButton.transform.parent);
            driveHomeButton.name = "DriveHomeButton";
            driveHomeButton.onClick.RemoveAllListeners();
            driveHomeButton.onClick.AddListener(() => flow?.DriveHomeYourself());
            var driveRect = (RectTransform)driveHomeButton.transform;
            driveRect.anchoredPosition = new Vector2(265f, 80f);
            driveHomeButton.image.color = new Color(0.25f, 0.7f, 0.35f);
            var driveLabel = driveHomeButton.GetComponentInChildren<Text>();
            if (driveLabel != null) driveLabel.text = "Drive home myself";
        }

        // ---------------- start menu ----------------

        public void ShowStartMenu(bool saveExists, int savedDay)
        {
            hasSave = saveExists;
            confirmNewGame = false;
            continueButton.gameObject.SetActive(saveExists);
            continueLabel.text = $"Continue  (Day {savedDay})";
            newGameLabel.text = "New Game";
            startMenu.SetActive(true);
        }

        public void HideStartMenu() => startMenu.SetActive(false);

        void OnNewGame()
        {
            if (hasSave && !confirmNewGame)
            {
                confirmNewGame = true;
                newGameLabel.text = "Tap again: erase save and start over";
                return;
            }
            flow?.NewGame();
        }
    }
}

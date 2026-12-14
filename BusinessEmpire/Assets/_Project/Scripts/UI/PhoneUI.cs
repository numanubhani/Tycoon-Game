using System;
using System.Collections.Generic;
using BusinessEmpire.Alerts;
using BusinessEmpire.Business;
using BusinessEmpire.CCTV;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Missions;
using BusinessEmpire.Player;
using BusinessEmpire.Suppliers;
using BusinessEmpire.World;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// The player's phone: tap "Phone" and a full phone opens (status bar, home screen, apps, nav bar).
    /// Apps:
    /// - Store Manager: Report, Stock &amp; Prices, Orders, Staff (the store management system)
    /// - Missions: first-day guide and today's missions
    /// - Map: city map, your car, fast travel to places you have been
    /// - Settings: joystick size, camera sensitivity, FPS counter, save
    /// - Alerts: store notifications (also shown as pop-ups and a badge on the Phone button)
    /// - CCTV: live security camera feeds (only the selected camera renders)
    /// The office computers (store and home) open the same system on a bigger monitor.
    /// Everything is built in code at start-up; texts refresh twice a second while open.
    /// </summary>
    public class PhoneUI : MonoBehaviour
    {
        [SerializeField] Button phoneButton;
        [SerializeField] Sprite roundedSprite;
        [SerializeField] Sprite knobSprite;

        [Header("Sizes (reference 1920x1080)")]
        [SerializeField] Vector2 phoneBodySize = new Vector2(1500f, 880f);
        [SerializeField] Vector2 monitorBodySize = new Vector2(1780f, 1010f);

        public const string ShowFpsKey = "Settings.ShowFps";

        static readonly Color Bezel = new Color(0.04f, 0.04f, 0.05f, 1f);
        static readonly Color MonitorBezel = new Color(0.2f, 0.21f, 0.24f, 1f);
        static readonly Color Wallpaper = new Color(0.09f, 0.14f, 0.27f, 1f);
        static readonly Color AppBackground = new Color(0.07f, 0.08f, 0.11f, 1f);
        static readonly Color Accent = new Color(0.36f, 0.56f, 0.86f);

        readonly List<(Text text, Func<string> value)> liveTexts = new List<(Text, Func<string>)>();
        readonly List<Action> liveActions = new List<Action>();
        Font font;
        BusinessAccount account;
        GameClock clock;
        DayFlowController flow;
        StoreInventory inventory;
        SupplierOrderService supplier;
        StaffRoster roster;
        CleanlinessManager cleanliness;
        GuideManager guide;
        MissionManager missions;
        TravelService travel;
        CityMap cityMap;
        PlayerInputReader input;
        AlertCenter alertCenter;
        CCTVManager cctv;
        int cctvIndex;

        // phone button badge + pop-up
        Text phoneButtonLabel;
        Color phoneButtonColor;
        GameObject toast;
        Image toastBar;
        Text toastText;
        float toastTimer;
        Text alertsIconLabel;

        // chrome
        GameObject window;
        RectTransform body;
        Image bodyImage;
        Text statusLeft, statusRight;
        GameObject homePage, appPage;
        Text homeClock, homeInfo;
        Text titleText;
        RectTransform tabsRow;
        Button reportTab, stockTab, ordersTab, staffTab;
        RectTransform scrollRect;
        RectTransform content;
        ScrollRect scroll;
        Text homeLabel;

        PhoneScreen screen = PhoneScreen.Home;
        PhoneApp app = PhoneApp.Report;
        bool computerMode;
        string feedback = string.Empty;
        string builtSignature;
        float refreshTimer;

        public bool IsOpen => window != null && window.activeSelf;
        public PhoneScreen CurrentScreen => screen;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var oldWindow = transform.Find("Window");            // layout from before the phone redesign
            if (oldWindow != null) Destroy(oldWindow.gameObject);
            // Above the clock / mission panel (25); the start menu never shows while the phone is open.
            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = 30;
            BuildChrome();
            window.SetActive(false);
        }

        void Start()
        {
            account = FindAnyObjectByType<BusinessAccount>();
            clock = FindAnyObjectByType<GameClock>();
            flow = FindAnyObjectByType<DayFlowController>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            roster = FindAnyObjectByType<StaffRoster>();
            cleanliness = FindAnyObjectByType<CleanlinessManager>();
            guide = FindAnyObjectByType<GuideManager>();
            missions = FindAnyObjectByType<MissionManager>();
            travel = FindAnyObjectByType<TravelService>();
            cityMap = FindAnyObjectByType<CityMap>();
            input = FindAnyObjectByType<PlayerInputReader>();
            alertCenter = FindAnyObjectByType<AlertCenter>();
            cctv = FindAnyObjectByType<CCTVManager>();
            if (alertCenter != null) alertCenter.Posted += ShowToast;

            if (phoneButton != null)
            {
                phoneButton.onClick.AddListener(() => { if (IsOpen) Close(); else Open(false); });
                phoneButtonLabel = phoneButton.GetComponentInChildren<Text>();
                phoneButtonColor = phoneButton.image != null ? phoneButton.image.color : Color.white;
            }
            ApplySavedSettings();
        }

        // ---------------- open / close ----------------

        /// <summary>Opens the phone (home screen), or the office computer (Store Manager on a big monitor).</summary>
        public void Open(bool computer)
        {
            computerMode = computer;
            body.sizeDelta = computer ? monitorBodySize : phoneBodySize;
            bodyImage.color = computer ? MonitorBezel : Bezel;
            homeLabel.text = computer ? "Desktop" : "Home";
            window.SetActive(true);
            feedback = string.Empty;
            ShowScreen(computer ? PhoneScreen.StoreManager : PhoneScreen.Home);
        }

        public void Close()
        {
            window.SetActive(false);
            if (cctv != null) cctv.StopWatching(); // no camera renders while nobody watches
        }

        void OnDestroy()
        {
            if (alertCenter != null) alertCenter.Posted -= ShowToast;
        }

        /// <summary>Opens an app (or the home screen).</summary>
        public void ShowScreen(PhoneScreen newScreen)
        {
            screen = newScreen;
            feedback = string.Empty;
            builtSignature = null;
            Rebuild();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void ShowTab(PhoneApp tab)
        {
            app = tab;
            ShowScreen(PhoneScreen.StoreManager);
        }

        void Back()
        {
            if (screen == PhoneScreen.Home) Close();
            else ShowScreen(PhoneScreen.Home);
        }

        void Update()
        {
            UpdateBadgeAndToast();
            if (!IsOpen) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.5f;
            RefreshChrome();
            if (Signature() != builtSignature) Rebuild();
            else
            {
                foreach (var (text, value) in liveTexts) text.text = value();
                foreach (var a in liveActions) a();
            }
        }

        /// <summary>Changes when the list's structure (not just numbers) changes.</summary>
        string Signature() =>
            $"{screen}|{app}|{account?.PastDays.Count}|{supplier?.Pending.Count}|{feedback}|{roster?.Staff.Count}|{roster?.Candidates.Count}|" +
            $"{(roster != null && roster.Notes.Count > 0 ? roster.Notes[0] : "")}|{guide?.Step}|{missions?.Missions.Count}|{CountVisited()}|" +
            $"{(screen == PhoneScreen.Alerts && alertCenter != null ? alertCenter.Alerts.Count : 0)}|{cctv?.WatchedIndex}";

        int CountVisited()
        {
            if (travel == null) return 0;
            int n = 0;
            foreach (var _ in travel.Visited) n++;
            return n;
        }

        void RefreshChrome()
        {
            string time = clock != null ? clock.TimeText : "--:--";
            statusLeft.text = clock != null ? $"{time}    Day {clock.Day}" : time;
            statusRight.text = account != null ? $"Bank {Money.Format(account.BalanceCents)}     100%" : "100%";
            if (homePage.activeSelf)
            {
                homeClock.text = time;
                string store = clock == null ? "" : clock.IsStoreOpen ? "Store OPEN" : clock.IsDayOver ? "Day over" : "Store closed";
                string next = guide != null && !guide.IsDone ? $"\nNext: {guide.Title}" : string.Empty;
                homeInfo.text = $"Day {(clock != null ? clock.Day : 1)}   ·   {store}{next}";
            }
        }

        void Rebuild()
        {
            builtSignature = Signature();
            liveTexts.Clear();
            liveActions.Clear();
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

            if (screen != PhoneScreen.CCTV && cctv != null) cctv.StopWatching();
            if (screen == PhoneScreen.Alerts && alertCenter != null) alertCenter.MarkAllRead();
            bool home = screen == PhoneScreen.Home;
            homePage.SetActive(home);
            appPage.SetActive(!home);
            RefreshChrome();
            if (home) return;

            bool tabs = screen == PhoneScreen.StoreManager;
            tabsRow.gameObject.SetActive(tabs);
            scrollRect.offsetMax = new Vector2(-16f, tabs ? -150f : -80f);

            switch (screen)
            {
                case PhoneScreen.StoreManager:
                    titleText.text = "Store Manager  ·  " + (app switch
                    {
                        PhoneApp.Report => "Business Report",
                        PhoneApp.StockAndPrices => "Stock & Prices",
                        PhoneApp.Orders => "Order Stock",
                        _ => "Staff"
                    });
                    HighlightTabs();
                    switch (app)
                    {
                        case PhoneApp.Report: BuildReport(); break;
                        case PhoneApp.StockAndPrices: BuildStock(); break;
                        case PhoneApp.Orders: BuildOrders(); break;
                        case PhoneApp.Staff: BuildStaff(); break;
                    }
                    break;
                case PhoneScreen.Missions: titleText.text = "Missions"; BuildMissions(); break;
                case PhoneScreen.Map: titleText.text = "Map"; BuildMap(); break;
                case PhoneScreen.Settings: titleText.text = "Settings"; BuildSettings(); break;
                case PhoneScreen.Alerts: titleText.text = "Alerts"; BuildAlerts(); break;
                case PhoneScreen.CCTV: titleText.text = "CCTV - live cameras"; BuildCCTV(); break;
            }
            foreach (var (text, value) in liveTexts) text.text = value();
            foreach (var a in liveActions) a();
        }

        void HighlightTabs()
        {
            Color off = new Color(0.22f, 0.25f, 0.3f);
            reportTab.image.color = app == PhoneApp.Report ? Accent : off;
            stockTab.image.color = app == PhoneApp.StockAndPrices ? Accent : off;
            ordersTab.image.color = app == PhoneApp.Orders ? Accent : off;
            staffTab.image.color = app == PhoneApp.Staff ? Accent : off;
        }

        // ---------------- phone chrome (built once) ----------------

        void BuildChrome()
        {
            window = new GameObject("PhoneWindow", typeof(RectTransform));
            window.transform.SetParent(transform, false);
            Stretch((RectTransform)window.transform, Vector2.zero, Vector2.zero);

            var overlay = MakeImage("Dim", window.transform, null, new Color(0f, 0f, 0f, 0.55f));
            Stretch(overlay.rectTransform, Vector2.zero, Vector2.zero);

            bodyImage = MakeImage("PhoneBody", window.transform, roundedSprite, Bezel);
            body = bodyImage.rectTransform;
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
            body.sizeDelta = phoneBodySize;

            // Camera dot on the left bezel (the phone is held sideways)
            var cam = MakeImage("CameraDot", body, knobSprite, new Color(0.15f, 0.15f, 0.18f));
            cam.rectTransform.anchorMin = cam.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            cam.rectTransform.anchoredPosition = new Vector2(30f, 0f);
            cam.rectTransform.sizeDelta = new Vector2(18f, 18f);

            var screenImage = MakeImage("Screen", body, roundedSprite, Wallpaper);
            var screenRt = screenImage.rectTransform;
            Stretch(screenRt, new Vector2(60f, 24f), new Vector2(-60f, -24f));

            // Status bar
            var status = MakeImage("StatusBar", screenRt, null, new Color(0f, 0f, 0f, 0.35f));
            TopStrip(status.rectTransform, 0f, 48f, 0f, 0f);
            statusLeft = MakeText(status.transform, "Left", "", 26, Color.white, TextAnchor.MiddleLeft);
            Stretch(statusLeft.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, 0f));
            statusRight = MakeText(status.transform, "Right", "", 26, Color.white, TextAnchor.MiddleRight);
            Stretch(statusRight.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, 0f));

            // Navigation bar
            var nav = MakeImage("NavBar", screenRt, null, new Color(0f, 0f, 0f, 0.45f));
            var navRt = nav.rectTransform;
            navRt.anchorMin = new Vector2(0f, 0f);
            navRt.anchorMax = new Vector2(1f, 0f);
            navRt.pivot = new Vector2(0.5f, 0f);
            navRt.offsetMin = new Vector2(0f, 0f);
            navRt.offsetMax = new Vector2(0f, 76f);
            var navLayout = nav.gameObject.AddComponent<HorizontalLayoutGroup>();
            navLayout.childAlignment = TextAnchor.MiddleCenter;
            navLayout.spacing = 120f;
            navLayout.padding = new RectOffset(0, 0, 8, 8);
            navLayout.childControlWidth = navLayout.childControlHeight = true;
            navLayout.childForceExpandWidth = navLayout.childForceExpandHeight = false;
            NavButton(navRt, "<  Back", Back);
            homeLabel = NavButton(navRt, "Home", () => ShowScreen(PhoneScreen.Home));
            NavButton(navRt, "Close  X", Close);

            // Pages
            var pages = new GameObject("Pages", typeof(RectTransform)).GetComponent<RectTransform>();
            pages.SetParent(screenRt, false);
            Stretch(pages, new Vector2(0f, 76f), new Vector2(0f, -48f));
            BuildHomePage(pages);
            BuildAppPage(pages);
            BuildToast();
        }

        Text NavButton(RectTransform parent, string label, Action onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, 0.12f);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 240f;
            le.preferredHeight = 60f;
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            var t = MakeText(go.transform, "Label", label, 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
            t.fontStyle = FontStyle.Bold;
            return t;
        }

        void BuildHomePage(RectTransform pages)
        {
            homePage = new GameObject("HomeScreen", typeof(RectTransform));
            var rt = (RectTransform)homePage.transform;
            rt.SetParent(pages, false);
            Stretch(rt, Vector2.zero, Vector2.zero);

            homeClock = MakeText(rt, "Clock", "09:00", 120, Color.white, TextAnchor.MiddleCenter);
            TopStrip(homeClock.rectTransform, 20f, 150f, 0f, 0f);
            homeClock.fontStyle = FontStyle.Bold;
            homeInfo = MakeText(rt, "Info", "", 32, new Color(0.85f, 0.9f, 1f), TextAnchor.UpperCenter);
            TopStrip(homeInfo.rectTransform, 175f, 100f, 0f, 0f);

            var grid = new GameObject("Apps", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            grid.SetParent(rt, false);
            grid.anchorMin = new Vector2(0f, 0f);
            grid.anchorMax = new Vector2(1f, 0f);
            grid.pivot = new Vector2(0.5f, 0f);
            grid.offsetMin = new Vector2(0f, 40f);
            grid.offsetMax = new Vector2(0f, 300f);
            var layout = grid.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 26f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            AppIcon(grid, "Store Manager", "$", new Color(0.2f, 0.65f, 0.35f), () => ShowScreen(PhoneScreen.StoreManager));
            AppIcon(grid, "Missions", "*", new Color(0.92f, 0.58f, 0.18f), () => ShowScreen(PhoneScreen.Missions));
            alertsIconLabel = AppIcon(grid, "Alerts", "!", new Color(0.85f, 0.3f, 0.3f), () => ShowScreen(PhoneScreen.Alerts));
            AppIcon(grid, "CCTV", "\u25CF", new Color(0.2f, 0.22f, 0.28f), () => ShowScreen(PhoneScreen.CCTV));
            AppIcon(grid, "Map", "M", new Color(0.25f, 0.55f, 0.9f), () => ShowScreen(PhoneScreen.Map));
            AppIcon(grid, "Settings", "=", new Color(0.45f, 0.47f, 0.52f), () => ShowScreen(PhoneScreen.Settings));
        }

        Text AppIcon(RectTransform parent, string label, string glyph, Color color, Action onClick)
        {
            var root = new GameObject(label, typeof(RectTransform), typeof(LayoutElement));
            root.transform.SetParent(parent, false);
            var le = root.GetComponent<LayoutElement>();
            le.preferredWidth = 190f;
            le.preferredHeight = 250f;

            var icon = MakeImage("Icon", root.transform, roundedSprite, color);
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(180f, 180f);
            var button = icon.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => onClick());
            var g = MakeText(icon.transform, "Glyph", glyph, 96, Color.white, TextAnchor.MiddleCenter);
            Stretch(g.rectTransform, Vector2.zero, Vector2.zero);
            g.fontStyle = FontStyle.Bold;

            var t = MakeText(root.transform, "Label", label, 28, Color.white, TextAnchor.MiddleCenter);
            var trt = t.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.offsetMin = new Vector2(-30f, 0f);
            trt.offsetMax = new Vector2(30f, 56f);
            return t;
        }

        void BuildAppPage(RectTransform pages)
        {
            var bg = MakeImage("AppScreen", pages, null, AppBackground);
            appPage = bg.gameObject;
            Stretch(bg.rectTransform, Vector2.zero, Vector2.zero);
            var rt = bg.rectTransform;

            titleText = MakeText(rt, "Title", "", 36, Color.white, TextAnchor.MiddleLeft);
            TopStrip(titleText.rectTransform, 6f, 64f, 26f, 26f);
            titleText.fontStyle = FontStyle.Bold;

            tabsRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            tabsRow.SetParent(rt, false);
            TopStrip(tabsRow, 76f, 64f, 16f, 16f);
            var hl = tabsRow.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 12f;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            reportTab = TabButton("Report", () => ShowTab(PhoneApp.Report));
            stockTab = TabButton("Stock & Prices", () => ShowTab(PhoneApp.StockAndPrices));
            ordersTab = TabButton("Orders", () => ShowTab(PhoneApp.Orders));
            staffTab = TabButton("Staff", () => ShowTab(PhoneApp.Staff));

            var viewport = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)).GetComponent<RectTransform>();
            viewport.SetParent(rt, false);
            Stretch(viewport, new Vector2(16f, 10f), new Vector2(-16f, -150f));
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            scrollRect = viewport;

            content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var vl = content.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 10, 10);
            vl.spacing = 6f;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll = viewport.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
        }

        Button TabButton(string label, Action onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(tabsRow, false);
            var img = go.GetComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            var b = go.GetComponent<Button>();
            b.onClick.AddListener(() => onClick());
            var t = MakeText(go.transform, "Label", label, 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
            t.fontStyle = FontStyle.Bold;
            return b;
        }

        Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return img;
        }

        Text MakeText(Transform parent, string name, string text, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        static void TopStrip(RectTransform rt, float top, float height, float left, float right)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // ---------------- Report ----------------

        void BuildReport()
        {
            if (account == null) { Heading("No business account found."); return; }

            Heading(() => clock != null
                ? $"Today - Day {account.Day}   {clock.TimeText}   {(clock.IsStoreOpen ? "open until 21:00" : "closed")}"
                : $"Today - Day {account.Day}");

            ReportLine("Sales", () => account.Today.SalesCount.ToString());
            ReportLine("Revenue", () => Money.Format(account.Today.RevenueCents));
            ReportLine("   Cash / Card / Mobile NFC", () =>
                $"{Money.Format(account.Today.CashCents)} / {Money.Format(account.Today.CardCents)} / {Money.Format(account.Today.NfcCents)}");
            ReportLine("Cost of goods sold", () => "- " + Money.Format(account.Today.CostOfGoodsCents));
            ReportLine("Gross profit", () => Money.Format(account.Today.GrossProfitCents), bold: true);
            ReportLine("Rent", () => "- " + Money.Format(account.Today.RentCents) + RentHint());
            ReportLine("Electricity", () => "- " + Money.Format(account.Today.ElectricityCents) + ElectricityHint());
            ReportLine("Salaries", () => "- " + Money.Format(account.Today.SalariesCents) + SalaryHint());
            ReportLine("Hiring fees", () => "- " + Money.Format(account.Today.HiringFeesCents));
            ReportLine("Mission rewards", () => "+ " + Money.Format(account.Today.OtherIncomeCents));
            ReportLine("Stolen goods (shrinkage)", () => "- " + Money.Format(account.Today.TheftLossCents),
                color: () => account.Today.TheftLossCents > 0 ? new Color(1f, 0.5f, 0.5f) : Color.white);
            ReportLine("Net profit", () => Money.Format(account.Today.NetProfitCents), bold: true,
                color: () => account.Today.NetProfitCents >= 0 ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.5f));
            ReportLine("Stock purchased (cash spent)", () => Money.Format(account.Today.StockPurchasesCents));
            ReportLine("Missed sales (sold out)", () => account.Today.MissedSales.ToString(),
                color: () => account.Today.MissedSales > 0 ? new Color(1f, 0.75f, 0.4f) : Color.white);
            ReportLine("Shoplifters", () => $"{account.Today.Thefts} got away  ·  {account.Today.ThievesCaught} caught",
                color: () => account.Today.Thefts > 0 ? new Color(1f, 0.6f, 0.5f) : Color.white);
            ReportLine("Average wait at the till", () => account.Today.TillWaitCount > 0
                ? $"{account.Today.AverageTillWaitSeconds:0} s  ({account.Today.TillWaitCount} customers)" : "-",
                color: () => account.Today.AverageTillWaitSeconds > 40f ? new Color(1f, 0.75f, 0.4f) : Color.white);
            ReportLine("Store balance", () => Money.Format(account.BalanceCents), bold: true);
            if (cleanliness != null)
                ReportLine("Store cleanliness", () => $"{cleanliness.Cleanliness * 100f:0}%  ({cleanliness.Spots.Count} spills)",
                    color: () => cleanliness.Cleanliness >= 0.7f ? Color.white : new Color(1f, 0.75f, 0.4f));
            if (roster != null)
                ReportLine("Staff", () => $"{roster.Staff.Count} employees  ·  {Money.Format(roster.TotalDailySalariesCents)}/day");

            if (clock != null)
                ButtonRow("Close the store early", 420f, () => clock.CloseStore());
            if (flow != null)
                ButtonRow("Save game", 300f, () => { feedback = flow.SaveNow() ? "Game saved." : "Could not save."; Rebuild(); });
            if (!string.IsNullOrEmpty(feedback)) Heading(feedback);

            if (account.PastDays.Count > 0)
            {
                Spacer();
                Heading("Previous days");
                for (int i = account.PastDays.Count - 1; i >= 0; i--)
                {
                    var d = account.PastDays[i];
                    ReportLine($"Day {d.Day}  ·  {d.SalesCount} sales",
                        () => $"revenue {Money.Format(d.RevenueCents)}  ·  net {Money.Format(d.NetProfitCents)}  ·  balance {Money.Format(d.ClosingBalanceCents)}");
                }
            }
        }

        BusinessDay Bookkeeping => account != null ? account.GetComponent<BusinessDay>() : null;
        string RentHint() => Bookkeeping != null && account.Today.RentCents == 0 ? $"  (charged at day end: {Money.Format(Bookkeeping.RentPerDayCents)})" : string.Empty;
        string SalaryHint() => roster != null && account.Today.SalariesCents == 0 && roster.TotalDailySalariesCents > 0
            ? $"  (day end: {Money.Format(roster.TotalDailySalariesCents)})" : string.Empty;

        string ElectricityHint() => Bookkeeping != null && account.Today.ElectricityCents == 0 ? $"  (day end: {Money.Format(Bookkeeping.ElectricityPerDayCents)})" : string.Empty;

        // ---------------- Stock & prices ----------------

        void BuildStock()
        {
            if (inventory == null || inventory.Catalog == null) { Heading("No inventory found."); return; }
            Heading("Shelf / storage stock. Tap - / + to change your price by 10c.");
            foreach (var product in inventory.Catalog.Products)
            {
                if (product == null) continue;
                var p = product;
                var row = Row(64f);
                AddText(row, p.DisplayName, 28, Color.white, flexible: true);
                AddLiveText(row, () => $"Shelf {inventory.GetShelfStock(p)}/{p.ShelfCapacity}   Storage {inventory.GetBackroomStock(p)}", 26, 330f,
                    () => inventory.GetShelfStock(p) == 0 ? new Color(1f, 0.5f, 0.5f) : new Color(0.85f, 0.88f, 0.92f));
                AddLiveText(row, () => $"{Money.Format(inventory.GetSellPrice(p))}  (cost {Money.Format(p.CostCents)})", 26, 300f,
                    () => inventory.GetSellPrice(p) > p.PriceCents ? new Color(1f, 0.8f, 0.45f) : new Color(0.6f, 0.95f, 0.6f));
                AddButton(row, "-", 70f, () => inventory.SetSellPrice(p, inventory.GetSellPrice(p) - 10));
                AddButton(row, "+", 70f, () => inventory.SetSellPrice(p, inventory.GetSellPrice(p) + 10));
            }
        }

        // ---------------- Orders ----------------

        void BuildOrders()
        {
            if (supplier == null || inventory == null) { Heading("No supplier service found."); return; }

            Heading(() => $"Balance {Money.Format(account != null ? account.BalanceCents : 0)}   ·   delivery to the storage room in about {supplier.DeliverySeconds:0} s");
            if (!string.IsNullOrEmpty(feedback)) Heading(feedback);

            long everything = supplier.OneOfEverythingCostCents(inventory.Catalog);
            ButtonRow($"Order 1 case of everything  ({Money.Format(everything)})", 620f, () =>
            {
                feedback = supplier.TryOrderOneOfEverything(inventory.Catalog)
                    ? $"Ordered 1 case of every product for {Money.Format(everything)}. The truck is on its way."
                    : $"Not enough money ({Money.Format(everything)} needed).";
                Rebuild();
            });

            if (supplier.Pending.Count > 0)
            {
                foreach (var delivery in supplier.Pending)
                {
                    var d = delivery;
                    var row = Row(52f);
                    AddLiveText(row, () => $"On the way: {d.Product.DisplayName} x{d.Cases} case(s)  -  {FormatTime(d.SecondsLeft)}", 26,
                        () => new Color(1f, 0.85f, 0.5f), 0f, flexible: true);
                }
                Spacer();
            }

            foreach (var product in inventory.Catalog.Products)
            {
                if (product == null) continue;
                var p = product;
                var row = Row(64f);
                AddText(row, p.DisplayName, 28, Color.white, flexible: true);
                AddLiveText(row, () => $"Shelf {inventory.GetShelfStock(p)}  Storage {inventory.GetBackroomStock(p)}", 26, 270f,
                    () => inventory.GetShelfStock(p) + inventory.GetBackroomStock(p) == 0 ? new Color(1f, 0.5f, 0.5f) : new Color(0.85f, 0.88f, 0.92f));
                AddText(row, $"case of {p.UnitsPerCase}  {Money.Format(p.CaseCostCents)}", 26, new Color(0.85f, 0.88f, 0.92f), width: 290f);
                AddButton(row, "Order", 130f, () =>
                {
                    feedback = supplier.TryOrder(p)
                        ? $"Ordered 1 case of {p.DisplayName} for {Money.Format(p.CaseCostCents)}."
                        : $"Not enough money for {p.DisplayName} ({Money.Format(p.CaseCostCents)}).";
                    Rebuild();
                });
            }
        }

        // ---------------- Staff ----------------

        void BuildStaff()
        {
            if (roster == null) { Heading("No staff system found."); return; }

            Heading(() => $"Your staff: {roster.Staff.Count}   ·   salaries {Money.Format(roster.TotalDailySalariesCents)} per day (paid at day end)");
            if (!string.IsNullOrEmpty(feedback)) Heading(feedback);

            if (roster.Staff.Count == 0) Heading("Nobody hired yet - pick candidates below.");
            foreach (var employee in roster.Staff)
            {
                var e = employee;
                var role = roster.RoleDef(e.Role);
                var row = Row(64f);
                AddText(row, $"{e.Name}  ·  {role.DisplayName}", 28, role.UniformColor, width: 360f);
                AddLiveText(row, () => WorkerStatus(e), 24, () => new Color(0.85f, 0.88f, 0.92f), 0f, flexible: true);
                AddText(row, $"{Money.Format(e.DailySalaryCents)}/day", 26, Color.white, width: 170f);
                AddButton(row, "Fire", 110f, () => { roster.Fire(e); feedback = $"{e.Name} was let go."; Rebuild(); });
            }

            Spacer();
            Heading("Candidates   (skills 1-5: Speed / Service / Reliability)");
            foreach (var candidate in roster.Candidates)
            {
                var c = candidate;
                var role = roster.RoleDef(c.Role);
                var row = Row(64f);
                AddText(row, $"{c.Name}  ·  {role.DisplayName}", 28, role.UniformColor, width: 360f);
                AddText(row, $"{Stars(c.Efficiency)} / {Stars(c.CustomerService)} / {Stars(c.Reliability)}   {c.ExperienceYears} yrs", 24,
                    new Color(0.85f, 0.88f, 0.92f), flexible: true);
                AddText(row, $"{Money.Format(c.DailySalaryCents)}/day\nfee {Money.Format(role.HiringFeeCents)}", 22, Color.white, width: 170f);
                bool locked = !roster.IsRoleUnlocked(c.Role);
                bool full = roster.CountOf(c.Role) >= role.MaxPerStore;
                AddButton(row, locked ? "Locked" : full ? "Full" : "Hire", 120f, () =>
                {
                    feedback = roster.Hire(c)
                        ? $"Hired {c.Name} as {role.DisplayName} (fee {Money.Format(role.HiringFeeCents)}). They are on their way in."
                        : roster.LastHireError;
                    Rebuild();
                });
            }
            ButtonRow("New candidates", 300f, () => { roster.RefreshCandidates(); feedback = "New candidates are in."; Rebuild(); });

            if (roster.Notes.Count > 0)
            {
                Spacer();
                Heading("Staff notes");
                foreach (var note in roster.Notes)
                {
                    var row = Row(46f);
                    AddText(row, note, 24, new Color(0.85f, 0.88f, 0.92f), flexible: true);
                }
            }
        }

        string WorkerStatus(EmployeeRecord e)
        {
            foreach (var w in FindObjectsByType<EmployeeWorker>())
                if (w.Record == e) return w.Status;
            return "-";
        }

        static string Stars(int n) => new string('*', n) + new string('.', 5 - n);

        // ---------------- Missions app ----------------

        void BuildMissions()
        {
            Heading(() => clock != null ? $"Day {clock.Day}   ·   {clock.TimeText}" : "Today");
            if (guide != null && !guide.IsDone)
            {
                Heading($"First day guide  -  step {(int)guide.Step + 1} of {(int)GuideStep.Done}");
                var row = Row(56f);
                AddLiveText(row, () => guide.Title, 30, () => new Color(1f, 0.85f, 0.4f), 0f, flexible: true, bold: true);
                var hint = Row(90f);
                AddLiveText(hint, () => guide.Hint, 26, () => new Color(0.85f, 0.88f, 0.92f), 0f, flexible: true);
                Spacer();
            }

            Heading("Today's missions");
            if (missions == null || missions.Missions.Count == 0)
            {
                Heading(guide != null && !guide.IsDone ? "Daily missions start after the first-day guide." : "No missions today - they start tomorrow morning.");
                return;
            }
            foreach (var mission in missions.Missions)
            {
                var m = mission;
                var row = Row(64f);
                AddLiveText(row, () => m.Completed ? "DONE" : m.Failed ? "MISSED" : "...", 26,
                    () => m.Completed ? new Color(0.5f, 0.95f, 0.5f) : m.Failed ? new Color(1f, 0.5f, 0.5f) : new Color(1f, 0.85f, 0.4f), 130f, bold: true);
                AddLiveText(row, () => MissionManager.Describe(m), 26, () => Color.white, 0f, flexible: true);
            }
            Spacer();
            Heading("Rewards are paid into the store account when a mission is done.");
        }

        // ---------------- Map app ----------------

        void BuildMap()
        {
            if (travel == null) { Heading("No map in this scene."); return; }

            var row = Row(420f);
            var mapBg = MakeImage("Map", row, roundedSprite, new Color(0.2f, 0.36f, 0.22f));
            var mapLe = mapBg.gameObject.AddComponent<LayoutElement>();
            mapLe.preferredWidth = 840f;
            var mapRt = mapBg.rectTransform;
            if (cityMap != null)
            {
                foreach (var b in cityMap.Buildings) MapRect(mapRt, b, new Color(0.45f, 0.45f, 0.48f));
                foreach (var r in cityMap.Roads) MapRect(mapRt, r, new Color(0.15f, 0.15f, 0.17f));
            }
            foreach (TravelDestination d in Enum.GetValues(typeof(TravelDestination)))
            {
                var p = travel.Point(d);
                if (p == null) continue;
                var marker = MapDot(mapRt, d == TravelDestination.Home ? "H" : "S", d == TravelDestination.Home ? new Color(0.35f, 0.65f, 1f) : new Color(0.3f, 0.85f, 0.4f), 44f, roundedSprite);
                PlaceOnMap(marker, p.transform.position);
            }
            if (travel.Car != null)
            {
                var car = MapDot(mapRt, "", new Color(1f, 0.6f, 0.2f), 22f, roundedSprite);
                liveActions.Add(() => PlaceOnMap(car, travel.Car.transform.position));
            }
            var you = MapDot(mapRt, "", Color.white, 26f, knobSprite);
            liveActions.Add(() => PlaceOnMap(you, travel.PlayerPosition));

            var legend = AddText(row, "", 26, new Color(0.85f, 0.88f, 0.92f), flexible: true);
            legend.text = "<b>Map</b>\n\n<color=#59A6FF>H</color>  Home\n<color=#4DD966>S</color>  Your grocery store\n<color=#FF9933>■</color>  Your car\n<color=#FFFFFF>●</color>  You\n\n" +
                          $"Fast travel takes {travel.FastTravelMinutes:0} min of game time and brings your car with you.";
            legend.alignment = TextAnchor.UpperLeft;
            legend.verticalOverflow = VerticalWrapMode.Overflow;

            if (!string.IsNullOrEmpty(feedback)) Heading(feedback);
            foreach (TravelDestination d in Enum.GetValues(typeof(TravelDestination)))
            {
                var p = travel.Point(d);
                if (p == null) continue;
                var dest = d;
                var line = Row(70f);
                AddText(line, p.DisplayName, 30, Color.white, width: 330f).fontStyle = FontStyle.Bold;
                AddLiveText(line, () =>
                {
                    if (travel.IsPlayerAt(dest)) return "You are here";
                    string dist = $"{travel.DistanceTo(dest):0} m away";
                    return travel.HasVisited(dest) ? dist : dist + "   ·   drive there once to unlock fast travel";
                }, 26, () => new Color(0.85f, 0.88f, 0.92f), 0f, flexible: true);
                if (travel.HasVisited(dest))
                {
                    var go = AddButton(line, "Fast travel", 220f, () =>
                    {
                        if (travel.FastTravel(dest)) Close();
                        else { travel.CanFastTravel(dest, out string why); feedback = why; Rebuild(); }
                    }).gameObject;
                    liveActions.Add(() => go.SetActive(!travel.IsPlayerAt(dest)));
                }
            }
        }

        void MapRect(RectTransform map, Vector4 worldRect, Color color)
        {
            var img = MakeImage("Rect", map, null, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            Vector2 min = cityMap.Normalize(new Vector3(worldRect.x, 0f, worldRect.y));
            Vector2 max = cityMap.Normalize(new Vector3(worldRect.z, 0f, worldRect.w));
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        RectTransform MapDot(RectTransform map, string label, Color color, float size, Sprite sprite)
        {
            var img = MakeImage("Marker", map, sprite, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            if (!string.IsNullOrEmpty(label))
            {
                var t = MakeText(rt, "Label", label, 28, Color.white, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
                t.fontStyle = FontStyle.Bold;
            }
            return rt;
        }

        void PlaceOnMap(RectTransform marker, Vector3 world)
        {
            if (marker == null) return;
            Vector2 n = cityMap != null ? cityMap.Normalize(world) : new Vector2(0.5f, 0.5f);
            marker.anchorMin = marker.anchorMax = n;
            marker.anchoredPosition = Vector2.zero;
        }

        // ---------------- Alerts app, badge and pop-ups ----------------

        void BuildAlerts()
        {
            if (alertCenter == null) { Heading("Alerts are not available here."); return; }
            var top = Row(70f);
            AddText(top, $"{alertCenter.Alerts.Count} alerts today  ·  newest first", 28, new Color(0.75f, 0.85f, 1f), flexible: true).fontStyle = FontStyle.Bold;
            if (alertCenter.Alerts.Count > 0) AddButton(top, "Clear all", 200f, () => { alertCenter.Clear(); Rebuild(); });
            if (alertCenter.Alerts.Count == 0)
            {
                Heading("No alerts. Sold-out products, long queues, spills, deliveries and shoplifters show up here.");
                return;
            }
            foreach (var alert in alertCenter.Alerts)
            {
                var row = Row(58f);
                AddText(row, $"Day {alert.Day}  {alert.TimeText}", 24, new Color(0.6f, 0.65f, 0.72f), width: 190f);
                AddText(row, alert.Message, 26, AlertColor(alert.Kind), flexible: true);
            }
        }

        static Color AlertColor(AlertKind kind) => kind switch
        {
            AlertKind.Suspicious or AlertKind.Theft => new Color(1f, 0.45f, 0.45f),
            AlertKind.ThiefCaught => new Color(0.5f, 0.95f, 0.5f),
            AlertKind.TruckArrived or AlertKind.Info => new Color(0.6f, 0.8f, 1f),
            _ => new Color(1f, 0.8f, 0.45f)
        };

        void BuildToast()
        {
            var bg = MakeImage("AlertPopup", transform, roundedSprite, new Color(0.05f, 0.06f, 0.09f, 0.92f));
            toast = bg.gameObject;
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -78f);
            rt.sizeDelta = new Vector2(1100f, 74f);
            bg.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                toast.SetActive(false);
                if (!IsOpen) Open(false);
                ShowScreen(PhoneScreen.Alerts);
            });
            toastBar = MakeImage("Bar", rt, null, Color.white);
            var br = toastBar.rectTransform;
            br.anchorMin = new Vector2(0f, 0f);
            br.anchorMax = new Vector2(0f, 1f);
            br.pivot = new Vector2(0f, 0.5f);
            br.offsetMin = new Vector2(10f, 12f);
            br.offsetMax = new Vector2(20f, -12f);
            toastText = MakeText(rt, "Text", "", 28, Color.white, TextAnchor.MiddleLeft);
            Stretch(toastText.rectTransform, new Vector2(36f, 4f), new Vector2(-20f, -4f));
            toast.SetActive(false);
        }

        void ShowToast(Alert alert)
        {
            if (toast == null || alert == null) return;
            if (IsOpen && screen == PhoneScreen.Alerts) return; // already looking at the list
            toastText.text = alert.Message + "  <color=#9AA6B8>(tap to open)</color>";
            toastBar.color = AlertColor(alert.Kind);
            toastTimer = alert.IsUrgent ? 6f : 4f;
            toast.SetActive(true);
            toast.transform.SetAsLastSibling();
        }

        void UpdateBadgeAndToast()
        {
            if (toast != null && toast.activeSelf)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f) toast.SetActive(false);
            }
            int unread = alertCenter != null ? alertCenter.UnreadCount : 0;
            if (phoneButtonLabel != null) phoneButtonLabel.text = unread > 0 ? $"Phone ({unread})" : "Phone";
            if (phoneButton != null && phoneButton.image != null)
                phoneButton.image.color = unread > 0 ? new Color(0.9f, 0.45f, 0.2f) : phoneButtonColor;
            if (alertsIconLabel != null) alertsIconLabel.text = unread > 0 ? $"Alerts ({unread})" : "Alerts";
        }

        // ---------------- CCTV app ----------------

        void BuildCCTV()
        {
            if (cctv == null || cctv.Cameras.Count == 0) { Heading("No cameras installed in this business."); return; }
            if (!cctv.IsWatching) cctv.Watch(cctvIndex);
            cctvIndex = cctv.WatchedIndex;
            var cam = cctv.Watched;

            var row = Row(470f);
            var screenBg = MakeImage("Feed", row, null, Color.black);
            screenBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 836f;
            var raw = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.transform.SetParent(screenBg.transform, false);
            Stretch(raw.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            raw.texture = cctv.Feed;
            raw.raycastTarget = false;
            var label = MakeText(screenBg.transform, "Label", $"CAM {cctvIndex + 1}  ·  {cam.DisplayName}", 26, Color.white, TextAnchor.UpperLeft);
            Stretch(label.rectTransform, new Vector2(16f, 10f), new Vector2(-16f, -10f));
            var rec = MakeText(screenBg.transform, "Rec", "", 26, new Color(1f, 0.35f, 0.35f), TextAnchor.UpperRight);
            Stretch(rec.rectTransform, new Vector2(16f, 10f), new Vector2(-16f, -10f));
            liveTexts.Add((rec, () => $"\u25CF REC   Day {(clock != null ? clock.Day : 1)}  {(clock != null ? clock.TimeText : "")}"));

            var column = new GameObject("Cameras", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            column.transform.SetParent(row, false);
            column.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var vl = column.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 10f;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            for (int i = 0; i < cctv.Cameras.Count; i++)
            {
                int index = i;
                var b = AddButton((RectTransform)column.transform, $"{i + 1}. {cctv.Cameras[i].DisplayName}", 0f, () => { cctvIndex = index; cctv.Watch(index); Rebuild(); });
                b.GetComponent<LayoutElement>().preferredHeight = 76f;
                if (i != cctvIndex) b.image.color = new Color(0.22f, 0.25f, 0.3f);
            }

            var info = Row(60f);
            AddLiveText(info, () => SuspiciousText(), 26, () => SuspiciousColor(), 0f, flexible: true);
            Heading("Only the camera you are watching records - it saves battery.");
        }

        string SuspiciousText()
        {
            foreach (var c in FindObjectsByType<BusinessEmpire.Customers.CustomerController>())
                if (c.IsStealing) return "Warning: someone is leaving without paying! Stop them at the door.";
            return "All quiet.";
        }

        Color SuspiciousColor() => SuspiciousText().StartsWith("Warning") ? new Color(1f, 0.45f, 0.45f) : new Color(0.6f, 0.9f, 0.6f);

        // ---------------- Settings app ----------------

        void BuildSettings()
        {
            Heading("Controls");
            SliderRow("Joystick size", JoystickSizer.MinScale, JoystickSizer.MaxScale, JoystickSizer.CurrentScale,
                JoystickSizer.SetScale, v => $"{v * 100f:0}%");
            SliderRow("Camera sensitivity", 0.4f, 2.5f, input != null ? input.LookSensitivity : 1f, v =>
            {
                if (input != null) input.LookSensitivity = v;
                PlayerPrefs.SetFloat(PlayerInputReader.LookSensitivityKey, v);
                PlayerPrefs.Save();
            }, v => $"{v:0.0}x");

            Spacer();
            Heading("Display");
            var fpsRow = Row(70f);
            AddText(fpsRow, "Show FPS counter", 28, Color.white, flexible: true);
            AddLiveText(fpsRow, () => PlayerPrefs.GetInt(ShowFpsKey, 1) == 1 ? "On" : "Off", 28, () => Color.white, 100f);
            AddButton(fpsRow, "Switch", 180f, () => SetShowFps(PlayerPrefs.GetInt(ShowFpsKey, 1) != 1));

            Spacer();
            Heading("Game");
            if (!string.IsNullOrEmpty(feedback)) Heading(feedback);
            if (flow != null)
                ButtonRow("Save game", 300f, () => { feedback = flow.SaveNow() ? "Game saved." : "Could not save."; Rebuild(); });
            ButtonRow("Reset settings", 300f, () =>
            {
                JoystickSizer.SetScale(JoystickSizer.DefaultScale);
                if (input != null) input.LookSensitivity = 1f;
                PlayerPrefs.SetFloat(PlayerInputReader.LookSensitivityKey, 1f);
                SetShowFps(true);
                feedback = "Settings reset.";
                Rebuild();
            });
            Heading("Settings are kept on this device.");
        }

        void ApplySavedSettings() => SetShowFps(PlayerPrefs.GetInt(ShowFpsKey, 1) == 1);

        void SetShowFps(bool show)
        {
            PlayerPrefs.SetInt(ShowFpsKey, show ? 1 : 0);
            PlayerPrefs.Save();
            var fps = FindAnyObjectByType<FpsCounter>(FindObjectsInactive.Include);
            if (fps != null) fps.gameObject.SetActive(show);
        }

        void SliderRow(string label, float min, float max, float value, Action<float> onChange, Func<float, string> format)
        {
            var row = Row(76f);
            AddText(row, label, 28, Color.white, width: 330f);

            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            go.transform.SetParent(row, false);
            go.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var rt = (RectTransform)go.transform;

            var track = MakeImage("Track", rt, roundedSprite, new Color(0.25f, 0.27f, 0.32f));
            track.rectTransform.anchorMin = new Vector2(0f, 0.38f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.62f);
            track.rectTransform.offsetMin = new Vector2(10f, 0f);
            track.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(rt, false);
            fillArea.anchorMin = new Vector2(0f, 0.38f);
            fillArea.anchorMax = new Vector2(1f, 0.62f);
            fillArea.offsetMin = new Vector2(10f, 0f);
            fillArea.offsetMax = new Vector2(-10f, 0f);
            var fill = MakeImage("Fill", fillArea, roundedSprite, Accent);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(rt, false);
            Stretch(handleArea, new Vector2(24f, 0f), new Vector2(-24f, 0f));
            var handle = MakeImage("Handle", handleArea, knobSprite, Color.white);
            handle.rectTransform.sizeDelta = new Vector2(52f, -16f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(value, min, max);

            var valueText = AddText(row, format(slider.value), 28, Color.white, width: 120f);
            valueText.alignment = TextAnchor.MiddleRight;
            slider.onValueChanged.AddListener(v => { onChange(v); valueText.text = format(v); });
        }

        // ---------------- row helpers ----------------

        static string FormatTime(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        RectTransform Row(float height)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(content, false);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            go.GetComponent<LayoutElement>().preferredHeight = height;
            return (RectTransform)go.transform;
        }

        void Heading(string text) => Heading(() => text);

        void Heading(Func<string> value)
        {
            var row = Row(56f);
            AddLiveText(row, value, 28, () => new Color(0.75f, 0.85f, 1f), 0f, flexible: true, bold: true);
        }

        void Spacer() => Row(20f);

        void ReportLine(string label, Func<string> value, bool bold = false, Func<Color> color = null)
        {
            var row = Row(52f);
            var l = AddText(row, label, 28, new Color(0.85f, 0.88f, 0.92f), flexible: true);
            if (bold) l.fontStyle = FontStyle.Bold;
            var v = AddLiveText(row, value, 28, color ?? (() => Color.white), 640f, bold: bold);
            v.alignment = TextAnchor.MiddleRight;
        }

        void ButtonRow(string label, float width, Action onClick)
        {
            var row = Row(70f);
            AddText(row, string.Empty, 20, Color.white, flexible: true);
            AddButton(row, label, width, onClick);
        }

        Text AddText(RectTransform row, string text, int size, Color color, float width = 0f, bool flexible = false)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(row, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var le = go.GetComponent<LayoutElement>();
            if (flexible) le.flexibleWidth = 1f;
            if (width > 0f) le.preferredWidth = width;
            return t;
        }

        Text AddLiveText(RectTransform row, Func<string> value, int size, Func<Color> color, float width, bool flexible = false, bool bold = false)
        {
            var t = AddText(row, value(), size, color(), width, flexible);
            if (bold) t.fontStyle = FontStyle.Bold;
            liveTexts.Add((t, () => { t.color = color(); return value(); }));
            return t;
        }

        Text AddLiveText(RectTransform row, Func<string> value, int size, float width, Func<Color> color) =>
            AddLiveText(row, value, size, color, width);

        Button AddButton(RectTransform row, string label, float width, Action onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(row, false);
            var image = go.GetComponent<Image>();
            image.sprite = roundedSprite;
            image.type = roundedSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Accent;
            go.GetComponent<LayoutElement>().preferredWidth = width;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => onClick());

            var text = AddText((RectTransform)go.transform, label, 28, Color.white);
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Destroy(text.GetComponent<LayoutElement>());
            return button;
        }
    }
}

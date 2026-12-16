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
using BusinessEmpire.Restaurants;
using BusinessEmpire.Suppliers;
using BusinessEmpire.Vehicles;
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
        [Tooltip("The phone is held upright on the left of the screen, so the game stays visible on the right.")]
        [SerializeField] Vector2 portraitPhoneSize = new Vector2(600f, 1010f);
        [SerializeField] float portraitLeftMargin = 40f;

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
        int cctvBusiness;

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
        RectTransform screenRect;
        RectTransform cameraDot;
        Image dimOverlay;
        GridLayoutGroup appGrid;
        RectTransform appGridRect;
        HorizontalLayoutGroup navLayout;
        readonly List<(LayoutElement element, Text label, string wide, string narrow)> navButtons = new List<(LayoutElement, Text, string, string)>();
        readonly List<Text> tabLabels = new List<Text>();
        readonly List<RectTransform> appIcons = new List<RectTransform>();

        /// <summary>Phone mode: upright on the left. Computer mode: big landscape monitor in the middle.</summary>
        bool Portrait => !computerMode;

        PhoneScreen screen = PhoneScreen.Home;
        PhoneApp app = PhoneApp.Report;
        int restaurantTab;
        RestaurantBusiness restaurant;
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
            restaurant = FindAnyObjectByType<RestaurantBusiness>();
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
            ApplyLayout();
            bodyImage.color = computer ? MonitorBezel : Bezel;
            homeLabel.text = computer ? "Desktop" : "Home";
            window.SetActive(true);
            BusinessEmpire.Audio.AudioManager.Play(BusinessEmpire.Audio.Sfx.PhoneOpen, 0.5f);
            feedback = string.Empty;
            ShowScreen(computer ? PhoneScreen.StoreManager : PhoneScreen.Home);
        }

        /// <summary>Upright phone on the left, or landscape monitor in the middle.</summary>
        void ApplyLayout()
        {
            if (Portrait)
            {
                body.anchorMin = body.anchorMax = new Vector2(0f, 0.5f);
                body.pivot = new Vector2(0f, 0.5f);
                body.anchoredPosition = new Vector2(portraitLeftMargin, 0f);
                body.sizeDelta = portraitPhoneSize;
                screenRect.offsetMin = new Vector2(18f, 58f);
                screenRect.offsetMax = new Vector2(-18f, -58f);
                cameraDot.anchorMin = cameraDot.anchorMax = new Vector2(0.5f, 1f);
                cameraDot.anchoredPosition = new Vector2(0f, -29f);
                dimOverlay.color = new Color(0f, 0f, 0f, 0.3f);
                appGrid.cellSize = new Vector2(160f, 175f);
                appGrid.spacing = new Vector2(14f, 14f);
                appGrid.constraintCount = 3;
                appGridRect.offsetMax = new Vector2(0f, 580f);
                navLayout.spacing = 14f;
            }
            else
            {
                body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
                body.pivot = new Vector2(0.5f, 0.5f);
                body.anchoredPosition = Vector2.zero;
                body.sizeDelta = monitorBodySize;
                screenRect.offsetMin = new Vector2(60f, 24f);
                screenRect.offsetMax = new Vector2(-60f, -24f);
                cameraDot.anchorMin = cameraDot.anchorMax = new Vector2(0f, 0.5f);
                cameraDot.anchoredPosition = new Vector2(30f, 0f);
                dimOverlay.color = new Color(0f, 0f, 0f, 0.55f);
                appGrid.cellSize = new Vector2(200f, 210f);
                appGrid.spacing = new Vector2(60f, 24f);
                appGrid.constraintCount = 4;
                appGridRect.offsetMax = new Vector2(0f, 470f);
                navLayout.spacing = 120f;
            }
            foreach (var (element, label, wide, narrow) in navButtons)
            {
                element.preferredWidth = Portrait ? 170f : 240f;
                label.fontSize = Portrait ? 26 : 30;
                label.text = Portrait ? narrow : wide;
            }
            if (homeLabel != null) homeLabel.text = computerMode ? "Desktop" : "Home";
            foreach (var t in tabLabels) t.fontSize = Portrait ? 22 : 30;
            if (titleText != null) titleText.fontSize = Portrait ? 28 : 36;
            foreach (var icon in appIcons) icon.sizeDelta = Portrait ? new Vector2(118f, 118f) : new Vector2(150f, 150f);
        }

        public void Close()
        {
            if (window.activeSelf) BusinessEmpire.Audio.AudioManager.Play(BusinessEmpire.Audio.Sfx.PhoneClose, 0.4f);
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

        void OnTab(int index)
        {
            if (screen == PhoneScreen.Restaurant) restaurantTab = index;
            else app = (PhoneApp)index;
            ShowScreen(screen == PhoneScreen.Restaurant ? PhoneScreen.Restaurant : PhoneScreen.StoreManager);
        }

        void SetTabs(int selected, params string[] labels)
        {
            var buttons = new[] { reportTab, stockTab, ordersTab, staffTab };
            Color off = new Color(0.22f, 0.25f, 0.3f);
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].GetComponentInChildren<Text>().text = labels[i];
                buttons[i].image.color = i == selected ? Accent : off;
            }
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
            $"{(screen == PhoneScreen.Alerts && alertCenter != null ? alertCenter.Alerts.Count : 0)}|{cctv?.WatchedIndex}|" +
            $"{restaurantTab}|{restaurant?.Owned}|{restaurant?.Roster?.Staff.Count}|{restaurant?.Roster?.Candidates.Count}|{restaurant?.PendingSupplyCount}|{restaurant?.Ledger?.PastDays.Count}";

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

            bool tabs = screen == PhoneScreen.StoreManager || (screen == PhoneScreen.Restaurant && restaurant != null && restaurant.Owned);
            tabsRow.gameObject.SetActive(tabs);
            scrollRect.offsetMax = new Vector2(-16f, tabs ? -150f : -80f);

            switch (screen)
            {
                case PhoneScreen.StoreManager:
                    titleText.text = "Store Manager";
                    SetTabs((int)app, "Report", "Stock", "Orders", "Staff");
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
                case PhoneScreen.Restaurant: BuildRestaurant(); break;
                case PhoneScreen.Empire: titleText.text = "Empire - all your businesses"; BuildEmpire(); break;
            }
            foreach (var (text, value) in liveTexts) text.text = value();
            foreach (var a in liveActions) a();
        }

        // ---------------- phone chrome (built once) ----------------

        void BuildChrome()
        {
            window = new GameObject("PhoneWindow", typeof(RectTransform));
            window.transform.SetParent(transform, false);
            Stretch((RectTransform)window.transform, Vector2.zero, Vector2.zero);

            dimOverlay = MakeImage("Dim", window.transform, null, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dimOverlay.rectTransform, Vector2.zero, Vector2.zero);

            bodyImage = MakeImage("PhoneBody", window.transform, roundedSprite, Bezel);
            body = bodyImage.rectTransform;
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
            body.sizeDelta = phoneBodySize;

            // Camera dot on the left bezel (the phone is held sideways)
            var cam = MakeImage("CameraDot", body, knobSprite, new Color(0.15f, 0.15f, 0.18f));
            cameraDot = cam.rectTransform;
            cam.rectTransform.anchorMin = cam.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            cam.rectTransform.anchoredPosition = new Vector2(30f, 0f);
            cam.rectTransform.sizeDelta = new Vector2(18f, 18f);

            var screenImage = MakeImage("Screen", body, roundedSprite, Wallpaper);
            var screenRt = screenImage.rectTransform;
            Stretch(screenRt, new Vector2(60f, 24f), new Vector2(-60f, -24f));
            screenRect = screenRt;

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
            navLayout = nav.gameObject.AddComponent<HorizontalLayoutGroup>();
            navLayout.childAlignment = TextAnchor.MiddleCenter;
            navLayout.spacing = 120f;
            navLayout.padding = new RectOffset(0, 0, 8, 8);
            navLayout.childControlWidth = navLayout.childControlHeight = true;
            navLayout.childForceExpandWidth = navLayout.childForceExpandHeight = false;
            NavButton(navRt, "<  Back", "<  Back", Back);
            homeLabel = NavButton(navRt, "Home", "Home", () => ShowScreen(PhoneScreen.Home));
            NavButton(navRt, "Close  X", "Close", Close);

            // Pages
            var pages = new GameObject("Pages", typeof(RectTransform)).GetComponent<RectTransform>();
            pages.SetParent(screenRt, false);
            Stretch(pages, new Vector2(0f, 76f), new Vector2(0f, -48f));
            BuildHomePage(pages);
            BuildAppPage(pages);
            BuildToast();
        }

        Text NavButton(RectTransform parent, string label, string narrowLabel, Action onClick)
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
            navButtons.Add((le, t, label, narrowLabel));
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

            homeClock = MakeText(rt, "Clock", "09:00", 92, Color.white, TextAnchor.MiddleCenter);
            TopStrip(homeClock.rectTransform, 4f, 110f, 0f, 0f);
            homeClock.fontStyle = FontStyle.Bold;
            homeInfo = MakeText(rt, "Info", "", 28, new Color(0.85f, 0.9f, 1f), TextAnchor.UpperCenter);
            TopStrip(homeInfo.rectTransform, 112f, 70f, 0f, 0f);

            // Two rows of four apps
            var grid = new GameObject("Apps", typeof(RectTransform), typeof(GridLayoutGroup)).GetComponent<RectTransform>();
            grid.SetParent(rt, false);
            grid.anchorMin = new Vector2(0f, 0f);
            grid.anchorMax = new Vector2(1f, 0f);
            grid.pivot = new Vector2(0.5f, 0f);
            grid.offsetMin = new Vector2(0f, 14f);
            grid.offsetMax = new Vector2(0f, 470f);
            var layout = grid.GetComponent<GridLayoutGroup>();
            appGrid = layout;
            appGridRect = grid;
            layout.cellSize = new Vector2(200f, 210f);
            layout.spacing = new Vector2(60f, 24f);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 4;

            AppIcon(grid, "Store Manager", "$", new Color(0.2f, 0.65f, 0.35f), () => ShowScreen(PhoneScreen.StoreManager));
            AppIcon(grid, "Restaurant", "R", new Color(0.85f, 0.45f, 0.15f), () => ShowScreen(PhoneScreen.Restaurant));
            AppIcon(grid, "Empire", "E", new Color(0.55f, 0.4f, 0.8f), () => ShowScreen(PhoneScreen.Empire));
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
            irt.sizeDelta = new Vector2(150f, 150f);
            appIcons.Add(irt);
            var button = icon.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => onClick());
            var g = MakeText(icon.transform, "Glyph", glyph, 80, Color.white, TextAnchor.MiddleCenter);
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
            reportTab = TabButton("Report", () => OnTab(0));
            stockTab = TabButton("Stock", () => OnTab(1));
            ordersTab = TabButton("Orders", () => OnTab(2));
            staffTab = TabButton("Staff", () => OnTab(3));

            var viewport = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)).GetComponent<RectTransform>();
            viewport.SetParent(rt, false);
            Stretch(viewport, new Vector2(16f, 10f), new Vector2(-16f, -150f));
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            scrollRect = viewport;

            content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var vl = content.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(4, 4, 8, 16);
            vl.spacing = 10f;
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
            tabLabels.Add(t);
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

        // =====================================================================
        // Mobile UI kit: every app is built from these pieces, so all screens look
        // the same: section titles, rounded cards, two-line list items with big
        // buttons underneath. Sizes are designed for the upright phone; the office
        // monitor uses the same layout with slightly larger text.
        // =====================================================================

        static readonly Color CardColor = new Color(0.12f, 0.14f, 0.19f);
        static readonly Color SubText = new Color(0.62f, 0.68f, 0.78f);
        static readonly Color Good = new Color(0.5f, 0.92f, 0.55f);
        static readonly Color Bad = new Color(1f, 0.5f, 0.5f);
        static readonly Color Warn = new Color(1f, 0.78f, 0.4f);
        static readonly Color ButtonGrey = new Color(0.25f, 0.28f, 0.35f);
        static readonly Color DangerRed = new Color(0.75f, 0.28f, 0.28f);

        int FS(int size) => computerMode ? size + 3 : size;

        static Func<Color> Fixed(Color c) => () => c;
        static Func<Color> PlusMinus(Func<long> value) => () => value() >= 0 ? Good : Bad;

        RectTransform VStack(Transform parent, string name, int padding, float spacing, Color? background)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            if (background.HasValue)
            {
                var img = go.AddComponent<Image>();
                img.sprite = roundedSprite;
                img.type = roundedSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                img.color = background.Value;
            }
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        RectTransform HStack(Transform parent, float spacing, float minHeight = 0f)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            if (minHeight > 0f) go.GetComponent<LayoutElement>().minHeight = minHeight;
            return (RectTransform)go.transform;
        }

        Text Label(Transform parent, string text, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool flexible = false, bool wrap = true)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = FS(size);
            t.color = color;
            t.text = text;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (flexible) go.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return t;
        }

        Text LiveLabel(Transform parent, Func<string> value, int size, Func<Color> color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool flexible = false, bool wrap = true)
        {
            var t = Label(parent, value(), size, color(), bold, align, flexible, wrap);
            liveTexts.Add((t, () => { t.color = color(); return value(); }));
            return t;
        }

        void SectionTitle(string text)
        {
            var t = Label(content, text.ToUpperInvariant(), 20, SubText, bold: true);
            t.GetComponent<LayoutElement>().minHeight = 34f;
            t.alignment = TextAnchor.LowerLeft;
        }

        RectTransform Card() => VStack(content, "Card", 16, 8, CardColor);

        /// <summary>A label on the left and a value on the right (values refresh twice a second).</summary>
        void Stat(RectTransform card, string label, Func<string> value, Func<Color> color = null, bool bold = false)
        {
            var row = HStack(card, 12f, 36f);
            Label(row, label, bold ? 24 : 22, bold ? Color.white : SubText, bold, TextAnchor.MiddleLeft, flexible: true);
            LiveLabel(row, value, bold ? 26 : 23, color ?? Fixed(Color.white), bold, TextAnchor.MiddleRight, wrap: false);
        }

        /// <summary>Two-line list item: title + value on top, details below. Add buttons with Actions().</summary>
        RectTransform Item(string title, Func<string> right = null, Func<Color> rightColor = null, Func<string> subtitle = null, Color? titleColor = null)
        {
            var card = Card();
            var top = HStack(card, 12f, 34f);
            Label(top, title, 25, titleColor ?? Color.white, bold: true, flexible: true);
            if (right != null) LiveLabel(top, right, 24, rightColor ?? Fixed(Color.white), true, TextAnchor.MiddleRight, wrap: false);
            if (subtitle != null) LiveLabel(card, subtitle, 21, Fixed(SubText));
            return card;
        }

        RectTransform Actions(RectTransform card) => HStack(card, 10f, 56f);

        Button Btn(RectTransform parent, string label, Action onClick, Color? color = null, float width = 0f, float height = 56f)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = roundedSprite;
            img.type = roundedSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color ?? Accent;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            if (width > 0f) { le.minWidth = le.preferredWidth = width; }
            else le.flexibleWidth = 1f;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => onClick());
            var t = MakeText(go.transform, "Label", label, FS(23), Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return button;
        }

        Button PrimaryButton(string label, Action onClick, Color? color = null)
        {
            var row = HStack(content, 10f, 64f);
            return Btn(row, label, onClick, color, 0f, 64f);
        }

        void Note(string text) => Label(content, text, 21, SubText);

        void ShowFeedback()
        {
            if (string.IsNullOrEmpty(feedback)) return;
            var card = VStack(content, "Feedback", 14, 4, new Color(0.3f, 0.24f, 0.1f));
            Label(card, feedback, 22, Warn);
        }

        /// <summary>A big status line at the top of an app.</summary>
        void Banner(Func<string> text, Func<Color> color)
        {
            var card = Card();
            LiveLabel(card, text, 26, color, bold: true);
        }

        static string Skills(EmployeeRecord e) => $"Speed {e.Efficiency}/5 · Service {e.CustomerService}/5 · Reliability {e.Reliability}/5 · {e.ExperienceYears} yrs";

        static string FormatTime(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        // ---------------- Store Manager: Report ----------------

        void BuildReport()
        {
            if (account == null) { Note("No business account found."); return; }
            Banner(() => clock != null
                ? $"Day {account.Day}  ·  {clock.TimeText}  ·  {(clock.IsStoreOpen ? "OPEN until 21:00" : clock.IsDayOver ? "Day over" : clock.HasOpenedToday ? "Closed" : "Not open yet")}"
                : $"Day {account.Day}", () => clock != null && clock.IsStoreOpen ? Good : Warn);

            SectionTitle("Sales today");
            var sales = Card();
            Stat(sales, "Customers served", () => account.Today.SalesCount.ToString());
            Stat(sales, "Revenue", () => Money.Format(account.Today.RevenueCents), bold: true);
            Stat(sales, "Cash", () => Money.Format(account.Today.CashCents));
            Stat(sales, "Card", () => Money.Format(account.Today.CardCents));
            Stat(sales, "Mobile NFC", () => Money.Format(account.Today.NfcCents));
            Stat(sales, "Supplies sold to restaurant", () => account.Today.SuppliedToRestaurantCents > 0 ? Money.Format(account.Today.SuppliedToRestaurantCents) : "-");

            SectionTitle("Costs today");
            var costs = Card();
            Stat(costs, "Cost of goods sold", () => "-" + Money.Format(account.Today.CostOfGoodsCents));
            Stat(costs, "Rent", () => account.Today.RentCents > 0 ? "-" + Money.Format(account.Today.RentCents) : $"{Money.Format(Bookkeeping != null ? Bookkeeping.RentPerDayCents : 0)} at day end", Fixed(SubText));
            Stat(costs, "Electricity", () => account.Today.ElectricityCents > 0 ? "-" + Money.Format(account.Today.ElectricityCents) : $"{Money.Format(Bookkeeping != null ? Bookkeeping.ElectricityPerDayCents : 0)} at day end", Fixed(SubText));
            Stat(costs, "Salaries", () => account.Today.SalariesCents > 0 ? "-" + Money.Format(account.Today.SalariesCents) : $"{Money.Format(roster != null ? roster.TotalDailySalariesCents : 0)} at day end", Fixed(SubText));
            Stat(costs, "Hiring fees", () => "-" + Money.Format(account.Today.HiringFeesCents));
            Stat(costs, "Stolen goods", () => "-" + Money.Format(account.Today.TheftLossCents), () => account.Today.TheftLossCents > 0 ? Bad : Color.white);

            SectionTitle("Result");
            var result = Card();
            Stat(result, "Gross profit", () => Money.Format(account.Today.GrossProfitCents));
            Stat(result, "Mission rewards", () => "+" + Money.Format(account.Today.OtherIncomeCents));
            Stat(result, "Net profit", () => Money.Format(account.Today.NetProfitCents), PlusMinus(() => account.Today.NetProfitCents), bold: true);
            Stat(result, "Balance", () => Money.Format(account.BalanceCents), bold: true);

            SectionTitle("Store health");
            var health = Card();
            Stat(health, "Missed sales (sold out)", () => account.Today.MissedSales.ToString(), () => account.Today.MissedSales > 0 ? Warn : Color.white);
            Stat(health, "Average wait at the till", () => account.Today.TillWaitCount > 0 ? $"{account.Today.AverageTillWaitSeconds:0} s" : "-",
                () => account.Today.AverageTillWaitSeconds > 40f ? Warn : Color.white);
            Stat(health, "Shoplifters (got away / caught)", () => $"{account.Today.Thefts} / {account.Today.ThievesCaught}", () => account.Today.Thefts > 0 ? Bad : Color.white);
            if (cleanliness != null)
                Stat(health, "Cleanliness", () => $"{cleanliness.Cleanliness * 100f:0}%  ({cleanliness.Spots.Count} spills)", () => cleanliness.Cleanliness >= 0.7f ? Color.white : Warn);
            if (roster != null) Stat(health, "Staff", () => $"{roster.Staff.Count}  ·  {Money.Format(roster.TotalDailySalariesCents)}/day");

            ShowFeedback();
            if (clock != null && clock.IsStoreOpen) PrimaryButton("Close the store early", () => { clock.CloseStore(); Rebuild(); }, DangerRed);
            if (flow != null) PrimaryButton("Save game", () => { feedback = flow.SaveNow() ? "Game saved." : "Could not save."; Rebuild(); }, ButtonGrey);

            if (account.PastDays.Count > 0)
            {
                SectionTitle("Previous days");
                for (int i = account.PastDays.Count - 1; i >= 0; i--)
                {
                    var d = account.PastDays[i];
                    Item($"Day {d.Day}", () => Money.Format(d.NetProfitCents), PlusMinus(() => d.NetProfitCents),
                        () => $"{d.SalesCount} sales · revenue {Money.Format(d.RevenueCents)} · balance {Money.Format(d.ClosingBalanceCents)}");
                }
            }
        }

        BusinessDay Bookkeeping => account != null ? account.GetComponent<BusinessDay>() : null;

        // ---------------- Store Manager: Stock & prices ----------------

        void BuildStock()
        {
            if (inventory == null || inventory.Catalog == null) { Note("No inventory found."); return; }
            Note("Shelf and storage stock for every product. Change your price in 10c steps - higher prices mean fewer buyers.");
            foreach (var product in inventory.Catalog.Products)
            {
                if (product == null) continue;
                var p = product;
                var card = Item(p.DisplayName,
                    () => Money.Format(inventory.GetSellPrice(p)),
                    () => inventory.GetSellPrice(p) > p.PriceCents ? Warn : inventory.GetSellPrice(p) < p.PriceCents ? Good : Color.white,
                    () => $"Shelf {inventory.GetShelfStock(p)}/{inventory.CapacityOf(p)}  ·  Storage {inventory.GetBackroomStock(p)}  ·  cost {Money.Format(p.CostCents)}" +
                          (inventory.GetShelfStock(p) == 0 ? "  ·  <color=#FF8080>shelf empty</color>" : string.Empty));
                var a = Actions(card);
                Btn(a, "- 10c", () => inventory.SetSellPrice(p, inventory.GetSellPrice(p) - 10), ButtonGrey);
                Btn(a, "+ 10c", () => inventory.SetSellPrice(p, inventory.GetSellPrice(p) + 10), ButtonGrey);
            }
        }

        // ---------------- Store Manager: Orders ----------------

        void BuildOrders()
        {
            if (supplier == null || inventory == null) { Note("No supplier found."); return; }
            Banner(() => $"Balance {Money.Format(account != null ? account.BalanceCents : 0)}", Fixed(Color.white));
            Note($"Cases are delivered by truck to the back alley in about {supplier.DeliverySeconds:0} s.");
            ShowFeedback();
            long everything = supplier.OneOfEverythingCostCents(inventory.Catalog);
            PrimaryButton($"Order 1 case of everything  ·  {Money.Format(everything)}", () =>
            {
                feedback = supplier.TryOrderOneOfEverything(inventory.Catalog)
                    ? $"Ordered 1 case of every product for {Money.Format(everything)}. The truck is on its way."
                    : $"Not enough money ({Money.Format(everything)} needed).";
                Rebuild();
            });

            if (supplier.Pending.Count > 0)
            {
                SectionTitle("On the way");
                var card = Card();
                foreach (var delivery in supplier.Pending)
                {
                    var d = delivery;
                    Stat(card, $"{d.Product.DisplayName} x{d.Cases}", () => FormatTime(d.SecondsLeft), Fixed(Warn));
                }
            }

            SectionTitle("Order cases");
            foreach (var product in inventory.Catalog.Products)
            {
                if (product == null) continue;
                var p = product;
                var card = Item(p.DisplayName, () => Money.Format(p.CaseCostCents), Fixed(Color.white),
                    () => $"Case of {p.UnitsPerCase}  ·  Shelf {inventory.GetShelfStock(p)}  ·  Storage {inventory.GetBackroomStock(p)}");
                Btn(Actions(card), "Order 1 case", () =>
                {
                    feedback = supplier.TryOrder(p)
                        ? $"Ordered 1 case of {p.DisplayName} for {Money.Format(p.CaseCostCents)}."
                        : $"Not enough money for {p.DisplayName} ({Money.Format(p.CaseCostCents)}).";
                    Rebuild();
                });
            }
        }

        // ---------------- Store Manager: Staff ----------------

        void BuildStaff()
        {
            if (roster == null) { Note("No staff system found."); return; }
            var summary = Card();
            Stat(summary, "Employees", () => roster.Staff.Count.ToString());
            Stat(summary, "Salaries per day", () => Money.Format(roster.TotalDailySalariesCents), bold: true);
            ShowFeedback();

            SectionTitle("Your staff");
            if (roster.Staff.Count == 0) Note("Nobody hired yet - pick someone from the candidates below.");
            foreach (var employee in roster.Staff)
            {
                var e = employee;
                var role = roster.RoleDef(e.Role);
                var card = Item(e.Name, () => $"{Money.Format(e.DailySalaryCents)}/day", Fixed(Color.white),
                    () => $"{role.DisplayName}  ·  {WorkerStatus(e)}", role.UniformColor);
                Btn(Actions(card), "Fire", () => { roster.Fire(e); feedback = $"{e.Name} was let go."; Rebuild(); }, DangerRed);
            }

            SectionTitle("Candidates");
            foreach (var candidate in roster.Candidates)
            {
                var c = candidate;
                var role = roster.RoleDef(c.Role);
                if (role == null) continue;
                bool locked = !roster.IsRoleUnlocked(c.Role);
                bool full = roster.CountOf(c.Role) >= role.MaxPerStore;
                var card = Item(c.Name, () => $"{Money.Format(c.DailySalaryCents)}/day", Fixed(Color.white),
                    () => $"{role.DisplayName}  ·  {Skills(c)}", role.UniformColor);
                string label = locked ? $"Locked - {roster.LockedReason(c.Role)}" : full ? $"Full ({role.MaxPerStore} max)" : $"Hire  ·  fee {Money.Format(role.HiringFeeCents)}";
                Btn(Actions(card), label, () =>
                {
                    feedback = roster.Hire(c) ? $"Hired {c.Name} as {role.DisplayName}. They are on their way in." : roster.LastHireError;
                    Rebuild();
                }, locked || full ? ButtonGrey : (Color?)null);
            }
            PrimaryButton("New candidates", () => { roster.RefreshCandidates(); feedback = "New candidates are in."; Rebuild(); }, ButtonGrey);

            if (roster.Notes.Count > 0)
            {
                SectionTitle("Staff notes");
                var notes = Card();
                foreach (var n in roster.Notes) Label(notes, n, 21, SubText);
            }
        }

        string WorkerStatus(EmployeeRecord e)
        {
            foreach (var w in FindObjectsByType<EmployeeWorker>())
                if (w.Record == e) return w.Status;
            return "-";
        }

        // ---------------- Missions ----------------

        void BuildMissions()
        {
            Banner(() => clock != null ? $"Day {clock.Day}  ·  {clock.TimeText}" : "Today", Fixed(Color.white));
            if (guide != null && !guide.IsDone)
            {
                SectionTitle($"First day guide  ·  step {(int)guide.Step + 1} of {(int)GuideStep.Done}");
                var card = Card();
                LiveLabel(card, () => guide.Title, 26, Fixed(Warn), bold: true);
                LiveLabel(card, () => guide.Hint, 22, Fixed(Color.white));
            }
            if (restaurant != null && !restaurant.Owned && account != null)
            {
                SectionTitle("Big goal");
                Item($"Buy {restaurant.DisplayName}",
                    () => $"{Mathf.Clamp01((float)account.BalanceCents / restaurant.PurchasePriceCents) * 100f:0}%",
                    () => restaurant.CanAffordPurchase ? Good : Warn,
                    () => $"{Money.Format(account.BalanceCents)} of {Money.Format(restaurant.PurchasePriceCents)}");
            }
            SectionTitle("Today's missions");
            if (missions == null || missions.Missions.Count == 0)
            {
                Note(guide != null && !guide.IsDone ? "Daily missions start after the first-day guide." : "No missions today - new ones arrive every morning.");
                return;
            }
            foreach (var mission in missions.Missions)
            {
                var m = mission;
                Item(m.Title, () => m.Completed ? "DONE" : m.Failed ? "MISSED" : $"+{Money.Format(m.RewardCents)}",
                    () => m.Completed ? Good : m.Failed ? Bad : Warn, () => MissionManager.Describe(m));
            }
            Note("Rewards are paid into your account as soon as a mission is done.");
        }

        // ---------------- Map ----------------

        void BuildMap()
        {
            if (travel == null) { Note("No map in this city."); return; }
            var card = VStack(content, "MapCard", 8, 0, CardColor);
            var mapBg = MakeImage("Map", card, roundedSprite, new Color(0.2f, 0.36f, 0.22f));
            var le = mapBg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = computerMode ? 440f : 290f;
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
                var marker = MapDot(mapRt, d == TravelDestination.Home ? "H" : d == TravelDestination.Restaurant ? "R" : "S",
                    d == TravelDestination.Home ? new Color(0.35f, 0.65f, 1f) : d == TravelDestination.Restaurant ? new Color(0.95f, 0.5f, 0.15f) : new Color(0.3f, 0.85f, 0.4f), 40f, roundedSprite);
                PlaceOnMap(marker, p.transform.position);
            }
            if (travel.Car != null)
            {
                var car = MapDot(mapRt, "", new Color(1f, 0.6f, 0.2f), 20f, roundedSprite);
                liveActions.Add(() => PlaceOnMap(car, travel.Car.transform.position));
            }
            var you = MapDot(mapRt, "", Color.white, 24f, knobSprite);
            liveActions.Add(() => PlaceOnMap(you, travel.PlayerPosition));
            Label(card, "  <color=#59A6FF>H</color> Home    <color=#4DD966>S</color> Grocery store    <color=#F28026>R</color> Restaurant    <color=#FF9933>■</color> Car    ● You", 20, SubText);

            ShowFeedback();
            SectionTitle("Places");
            foreach (TravelDestination d in Enum.GetValues(typeof(TravelDestination)))
            {
                var p = travel.Point(d);
                if (p == null) continue;
                var dest = d;
                var item = Item(p.DisplayName,
                    () => travel.IsPlayerAt(dest) ? "You are here" : $"{travel.DistanceTo(dest):0} m",
                    () => travel.IsPlayerAt(dest) ? Good : Color.white,
                    () => travel.IsPlayerAt(dest) ? "You are here." : travel.HasVisited(dest)
                        ? $"Fast travel takes {travel.FastTravelMinutes:0} min and brings your car."
                        : "Drive or walk there once to unlock fast travel.");
                if (travel.HasVisited(dest))
                {
                    var go = Btn(Actions(item), "Fast travel", () =>
                    {
                        if (travel.FastTravel(dest)) Close();
                        else { travel.CanFastTravel(dest, out string why); feedback = why; Rebuild(); }
                    }).transform.parent.gameObject;
                    liveActions.Add(() => go.SetActive(!travel.IsPlayerAt(dest)));
                }
            }
        }

        void MapRect(RectTransform map, Vector4 worldRect, Color color)
        {
            var img = MakeImage("Rect", map, null, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = cityMap.Normalize(new Vector3(worldRect.x, 0f, worldRect.y));
            rt.anchorMax = cityMap.Normalize(new Vector3(worldRect.z, 0f, worldRect.w));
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
                var t = MakeText(rt, "Label", label, 26, Color.white, TextAnchor.MiddleCenter);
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

        // ---------------- Alerts ----------------

        void BuildAlerts()
        {
            if (alertCenter == null) { Note("Alerts are not available here."); return; }
            var top = HStack(content, 10f, 56f);
            Label(top, $"{alertCenter.Alerts.Count} alerts  ·  newest first", 22, SubText, flexible: true);
            if (alertCenter.Alerts.Count > 0) Btn(top, "Clear all", () => { alertCenter.Clear(); Rebuild(); }, ButtonGrey, 170f);
            if (alertCenter.Alerts.Count == 0)
            {
                Note("All quiet. Sold-out products, long queues, spills, deliveries, shoplifters and restaurant news show up here.");
                return;
            }
            foreach (var alert in alertCenter.Alerts)
            {
                var card = VStack(content, "Alert", 14, 4, CardColor);
                var row = HStack(card, 10f);
                var bar = MakeImage("Bar", row, null, AlertColor(alert.Kind));
                var ble = bar.gameObject.AddComponent<LayoutElement>();
                ble.minWidth = ble.preferredWidth = 6f;
                ble.minHeight = 40f;
                var texts = VStack(row, "Texts", 0, 2, null);
                texts.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                Label(texts, $"Day {alert.Day}  ·  {alert.TimeText}", 19, SubText);
                Label(texts, alert.Message, 22, AlertColor(alert.Kind));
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
            rt.anchoredPosition = new Vector2(0f, -86f);     // top centre, below the money bar
            rt.sizeDelta = new Vector2(760f, 56f);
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
            br.offsetMin = new Vector2(10f, 10f);
            br.offsetMax = new Vector2(18f, -10f);
            toastText = MakeText(rt, "Text", "", 22, Color.white, TextAnchor.MiddleLeft);
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            toastText.verticalOverflow = VerticalWrapMode.Truncate;
            Stretch(toastText.rectTransform, new Vector2(30f, 2f), new Vector2(-16f, -2f));
            toast.SetActive(false);
        }

        void ShowToast(Alert alert)
        {
            if (toast == null || alert == null) return;
            if (IsOpen) return;                         // the phone already shows the Alerts badge
            if (!ShowsPopup(alert.Kind)) return;        // everything else only goes to the badge + Alerts app
            toastText.text = alert.Message;
            toastBar.color = AlertColor(alert.Kind);
            toastTimer = alert.IsUrgent ? 5f : 3f;
            toast.SetActive(true);
            toast.transform.SetAsLastSibling();
        }

        /// <summary>Only important things pop up on the main screen; the rest wait quietly in the Alerts app.</summary>
        static bool ShowsPopup(AlertKind kind) =>
            kind == AlertKind.Suspicious || kind == AlertKind.Theft || kind == AlertKind.ThiefCaught || kind == AlertKind.TruckArrived;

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

        // ---------------- CCTV ----------------

        static bool IsRestaurantCamera(SecurityCamera c) =>
            c != null && c.GetComponentInParent<BusinessEmpire.Restaurants.RestaurantBusiness>(true) != null;

        /// <summary>Cameras of the chosen business (0 = grocery store, 1 = restaurant).</summary>
        List<SecurityCamera> CamerasOf(int business)
        {
            var list = new List<SecurityCamera>();
            foreach (var c in cctv.Cameras)
                if (IsRestaurantCamera(c) == (business == 1)) list.Add(c);
            return list;
        }

        void BuildCCTV()
        {
            if (cctv == null || cctv.Cameras.Count == 0) { Note("No cameras installed."); return; }
            bool ownsRestaurant = restaurant != null && restaurant.Owned;
            if (!ownsRestaurant) cctvBusiness = 0;

            // 1) pick the business
            SectionTitle("Business");
            var pick = HStack(content, 10f, 56f);
            Btn(pick, "Grocery Store", () => { cctvBusiness = 0; cctv.StopWatching(); Rebuild(); }, cctvBusiness == 0 ? Accent : ButtonGrey);
            if (ownsRestaurant)
                Btn(pick, restaurant.DisplayName, () => { cctvBusiness = 1; cctv.StopWatching(); Rebuild(); }, cctvBusiness == 1 ? Accent : ButtonGrey);

            var cams = CamerasOf(cctvBusiness);
            if (cams.Count == 0) { Note("No cameras installed here."); return; }
            if (!cctv.IsWatching || !cams.Contains(cctv.Watched)) cctv.Watch(cams[0]);
            var cam = cctv.Watched;
            int camNumber = cams.IndexOf(cam);

            var card = VStack(content, "FeedCard", 8, 6, Color.black);
            var feedBox = new GameObject("Picture", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            feedBox.transform.SetParent(card, false);
            var fle = feedBox.GetComponent<LayoutElement>();
            fle.preferredHeight = fle.minHeight = computerMode ? 480f : 290f;
            var raw = feedBox.GetComponent<RawImage>();
            raw.texture = cctv.Feed;
            raw.raycastTarget = false;
            var label = MakeText(feedBox.transform, "Label", $"CAM {camNumber + 1}  ·  {cam.DisplayName}", FS(22), Color.white, TextAnchor.UpperLeft);
            Stretch(label.rectTransform, new Vector2(12f, 8f), new Vector2(-12f, -8f));
            var rec = MakeText(feedBox.transform, "Rec", "", FS(20), new Color(1f, 0.35f, 0.35f), TextAnchor.LowerRight);
            Stretch(rec.rectTransform, new Vector2(12f, 8f), new Vector2(-12f, -8f));
            liveTexts.Add((rec, () => $"● REC  Day {(clock != null ? clock.Day : 1)}  {(clock != null ? clock.TimeText : "")}"));

            Banner(() => SuspiciousText(), () => SuspiciousColor());

            SectionTitle("Camera locations");
            for (int i = 0; i < cams.Count; i += 2)
            {
                var row = HStack(content, 10f, 56f);
                for (int j = i; j < Mathf.Min(i + 2, cams.Count); j++)
                {
                    var target = cams[j];
                    Btn(row, $"{j + 1}. {target.DisplayName}", () => { cctv.Watch(target); Rebuild(); },
                        target == cam ? Accent : ButtonGrey);
                }
            }
            Note("Only the camera you are watching records - it saves battery.");
        }

        string SuspiciousText()
        {
            foreach (var c in FindObjectsByType<BusinessEmpire.Customers.CustomerController>())
                if (c.IsStealing) return "Someone is leaving without paying!";
            return "All quiet";
        }

        Color SuspiciousColor() => SuspiciousText().StartsWith("All") ? Good : Bad;

        // ---------------- Restaurant ----------------

        void BuildRestaurant()
        {
            if (restaurant == null) { titleText.text = "Restaurant"; Note("There is no restaurant in this city yet."); return; }
            if (!restaurant.Owned) { BuildRestaurantForSale(); return; }
            titleText.text = restaurant.DisplayName;
            SetTabs(restaurantTab, "Overview", "Menu", "Kitchen", "Staff");
            switch (restaurantTab)
            {
                case 0: BuildRestaurantOverview(); break;
                case 1: BuildRestaurantMenu(); break;
                case 2: BuildRestaurantKitchen(); break;
                default: BuildRestaurantStaff(); break;
            }
        }

        void BuildRestaurantForSale()
        {
            titleText.text = restaurant.DisplayName;
            var hero = Card();
            Label(hero, "FOR SALE", 22, Warn, bold: true);
            Label(hero, Money.Format(restaurant.PurchasePriceCents), 44, Color.white, bold: true);
            Label(hero, "A sit-down fast-food restaurant on Main Street, west of your grocery store.", 22, SubText);
            LiveLabel(hero, () => $"You have {Money.Format(account != null ? account.BalanceCents : 0)}", 24,
                () => restaurant.CanAffordPurchase ? Good : Warn, bold: true);

            SectionTitle("What you get");
            var card = Card();
            Stat(card, "Tables", () => restaurant.Tables.Count.ToString());
            Stat(card, "Menu", () => "8 fast-food items");
            Stat(card, "Starter supplies", () => "included");
            Label(card, "Burgers, fried chicken, chicken sandwiches, pizza, hot dogs, fries, cola and milkshakes. Guests pay at the billing counter. Ingredients come from YOUR grocery store, which earns 10% on them. Chefs cook, waiters serve, a cashier takes payments, a manager re-orders.", 21, SubText);

            ShowFeedback();
            PrimaryButton($"Buy for {Money.Format(restaurant.PurchasePriceCents)}", () => { restaurant.Buy(out feedback); Rebuild(); },
                restaurant.CanAffordPurchase ? new Color(0.25f, 0.7f, 0.35f) : ButtonGrey);
            Note("You can also buy it at the FOR SALE sign by the restaurant door.");
        }

        void BuildRestaurantOverview()
        {
            var ledger = restaurant.Ledger;
            Banner(() => restaurant.IsOpen ? "OPEN for guests" : restaurant.ClosedReason, () => restaurant.IsOpen ? Good : Warn);
            if (ledger == null) return;
            var now = Card();
            Stat(now, "Tables in use", () =>
            {
                int used = 0;
                foreach (var t in restaurant.Tables) if (t.State != TableState.Free) used++;
                return $"{used} / {restaurant.Tables.Count}";
            });
            Stat(now, "Orders in the kitchen", () => restaurant.Orders.Count.ToString());
            var billing = restaurant.GetComponentInChildren<BillingCounter>();
            if (billing != null)
                Stat(now, "Waiting to pay at the counter", () => billing.WaitingCount.ToString(), () => billing.WaitingCount >= 3 ? Warn : Color.white);

            SectionTitle("Today");
            var today = Card();
            Stat(today, "Guests served", () => ledger.Today.Diners.ToString());
            Stat(today, "Left unhappy", () => ledger.Today.LeftUnhappy.ToString(), () => ledger.Today.LeftUnhappy > 0 ? Warn : Color.white);
            Stat(today, "Revenue", () => Money.Format(ledger.Today.RevenueCents), bold: true);
            Stat(today, "Cash / Card / NFC", () => $"{Money.Format(ledger.Today.CashCents)} / {Money.Format(ledger.Today.CardCents)} / {Money.Format(ledger.Today.NfcCents)}");

            SectionTitle("Costs");
            var costs = Card();
            Stat(costs, "Food (ingredients used)", () => "-" + Money.Format(ledger.Today.FoodCostCents));
            Stat(costs, "Rent + electricity", () => ledger.Today.RentCents > 0 ? "-" + Money.Format(ledger.Today.RentCents + ledger.Today.ElectricityCents)
                : $"{Money.Format(ledger.RentPerDayCents + ledger.ElectricityPerDayCents)} at day end", Fixed(SubText));
            Stat(costs, "Salaries", () => ledger.Today.SalariesCents > 0 ? "-" + Money.Format(ledger.Today.SalariesCents)
                : $"{Money.Format(restaurant.Roster != null ? restaurant.Roster.TotalDailySalariesCents : 0)} at day end", Fixed(SubText));
            Stat(costs, "Hiring fees", () => "-" + Money.Format(ledger.Today.HiringFeesCents));
            Stat(costs, "Ingredients bought", () => Money.Format(ledger.Today.SuppliesBoughtCents), Fixed(SubText));

            SectionTitle("Result");
            var result = Card();
            Stat(result, "Gross profit", () => Money.Format(ledger.Today.GrossProfitCents));
            Stat(result, "Net profit so far", () => Money.Format(ledger.Today.NetProfitCents), PlusMinus(() => ledger.Today.NetProfitCents), bold: true);

            if (ledger.PastDays.Count > 0)
            {
                SectionTitle("Previous days");
                for (int i = ledger.PastDays.Count - 1; i >= 0; i--)
                {
                    var d = ledger.PastDays[i];
                    Item($"Day {d.Day}", () => Money.Format(d.NetProfitCents), PlusMinus(() => d.NetProfitCents),
                        () => $"{d.Diners} guests · {d.LeftUnhappy} unhappy · revenue {Money.Format(d.RevenueCents)}");
                }
            }
        }

        void BuildRestaurantMenu()
        {
            Note("Change prices in 25c steps. Higher prices: fewer guests order that item.");
            foreach (var item in restaurant.Menu.Items)
            {
                if (item == null) continue;
                var m = item;
                long cost = 0;
                foreach (var r in m.Recipe) if (r.Ingredient != null) cost += restaurant.UnitCost(r.Ingredient) * r.Units;
                var card = Item(m.DisplayName, () => Money.Format(restaurant.PriceOf(m)),
                    () => restaurant.PriceOf(m) > m.PriceCents ? Warn : restaurant.PriceOf(m) < m.PriceCents ? Good : Color.white,
                    () => $"{m.Kind}  ·  ingredients {Money.Format(cost)}  ·  " + (restaurant.CanMake(m) ? "<color=#80EB8C>available</color>" : "<color=#FF8080>out of ingredients</color>"));
                var a = Actions(card);
                Btn(a, "- 25c", () => restaurant.SetPrice(m, restaurant.PriceOf(m) - 25), ButtonGrey);
                Btn(a, "+ 25c", () => restaurant.SetPrice(m, restaurant.PriceOf(m) + 25), ButtonGrey);
            }
        }

        void BuildRestaurantKitchen()
        {
            Note($"Ingredients come from your grocery store at cost + {restaurant.SupplyMarkup * 100f:0}%, delivered in about 25 s.");
            ShowFeedback();
            long restock = restaurant.RestockCostCents();
            PrimaryButton(restock > 0 ? $"Restock everything low  ·  {Money.Format(restock)}" : "Kitchen is well stocked", () =>
            {
                int n = restaurant.OrderRestock();
                feedback = n > 0 ? $"Ordered {n} ingredient(s) from your grocery store." : "Nothing needed (or not enough money).";
                Rebuild();
            }, restock > 0 ? (Color?)null : ButtonGrey);
            SectionTitle("Pantry");
            foreach (var ingredient in restaurant.Menu.Ingredients)
            {
                if (ingredient == null) continue;
                var i = ingredient;
                var card = Item(i.DisplayName, () => $"{restaurant.Units(i)} / {restaurant.CapacityOf(i)}",
                    () => restaurant.Units(i) == 0 ? Bad : restaurant.Units(i) < restaurant.CapacityOf(i) / 4 ? Warn : Color.white,
                    () =>
                    {
                        int way = restaurant.UnitsOnTheWay(i);
                        return $"Pack of {i.PackUnits}  ·  {Money.Format(Mathf.RoundToInt(i.PackCostCents * (1f + restaurant.SupplyMarkup)))}" + (way > 0 ? $"  ·  <color=#FFC766>{way} on the way</color>" : string.Empty);
                    });
                Btn(Actions(card), "Order 1 pack", () => { restaurant.OrderSupplies(i, 1, out feedback); Rebuild(); });
            }
        }

        void BuildRestaurantStaff()
        {
            var r = restaurant.Roster;
            if (r == null) { Note("No staff system."); return; }
            var summary = Card();
            Stat(summary, "Employees", () => r.Staff.Count.ToString());
            Stat(summary, "Salaries per day", () => Money.Format(r.TotalDailySalariesCents), bold: true);
            Stat(summary, "Can open", () => r.HasCrew ? "Yes" : "Needs a chef + a waiter", () => r.HasCrew ? Good : Warn);
            ShowFeedback();

            SectionTitle("Your staff");
            if (r.Staff.Count == 0) Note("Nobody hired yet. Hire at least one chef and one waiter to open.");
            foreach (var employee in r.Staff)
            {
                var e = employee;
                var role = r.RoleDef(e.Role);
                var card = Item(e.Name, () => $"{Money.Format(e.DailySalaryCents)}/day", Fixed(Color.white),
                    () => { var w = r.WorkerOf(e); return $"{role.DisplayName}  ·  {(w != null ? w.Status : "-")}"; }, role.UniformColor);
                Btn(Actions(card), "Fire", () => { r.Fire(e); feedback = $"{e.Name} was let go."; Rebuild(); }, DangerRed);
            }

            SectionTitle("Candidates");
            foreach (var candidate in r.Candidates)
            {
                var c = candidate;
                var role = r.RoleDef(c.Role);
                if (role == null) continue;
                bool full = r.CountOf(c.Role) >= role.MaxPerStore;
                var card = Item(c.Name, () => $"{Money.Format(c.DailySalaryCents)}/day", Fixed(Color.white),
                    () => $"{role.DisplayName}  ·  {Skills(c)}", role.UniformColor);
                Btn(Actions(card), full ? $"Full ({role.MaxPerStore} max)" : $"Hire  ·  fee {Money.Format(role.HiringFeeCents)}", () =>
                {
                    feedback = r.Hire(c) ? $"Hired {c.Name} as {role.DisplayName}." : r.LastHireError;
                    Rebuild();
                }, full ? ButtonGrey : (Color?)null);
            }
            PrimaryButton("New candidates", () => { r.RefreshCandidates(); feedback = "New candidates are in."; Rebuild(); }, ButtonGrey);
        }

        // ---------------- Empire ----------------

        void BuildEmpire()
        {
            if (account == null) { Note("No accounts."); return; }
            var ledger = restaurant != null ? restaurant.Ledger : null;
            bool owned = restaurant != null && restaurant.Owned && ledger != null;

            var wallet = Card();
            Label(wallet, "OWNER WALLET", 20, SubText, bold: true);
            LiveLabel(wallet, () => Money.Format(account.BalanceCents), 44, Fixed(Color.white), bold: true);
            Label(wallet, owned ? "2 businesses" : "1 business", 21, SubText);

            SectionTitle($"Today  ·  Day {account.Day}");
            var g = Item("Grocery store", () => Money.Format(account.Today.NetProfitCents), PlusMinus(() => account.Today.NetProfitCents),
                () => $"Revenue {Money.Format(account.Today.RevenueCents)}  ·  {account.Today.SalesCount} sales");
            if (owned)
                Item(restaurant.DisplayName, () => Money.Format(ledger.Today.NetProfitCents), PlusMinus(() => ledger.Today.NetProfitCents),
                    () => $"Revenue {Money.Format(ledger.Today.RevenueCents)}  ·  {ledger.Today.Diners} guests");
            var total = Card();
            Stat(total, "Empire net profit so far", () => Money.Format(account.Today.NetProfitCents + (owned ? ledger.Today.NetProfitCents : 0)),
                PlusMinus(() => account.Today.NetProfitCents + (owned ? ledger.Today.NetProfitCents : 0)), bold: true);
            if (owned) Note("Supplies your grocery store sells to your restaurant are counted once: the store earns the markup, the restaurant pays it.");

            if (!owned && restaurant != null)
            {
                SectionTitle("Next business");
                Item($"Buy {restaurant.DisplayName}",
                    () => $"{Mathf.Clamp01((float)account.BalanceCents / restaurant.PurchasePriceCents) * 100f:0}%",
                    () => restaurant.CanAffordPurchase ? Good : Warn,
                    () => $"{Money.Format(account.BalanceCents)} of {Money.Format(restaurant.PurchasePriceCents)}");
            }

            if (account.PastDays.Count > 0)
            {
                SectionTitle("Previous days");
                for (int i = account.PastDays.Count - 1; i >= 0; i--)
                {
                    var day = account.PastDays[i];
                    RestaurantDailyReport rd = null;
                    if (ledger != null) foreach (var d in ledger.PastDays) if (d.Day == day.Day) rd = d;
                    long sum = day.NetProfitCents + (rd != null ? rd.NetProfitCents : 0);
                    Item($"Day {day.Day}", () => Money.Format(sum), PlusMinus(() => sum),
                        () => $"Grocery {Money.Format(day.NetProfitCents)}" + (rd != null ? $"  ·  Restaurant {Money.Format(rd.NetProfitCents)}" : string.Empty));
                }
            }
        }

        // ---------------- Settings ----------------

        void BuildSettings()
        {
            SectionTitle("Controls");
            var controls = Card();
            SliderRow(controls, "Joystick size", JoystickSizer.MinScale, JoystickSizer.MaxScale, JoystickSizer.CurrentScale,
                JoystickSizer.SetScale, v => $"{v * 100f:0}%");
            SliderRow(controls, "Camera sensitivity", 0.4f, 2.5f, input != null ? input.LookSensitivity : 1f, v =>
            {
                if (input != null) input.LookSensitivity = v;
                PlayerPrefs.SetFloat(PlayerInputReader.LookSensitivityKey, v);
                PlayerPrefs.Save();
            }, v => $"{v:0.0}x");

            SectionTitle("Sound");
            var sound = Card();
            SliderRow(sound, "Music", 0f, 1f, BusinessEmpire.Audio.AudioManager.MusicVolume,
                BusinessEmpire.Audio.AudioManager.SetMusicVolume, v => v <= 0.001f ? "Off" : $"{v * 100f:0}%");
            SliderRow(sound, "Sound effects", 0f, 1f, BusinessEmpire.Audio.AudioManager.SfxVolume,
                BusinessEmpire.Audio.AudioManager.SetSfxVolume, v => v <= 0.001f ? "Off" : $"{v * 100f:0}%");

            SectionTitle("Car steering");
            var steer = Card();
            var steerRow = HStack(steer, 10f, 56f);
            bool wheel = DrivingHUD.UseWheel;
            Btn(steerRow, "Joystick", () => { SetSteering(false); Rebuild(); }, !wheel ? Accent : ButtonGrey);
            Btn(steerRow, "Steering wheel", () => { SetSteering(true); Rebuild(); }, wheel ? Accent : ButtonGrey);
            Label(steer, wheel ? "Turn the wheel with your thumb (bottom left) while driving." : "Steer with the left joystick while driving.", 21, SubText);

            SectionTitle("Display");
            var display = Card();
            var gfxRow = HStack(display, 10f, 56f);
            Label(gfxRow, "Graphics", 23, Color.white, flexible: true);
            bool high = GraphicsQuality.EffectsOn;
            Btn(gfxRow, "Low", () => { GraphicsQuality.SetEffects(false); Rebuild(); }, !high ? Accent : ButtonGrey, 110f);
            Btn(gfxRow, "High", () => { GraphicsQuality.SetEffects(true); Rebuild(); }, high ? Accent : ButtonGrey, 110f);
            Label(display, high ? "Glow and warm colours on." : "Effects off - smoother on older phones.", 21, SubText);
            var row = HStack(display, 10f, 56f);
            Label(row, "Show FPS counter", 23, Color.white, flexible: true);
            bool on = PlayerPrefs.GetInt(ShowFpsKey, 1) == 1;
            Btn(row, on ? "On" : "Off", () => { SetShowFps(!on); Rebuild(); }, on ? new Color(0.25f, 0.7f, 0.35f) : ButtonGrey, 130f);

            SectionTitle("Game");
            ShowFeedback();
            if (flow != null) PrimaryButton("Save game", () => { feedback = flow.SaveNow() ? "Game saved." : "Could not save."; Rebuild(); });
            PrimaryButton("Reset settings", () =>
            {
                JoystickSizer.SetScale(JoystickSizer.DefaultScale);
                if (input != null) input.LookSensitivity = 1f;
                PlayerPrefs.SetFloat(PlayerInputReader.LookSensitivityKey, 1f);
                SetShowFps(true);
                SetSteering(false);
                GraphicsQuality.SetEffects(true);
                BusinessEmpire.Audio.AudioManager.SetMusicVolume(BusinessEmpire.Audio.AudioManager.DefaultMusicVolume);
                BusinessEmpire.Audio.AudioManager.SetSfxVolume(BusinessEmpire.Audio.AudioManager.DefaultSfxVolume);
                feedback = "Settings reset.";
                Rebuild();
            }, ButtonGrey);
            Note("Settings are kept on this device.");
        }

        static void SetSteering(bool wheel)
        {
            PlayerPrefs.SetInt(DrivingHUD.SteeringKey, wheel ? 1 : 0);
            PlayerPrefs.Save();
        }

        void ApplySavedSettings() => SetShowFps(PlayerPrefs.GetInt(ShowFpsKey, 1) == 1);

        void SetShowFps(bool show)
        {
            PlayerPrefs.SetInt(ShowFpsKey, show ? 1 : 0);
            PlayerPrefs.Save();
            var fps = FindAnyObjectByType<FpsCounter>(FindObjectsInactive.Include);
            if (fps != null) fps.gameObject.SetActive(show);
        }

        void SliderRow(RectTransform card, string label, float min, float max, float value, Action<float> onChange, Func<float, string> format)
        {
            var top = HStack(card, 10f, 34f);
            Label(top, label, 23, Color.white, flexible: true);
            var valueText = Label(top, format(Mathf.Clamp(value, min, max)), 23, Color.white, true, TextAnchor.MiddleRight, wrap: false);

            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            go.transform.SetParent(card, false);
            var sle = go.GetComponent<LayoutElement>();
            sle.minHeight = sle.preferredHeight = 52f;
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
            handle.rectTransform.sizeDelta = new Vector2(48f, -6f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(value, min, max);
            slider.onValueChanged.AddListener(v => { onChange(v); valueText.text = format(v); });
        }
    }
}

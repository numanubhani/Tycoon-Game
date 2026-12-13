using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// The player's phone (HUD button) and the office computer show the same business apps:
    /// - Report: today's profit and loss, payment split, missed sales, past days
    /// - Stock & Prices: shelf/storage stock per product, change sell prices
    /// - Orders: order cases from the supplier, see deliveries on the way
    /// - Staff: hire and fire employees, see what they are doing, staff notes
    /// Rows are built in code; their texts refresh twice a second while open.
    /// </summary>
    public class PhoneUI : MonoBehaviour
    {
        [SerializeField] GameObject window;
        [SerializeField] RectTransform windowRect;
        [SerializeField] Text titleText;
        [SerializeField] RectTransform content;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button reportTab, stockTab, ordersTab, staffTab;
        [SerializeField] Button closeButton;
        [SerializeField] Button phoneButton;

        [Header("Sizes (reference 1920x1080)")]
        [SerializeField] Vector2 phoneSize = new Vector2(1100f, 860f);
        [SerializeField] Vector2 computerSize = new Vector2(1500f, 940f);

        readonly List<(Text text, Func<string> value)> liveTexts = new List<(Text, Func<string>)>();
        Font font;
        BusinessAccount account;
        GameClock clock;
        DayFlowController flow;
        StoreInventory inventory;
        SupplierOrderService supplier;
        StaffRoster roster;
        CleanlinessManager cleanliness;
        PhoneApp app = PhoneApp.Report;
        string feedback = string.Empty;
        string builtSignature;
        float refreshTimer;

        public bool IsOpen => window != null && window.activeSelf;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            account = FindAnyObjectByType<BusinessAccount>();
            clock = FindAnyObjectByType<GameClock>();
            flow = FindAnyObjectByType<DayFlowController>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            roster = FindAnyObjectByType<StaffRoster>();
            cleanliness = FindAnyObjectByType<CleanlinessManager>();

            reportTab.onClick.AddListener(() => Show(PhoneApp.Report));
            stockTab.onClick.AddListener(() => Show(PhoneApp.StockAndPrices));
            ordersTab.onClick.AddListener(() => Show(PhoneApp.Orders));
            if (staffTab != null) staffTab.onClick.AddListener(() => Show(PhoneApp.Staff));
            closeButton.onClick.AddListener(Close);
            if (phoneButton != null) phoneButton.onClick.AddListener(() => { if (IsOpen) Close(); else Open(false); });
            window.SetActive(false);
        }

        // ---------------- open / close ----------------

        /// <summary>Opens the apps. computer = true for the office computer (bigger screen).</summary>
        public void Open(bool computer)
        {
            windowRect.sizeDelta = computer ? computerSize : phoneSize;
            window.SetActive(true);
            builtSignature = null;
            feedback = string.Empty;
            Show(app);
        }

        public void Close() => window.SetActive(false);

        void Show(PhoneApp newApp)
        {
            app = newApp;
            builtSignature = null;
            Rebuild();
            scroll.verticalNormalizedPosition = 1f;
        }

        void Update()
        {
            if (!IsOpen) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.5f;
            if (Signature() != builtSignature) Rebuild();
            else foreach (var (text, value) in liveTexts) text.text = value();
        }

        /// <summary>Changes when the list's structure (not just numbers) changes.</summary>
        string Signature() =>
            $"{app}|{account?.PastDays.Count}|{supplier?.Pending.Count}|{feedback}|{roster?.Staff.Count}|{roster?.Candidates.Count}|{(roster != null && roster.Notes.Count > 0 ? roster.Notes[0] : "")}";

        void Rebuild()
        {
            builtSignature = Signature();
            liveTexts.Clear();
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

            titleText.text = app switch
            {
                PhoneApp.Report => "Business Report",
                PhoneApp.StockAndPrices => "Stock & Prices",
                PhoneApp.Orders => "Order Stock",
                _ => "Staff"
            };
            HighlightTabs();

            switch (app)
            {
                case PhoneApp.Report: BuildReport(); break;
                case PhoneApp.StockAndPrices: BuildStock(); break;
                case PhoneApp.Orders: BuildOrders(); break;
                case PhoneApp.Staff: BuildStaff(); break;
            }
            foreach (var (text, value) in liveTexts) text.text = value();
        }

        void HighlightTabs()
        {
            Color on = new Color(0.36f, 0.56f, 0.86f), off = new Color(0.22f, 0.25f, 0.3f);
            reportTab.image.color = app == PhoneApp.Report ? on : off;
            stockTab.image.color = app == PhoneApp.StockAndPrices ? on : off;
            ordersTab.image.color = app == PhoneApp.Orders ? on : off;
            if (staffTab != null) staffTab.image.color = app == PhoneApp.Staff ? on : off;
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
            ReportLine("Net profit", () => Money.Format(account.Today.NetProfitCents), bold: true,
                color: () => account.Today.NetProfitCents >= 0 ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.5f));
            ReportLine("Stock purchased (cash spent)", () => Money.Format(account.Today.StockPurchasesCents));
            ReportLine("Missed sales (sold out)", () => account.Today.MissedSales.ToString(),
                color: () => account.Today.MissedSales > 0 ? new Color(1f, 0.75f, 0.4f) : Color.white);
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
            go.GetComponent<Image>().color = new Color(0.36f, 0.56f, 0.86f);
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

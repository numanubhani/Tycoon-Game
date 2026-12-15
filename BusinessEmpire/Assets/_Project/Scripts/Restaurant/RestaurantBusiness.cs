using System;
using System.Collections.Generic;
using BusinessEmpire.Alerts;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>
    /// Tycoon Burger, the player's second business (M9).
    /// - Starts locked "For Sale"; buy it for $3,000 at the door or on the phone.
    /// - Opens and closes with the grocery store's day, if a chef and a waiter are hired.
    /// - Kitchen pantry: ingredients are ordered from YOUR grocery store, which sells them at
    ///   cost + 10% (the grocery report shows that as "supplied to restaurant").
    /// - Keeps the orders queue the chefs and waiters work from.
    /// </summary>
    public class RestaurantBusiness : MonoBehaviour
    {
        [SerializeField] string displayName = "Tycoon Burger";
        [SerializeField] long purchasePriceCents = 300000;   // $3,000
        [SerializeField] RestaurantMenu menu;
        [Tooltip("Grocery store markup on supplies sold to the restaurant.")]
        [Range(0f, 0.5f)] [SerializeField] float supplyMarkup = 0.1f;
        [SerializeField] float supplyDeliverySeconds = 25f;
        [Tooltip("Pantry filled to this share of capacity when you buy the restaurant (starter supplies).")]
        [Range(0f, 1f)] [SerializeField] float starterPantryFill = 0.5f;

        [Header("Building")]
        [SerializeField] GameObject lockedDoor;     // blocks the front door until bought
        [SerializeField] GameObject forSaleSign;
        [SerializeField] GameObject openSign;

        class PendingSupply { public IngredientDefinition Ingredient; public int Units; public float SecondsLeft; }

        readonly Dictionary<IngredientDefinition, int> pantry = new Dictionary<IngredientDefinition, int>();
        readonly Dictionary<MenuItemDefinition, long> prices = new Dictionary<MenuItemDefinition, long>();
        readonly List<PendingSupply> pending = new List<PendingSupply>();
        readonly List<DinerOrder> orders = new List<DinerOrder>();
        readonly List<RestaurantTable> tables = new List<RestaurantTable>();
        readonly Dictionary<RestaurantPointType, Transform> points = new Dictionary<RestaurantPointType, Transform>();
        BusinessAccount wallet;
        GameClock clock;
        AlertCenter alerts;
        bool wasOpen;

        public string DisplayName => displayName;
        public long PurchasePriceCents => purchasePriceCents;
        public RestaurantMenu Menu => menu;
        public bool Owned { get; private set; }
        public RestaurantRoster Roster { get; private set; }
        public RestaurantLedger Ledger { get; private set; }
        public IReadOnlyList<RestaurantTable> Tables => tables;
        public IReadOnlyList<DinerOrder> Orders => orders;
        public float SupplyMarkup => supplyMarkup;
        public int PendingSupplyCount => pending.Count;

        public event Action Changed;

        /// <summary>Open for guests: owned, the grocery day is running and a chef + waiter are hired.</summary>
        public bool IsOpen => Owned && clock != null && clock.IsStoreOpen && Roster != null && Roster.HasCrew;

        public string ClosedReason =>
            !Owned ? $"For sale - {Money.Format(purchasePriceCents)}" :
            Roster == null || !Roster.HasCrew ? "Closed - hire at least one chef and one waiter" :
            clock != null && !clock.IsStoreOpen ? (clock.HasOpenedToday ? "Closed for today" : "Opens with your grocery store") : "Open";

        void Awake()
        {
            Roster = GetComponent<RestaurantRoster>();
            Ledger = GetComponent<RestaurantLedger>();
            tables.AddRange(GetComponentsInChildren<RestaurantTable>(true));
            foreach (var p in GetComponentsInChildren<RestaurantPoint>(true)) points[p.Type] = p.transform;
            if (menu != null)
            {
                foreach (var i in menu.Ingredients) if (i != null) pantry[i] = 0;
                foreach (var m in menu.Items) if (m != null) prices[m] = m.PriceCents;
            }
            ApplyOwnedVisuals();
        }

        void Start()
        {
            wallet = FindAnyObjectByType<BusinessAccount>();
            clock = FindAnyObjectByType<GameClock>();
            alerts = FindAnyObjectByType<AlertCenter>();
        }

        public Transform Point(RestaurantPointType type) => points.TryGetValue(type, out var t) ? t : transform;

        // ---------------- buying ----------------

        public bool CanAffordPurchase => wallet != null && wallet.BalanceCents >= purchasePriceCents;

        public bool Buy(out string message)
        {
            if (Owned) { message = "You already own this restaurant."; return false; }
            if (wallet == null || !wallet.PayForOtherBusiness(purchasePriceCents, $"Bought {displayName}", property: true))
            {
                message = $"You need {Money.Format(purchasePriceCents)} (you have {Money.Format(wallet != null ? wallet.BalanceCents : 0)}).";
                return false;
            }
            Owned = true;
            foreach (var i in new List<IngredientDefinition>(pantry.Keys)) pantry[i] = Mathf.RoundToInt(CapacityOf(i) * starterPantryFill);
            if (Roster != null) Roster.RefreshCandidates();
            ApplyOwnedVisuals();
            message = $"You bought {displayName}! Starter kitchen supplies are included. Hire a chef and a waiter to open.";
            if (alerts != null) alerts.Post(AlertKind.Info, message);
            Changed?.Invoke();
            return true;
        }

        void ApplyOwnedVisuals()
        {
            if (lockedDoor != null) lockedDoor.SetActive(!Owned);
            if (forSaleSign != null) forSaleSign.SetActive(!Owned);
            if (openSign != null) openSign.SetActive(Owned);
        }

        // ---------------- menu & prices ----------------

        public long PriceOf(MenuItemDefinition item) => prices.TryGetValue(item, out long p) ? p : item.PriceCents;

        public void SetPrice(MenuItemDefinition item, long cents)
        {
            prices[item] = (long)Mathf.Clamp(cents, Mathf.Max(10, item.PriceCents / 2), item.PriceCents * 3);
            Changed?.Invoke();
        }

        /// <summary>Above the usual price fewer guests order it (like the grocery store).</summary>
        public float OrderChance(MenuItemDefinition item)
        {
            float ratio = (float)PriceOf(item) / Mathf.Max(1, item.PriceCents);
            return Mathf.Clamp(1f - (ratio - 1f) * 1.5f, 0.05f, 1f);
        }

        // ---------------- pantry ----------------

        BusinessEmpire.Upgrades.UpgradeManager upgrades;
        bool upgradesLooked;

        /// <summary>Pantry space for an ingredient, including the "Bigger pantry" upgrade.</summary>
        public int CapacityOf(IngredientDefinition i)
        {
            if (!upgradesLooked) { upgrades = BusinessEmpire.Upgrades.UpgradeManager.Find(); upgradesLooked = true; }
            return Mathf.RoundToInt(i.Capacity * (upgrades != null ? upgrades.PantryMultiplier : 1f));
        }

        public int Units(IngredientDefinition i) => pantry.TryGetValue(i, out int u) ? u : 0;

        public int UnitsOnTheWay(IngredientDefinition i)
        {
            int n = 0;
            foreach (var p in pending) if (p.Ingredient == i) n += p.Units;
            return n;
        }

        public bool CanMake(MenuItemDefinition item)
        {
            foreach (var r in item.Recipe)
                if (r.Ingredient != null && Units(r.Ingredient) < r.Units) return false;
            return true;
        }

        /// <summary>Ingredient value per unit as the restaurant paid it (cost + grocery markup).</summary>
        public long UnitCost(IngredientDefinition i) => Mathf.RoundToInt(i.CostPerUnitCents * (1f + supplyMarkup));

        /// <summary>Takes the ingredients for an order (when the waiter writes it down). Returns the food cost.</summary>
        public long Consume(MenuItemDefinition item)
        {
            long cost = 0;
            foreach (var r in item.Recipe)
            {
                if (r.Ingredient == null) continue;
                pantry[r.Ingredient] = Mathf.Max(0, Units(r.Ingredient) - r.Units);
                cost += UnitCost(r.Ingredient) * r.Units;
                if (alerts != null && Units(r.Ingredient) == 0)
                    alerts.Post(AlertKind.SoldOut, $"Restaurant: out of {r.Ingredient.DisplayName} - order more in Restaurant > Kitchen.", "rest-out:" + r.Ingredient.IngredientId, 300f);
            }
            Changed?.Invoke();
            return cost;
        }

        /// <summary>Orders packs of an ingredient from your grocery store (delivered in ~25 s).</summary>
        public bool OrderSupplies(IngredientDefinition i, int packs, out string message)
        {
            message = string.Empty;
            if (!Owned) { message = "Buy the restaurant first."; return false; }
            int space = CapacityOf(i) - Units(i) - UnitsOnTheWay(i);
            packs = Mathf.Min(packs, space / Mathf.Max(1, i.PackUnits));
            if (packs <= 0) { message = $"No room for more {i.DisplayName}."; return false; }
            int units = packs * i.PackUnits;
            long cost = i.PackCostCents * packs;                         // what the grocery store pays its supplier
            long charged = Mathf.RoundToInt(cost * (1f + supplyMarkup));  // what the restaurant pays the grocery store
            if (wallet == null || !wallet.TryPay(cost, ExpenseCategory.StockPurchase, $"Supplies for {displayName}: {units} {i.DisplayName}"))
            {
                message = $"Not enough money for {i.DisplayName} ({Money.Format(cost)}).";
                return false;
            }
            // Internal sale: grocery store earns the markup, the restaurant books the full price.
            wallet.RecordSupplyToRestaurant(charged, cost);
            if (Ledger != null) Ledger.Today.SuppliesBoughtCents += charged;
            pending.Add(new PendingSupply { Ingredient = i, Units = units, SecondsLeft = supplyDeliverySeconds });
            message = $"Ordered {units} {i.DisplayName} from your grocery store ({Money.Format(charged)}).";
            Changed?.Invoke();
            return true;
        }

        /// <summary>Refills every ingredient below 60% to full. Returns how many orders were placed.</summary>
        public int OrderRestock(float below = 0.6f)
        {
            int placed = 0;
            if (menu == null) return 0;
            foreach (var i in menu.Ingredients)
            {
                if (i == null) continue;
                int have = Units(i) + UnitsOnTheWay(i);
                if (have >= CapacityOf(i) * below) continue;
                int packs = (CapacityOf(i) - have) / Mathf.Max(1, i.PackUnits);
                if (packs > 0 && OrderSupplies(i, packs, out _)) placed++;
            }
            return placed;
        }

        public long RestockCostCents(float below = 0.6f)
        {
            long total = 0;
            if (menu == null) return 0;
            foreach (var i in menu.Ingredients)
            {
                if (i == null) continue;
                int have = Units(i) + UnitsOnTheWay(i);
                if (have >= CapacityOf(i) * below) continue;
                int packs = (CapacityOf(i) - have) / Mathf.Max(1, i.PackUnits);
                total += Mathf.RoundToInt(i.PackCostCents * packs * (1f + supplyMarkup));
            }
            return total;
        }

        // ---------------- tables & orders ----------------

        public RestaurantTable ClaimFreeTable(Diner guest)
        {
            foreach (var t in tables)
                if (t.State == TableState.Free && t.ReservedBy == null) { t.SeatGuest(guest); return t; }
            return null;
        }

        public void AddOrder(DinerOrder order) { orders.Add(order); Changed?.Invoke(); }

        public void RemoveOrder(DinerOrder order) { orders.Remove(order); }

        // ---------------- running ----------------

        void Update()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                p.SecondsLeft -= Time.deltaTime;
                if (p.SecondsLeft > 0f) continue;
                pantry[p.Ingredient] = Mathf.Min(CapacityOf(p.Ingredient), Units(p.Ingredient) + p.Units);
                pending.RemoveAt(i);
                if (alerts != null) alerts.Post(AlertKind.TruckArrived, $"Restaurant: {p.Units} {p.Ingredient.DisplayName} delivered from your grocery store.", "rest-delivery", 20f);
                Changed?.Invoke();
            }

            bool open = IsOpen;
            if (open != wasOpen)
            {
                wasOpen = open;
                if (alerts != null && Owned) alerts.Post(AlertKind.Info, open ? $"{displayName} is open for guests." : $"{displayName} closed: {ClosedReason}.", "rest-open", 5f);
            }
            else if (Owned && clock != null && clock.IsStoreOpen && Roster != null && !Roster.HasCrew && alerts != null)
                alerts.Post(AlertKind.Info, $"{displayName} can't open - hire at least one chef and one waiter (Restaurant > Staff).", "rest-crew", 300f);
        }

        // ---------------- save / new game ----------------

        public void ResetForNewGame()
        {
            Owned = false;
            foreach (var i in new List<IngredientDefinition>(pantry.Keys)) pantry[i] = 0;
            foreach (var m in new List<MenuItemDefinition>(prices.Keys)) prices[m] = m.PriceCents;
            pending.Clear();
            ClearGuests();
            ApplyOwnedVisuals();
            Changed?.Invoke();
        }

        /// <summary>Removes guests and orders (new game / loading / day change).</summary>
        public void ClearGuests()
        {
            orders.Clear();
            foreach (var t in tables) t.ResetTable();
            var counter = GetComponentInChildren<BillingCounter>();
            if (counter != null) counter.Clear();
            var spawner = GetComponent<DinerSpawner>();
            if (spawner != null) spawner.RemoveAll();
        }

        public RestaurantSave Capture()
        {
            var s = new RestaurantSave { Owned = Owned };
            foreach (var kv in pantry) s.Pantry.Add(new RestaurantSave.Amount { Id = kv.Key.IngredientId, Units = kv.Value });
            foreach (var kv in prices) s.Prices.Add(new RestaurantSave.Price { Id = kv.Key.ItemId, Cents = kv.Value });
            foreach (var p in pending) s.Pending.Add(new RestaurantSave.Delivery { Id = p.Ingredient.IngredientId, Units = p.Units, SecondsLeft = p.SecondsLeft });
            return s;
        }

        public void Restore(RestaurantSave s)
        {
            ResetForNewGame();
            if (s == null) return;
            Owned = s.Owned;
            foreach (var a in s.Pantry) { var i = FindIngredient(a.Id); if (i != null) pantry[i] = a.Units; }
            foreach (var p in s.Prices) { var m = FindItem(p.Id); if (m != null) prices[m] = p.Cents; }
            foreach (var d in s.Pending) { var i = FindIngredient(d.Id); if (i != null) pending.Add(new PendingSupply { Ingredient = i, Units = d.Units, SecondsLeft = d.SecondsLeft }); }
            ApplyOwnedVisuals();
            Changed?.Invoke();
        }

        IngredientDefinition FindIngredient(string id)
        {
            foreach (var i in pantry.Keys) if (i.IngredientId == id) return i;
            return null;
        }

        MenuItemDefinition FindItem(string id)
        {
            foreach (var m in prices.Keys) if (m.ItemId == id) return m;
            return null;
        }
    }
}

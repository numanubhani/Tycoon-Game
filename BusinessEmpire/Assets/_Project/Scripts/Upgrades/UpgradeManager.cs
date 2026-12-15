using System;
using System.Collections.Generic;
using BusinessEmpire.Alerts;
using BusinessEmpire.Economy;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace BusinessEmpire.Upgrades
{
    public enum UpgradeBusiness { GroceryStore, Restaurant }

    /// <summary>One upgrade with one or more levels (each level costs more and does more).</summary>
    public class UpgradeInfo
    {
        public string Id;
        public string Title;
        public UpgradeBusiness Business;
        public long[] CostCents;          // cost of level 1, 2, ...
        public string[] LevelEffect;      // what each level gives, for the UI
        public int MaxLevel => CostCents.Length;
    }

    /// <summary>
    /// Business upgrades bought from the main screen (Upgrades button). Paid from the owner wallet
    /// as an investment (not part of a day's profit). Other systems read the bonuses below.
    /// </summary>
    [NoAutoStaticsCleanup] // only constant upgrade data is static
    public class UpgradeManager : MonoBehaviour
    {
        public const string BiggerShelves = "grocery_shelves";
        public const string StoreAds = "grocery_ads";
        public const string FasterKitchen = "restaurant_kitchen";
        public const string BiggerPantry = "restaurant_pantry";
        public const string FoodAds = "restaurant_ads";

        public static readonly UpgradeInfo[] All =
        {
            new UpgradeInfo { Id = BiggerShelves, Title = "Bigger shelves", Business = UpgradeBusiness.GroceryStore,
                CostCents = new long[] { 80000, 150000 }, LevelEffect = new[] { "Shelves hold 50% more", "Shelves hold twice as much" } },
            new UpgradeInfo { Id = StoreAds, Title = "Neighbourhood ads", Business = UpgradeBusiness.GroceryStore,
                CostCents = new long[] { 100000, 200000 }, LevelEffect = new[] { "20% more customers", "40% more customers" } },
            new UpgradeInfo { Id = FasterKitchen, Title = "Faster kitchen", Business = UpgradeBusiness.Restaurant,
                CostCents = new long[] { 90000 }, LevelEffect = new[] { "Chefs cook 40% faster" } },
            new UpgradeInfo { Id = BiggerPantry, Title = "Bigger pantry", Business = UpgradeBusiness.Restaurant,
                CostCents = new long[] { 50000 }, LevelEffect = new[] { "Kitchen stores 50% more ingredients" } },
            new UpgradeInfo { Id = FoodAds, Title = "Food ads", Business = UpgradeBusiness.Restaurant,
                CostCents = new long[] { 100000 }, LevelEffect = new[] { "25% more guests" } },
        };

        readonly Dictionary<string, int> levels = new Dictionary<string, int>();
        BusinessAccount wallet;

        public event Action Changed;

        void Awake() => wallet = FindAnyObjectByType<BusinessAccount>();

        public int Level(string id) => levels.TryGetValue(id, out int l) ? l : 0;

        public static UpgradeInfo Info(string id)
        {
            foreach (var u in All) if (u.Id == id) return u;
            return null;
        }

        public bool IsMaxed(string id) { var u = Info(id); return u != null && Level(id) >= u.MaxLevel; }

        public long NextCost(string id) { var u = Info(id); return u == null || IsMaxed(id) ? 0 : u.CostCents[Level(id)]; }

        public bool Buy(string id, out string message)
        {
            var u = Info(id);
            if (u == null) { message = "Unknown upgrade."; return false; }
            if (IsMaxed(id)) { message = $"{u.Title} is already at the top level."; return false; }
            long cost = NextCost(id);
            if (wallet == null || !wallet.PayForOtherBusiness(cost, $"Upgrade: {u.Title} level {Level(id) + 1}", property: true))
            {
                message = $"You need {Money.Format(cost)} for {u.Title}.";
                return false;
            }
            levels[id] = Level(id) + 1;
            message = $"{u.Title} upgraded: {u.LevelEffect[Level(id) - 1]}.";
            var alerts = FindAnyObjectByType<AlertCenter>();
            if (alerts != null) alerts.Post(AlertKind.Info, message);
            Changed?.Invoke();
            return true;
        }

        // ---------------- bonuses read by the game ----------------

        /// <summary>Shelf capacity multiplier for the grocery store (1, 1.5, 2).</summary>
        public float ShelfMultiplier => 1f + 0.5f * Level(BiggerShelves);
        /// <summary>Customer traffic multiplier for the grocery store.</summary>
        public float StoreTrafficMultiplier => 1f + 0.2f * Level(StoreAds);
        public float KitchenSpeedMultiplier => 1f + 0.4f * Level(FasterKitchen);
        public float PantryMultiplier => 1f + 0.5f * Level(BiggerPantry);
        public float RestaurantTrafficMultiplier => 1f + 0.25f * Level(FoodAds);

        // ---------------- save ----------------

        [Serializable] public class SavedLevel { public string Id; public int Level; }

        public List<SavedLevel> Capture()
        {
            var list = new List<SavedLevel>();
            foreach (var kv in levels) list.Add(new SavedLevel { Id = kv.Key, Level = kv.Value });
            return list;
        }

        public void Restore(List<SavedLevel> saved)
        {
            levels.Clear();
            if (saved != null) foreach (var s in saved) levels[s.Id] = s.Level;
            Changed?.Invoke();
        }

        /// <summary>Cached lookup for systems that read bonuses every frame.</summary>
        public static UpgradeManager Find() => FindAnyObjectByType<UpgradeManager>();
    }
}

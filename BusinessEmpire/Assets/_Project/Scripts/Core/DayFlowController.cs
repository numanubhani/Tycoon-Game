using BusinessEmpire.Alerts;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Missions;
using BusinessEmpire.SaveSystem;
using BusinessEmpire.Suppliers;
using BusinessEmpire.UI;
using BusinessEmpire.World;
using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Runs the game's day loop:
    /// start menu (Continue / New Game) -> morning prep -> open -> close -> missions checked ->
    /// salaries, rent and electricity paid -> day summary -> Sleep -> autosave -> next morning.
    /// </summary>
    public class DayFlowController : MonoBehaviour
    {
        [Tooltip("Cash left over after the starter stock order (new game).")]
        [SerializeField] long startingCashCents = 4000; // $40

        GameClock clock;
        BusinessAccount account;
        BusinessDay businessDay;
        StoreInventory inventory;
        SupplierOrderService supplier;
        StaffRoster roster;
        GuideManager guide;
        MissionManager missions;
        CleanlinessManager cleanliness;
        SaveManager save;
        GameFlowHUD hud;
        TravelService travel;

        void Start()
        {
            clock = FindAnyObjectByType<GameClock>();
            account = FindAnyObjectByType<BusinessAccount>();
            businessDay = FindAnyObjectByType<BusinessDay>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            roster = FindAnyObjectByType<StaffRoster>();
            guide = FindAnyObjectByType<GuideManager>();
            missions = FindAnyObjectByType<MissionManager>();
            cleanliness = FindAnyObjectByType<CleanlinessManager>();
            save = FindAnyObjectByType<SaveManager>();
            hud = FindAnyObjectByType<GameFlowHUD>();
            travel = FindAnyObjectByType<TravelService>();

            if (clock != null) clock.DayFinished += OnDayFinished;

            // Show the start menu; the world waits until the player chooses.
            Time.timeScale = 0f;
            if (hud != null) hud.ShowStartMenu(save != null && save.HasSave, save != null ? save.PeekSavedDay() : 0);
            else NewGame();
        }

        void OnDestroy()
        {
            if (clock != null) clock.DayFinished -= OnDayFinished;
            Time.timeScale = 1f;
        }

        // ---------------- start menu ----------------

        public void NewGame()
        {
            if (save != null) save.DeleteSave();
            SaveManager.ClearBoxes();
            if (cleanliness != null) cleanliness.ClearAll();

            long starterCost = supplier != null && inventory != null ? supplier.OneOfEverythingCostCents(inventory.Catalog) : 0;
            long startMoney = (starterCost + startingCashCents + 99) / 100 * 100; // round up to whole dollars
            account.StartNew(startMoney);

            foreach (var p in inventory.Catalog.Products)
            {
                if (p == null) continue;
                inventory.SetShelfStock(p, 0);
                inventory.SetSellPrice(p, p.PriceCents);
            }
            inventory.ResetDailyCounters();

            if (roster != null)
            {
                roster.Restore(null, null, null, roster.NextId);
                roster.RefreshCandidates();
            }
            if (missions != null) missions.Clear();
            var upgradeManager = BusinessEmpire.Upgrades.UpgradeManager.Find();
            if (upgradeManager != null) upgradeManager.Restore(null);
            var restaurant = FindAnyObjectByType<BusinessEmpire.Restaurants.RestaurantBusiness>();
            if (restaurant != null)
            {
                restaurant.ResetForNewGame();
                if (restaurant.Roster != null) restaurant.Roster.Restore(null, null, restaurant.Roster.NextId);
                if (restaurant.Ledger != null) restaurant.Ledger.Restore(null, null, 1);
            }
            if (guide != null) guide.StartNew();
            clock.SetDay(1);
            if (travel != null)
            {
                // Day 1 starts at home with your car in the garage; drive to the store.
                travel.ResetVisited(TravelDestination.Home);
                travel.MoveTo(TravelDestination.Home, wake: true, bringCar: true);
            }
            Begin();
            Debug.Log($"[Game] New game: {Money.Format(startMoney)} (starter stock {Money.Format(starterCost)} + cash).");
        }

        public void Continue()
        {
            if (save == null || !save.Load()) { NewGame(); return; }
            Begin();
        }

        void Begin()
        {
            var alerts = FindAnyObjectByType<AlertCenter>();
            if (alerts != null) alerts.ResetAll();
            Time.timeScale = 1f;
            if (hud != null) hud.HideStartMenu();
        }

        // ---------------- end of day ----------------

        void OnDayFinished()
        {
            if (missions != null) missions.EvaluateAtClose();
            if (businessDay != null) businessDay.EndDay();   // salaries, rent, electricity, report filed
            var report = account.PastDays.Count > 0 ? account.PastDays[account.PastDays.Count - 1] : account.Today;
            if (hud != null) hud.ShowDaySummary(report, missions);
            else Sleep();
        }

        /// <summary>Sleep: next morning, new missions, autosave.</summary>
        public void Sleep()
        {
            if (!clock.IsDayOver) return; // only after the day summary (stops a double tap skipping a day)
            if (travel != null) travel.MoveTo(TravelDestination.Home, wake: true, bringCar: false); // wake up next to the bed
            clock.StartNextDay();
            inventory.ResetDailyCounters();
            if (missions != null && guide != null && guide.IsDone) missions.GenerateForDay(clock.Day);
            if (hud != null) hud.HideDaySummary();
            if (save != null) save.Save();
        }

        /// <summary>Day summary "Sleep": go straight home (car too) and sleep.</summary>
        public void SleepAtHome()
        {
            if (!clock.IsDayOver) return;
            if (travel != null) travel.MoveTo(TravelDestination.Home, wake: true, bringCar: true);
            Sleep();
        }

        /// <summary>Day summary "Drive home": close the summary; sleep in your bed at home.</summary>
        public void DriveHomeYourself()
        {
            if (hud != null) hud.HideDaySummary();
        }

        /// <summary>Manual save (phone).</summary>
        public bool SaveNow() => save != null && save.Save();
    }
}

using System.Collections.Generic;
using BusinessEmpire.Economy;
using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>
    /// The restaurant's books. Cash goes in and out of the owner's wallet (the BusinessAccount),
    /// but sales and costs are reported here, separately from the grocery store.
    /// At day end (when the grocery day closes) rent, electricity and salaries are paid
    /// and the day's report is filed.
    /// </summary>
    public class RestaurantLedger : MonoBehaviour
    {
        [SerializeField] long rentPerDayCents = 3000;        // $30
        [SerializeField] long electricityPerDayCents = 1200; // $12

        readonly List<RestaurantDailyReport> pastDays = new List<RestaurantDailyReport>();
        BusinessAccount wallet;
        BusinessDay businessDay;
        RestaurantBusiness business;

        public RestaurantDailyReport Today { get; private set; } = new RestaurantDailyReport { Day = 1 };
        public IReadOnlyList<RestaurantDailyReport> PastDays => pastDays;
        public long RentPerDayCents => rentPerDayCents;
        public long ElectricityPerDayCents => electricityPerDayCents;

        void Awake()
        {
            wallet = FindAnyObjectByType<BusinessAccount>();
            businessDay = FindAnyObjectByType<BusinessDay>();
            business = GetComponent<RestaurantBusiness>();
        }

        void OnEnable() { if (businessDay != null) businessDay.DayEnding += CloseDay; }
        void OnDisable() { if (businessDay != null) businessDay.DayEnding -= CloseDay; }

        public void RecordSale(DinerOrder order, PaymentMethod method)
        {
            if (wallet == null || order == null || order.TotalCents <= 0) return;
            wallet.AddFromOtherBusiness(order.TotalCents, $"Restaurant: {order.Summary}");
            Today.Diners++;
            Today.ItemsSold += order.Items.Count;
            Today.RevenueCents += order.TotalCents;
            Today.FoodCostCents += order.FoodCostCents;
            switch (method)
            {
                case PaymentMethod.Cash: Today.CashCents += order.TotalCents; break;
                case PaymentMethod.Card: Today.CardCents += order.TotalCents; break;
                default: Today.NfcCents += order.TotalCents; break;
            }
        }

        public void RecordUnhappyGuest() => Today.LeftUnhappy++;

        public bool PayHiringFee(long cents, string description)
        {
            if (wallet == null || !wallet.PayForOtherBusiness(cents, description)) return false;
            Today.HiringFeesCents += cents;
            return true;
        }

        public bool PaySupplies(long cents, string description)
        {
            if (wallet == null || !wallet.PayForOtherBusiness(cents, description)) return false;
            Today.SuppliesBoughtCents += cents;
            return true;
        }

        /// <summary>Called when the grocery day closes (BusinessDay.DayEnding), before its books close.</summary>
        void CloseDay()
        {
            if (business == null || !business.Owned || wallet == null) return;
            int day = wallet.Day;
            long salaries = business.Roster != null ? business.Roster.TotalDailySalariesCents : 0;
            Pay(rentPerDayCents, $"Restaurant rent day {day}", c => Today.RentCents += c);
            Pay(electricityPerDayCents, $"Restaurant electricity day {day}", c => Today.ElectricityCents += c);
            if (salaries > 0) Pay(salaries, $"Restaurant salaries day {day}", c => Today.SalariesCents += c);

            Today.Day = day;
            Today.ClosingWalletCents = wallet.BalanceCents;
            pastDays.Add(Today.Clone());
            Today = new RestaurantDailyReport { Day = day + 1 };
            if (business.Roster != null) business.Roster.OnDayClosed();
        }

        void Pay(long cents, string description, System.Action<long> book)
        {
            wallet.PayForOtherBusiness(cents, description, allowOverdraft: true);
            book(cents);
        }

        /// <summary>Most recent finished day (for the day summary), or null.</summary>
        public RestaurantDailyReport LastDay => pastDays.Count > 0 ? pastDays[pastDays.Count - 1] : null;

        public void Restore(RestaurantDailyReport today, List<RestaurantDailyReport> history, int day)
        {
            pastDays.Clear();
            if (history != null) pastDays.AddRange(history);
            Today = today != null ? today.Clone() : new RestaurantDailyReport();
            Today.Day = Mathf.Max(1, day);
        }
    }
}

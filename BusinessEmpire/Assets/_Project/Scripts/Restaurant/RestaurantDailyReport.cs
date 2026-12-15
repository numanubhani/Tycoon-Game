using System;

namespace BusinessEmpire.Restaurants
{
    /// <summary>One day of restaurant trading (kept for the report and saved).</summary>
    [Serializable]
    public class RestaurantDailyReport
    {
        public int Day;
        public int Diners;               // paying guests
        public int LeftUnhappy;          // walked out (no table, slow service, nothing available)
        public int ItemsSold;
        public long RevenueCents;
        public long CashCents, CardCents, NfcCents;
        public long FoodCostCents;       // ingredients used for the food that was sold
        public long SuppliesBoughtCents; // ingredients ordered today (cash spent)
        public long RentCents, ElectricityCents, SalariesCents, HiringFeesCents;
        public long ClosingWalletCents;

        public long GrossProfitCents => RevenueCents - FoodCostCents;
        public long OperatingExpensesCents => RentCents + ElectricityCents + SalariesCents + HiringFeesCents;
        public long NetProfitCents => GrossProfitCents - OperatingExpensesCents;

        public RestaurantDailyReport Clone() => (RestaurantDailyReport)MemberwiseClone();
    }
}

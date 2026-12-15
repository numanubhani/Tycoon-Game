using System;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// Profit and loss of one business for one day.
    /// Net profit = revenue - cost of goods sold + other income (mission rewards) - operating expenses.
    /// Stock purchases are shown separately: they are cash spent on goods
    /// that only become a cost when sold.
    /// </summary>
    [Serializable]
    public class DailyReport
    {
        public int Day;
        public int SalesCount;
        public int MissedSales;          // customer wanted something that was sold out
        public long RevenueCents;
        public long CashCents, CardCents, NfcCents;
        public long CostOfGoodsCents;
        public long RentCents, ElectricityCents, SalariesCents, HiringFeesCents, OtherExpensesCents;
        public long OtherIncomeCents;    // mission rewards etc.
        public int MissionsCompleted;
        public long StockPurchasesCents;
        public long ClosingBalanceCents;

        // Supply chain (M9): stock the grocery store supplied to your restaurant (internal sale)
        public long SuppliedToRestaurantCents;   // what the restaurant paid (cost + markup)
        public long SuppliedCostCents;           // what those supplies cost the grocery store

        // Security & service (M8)
        public int Thefts;               // shoplifters who got away
        public long TheftLossCents;      // cost value of the stolen goods (shrinkage)
        public int ThievesCaught;        // stopped by you or a security guard
        public float TillWaitSeconds;    // total time customers spent queuing at the till
        public int TillWaitCount;

        /// <summary>Average seconds a paying customer waited at the till (0 if nobody paid).</summary>
        public float AverageTillWaitSeconds => TillWaitCount > 0 ? TillWaitSeconds / TillWaitCount : 0f;

        public long GrossProfitCents => RevenueCents - CostOfGoodsCents + SuppliedToRestaurantCents - SuppliedCostCents;
        public long OperatingExpensesCents => RentCents + ElectricityCents + SalariesCents + HiringFeesCents + OtherExpensesCents;
        public long NetProfitCents => GrossProfitCents + OtherIncomeCents - OperatingExpensesCents - TheftLossCents;

        public DailyReport Clone() => (DailyReport)MemberwiseClone();
    }
}

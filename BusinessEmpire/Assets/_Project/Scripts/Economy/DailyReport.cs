using System;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// Profit and loss of one business for one day.
    /// Net profit = revenue - cost of goods sold - operating expenses.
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
        public long RentCents, ElectricityCents, SalariesCents, OtherExpensesCents;
        public long StockPurchasesCents;
        public long ClosingBalanceCents;

        public long GrossProfitCents => RevenueCents - CostOfGoodsCents;
        public long OperatingExpensesCents => RentCents + ElectricityCents + SalariesCents + OtherExpensesCents;
        public long NetProfitCents => GrossProfitCents - OperatingExpensesCents;

        public DailyReport Clone() => (DailyReport)MemberwiseClone();
    }
}

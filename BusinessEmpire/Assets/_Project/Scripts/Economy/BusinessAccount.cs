using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// The money account of one business. Each business has its own account;
    /// the owner's central wallet comes later.
    /// Keeps every transaction, today's running report and the reports of past days.
    /// </summary>
    public class BusinessAccount : MonoBehaviour
    {
        [SerializeField] long startingBalanceCents = 100000; // $1,000.00

        readonly List<Transaction> transactions = new List<Transaction>();
        readonly List<DailyReport> pastDays = new List<DailyReport>();

        public long BalanceCents { get; private set; }
        public int Day { get; private set; } = 1;

        /// <summary>Running report for the current day.</summary>
        public DailyReport Today { get; private set; } = new DailyReport { Day = 1 };

        /// <summary>Closed days, oldest first.</summary>
        public IReadOnlyList<DailyReport> PastDays => pastDays;
        public IReadOnlyList<Transaction> Transactions => transactions;

        // Convenience for the HUD
        public long TodayRevenueCents => Today.RevenueCents;
        public int TodaySalesCount => Today.SalesCount;

        /// <summary>Raised whenever money or the report changes.</summary>
        public event Action Changed;

        /// <summary>Raised when a day is closed, with its final report.</summary>
        public event Action<DailyReport> DayClosed;

        void Awake() => BalanceCents = startingBalanceCents;

        public bool CanAfford(long cents) => BalanceCents >= cents;

        public void RecordSale(long revenueCents, long costOfGoodsCents, PaymentMethod method, string description)
        {
            if (revenueCents <= 0) return;
            transactions.Add(Transaction.Sale(revenueCents, costOfGoodsCents, method, description, Day, Time.time));
            BalanceCents += revenueCents;

            Today.SalesCount++;
            Today.RevenueCents += revenueCents;
            Today.CostOfGoodsCents += costOfGoodsCents;
            switch (method)
            {
                case PaymentMethod.Cash: Today.CashCents += revenueCents; break;
                case PaymentMethod.Card: Today.CardCents += revenueCents; break;
                default:                 Today.NfcCents += revenueCents; break;
            }
            Changed?.Invoke();
        }

        /// <summary>Takes money out of the account. Returns false (and does nothing) if it can't be afforded.</summary>
        public bool TryPay(long amountCents, ExpenseCategory category, string description, bool allowOverdraft = false)
        {
            if (amountCents <= 0) return true;
            if (!allowOverdraft && BalanceCents < amountCents) return false;

            transactions.Add(Transaction.ExpenseOf(amountCents, category, description, Day, Time.time));
            BalanceCents -= amountCents;
            switch (category)
            {
                case ExpenseCategory.Rent:          Today.RentCents += amountCents; break;
                case ExpenseCategory.Electricity:   Today.ElectricityCents += amountCents; break;
                case ExpenseCategory.Salaries:      Today.SalariesCents += amountCents; break;
                case ExpenseCategory.StockPurchase: Today.StockPurchasesCents += amountCents; break;
                case ExpenseCategory.HiringFees:    Today.HiringFeesCents += amountCents; break;
                default:                            Today.OtherExpensesCents += amountCents; break;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Money in that is not a sale, e.g. a mission reward.</summary>
        public void RecordOtherIncome(long amountCents, string description)
        {
            if (amountCents <= 0) return;
            transactions.Add(Transaction.IncomeOf(amountCents, description, Day, Time.time));
            BalanceCents += amountCents;
            Today.OtherIncomeCents += amountCents;
            Changed?.Invoke();
        }

        /// <summary>Restores the account from a save (saves are made in the morning).</summary>
        public void Restore(long balanceCents, int day, List<DailyReport> history, DailyReport today = null)
        {
            BalanceCents = balanceCents;
            Day = Mathf.Max(1, day);
            pastDays.Clear();
            if (history != null) pastDays.AddRange(history);
            transactions.Clear();
            Today = today != null ? today.Clone() : new DailyReport { Day = Day };
            Today.Day = Day;
            Changed?.Invoke();
        }

        /// <summary>Sets the opening balance for a new game.</summary>
        public void StartNew(long balanceCents)
        {
            Restore(balanceCents, 1, null);
        }

        /// <summary>A customer wanted a product that was sold out.</summary>
        public void RecordMissedSale()
        {
            Today.MissedSales++;
            Changed?.Invoke();
        }

        // ---------------- other businesses (M9) ----------------
        // The account is the owner's wallet. Money for other businesses (the restaurant) moves
        // through it without touching the grocery store's daily report.

        /// <summary>Money earned by another business you own (e.g. restaurant sales).</summary>
        public void AddFromOtherBusiness(long amountCents, string description)
        {
            if (amountCents <= 0) return;
            transactions.Add(Transaction.IncomeOf(amountCents, description, Day, Time.time));
            BalanceCents += amountCents;
            Changed?.Invoke();
        }

        /// <summary>Money spent by another business you own, or on property. Not in the grocery report.</summary>
        public bool PayForOtherBusiness(long amountCents, string description, bool allowOverdraft = false, bool property = false)
        {
            if (amountCents <= 0) return true;
            if (!allowOverdraft && BalanceCents < amountCents) return false;
            transactions.Add(Transaction.ExpenseOf(amountCents, property ? ExpenseCategory.Property : ExpenseCategory.OtherBusiness, description, Day, Time.time));
            BalanceCents -= amountCents;
            Changed?.Invoke();
            return true;
        }

        /// <summary>The grocery store supplied stock to your restaurant (internal sale at cost + markup).</summary>
        public void RecordSupplyToRestaurant(long chargedCents, long costCents)
        {
            Today.SuppliedToRestaurantCents += chargedCents;
            Today.SuppliedCostCents += costCents;
            Changed?.Invoke();
        }

        /// <summary>A shoplifter left with goods: their cost counts as a loss in today's report (no cash moves).</summary>
        public void RecordTheft(long costCents)
        {
            Today.Thefts++;
            Today.TheftLossCents += costCents > 0 ? costCents : 0;
            Changed?.Invoke();
        }

        /// <summary>A shoplifter was stopped and the goods went back on the shelves.</summary>
        public void RecordThiefCaught()
        {
            Today.ThievesCaught++;
            Changed?.Invoke();
        }

        /// <summary>How long a paying customer queued before reaching the till.</summary>
        public void RecordTillWait(float seconds)
        {
            Today.TillWaitSeconds += Mathf.Max(0f, seconds);
            Today.TillWaitCount++;
        }

        /// <summary>Ends the day: stores its report and starts a fresh one.</summary>
        public DailyReport CloseDay()
        {
            Today.ClosingBalanceCents = BalanceCents;
            var finished = Today.Clone();
            pastDays.Add(finished);
            Day++;
            Today = new DailyReport { Day = Day };
            DayClosed?.Invoke(finished);
            Changed?.Invoke();
            return finished;
        }
    }
}

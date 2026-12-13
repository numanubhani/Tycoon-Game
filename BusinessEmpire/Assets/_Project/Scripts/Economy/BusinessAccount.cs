using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// The money account of one business. Each business has its own account;
    /// the owner's central wallet comes later. Sales are recorded per payment method.
    /// </summary>
    public class BusinessAccount : MonoBehaviour
    {
        [SerializeField] long startingBalanceCents = 100000; // $1,000.00

        readonly List<Transaction> transactions = new List<Transaction>();

        public long BalanceCents { get; private set; }
        public long TodayRevenueCents { get; private set; }
        public int TodaySalesCount { get; private set; }
        public IReadOnlyList<Transaction> Transactions => transactions;

        /// <summary>Raised whenever the balance changes.</summary>
        public event Action Changed;

        void Awake() => BalanceCents = startingBalanceCents;

        public void RecordSale(long amountCents, PaymentMethod method, string description)
        {
            if (amountCents <= 0) return;
            transactions.Add(new Transaction(amountCents, method, description, Time.time));
            BalanceCents += amountCents;
            TodayRevenueCents += amountCents;
            TodaySalesCount++;
            Changed?.Invoke();
        }

        /// <summary>Today's sales total for one payment method.</summary>
        public long TodayRevenueBy(PaymentMethod method)
        {
            long sum = 0;
            foreach (var t in transactions)
                if (t.Method == method) sum += t.AmountCents;
            return sum;
        }
    }
}

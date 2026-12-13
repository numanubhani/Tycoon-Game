using System;
using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// One customer's checkout: which items are scanned, the total, and how they pay.
    /// Plain C# object owned by a CheckoutCounter.
    /// </summary>
    public class CheckoutSession
    {
        readonly List<ProductDefinition> items;
        readonly List<long> scannedPrices = new List<long>();
        readonly Func<ProductDefinition, long> priceOf;

        public ICheckoutCustomer Customer { get; }
        public CheckoutStage Stage { get; internal set; } = CheckoutStage.Scanning;
        public int ScannedCount { get; private set; }
        public int ItemCount => items.Count;
        public IReadOnlyList<ProductDefinition> Items => items;
        public long ScannedTotalCents { get; private set; }
        /// <summary>What the scanned items cost the store (for profit).</summary>
        public long ScannedCostCents { get; private set; }
        /// <summary>Price charged for each scanned item, in scan order.</summary>
        public IReadOnlyList<long> ScannedPrices => scannedPrices;
        public PaymentMethod Method => Customer.PaymentMethod;

        /// <summary>Cash handed over by the customer (only for cash payments).</summary>
        public long CashGivenCents { get; private set; }
        public long ChangeDueCents => CashGivenCents - ScannedTotalCents;

        public bool AllScanned => ScannedCount >= items.Count;

        /// <param name="priceOf">The store's current sell price for a product.</param>
        public CheckoutSession(ICheckoutCustomer customer, Func<ProductDefinition, long> priceOf)
        {
            Customer = customer;
            this.priceOf = priceOf ?? (p => p.PriceCents);
            items = new List<ProductDefinition>(customer.Basket);
            if (items.Count == 0) Stage = CheckoutStage.AwaitingPayment;
        }

        /// <summary>Scans the next item and returns it, or null if everything is scanned.</summary>
        public ProductDefinition ScanNext()
        {
            if (Stage != CheckoutStage.Scanning || AllScanned) return null;
            var product = items[ScannedCount++];
            long price = priceOf(product);
            scannedPrices.Add(price);
            ScannedTotalCents += price;
            ScannedCostCents += product.CostCents;
            if (AllScanned) BeginPayment();
            return product;
        }

        void BeginPayment()
        {
            Stage = CheckoutStage.AwaitingPayment;
            if (Method == PaymentMethod.Cash) CashGivenCents = PickCashAmount(ScannedTotalCents);
        }

        /// <summary>Customers pay with the smallest note that covers the bill (or exact money now and then).</summary>
        static long PickCashAmount(long total)
        {
            long[] cashNotes = { 500, 1000, 2000, 5000, 10000 }; // $5 .. $100
            if (UnityEngine.Random.value < 0.2f) return total; // exact money
            foreach (var note in cashNotes)
                if (note >= total) return note;
            long hundred = cashNotes[cashNotes.Length - 1];
            return (total + hundred - 1) / hundred * hundred;
        }
    }
}

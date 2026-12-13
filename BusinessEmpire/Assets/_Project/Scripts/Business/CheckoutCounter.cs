using System;
using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// A checkout counter: manages the customer queue and the current checkout.
    /// The cashier (the player for now, an employee in M5) must stand at the cashier point
    /// to scan items and take payment by cash, card or mobile NFC.
    /// </summary>
    public class CheckoutCounter : MonoBehaviour
    {
        [SerializeField] Transform cashierPoint;
        [SerializeField] Transform customerPayPoint;
        [SerializeField] Transform[] queuePoints = new Transform[0];
        [SerializeField] BusinessAccount account;
        [SerializeField] StoreInventory inventory;

        [Header("Cashier")]
        [Tooltip("How close (m) the player must stand to the cashier point to operate the till.")]
        [SerializeField] float cashierZoneRadius = 1.2f;
        [SerializeField] float cardProcessingSeconds = 1.5f;
        [SerializeField] float nfcProcessingSeconds = 0.8f;

        readonly List<ICheckoutCustomer> line = new List<ICheckoutCustomer>(); // [0] = at the till
        Transform player;
        float processingTimer;

        public Transform CashierPoint => cashierPoint;
        public Transform CustomerPayPoint => customerPayPoint;
        public Transform[] QueuePoints => queuePoints;
        public int QueueCapacity => queuePoints.Length;
        public int Capacity => 1 + queuePoints.Length;
        public int WaitingCount => line.Count;

        /// <summary>The checkout in progress, or null.</summary>
        public CheckoutSession Session { get; private set; }

        /// <summary>The customer standing at the till (may still be walking there).</summary>
        public ICheckoutCustomer CurrentCustomer => line.Count > 0 ? line[0] : null;

        MonoBehaviour staffCashier;

        /// <summary>An employee cashier standing at the till (or null).</summary>
        public bool HasStaffCashier => staffCashier != null;

        /// <summary>Employees call this when they arrive at / leave the cashier point.</summary>
        public void SetStaffCashier(MonoBehaviour worker, bool present)
        {
            if (present) staffCashier = worker;
            else if (staffCashier == worker) staffCashier = null;
            Changed?.Invoke();
        }

        /// <summary>True while someone (the player or an employee) is operating the till.</summary>
        public bool IsCashierPresent => IsPlayerAtTill || HasStaffCashier;

        /// <summary>True while the player stands at the cashier point.</summary>
        public bool IsPlayerAtTill
        {
            get
            {
                if (player == null || cashierPoint == null) return false;
                Vector3 d = player.position - cashierPoint.position;
                d.y = 0f;
                return d.magnitude <= cashierZoneRadius;
            }
        }

        /// <summary>Raised when the queue or the checkout state changes.</summary>
        public event Action Changed;

        /// <summary>Raised after each scanned item (for sound/visual feedback).</summary>
        public event Action<ProductDefinition> ItemScanned;

        /// <summary>Raised when a sale is completed.</summary>
        public event Action<long, PaymentMethod> SaleCompleted;

        void Start()
        {
            var motor = FindAnyObjectByType<PlayerMotor>();
            if (motor != null) player = motor.transform;
            if (account == null) account = GetComponentInParent<BusinessAccount>();
            if (inventory == null) inventory = GetComponentInParent<StoreInventory>();
        }

        void Update()
        {
            if (Session == null || Session.Stage != CheckoutStage.Processing) return;
            processingTimer -= Time.deltaTime;
            if (processingTimer <= 0f) CompleteSale();
        }

        // ---------------- queue ----------------

        /// <summary>Adds a customer to the line. Returns false when the line is full.</summary>
        public bool TryJoin(ICheckoutCustomer customer)
        {
            if (line.Contains(customer)) return true;
            if (line.Count >= Capacity) return false;
            line.Add(customer);
            Changed?.Invoke();
            return true;
        }

        public void Leave(ICheckoutCustomer customer)
        {
            int index = line.IndexOf(customer);
            if (index < 0) return;
            if (index == 0) Session = null;
            line.RemoveAt(index);
            Changed?.Invoke();
        }

        /// <summary>Where this customer should stand right now (till or a queue spot).</summary>
        public Transform GetSpot(ICheckoutCustomer customer)
        {
            int index = line.IndexOf(customer);
            if (index < 0) return null;
            if (index == 0) return customerPayPoint;
            return queuePoints[Mathf.Min(index - 1, queuePoints.Length - 1)];
        }

        /// <summary>Called by the customer once it reaches the till.</summary>
        public void CustomerArrivedAtTill(ICheckoutCustomer customer)
        {
            if (CurrentCustomer != customer || Session != null) return;
            Session = new CheckoutSession(customer, p => inventory != null ? inventory.GetSellPrice(p) : p.PriceCents);
            Changed?.Invoke();
        }

        // ---------------- cashier actions ----------------

        /// <summary>Text for the cashier's main button, or null if there is nothing to do.</summary>
        public string PrimaryActionLabel
        {
            get
            {
                if (Session == null) return null;
                switch (Session.Stage)
                {
                    case CheckoutStage.Scanning:
                        return $"Scan item ({Session.ScannedCount + 1}/{Session.ItemCount})";
                    case CheckoutStage.AwaitingPayment:
                        switch (Session.Method)
                        {
                            case PaymentMethod.Cash:
                                return Session.ChangeDueCents > 0 ? $"Give change {Money.Format(Session.ChangeDueCents)}" : "Take cash (exact)";
                            case PaymentMethod.Card:
                                return "Card terminal: request payment";
                            default:
                                return "NFC reader: ready for tap";
                        }
                    case CheckoutStage.Processing:
                        return Session.Method == PaymentMethod.Card ? "Card processing..." : "Waiting for phone tap...";
                    default:
                        return null;
                }
            }
        }

        public bool CanUsePrimaryAction =>
            IsCashierPresent && Session != null &&
            (Session.Stage == CheckoutStage.Scanning || Session.Stage == CheckoutStage.AwaitingPayment);

        /// <summary>The cashier's main button: scan the next item, or take the payment.</summary>
        public void PrimaryAction()
        {
            if (!CanUsePrimaryAction) return;

            if (Session.Stage == CheckoutStage.Scanning)
            {
                var product = Session.ScanNext();
                if (product != null) ItemScanned?.Invoke(product);
            }
            else if (Session.Method == PaymentMethod.Cash)
            {
                CompleteSale();
                return;
            }
            else
            {
                Session.Stage = CheckoutStage.Processing;
                processingTimer = Session.Method == PaymentMethod.Card ? cardProcessingSeconds : nfcProcessingSeconds;
            }
            Changed?.Invoke();
        }

        void CompleteSale()
        {
            var session = Session;
            session.Stage = CheckoutStage.Complete;
            long total = session.ScannedTotalCents;

            if (account != null)
                account.RecordSale(total, session.ScannedCostCents, session.Method, $"{session.Customer.CustomerName}: {session.ItemCount} items");

            Session = null;
            line.Remove(session.Customer);
            SaleCompleted?.Invoke(total, session.Method);
            session.Customer.OnCheckoutComplete();
            Changed?.Invoke();
        }

        void OnDrawGizmos()
        {
            if (cashierPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(cashierPoint.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            }
            if (customerPayPoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(customerPayPoint.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            }
            Gizmos.color = new Color(0.3f, 1f, 0.3f, 0.6f);
            Vector3 previous = customerPayPoint != null ? customerPayPoint.position : transform.position;
            foreach (var q in queuePoints)
            {
                if (q == null) continue;
                Gizmos.DrawWireSphere(q.position + Vector3.up * 0.05f, 0.25f);
                Gizmos.DrawLine(previous + Vector3.up * 0.05f, q.position + Vector3.up * 0.05f);
                previous = q.position;
            }
        }
    }
}

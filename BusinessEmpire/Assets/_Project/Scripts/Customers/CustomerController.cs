using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Customers
{
    /// <summary>
    /// A grocery customer: walks in, takes a basket, visits 1-3 sections and picks products,
    /// queues at the checkout, pays (cash / card / mobile NFC) and leaves.
    /// Movement uses a NavMeshAgent on the baked store NavMesh.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerController : MonoBehaviour, ICheckoutCustomer
    {
        [SerializeField] GameObject basketVisual;
        [SerializeField] Vector2 browseSeconds = new Vector2(2f, 4f);
        [SerializeField] Vector2Int sectionsToVisit = new Vector2Int(1, 3);
        [Tooltip("Chance to pay by Cash, Card and Mobile NFC (normalised).")]
        [SerializeField] Vector3 paymentWeights = new Vector3(0.4f, 0.35f, 0.25f);

        readonly List<ProductDefinition> basket = new List<ProductDefinition>();
        readonly Queue<ShelfSection> sectionsLeft = new Queue<ShelfSection>();

        NavMeshAgent agent;
        ProductCatalog catalog;
        StoreInventory inventory;
        BusinessAccount account;
        CheckoutCounter checkout;
        Transform exitPoint;
        Transform currentTarget;
        ShelfSection currentSection;
        float waitTimer;

        public CustomerState State { get; private set; }
        public string CustomerName { get; private set; }
        public Transform Transform => transform;
        public IReadOnlyList<ProductDefinition> Basket => basket;
        public PaymentMethod PaymentMethod { get; private set; }

        /// <summary>Raised when the customer has left the store and can be removed.</summary>
        public event Action<CustomerController> Exited;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (basketVisual != null) basketVisual.SetActive(false);
        }

        /// <summary>Called by the spawner right after creation.</summary>
        public void Begin(string customerName, ProductCatalog productCatalog, CheckoutCounter counter, Transform exit)
        {
            CustomerName = customerName;
            catalog = productCatalog;
            checkout = counter;
            exitPoint = exit;
            inventory = counter != null ? counter.GetComponentInParent<StoreInventory>() : null;
            account = counter != null ? counter.GetComponentInParent<BusinessAccount>() : null;
            PaymentMethod = PickPaymentMethod();
            agent.avoidancePriority = UnityEngine.Random.Range(30, 70);
            PlanShopping();
            GoTo(CustomerState.WalkingIn, StorePoint.Find(StorePointType.Entrance)?.transform);
        }

        // ------------------------------------------------------------------

        void Update()
        {
            switch (State)
            {
                case CustomerState.WalkingIn:
                    if (Arrived()) GoTo(CustomerState.GettingBasket, StorePoint.Find(StorePointType.BasketStand)?.transform);
                    break;

                case CustomerState.GettingBasket:
                    if (Arrived())
                    {
                        if (basketVisual != null) basketVisual.SetActive(true);
                        NextSectionOrCheckout();
                    }
                    break;

                case CustomerState.WalkingToSection:
                    if (Arrived())
                    {
                        FaceTarget();
                        waitTimer = UnityEngine.Random.Range(browseSeconds.x, browseSeconds.y);
                        State = CustomerState.Browsing;
                    }
                    break;

                case CustomerState.Browsing:
                    waitTimer -= Time.deltaTime;
                    if (waitTimer <= 0f)
                    {
                        PickProducts(currentSection);
                        NextSectionOrCheckout();
                    }
                    break;

                case CustomerState.JoiningQueue:
                    waitTimer -= Time.deltaTime;
                    if (waitTimer <= 0f)
                    {
                        if (checkout != null && checkout.TryJoin(this)) { State = CustomerState.Queuing; }
                        else waitTimer = 2f; // line full: try again shortly
                    }
                    break;

                case CustomerState.Queuing:
                    UpdateQueuePosition();
                    break;

                case CustomerState.AtTill:
                    FaceTarget();
                    break;

                case CustomerState.Leaving:
                    if (Arrived()) GoTo(CustomerState.Exiting, exitPoint);
                    break;

                case CustomerState.Exiting:
                    if (Arrived()) Exited?.Invoke(this);
                    break;
            }
        }

        void UpdateQueuePosition()
        {
            var spot = checkout.GetSpot(this);
            if (spot == null) return;
            if (spot != currentTarget) SetTarget(spot);

            if (spot == checkout.CustomerPayPoint && Arrived())
            {
                State = CustomerState.AtTill;
                checkout.CustomerArrivedAtTill(this);
            }
            else if (Arrived())
            {
                FaceTarget();
            }
        }

        public void OnCheckoutComplete()
        {
            if (basketVisual != null) basketVisual.SetActive(false);
            GoTo(CustomerState.Leaving, StorePoint.Find(StorePointType.Entrance)?.transform);
        }

        // ------------------------------------------------------------------

        void PlanShopping()
        {
            var candidates = new List<ShelfSection>();
            foreach (var s in ShelfSection.All)
                if (catalog != null && catalog.InCategory(s.Category).Count > 0) candidates.Add(s);

            int count = Mathf.Clamp(UnityEngine.Random.Range(sectionsToVisit.x, sectionsToVisit.y + 1), 1, Mathf.Max(1, candidates.Count));
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                sectionsLeft.Enqueue(candidates[pick]);
                candidates.RemoveAt(pick);
            }
        }

        void PickProducts(ShelfSection section)
        {
            if (section == null || catalog == null) return;
            var options = catalog.InCategory(section.Category);
            int count = UnityEngine.Random.Range(1, 3);
            for (int i = 0; i < count && options.Count > 0; i++)
            {
                var wanted = options[UnityEngine.Random.Range(0, options.Count)];
                if (inventory == null) { basket.Add(wanted); continue; }

                // Too expensive compared with the usual price? Some customers put it back.
                if (UnityEngine.Random.value > inventory.BuyChance(wanted)) continue;

                if (inventory.TryTakeFromShelf(wanted)) basket.Add(wanted);
                else if (account != null) account.RecordMissedSale(); // sold out
            }
        }

        void NextSectionOrCheckout()
        {
            if (sectionsLeft.Count > 0)
            {
                currentSection = sectionsLeft.Dequeue();
                GoTo(CustomerState.WalkingToSection, currentSection.CustomerStandPoint);
                return;
            }
            currentSection = null;
            if (basket.Count == 0)
            {
                // Found nothing to buy (sold out / too expensive): leave without queuing.
                if (basketVisual != null) basketVisual.SetActive(false);
                GoTo(CustomerState.Leaving, StorePoint.Find(StorePointType.Entrance)?.transform);
                return;
            }
            State = CustomerState.JoiningQueue;
            waitTimer = 0f;
        }

        PaymentMethod PickPaymentMethod()
        {
            float total = paymentWeights.x + paymentWeights.y + paymentWeights.z;
            float roll = UnityEngine.Random.value * total;
            if (roll < paymentWeights.x) return PaymentMethod.Cash;
            if (roll < paymentWeights.x + paymentWeights.y) return PaymentMethod.Card;
            return PaymentMethod.MobileNfc;
        }

        // ---- movement helpers ----

        void GoTo(CustomerState state, Transform target)
        {
            State = state;
            SetTarget(target);
        }

        void SetTarget(Transform target)
        {
            currentTarget = target;
            if (target != null && agent.isOnNavMesh) agent.SetDestination(target.position);
        }

        bool Arrived()
        {
            if (currentTarget == null) return true;
            if (!agent.isOnNavMesh || agent.pathPending) return false;
            return agent.remainingDistance <= agent.stoppingDistance + 0.1f;
        }

        void FaceTarget()
        {
            if (currentTarget == null) return;
            Quaternion look = Quaternion.LookRotation(currentTarget.forward, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 360f * Time.deltaTime);
        }

        void OnDestroy()
        {
            if (checkout != null) checkout.Leave(this);
        }
    }
}

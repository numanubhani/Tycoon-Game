using System;
using System.Collections.Generic;
using BusinessEmpire.Alerts;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Employees;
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
        [SerializeField] Vector2 browseSeconds = new Vector2(1.5f, 3f);
        [SerializeField] Vector2Int sectionsToVisit = new Vector2Int(2, 4);
        [Tooltip("Chance that a customer doesn't know where to find their first item.")]
        [Range(0f, 1f)] [SerializeField] float needsHelpChance = 0.4f;
        [Tooltip("Extra seconds a lost customer spends searching when no assistant is available.")]
        [SerializeField] float searchingSeconds = 4f;
        [Tooltip("Chance to leave a spill after browsing a section.")]
        [Range(0f, 1f)] [SerializeField] float messChance = 0.12f;
        [Tooltip("Chance to pay by Cash, Card and Mobile NFC (normalised).")]
        [SerializeField] Vector3 paymentWeights = new Vector3(0.4f, 0.35f, 0.25f);
        [Tooltip("Chance (from day 2) that a customer tries to walk out without paying.")]
        [Range(0f, 1f)] [SerializeField] float shoplifterChance = 0.07f;
        [SerializeField] float shoplifterSpeedBoost = 1.3f;

        readonly List<ProductDefinition> basket = new List<ProductDefinition>();
        readonly Queue<ShelfSection> sectionsLeft = new Queue<ShelfSection>();

        NavMeshAgent agent;
        ProductCatalog catalog;
        StoreInventory inventory;
        BusinessAccount account;
        StaffRoster roster;
        CleanlinessManager cleanliness;
        SpeechBubble speech;
        CustomerAssistantWorker assistant;
        bool needsHelp;
        bool askedForHelp;
        float extraSearch;
        CheckoutCounter checkout;
        Transform exitPoint;
        Transform currentTarget;
        ShelfSection currentSection;
        float waitTimer;
        AlertCenter alerts;
        bool isShoplifter;
        bool stealing;
        float queueStartTime;

        public CustomerState State { get; private set; }
        public string CustomerName { get; private set; }
        public Transform Transform => transform;
        public IReadOnlyList<ProductDefinition> Basket => basket;
        public PaymentMethod PaymentMethod { get; private set; }

        /// <summary>Raised when the customer has left the store and can be removed.</summary>
        public event Action<CustomerController> Exited;

        /// <summary>Walking out with unpaid goods right now (a guard or the player can stop them).</summary>
        public bool IsStealing => stealing;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (basketVisual != null) basketVisual.SetActive(false);
            speech = GetComponent<SpeechBubble>();
            if (speech == null) speech = gameObject.AddComponent<SpeechBubble>();

            // Body trigger: found by the player's interaction probe ("Stop thief!") and by cars.
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                col.radius = 0.35f;
                col.height = 1.8f;
                col.center = new Vector3(0f, 0.9f, 0f);
            }
            if (GetComponent<ShoplifterTarget>() == null) gameObject.AddComponent<ShoplifterTarget>();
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
            roster = counter != null ? counter.GetComponentInParent<StaffRoster>() : null;
            cleanliness = counter != null ? counter.GetComponentInParent<CleanlinessManager>() : null;
            needsHelp = UnityEngine.Random.value < needsHelpChance;
            alerts = FindAnyObjectByType<AlertCenter>();
            int day = account != null ? account.Day : 1;
            isShoplifter = day >= 2 && UnityEngine.Random.value < shoplifterChance; // nobody steals on your first day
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

                case CustomerState.AskingForHelp:
                    if (assistant == null || !assistant.isActiveAndEnabled) { GoToSection(); break; }
                    if (Vector3.Distance(transform.position, assistant.transform.position) < 1.6f || Arrived())
                    {
                        agent.ResetPath();
                        string product = FirstWantedProductName();
                        speech.Say($"Where can I find {product}?", 2f);
                        assistant.Answer(product, currentSection, transform.position);
                        waitTimer = 2.5f;
                        State = CustomerState.WaitingForAnswer;
                    }
                    break;

                case CustomerState.WaitingForAnswer:
                    if (assistant != null) Face(assistant.transform.position - transform.position);
                    waitTimer -= Time.deltaTime;
                    if (waitTimer <= 0f)
                    {
                        speech.Say("Thanks!", 1.2f);
                        GoToSection();
                    }
                    break;

                case CustomerState.WalkingToSection:
                    if (Arrived())
                    {
                        FaceTarget();
                        waitTimer = UnityEngine.Random.Range(browseSeconds.x, browseSeconds.y) + extraSearch;
                        if (extraSearch > 0f) speech.Say($"Hmm, where is the {FirstWantedProductName()}...?", 3f);
                        extraSearch = 0f;
                        State = CustomerState.Browsing;
                    }
                    break;

                case CustomerState.Browsing:
                    waitTimer -= Time.deltaTime;
                    if (waitTimer <= 0f)
                    {
                        PickProducts(currentSection);
                        if (cleanliness != null) cleanliness.TrySpawnDirt(transform.position, messChance);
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
                    if (Arrived())
                    {
                        if (stealing) GetAway();
                        Exited?.Invoke(this);
                    }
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
                if (account != null) account.RecordTillWait(Time.time - queueStartTime);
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

                if (inventory.TryTakeFromShelf(wanted))
                {
                    basket.Add(wanted);
                    BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.ItemPick, transform.position + Vector3.up, 0.6f);
                }
                else if (account != null) account.RecordMissedSale(); // sold out
            }
        }

        void NextSectionOrCheckout()
        {
            if (sectionsLeft.Count > 0)
            {
                currentSection = sectionsLeft.Dequeue();
                if (needsHelp && !askedForHelp)
                {
                    askedForHelp = true;
                    assistant = roster != null ? roster.FindWorker<CustomerAssistantWorker>() : null;
                    if (assistant != null && assistant.IsAvailable)
                    {
                        GoTo(CustomerState.AskingForHelp, assistant.transform);
                        return;
                    }
                    extraSearch = searchingSeconds; // nobody to ask: wander and search
                }
                GoToSection();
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
            if (isShoplifter) { StartStealing(); return; }
            queueStartTime = Time.time;
            State = CustomerState.JoiningQueue;
            waitTimer = 0f;
        }

        // ---------------- shoplifting ----------------

        void StartStealing()
        {
            stealing = true;
            agent.speed *= shoplifterSpeedBoost;
            GoTo(CustomerState.Leaving, StorePoint.Find(StorePointType.Entrance)?.transform);
            if (alerts != null)
                alerts.Post(AlertKind.Suspicious, $"CCTV: a customer is walking out without paying ({basket.Count} items)! Stop them at the door.", "suspicious", 5f);
        }

        /// <summary>Stopped by the player or a security guard: the goods go back on the shelves.</summary>
        public bool Catch(string caughtBy)
        {
            if (!stealing) return false;
            stealing = false;
            isShoplifter = false;
            int items = basket.Count;
            if (inventory != null) foreach (var p in basket) inventory.Restock(p, 1);
            basket.Clear();
            if (basketVisual != null) basketVisual.SetActive(false);
            agent.speed /= shoplifterSpeedBoost;
            speech.Say("Sorry! I'll put it all back...", 2.5f);
            if (account != null) account.RecordThiefCaught();
            if (alerts != null) alerts.Post(AlertKind.ThiefCaught, $"{caughtBy} caught a shoplifter - {items} items are back on the shelves.");
            GoTo(CustomerState.Leaving, StorePoint.Find(StorePointType.Entrance)?.transform);
            return true;
        }

        void GetAway()
        {
            stealing = false;
            long cost = 0;
            foreach (var p in basket) if (p != null) cost += p.CostCents;
            if (account != null) account.RecordTheft(cost);
            if (alerts != null) alerts.Post(AlertKind.Theft, $"A shoplifter got away with {basket.Count} items (cost {Money.Format(cost)})." +
                    (roster != null && roster.CountOf(EmployeeRole.SecurityGuard) == 0 ? " A security guard would stop them." : string.Empty));
            basket.Clear();
        }

        void GoToSection() => GoTo(CustomerState.WalkingToSection, currentSection.CustomerStandPoint);

        /// <summary>A product from the current section, used for the "where can I find...?" question.</summary>
        string FirstWantedProductName()
        {
            if (currentSection == null || catalog == null) return "something";
            var options = catalog.InCategory(currentSection.Category);
            return options.Count > 0 ? options[0].DisplayName : currentSection.DisplayName;
        }

        void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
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

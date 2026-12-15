using System;
using System.Collections.Generic;
using BusinessEmpire.Alerts;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Restaurants
{
    public enum DinerState { WalkingIn, WaitingForTable, WalkingToTable, WaitingToOrder, WaitingForFood, Eating, GoingToPay, WaitingToPay, Leaving, Exiting }

    /// <summary>
    /// A restaurant guest: walks in, takes a free table, orders (main, maybe fries, maybe a drink)
    /// when a waiter comes, eats, then pays at the billing counter and leaves. Waits too long = leaves unhappy
    /// (waiting too long at the counter = walks out without paying).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Diner : MonoBehaviour
    {
        [SerializeField] float tablePatience = 40f;
        [SerializeField] float orderPatience = 60f;
        [SerializeField] float foodPatience = 150f;
        [SerializeField] Vector2 eatSeconds = new Vector2(20f, 35f);
        [SerializeField] float payPatience = 70f;
        [Range(0f, 1f)] [SerializeField] float sideChance = 0.5f;
        [Range(0f, 1f)] [SerializeField] float drinkChance = 0.7f;

        NavMeshAgent agent;
        RestaurantBusiness business;
        SpeechBubble speech;
        AlertCenter alerts;
        RestaurantTable table;
        DinerOrder order;
        Transform target;
        Transform exit;
        float timer;
        bool ate;
        BillingCounter counter;
        float repath;

        public DinerState State { get; private set; }
        public bool WantsToOrder => State == DinerState.WaitingToOrder;

        /// <summary>Standing at the front of the billing line, ready to pay.</summary>
        public bool AtCounter { get; private set; }
        public event Action<Diner> Exited;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            speech = GetComponent<SpeechBubble>();
            if (speech == null) speech = gameObject.AddComponent<SpeechBubble>();
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>(); // cars stop for people
                col.isTrigger = true;
                col.radius = 0.35f;
                col.height = 1.8f;
                col.center = new Vector3(0f, 0.9f, 0f);
            }
        }

        public void Begin(RestaurantBusiness restaurant, Transform exitPoint)
        {
            business = restaurant;
            exit = exitPoint;
            alerts = FindAnyObjectByType<AlertCenter>();
            counter = business.GetComponentInChildren<BillingCounter>();
            agent.avoidancePriority = UnityEngine.Random.Range(30, 70);
            GoTo(DinerState.WalkingIn, business.Point(RestaurantPointType.Entrance));
        }

        void Update()
        {
            switch (State)
            {
                case DinerState.WalkingIn:
                    if (Arrived()) TryTakeTable();
                    break;

                case DinerState.WaitingForTable:
                    timer -= Time.deltaTime;
                    if (Mathf.Repeat(timer, 1f) < Time.deltaTime) TryTakeTable(); // look again every second
                    if (State == DinerState.WaitingForTable && timer <= 0f) LeaveUnhappy("No free table...");
                    break;

                case DinerState.WalkingToTable:
                    if (Arrived())
                    {
                        State = DinerState.WaitingToOrder;
                        timer = orderPatience;
                    }
                    break;

                case DinerState.WaitingToOrder:
                    FaceTable();
                    timer -= Time.deltaTime;
                    if (timer <= 0f) LeaveUnhappy("Nobody came to take my order!");
                    break;

                case DinerState.WaitingForFood:
                    FaceTable();
                    timer -= Time.deltaTime;
                    if (timer <= 0f) LeaveUnhappy("The food takes forever!");
                    break;

                case DinerState.Eating:
                    FaceTable();
                    timer -= Time.deltaTime;
                    if (timer <= 0f) FinishMeal();
                    break;

                case DinerState.GoingToPay:
                case DinerState.WaitingToPay:
                    UpdatePayLine();
                    break;

                case DinerState.Leaving:
                    if (Arrived()) GoTo(DinerState.Exiting, exit);
                    break;

                case DinerState.Exiting:
                    if (Arrived()) Exited?.Invoke(this);
                    break;
            }
        }

        void TryTakeTable()
        {
            table = business.ClaimFreeTable(this);
            if (table != null) { GoTo(DinerState.WalkingToTable, table.Seat); return; }
            if (State != DinerState.WaitingForTable)
            {
                timer = tablePatience;
                GoTo(DinerState.WaitingForTable, business.Point(RestaurantPointType.WaitingSpot));
            }
        }

        // ---------------- called by the waiter ----------------

        /// <summary>The waiter is at the table: pick dishes that the kitchen can make.</summary>
        public void PlaceOrder()
        {
            if (State != DinerState.WaitingToOrder) return;
            var picks = new List<MenuItemDefinition>();
            var mains = new List<MenuItemDefinition>();
            MenuItemDefinition side = null, drink = null;
            foreach (var m in business.Menu.Items)
            {
                if (m == null || !business.CanMake(m)) continue;
                if (m.Kind == MenuItemDefinition.Course.Main) mains.Add(m);
                else if (m.Kind == MenuItemDefinition.Course.Side && (side == null || UnityEngine.Random.value < 0.5f)) side = m;
                else if (m.Kind == MenuItemDefinition.Course.Drink && (drink == null || UnityEngine.Random.value < 0.5f)) drink = m;
            }
            while (mains.Count > 0)
            {
                var m = mains[UnityEngine.Random.Range(0, mains.Count)];
                mains.Remove(m);
                if (UnityEngine.Random.value <= business.OrderChance(m)) { picks.Add(m); break; }
            }
            if (picks.Count == 0) { LeaveUnhappy("Nothing I want is available..."); return; }
            if (side != null && UnityEngine.Random.value < sideChance * business.OrderChance(side)) picks.Add(side);
            if (drink != null && UnityEngine.Random.value < drinkChance * business.OrderChance(drink)) picks.Add(drink);

            order = new DinerOrder { Guest = this, Table = table };
            foreach (var p in picks)
            {
                if (!business.CanMake(p)) continue;
                order.Items.Add(p);
                order.FoodCostCents += business.Consume(p);
                order.TotalCents += business.PriceOf(p);
            }
            business.AddOrder(order);
            speech.Say(order.Summary + ", please.", 2f);
            State = DinerState.WaitingForFood;
            timer = foodPatience;
        }

        /// <summary>The waiter brought the food.</summary>
        public void Serve()
        {
            if (State != DinerState.WaitingForFood) return;
            table.ShowFood(true);
            State = DinerState.Eating;
            timer = UnityEngine.Random.Range(eatSeconds.x, eatSeconds.y);
        }

        /// <summary>Done eating: leave the table (dirty plates) and queue at the billing counter.</summary>
        void FinishMeal()
        {
            ate = true;
            if (table != null) table.GuestLeft(true);
            table = null;
            if (counter == null) { Pay(); return; }   // no counter in this restaurant: pay at the table
            if (!counter.TryJoin(this)) { timer = 2f; return; }
            State = DinerState.GoingToPay;
            timer = payPatience;
            repath = 0f;
        }

        void UpdatePayLine()
        {
            repath -= Time.deltaTime;
            if (repath <= 0f)
            {
                repath = 0.4f;
                Vector3 spot = counter.SpotFor(this);
                if (agent.isOnNavMesh) agent.SetDestination(spot);
            }
            bool front = counter.Front == this;
            AtCounter = front && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.25f;
            if (AtCounter) State = DinerState.WaitingToPay;
            if (AtCounter)
            {
                Vector3 d = counter.CashierSpot.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
            }
            timer -= Time.deltaTime;
            if (timer <= 0f) WalkOutUnpaid();
        }

        /// <summary>Called by the billing counter when someone takes this guest's payment.</summary>
        public void PayAtCounter()
        {
            AtCounter = false;
            Pay();
        }

        void WalkOutUnpaid()
        {
            counter.Leave(this);
            AtCounter = false;
            speech.Say("Nobody at the counter... I'm leaving!", 2.5f);
            if (business.Ledger != null) business.Ledger.RecordUnhappyGuest();
            if (alerts != null) alerts.Post(AlertKind.Theft, $"Restaurant: a guest left WITHOUT PAYING ({Money.Format(order != null ? order.TotalCents : 0)}) - nobody was at the billing counter.", "rest-unpaid", 30f);
            order = null;
            Leave();
        }

        void Pay()
        {
            ate = true;
            var roll = UnityEngine.Random.value;
            var method = roll < 0.35f ? PaymentMethod.Cash : roll < 0.75f ? PaymentMethod.Card : PaymentMethod.MobileNfc;
            if (business.Ledger != null) business.Ledger.RecordSale(order, method);
            BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.AudioManager.PaymentSound(method), transform.position);
            speech.Say("Delicious, thanks!", 1.5f);
            order = null;
            Leave();
        }

        void LeaveUnhappy(string reason)
        {
            speech.Say(reason, 2.5f);
            if (business.Ledger != null) business.Ledger.RecordUnhappyGuest();
            if (alerts != null) alerts.Post(AlertKind.LongQueue, $"Restaurant: a guest left unhappy - \"{reason}\"", "rest-unhappy", 60f);
            if (order != null)
            {
                order.State = OrderState.Cancelled;
                order.Guest = null;
                business.RemoveOrder(order);
                order = null;
            }
            Leave();
        }

        void Leave()
        {
            if (table != null) table.GuestLeft(ate);
            table = null;
            GoTo(DinerState.Leaving, business.Point(RestaurantPointType.Entrance));
        }

        void OnDestroy()
        {
            if (table != null) table.GuestLeft(false);
            if (counter != null) counter.Leave(this);
            if (order != null) { order.State = OrderState.Cancelled; order.Guest = null; if (business != null) business.RemoveOrder(order); }
        }

        // ---------------- movement ----------------

        void GoTo(DinerState state, Transform t)
        {
            State = state;
            target = t;
            if (t != null && agent.isOnNavMesh) agent.SetDestination(t.position);
        }

        bool Arrived()
        {
            if (target == null) return true;
            if (!agent.isOnNavMesh || agent.pathPending) return false;
            return agent.remainingDistance <= agent.stoppingDistance + 0.15f;
        }

        void FaceTable()
        {
            if (table == null) return;
            Vector3 d = table.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
        }
    }
}

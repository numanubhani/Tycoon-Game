using System.Collections.Generic;
using BusinessEmpire.Core;
using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>
    /// The restaurant's billing counter by the entrance. Guests queue here after eating.
    /// A restaurant cashier, a waiter (when no cashier is hired) or the player standing
    /// behind the counter takes their payment.
    /// </summary>
    public class BillingCounter : Interactable
    {
        [SerializeField] float queueSpacing = 0.85f;
        [SerializeField] int maxQueue = 6;

        readonly List<Diner> queue = new List<Diner>();
        RestaurantBusiness business;

        public int WaitingCount => queue.Count;
        public Diner Front => queue.Count > 0 ? queue[0] : null;
        public bool FrontIsReady => Front != null && Front.AtCounter;
        public Transform CashierSpot => business.Point(RestaurantPointType.BillingCashier);

        /// <summary>The staff member at the till right now (so two people don't take the same payment).</summary>
        public Object Operator { get; set; }

        void Awake() => business = GetComponentInParent<RestaurantBusiness>();

        public bool TryJoin(Diner d)
        {
            if (queue.Contains(d)) return true;
            if (queue.Count >= maxQueue) return false;
            queue.Add(d);
            return true;
        }

        public void Leave(Diner d) => queue.Remove(d);

        /// <summary>Where a guest should stand: the front spot, or behind it in the line.</summary>
        public Vector3 SpotFor(Diner d)
        {
            var front = business.Point(RestaurantPointType.BillingCustomer);
            int i = Mathf.Max(0, queue.IndexOf(d));
            return front.position + front.right * (queueSpacing * i);
        }

        /// <summary>Takes the front guest's payment.</summary>
        public bool ServeFront()
        {
            var d = Front;
            if (d == null || !d.AtCounter) return false;
            queue.RemoveAt(0);
            d.PayAtCounter();
            return true;
        }

        public void Clear() => queue.Clear();

        // ---------------- the player at the till ----------------

        bool PlayerBehindCounter(PlayerInteractor who) =>
            who != null && Vector3.Distance(who.transform.position, CashierSpot.position) < 1.6f;

        public override string PromptFor(PlayerInteractor who) => $"Take payment ({queue.Count} waiting)";

        public override bool CanInteract(PlayerInteractor who) => base.CanInteract(who) && FrontIsReady && PlayerBehindCounter(who);

        public override void Interact(PlayerInteractor who) => ServeFront();
    }
}

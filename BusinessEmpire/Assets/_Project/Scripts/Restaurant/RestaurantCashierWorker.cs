using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Restaurant cashier: stands behind the billing counter and takes guests' payments.</summary>
    public class RestaurantCashierWorker : RestaurantWorker
    {
        BillingCounter counter;
        float timer;

        protected override void OnHired()
        {
            counter = Business.GetComponentInChildren<BillingCounter>();
            Status = "Walking to the billing counter";
            if (counter != null) MoveTo(counter.CashierSpot);
        }

        protected override void Work()
        {
            if (counter == null) return;
            if (FlatDistance(counter.CashierSpot.position) > 0.8f)
            {
                if (!Agent.hasPath) MoveTo(counter.CashierSpot);
                return;
            }
            Face(counter.CashierSpot.forward);
            if (!counter.FrontIsReady || (counter.Operator != null && counter.Operator != this))
            {
                Status = counter.WaitingCount > 0 ? "Waiting for the next guest" : "At the billing counter";
                timer = 2.2f / Record.SpeedFactor;
                return;
            }
            counter.Operator = this;
            Status = "Taking a payment";
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            counter.ServeFront();
            counter.Operator = null;
            Say("Thank you, come again!", 1.5f);
            timer = 2.2f / Record.SpeedFactor;
        }

        void OnDestroy() { if (counter != null && counter.Operator == this) counter.Operator = null; }
    }
}

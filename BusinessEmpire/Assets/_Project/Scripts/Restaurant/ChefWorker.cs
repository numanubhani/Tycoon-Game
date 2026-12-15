using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Chef: takes the oldest waiting order, cooks it at the stove and puts it on the pass.</summary>
    public class ChefWorker : RestaurantWorker
    {
        enum Step { Idle, GoingToStove, Cooking, GoingToPass }

        float sizzleTimer;

        Step step;
        DinerOrder order;
        float timer;

        protected override void OnHired()
        {
            Status = "Walking to the kitchen";
            MoveTo(Business.Point(RestaurantPointType.Stove));
        }

        protected override void Work()
        {
            if (order != null && (order.State == OrderState.Cancelled || order.Guest == null)) { order = null; step = Step.Idle; }

            switch (step)
            {
                case Step.Idle:
                    order = NextOrder();
                    if (order == null)
                    {
                        Status = "Waiting for orders";
                        if (FlatDistance(Business.Point(RestaurantPointType.Stove).position) > 1f && !Agent.hasPath) MoveTo(Business.Point(RestaurantPointType.Stove));
                        return;
                    }
                    order.Cook = this;
                    order.State = OrderState.Cooking;
                    step = Step.GoingToStove;
                    Status = $"Cooking: {order.Summary}";
                    MoveTo(Business.Point(RestaurantPointType.Stove));
                    break;

                case Step.GoingToStove:
                    if (Arrived(0.4f))
                    {
                        float seconds = 0f;
                        foreach (var i in order.Items) seconds += i.CookSeconds;
                        var upgrades = BusinessEmpire.Upgrades.UpgradeManager.Find();
                        timer = seconds / (Record.SpeedFactor * (upgrades != null ? upgrades.KitchenSpeedMultiplier : 1f));
                        step = Step.Cooking;
                    }
                    break;

                case Step.Cooking:
                    Face(Business.Point(RestaurantPointType.Stove).forward);
                    sizzleTimer -= Time.deltaTime;
                    if (sizzleTimer <= 0f)
                    {
                        sizzleTimer = 1.8f; // the sizzle clip is 2 s - overlap slightly
                        BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.Sizzle, Business.Point(RestaurantPointType.Stove).position + Vector3.up, 0.6f);
                    }
                    timer -= Time.deltaTime;
                    if (timer > 0f) return;
                    step = Step.GoingToPass;
                    MoveTo(Business.Point(RestaurantPointType.KitchenPass));
                    break;

                case Step.GoingToPass:
                    if (Arrived(0.4f))
                    {
                        order.State = OrderState.Ready;
                        order.Cook = null;
                        Say("Order up!", 1.5f);
                        order = null;
                        step = Step.Idle;
                    }
                    break;
            }
        }

        DinerOrder NextOrder()
        {
            foreach (var o in Business.Orders)
                if (o.State == OrderState.Waiting && o.Cook == null) return o;
            return null;
        }
    }
}

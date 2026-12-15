using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>
    /// Waiter, in order of priority: bring ready food to the table, take payments at the billing counter
    /// (only when no cashier is hired), take orders from seated guests, clear dirty tables. Several waiters share the work (each job is reserved by one waiter).
    /// </summary>
    public class WaiterWorker : RestaurantWorker
    {
        enum Job { None, PickUp, Deliver, TakeOrder, Clean, Billing }

        Job job;
        DinerOrder order;
        RestaurantTable table;
        float timer;
        bool working;
        BillingCounter counter;

        protected override void OnHired()
        {
            counter = Business.GetComponentInChildren<BillingCounter>();
            Status = "Walking to the dining room";
            MoveTo(Business.Point(RestaurantPointType.WaiterPost));
        }

        protected override void Work()
        {
            switch (job)
            {
                case Job.None: FindJob(); break;
                case Job.PickUp: DoPickUp(); break;
                case Job.Deliver: DoDeliver(); break;
                case Job.TakeOrder: DoTakeOrder(); break;
                case Job.Clean: DoClean(); break;
                case Job.Billing: DoBilling(); break;
            }
        }

        void FindJob()
        {
            foreach (var o in Business.Orders)
                if (o.State == OrderState.Ready && o.Runner == null && o.Guest != null)
                {
                    order = o; o.Runner = this; job = Job.PickUp; working = false;
                    Status = "Picking up food";
                    MoveTo(Business.Point(RestaurantPointType.Pass));
                    return;
                }
            if (counter != null && counter.FrontIsReady && counter.Operator == null && Business.Roster != null
                && Business.Roster.CountOf(BusinessEmpire.Employees.EmployeeRole.Cashier) == 0)
            {
                counter.Operator = this; job = Job.Billing; working = false;
                Status = "Taking payments at the counter";
                MoveTo(counter.CashierSpot);
                return;
            }
            foreach (var t in Business.Tables)
                if (t.State == TableState.Occupied && t.ReservedBy == null && t.Guest != null && t.Guest.WantsToOrder)
                {
                    table = t; t.ReservedBy = this; job = Job.TakeOrder; working = false;
                    Status = "Taking an order";
                    MoveTo(t.WaiterSpot);
                    return;
                }
            foreach (var t in Business.Tables)
                if (t.State == TableState.Dirty && t.ReservedBy == null)
                {
                    table = t; t.ReservedBy = this; job = Job.Clean; working = false;
                    Status = "Clearing a table";
                    MoveTo(t.WaiterSpot);
                    return;
                }
            Status = "Ready to serve";
            var post = Business.Point(RestaurantPointType.WaiterPost);
            if (FlatDistance(post.position) > 1f && !Agent.hasPath) MoveTo(post);
        }

        void DoPickUp()
        {
            if (order.Guest == null || order.State == OrderState.Cancelled) { Done(); return; }
            if (!Arrived(0.4f)) return;
            job = Job.Deliver;
            Status = $"Serving {order.Summary}";
            MoveTo(order.Table.WaiterSpot);
        }

        void DoDeliver()
        {
            if (order.Guest == null || order.State == OrderState.Cancelled) { Done(); return; }
            if (!Arrived(0.4f)) return;
            Face(order.Table.transform.position - transform.position);
            order.State = OrderState.Served;
            order.Guest.Serve();
            BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.PlateClink, order.Table.transform.position + Vector3.up, 0.8f);
            Say("Enjoy your meal!", 1.5f);
            Business.RemoveOrder(order);
            Done();
        }

        void DoTakeOrder()
        {
            if (table.Guest == null || !table.Guest.WantsToOrder) { Done(); return; }
            if (!working)
            {
                if (!Arrived(0.4f)) return;
                working = true;
                timer = 2.5f / Record.SpeedFactor;
                Say("What can I get you?", 1.5f);
                return;
            }
            Face(table.transform.position - transform.position);
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            table.Guest.PlaceOrder();
            Done();
        }

        void DoClean()
        {
            if (table.State != TableState.Dirty) { Done(); return; }
            if (!working)
            {
                if (!Arrived(0.4f)) return;
                working = true;
                timer = 3f / Record.SpeedFactor;
                return;
            }
            Face(table.transform.position - transform.position);
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            table.Clean();
            Done();
        }

        void DoBilling()
        {
            if (!working)
            {
                if (!Arrived(0.4f)) return;
                working = true;
                timer = 2.5f / Record.SpeedFactor;
                return;
            }
            Face(counter.CashierSpot.forward);
            if (!counter.FrontIsReady) { Done(); return; }   // nobody else waiting: back to the tables
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            counter.ServeFront();
            Say("Thank you!", 1.2f);
            timer = 2.5f / Record.SpeedFactor;
        }

        void Done()
        {
            if (counter != null && counter.Operator == this) counter.Operator = null;
            if (order != null && ReferenceEquals(order.Runner, this)) order.Runner = null;
            if (table != null && table.ReservedBy == this) table.ReservedBy = null;
            order = null;
            table = null;
            job = Job.None;
            working = false;
        }

        void OnDestroy() => Done();
    }
}

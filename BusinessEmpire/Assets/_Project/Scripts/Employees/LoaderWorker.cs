using BusinessEmpire.Business;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Delivery receiver: when the supplier truck is parked out back, carries the cases off
    /// the truck bed one by one and stacks them in the storage room.
    /// </summary>
    public class LoaderWorker : EmployeeWorker
    {
        enum Step { Idle, ToBox, ToStorage }

        Step step = Step.Idle;
        StockBox box;
        SupplierOrderService supplier;
        Transform waitPoint;
        Vector3 dropSpot;
        bool waiting;
        float timer;

        protected override void OnHired()
        {
            supplier = Store != null ? Store.GetComponent<SupplierOrderService>() : null;
            waitPoint = StorePoint.Find(StorePointType.StorageDropOff)?.transform;
            Status = "Waiting for deliveries";
        }

        protected override bool CanTakeBreakNow() => step == Step.Idle;

        protected override void Work()
        {
            if (supplier == null) return;
            switch (step)
            {
                case Step.Idle:
                    timer -= Time.deltaTime;
                    if (timer > 0f) return;
                    timer = 1f;
                    box = FindBoxOnTruck();
                    if (box != null)
                    {
                        box.ReservedBy = this;
                        waiting = false;
                        step = Step.ToBox;
                        MoveTo(box.transform.position);
                        Status = $"Unloading {box.Product.DisplayName}";
                    }
                    else if (!waiting)
                    {
                        waiting = true;
                        MoveTo(waitPoint);
                        Status = "Waiting for deliveries";
                    }
                    break;

                case Step.ToBox:
                    if (box == null || box.IsHeld) { Release(); return; }
                    if (FlatDistance(box.transform.position) < 1.3f || Arrived(0.4f))
                    {
                        box.AttachTo(Look.HoldPoint);
                        dropSpot = supplier.NextStoragePosition();
                        step = Step.ToStorage;
                        MoveTo(dropSpot);
                        Status = $"Carrying {box.Product.DisplayName} to storage";
                    }
                    break;

                case Step.ToStorage:
                    if (box == null) { Release(); return; }
                    if (FlatDistance(dropSpot) < 0.9f || Arrived(0.4f))
                    {
                        box.Detach(dropSpot, Quaternion.identity);
                        Release();
                        timer = 0.6f / Record.SpeedFactor;
                    }
                    break;
            }
        }

        StockBox FindBoxOnTruck()
        {
            StockBox best = null;
            float bestDistance = float.MaxValue;
            foreach (var b in StockBox.All)
            {
                if (!b.OnTruck || b.IsHeld || b.ReservedBy != null) continue;
                float d = (b.transform.position - transform.position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = b; }
            }
            return best;
        }

        void Release()
        {
            if (box != null) box.ReservedBy = null;
            box = null;
            step = Step.Idle;
        }

        void OnDestroy()
        {
            if (box == null) return;
            if (box.IsHeld) box.Detach(transform.position, transform.rotation);
            box.ReservedBy = null;
        }
    }
}

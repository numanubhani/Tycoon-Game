using BusinessEmpire.Business;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Keeps shelves full: picks the emptiest section that has a stock box in storage,
    /// carries the box there, restocks, and brings back any leftover units.
    /// </summary>
    public class ShelfStockerWorker : EmployeeWorker
    {
        enum Step { Idle, ToBox, ToShelf, Restocking, ReturningBox }

        [SerializeField] float refillBelowFill = 0.5f;

        Step step = Step.Idle;
        StoreInventory inventory;
        StockBox box;
        ShelfSection section;
        Transform storage;
        float timer;

        protected override void OnHired()
        {
            inventory = Store != null ? Store.GetComponent<StoreInventory>() : null;
            storage = StorePoint.Find(StorePointType.StorageDropOff)?.transform;
            Status = "Looking for empty shelves";
        }

        protected override bool CanTakeBreakNow() => step == Step.Idle;

        protected override void Work()
        {
            if (inventory == null) return;
            switch (step)
            {
                case Step.Idle:
                    timer -= Time.deltaTime;
                    if (timer > 0f) return;
                    timer = 2f;
                    if (FindJob()) { step = Step.ToBox; MoveTo(box.transform.position); Status = $"Fetching {box.Product.DisplayName}"; }
                    else Status = "Shelves are fine";
                    break;

                case Step.ToBox:
                    if (box == null || box.IsHeld) { Release(); return; }
                    if (FlatDistance(box.transform.position) < 1.1f || Arrived())
                    {
                        box.AttachTo(Look.HoldPoint);
                        step = Step.ToShelf;
                        MoveTo(section.CustomerStandPoint);
                        Status = $"Carrying {box.Product.DisplayName} to {section.DisplayName}";
                    }
                    break;

                case Step.ToShelf:
                    if (Arrived())
                    {
                        step = Step.Restocking;
                        timer = 2.5f / Record.SpeedFactor;
                        Status = $"Restocking {box.Product.DisplayName}";
                    }
                    break;

                case Step.Restocking:
                    Face(section.CustomerStandPoint.forward);
                    timer -= Time.deltaTime;
                    if (timer > 0f) return;
                    int placed = inventory.Restock(box.Product, box.Units);
                    box.TakeUnits(placed);
                    if (placed > 0) BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.ShelfStock, transform.position, 0.8f);
                    if (placed > 0) Say($"+{placed} {box.Product.DisplayName}");
                    if (box.Units <= 0)
                    {
                        Destroy(box.gameObject);
                        box = null;
                        step = Step.Idle;
                    }
                    else
                    {
                        step = Step.ReturningBox;
                        MoveTo(storage);
                        Status = "Taking the rest back to storage";
                    }
                    break;

                case Step.ReturningBox:
                    if (Arrived(0.4f))
                    {
                        Vector3 spot = storage.position + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.4f, 0.4f));
                        box.Detach(spot, storage.rotation);
                        Release();
                    }
                    break;
            }
        }

        /// <summary>Finds the emptiest product (below the refill threshold) that has a free box in storage.</summary>
        bool FindJob()
        {
            float bestFill = refillBelowFill;
            StockBox bestBox = null;
            foreach (var candidate in StockBox.All)
            {
                if (candidate.IsHeld || candidate.OnTruck || candidate.ReservedBy != null || candidate.Product == null || candidate.Units <= 0) continue;
                var p = candidate.Product;
                float fill = (float)inventory.GetShelfStock(p) / Mathf.Max(1, inventory.CapacityOf(p));
                if (fill < bestFill) { bestFill = fill; bestBox = candidate; }
            }
            if (bestBox == null) return false;

            section = null;
            foreach (var s in ShelfSection.All) if (s.Category == bestBox.Product.Category) { section = s; break; }
            if (section == null) return false;

            box = bestBox;
            box.ReservedBy = this;
            return true;
        }

        void Release()
        {
            if (box != null) box.ReservedBy = null;
            box = null;
            section = null;
            step = Step.Idle;
            timer = 1f;
        }

        void OnDestroy()
        {
            if (box == null) return;
            if (box.IsHeld) box.Detach(transform.position, transform.rotation);
            box.ReservedBy = null;
        }
    }
}

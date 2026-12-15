using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Runs the store from the office: regularly checks stock and orders a case of anything
    /// down to less than half a shelf (keeping a cash reserve), and notes it in the staff log.
    /// Higher efficiency = checks more often.
    /// </summary>
    public class StoreManagerWorker : EmployeeWorker
    {
        [SerializeField] long cashReserveCents = 30000;   // never spend below $300
        [SerializeField] int maxOrdersPerCheck = 4;

        StoreInventory inventory;
        SupplierOrderService supplier;
        BusinessAccount account;
        Transform office;
        bool atOffice;
        bool heading;
        float checkTimer = 5f;

        protected override void OnHired()
        {
            inventory = Store != null ? Store.GetComponent<StoreInventory>() : null;
            supplier = Store != null ? Store.GetComponent<SupplierOrderService>() : null;
            account = Store != null ? Store.GetComponent<BusinessAccount>() : null;
            office = StorePoint.Find(StorePointType.OfficeDesk)?.transform;
            Status = "Walking to the office";
        }

        protected override void Work()
        {
            if (!atOffice)
            {
                if (!heading) { MoveTo(office); heading = true; }
                if (Arrived()) { atOffice = true; heading = false; Status = "Managing the store"; }
                return;
            }

            if (office != null) Face(office.forward);
            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 15f / Record.SpeedFactor;
            CheckStock();
        }

        void CheckStock()
        {
            if (inventory == null || supplier == null || account == null) return;
            int orders = 0;
            foreach (var p in inventory.Catalog.Products)
            {
                if (p == null || orders >= maxOrdersPerCheck) continue;
                int onTheWay = 0;
                foreach (var d in supplier.Pending) if (d.Product == p) onTheWay += d.Cases * p.UnitsPerCase;
                int total = inventory.GetShelfStock(p) + inventory.GetBackroomStock(p) + onTheWay;
                // Reorder point (balanced v0.3 for busier days): less than one full shelf left in the whole store
                if (total >= inventory.CapacityOf(p)) continue;
                if (account.BalanceCents - p.CaseCostCents < cashReserveCents)
                {
                    Roster.AddNote($"Manager {Record.Name}: low on {p.DisplayName} but keeping the cash reserve.");
                    continue;
                }
                if (supplier.TryOrder(p))
                {
                    orders++;
                    Roster.AddNote($"Manager {Record.Name} ordered 1 case of {p.DisplayName} ({Money.Format(p.CaseCostCents)}).");
                    Say($"Ordered more {p.DisplayName}");
                }
            }
            Status = orders > 0 ? $"Ordered {orders} case(s)" : "Managing the store";
        }

        protected override void OnBreakStarted()
        {
            atOffice = false;
            heading = false;
        }
    }
}

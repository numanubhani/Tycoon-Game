using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using UnityEngine;

namespace BusinessEmpire.Alerts
{
    /// <summary>
    /// Watches the store every couple of seconds and raises alerts:
    /// sold out / empty shelves, long queue, nobody at the till, new spills,
    /// the delivery truck arriving and staff going on a break.
    /// (Shoplifting alerts come from the customers themselves.)
    /// </summary>
    public class StoreAlertMonitor : MonoBehaviour
    {
        [SerializeField] float checkSeconds = 2f;
        [SerializeField] int longQueue = 4;

        AlertCenter center;
        GameClock clock;
        StoreInventory inventory;
        SupplierOrderService supplier;
        CheckoutCounter counter;
        CleanlinessManager cleanliness;
        StaffRoster roster;
        float timer;
        int lastSpills;
        bool truckWasParked;
        readonly HashSet<EmployeeWorker> onBreak = new HashSet<EmployeeWorker>();
        readonly HashSet<ProductDefinition> pendingProducts = new HashSet<ProductDefinition>();

        void Start()
        {
            center = FindAnyObjectByType<AlertCenter>();
            clock = FindAnyObjectByType<GameClock>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            counter = FindAnyObjectByType<CheckoutCounter>();
            cleanliness = FindAnyObjectByType<CleanlinessManager>();
            roster = FindAnyObjectByType<StaffRoster>();
            if (clock != null) clock.StoreOpened += OnStoreOpened;
        }

        void OnDestroy()
        {
            if (clock != null) clock.StoreOpened -= OnStoreOpened;
        }

        void OnStoreOpened()
        {
            if (center == null || roster == null) return;
            int staff = roster.Staff.Count;
            center.Post(AlertKind.Info, staff > 0 ? $"Store is open - {staff} staff on duty." : "Store is open - you are running it alone today.");
        }

        void Update()
        {
            if (center == null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = checkSeconds;

            CheckTruck();
            bool trading = clock == null || (clock.HasOpenedToday && !clock.IsDayOver);
            if (!trading) { lastSpills = cleanliness != null ? cleanliness.Spots.Count : 0; return; }
            CheckStock();
            CheckTill();
            CheckSpills();
            CheckBreaks();
        }

        void CheckTruck()
        {
            if (supplier == null) return;
            bool parked = supplier.ActiveTruck != null && supplier.ActiveTruck.IsParked && DeliveryTruck.BoxesOnBoard() > 0;
            if (parked && !truckWasParked)
            {
                bool loader = roster != null && roster.CountOf(EmployeeRole.Loader) > 0;
                center.Post(AlertKind.TruckArrived, $"Delivery truck arrived with {DeliveryTruck.BoxesOnBoard()} cases" +
                    (loader ? " - your loader is unloading it." : " - unload it into the storage room."));
            }
            truckWasParked = parked;
        }

        void CheckStock()
        {
            if (inventory == null || inventory.Catalog == null) return;
            pendingProducts.Clear();
            if (supplier != null) foreach (var p in supplier.Pending) if (p.Product != null) pendingProducts.Add(p.Product);

            foreach (var p in inventory.Catalog.Products)
            {
                if (p == null || inventory.GetShelfStock(p) > 0) continue;
                if (inventory.GetBackroomStock(p) > 0)
                    center.Post(AlertKind.ShelfEmpty, $"{p.DisplayName} shelf is empty - restock it from the storage room.", "empty:" + p.ProductId, 240f);
                else if (!pendingProducts.Contains(p))
                    center.Post(AlertKind.SoldOut, $"{p.DisplayName} is sold out - order more on Store Manager > Orders.", "soldout:" + p.ProductId, 600f);
            }
        }

        void CheckTill()
        {
            if (counter == null) return;
            int waiting = counter.WaitingCount;
            if (waiting >= longQueue)
                center.Post(AlertKind.LongQueue, $"Long queue at the till: {waiting} customers waiting.", "queue", 90f);
            else if (waiting > 0 && !counter.IsCashierPresent)
                center.Post(AlertKind.NobodyAtTill, "Customers are waiting at the till - nobody is at the register.", "nobodyAtTill", 60f);
        }

        void CheckSpills()
        {
            if (cleanliness == null) return;
            int spills = cleanliness.Spots.Count;
            if (spills > lastSpills)
            {
                bool cleaner = roster != null && roster.CountOf(EmployeeRole.Cleaner) > 0;
                center.Post(AlertKind.Spill, $"New spill on the shop floor ({spills} to clean)" + (cleaner ? "." : " - customers dislike a dirty store."), "spill", 45f);
            }
            lastSpills = spills;
        }

        void CheckBreaks()
        {
            foreach (var w in FindObjectsByType<EmployeeWorker>())
            {
                if (w.Record == null) continue;
                if (w.OnBreak && onBreak.Add(w))
                    center.Post(AlertKind.StaffBreak, $"{w.Record.Name} ({w.RoleDefinition.DisplayName}) is taking a short break.", "break:" + w.Record.Id, 120f);
                else if (!w.OnBreak) onBreak.Remove(w);
            }
        }
    }
}

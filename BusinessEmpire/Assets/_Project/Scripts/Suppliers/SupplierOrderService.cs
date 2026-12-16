using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Suppliers
{
    /// <summary>
    /// Orders stock from the supplier: the case cost is paid straight away from the
    /// store account, and after a delivery delay the cases appear as stock boxes in
    /// the storage room (near the storage drop-off point).
    /// </summary>
    public class SupplierOrderService : MonoBehaviour
    {
        [SerializeField] StockBox stockBoxPrefab;
        [SerializeField] DeliveryTruck truckPrefab;
        [Tooltip("Where the truck parks (behind the store) and where it comes from / leaves to.")]
        [SerializeField] Vector3 truckParkPosition = new Vector3(6.4f, 0f, 21.6f);
        [SerializeField] Vector3 truckEntryPosition = new Vector3(18f, 0f, 21.6f);
        [Tooltip("Delivery time in seconds (= in-game minutes at normal clock speed).")]
        [SerializeField] float deliverySeconds = 30f;
        [Tooltip("Boxes per row when unloading at the drop-off point.")]
        [SerializeField] int boxesPerRow = 4;
        [SerializeField] float boxSpacing = 0.55f;
        [SerializeField] int maxStackHeight = 3;

        readonly List<PendingDelivery> pending = new List<PendingDelivery>();
        BusinessAccount account;
        Transform dropOff;
        DeliveryTruck truck;
        int unloadIndex;
        StorageRacks racks;

        public IReadOnlyList<PendingDelivery> Pending => pending;
        public float DeliverySeconds => deliverySeconds;

        public event Action Changed;
        public event Action<PendingDelivery> Delivered;

        /// <summary>Raised when an order is paid (true = the starter order of one case of everything).</summary>
        public event Action<bool> Ordered;

        public DeliveryTruck ActiveTruck => truck;

        void Start()
        {
            account = GetComponentInParent<BusinessAccount>();
            dropOff = StorePoint.Find(StorePointType.StorageDropOff)?.transform;
        }

        void Update()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                pending[i].SecondsLeft -= Time.deltaTime;
                if (pending[i].SecondsLeft > 0f) continue;
                var delivery = pending[i];
                pending.RemoveAt(i);
                Unload(delivery);
                Delivered?.Invoke(delivery);
                Changed?.Invoke();
            }
        }

        /// <summary>Pays for and orders `cases` cases. Returns false if the store can't afford it.</summary>
        public bool TryOrder(ProductDefinition product, int cases = 1)
        {
            if (product == null || cases <= 0 || account == null) return false;
            long cost = product.CaseCostCents * cases;
            if (!account.TryPay(cost, ExpenseCategory.StockPurchase, $"Order {cases} x {product.DisplayName} (case of {product.UnitsPerCase})"))
                return false;

            pending.Add(new PendingDelivery { Product = product, Cases = cases, SecondsLeft = deliverySeconds });
            Ordered?.Invoke(false);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Cost of one case of every product in the catalog.</summary>
        public long OneOfEverythingCostCents(ProductCatalog catalog)
        {
            long sum = 0;
            foreach (var p in catalog.Products) if (p != null) sum += p.CaseCostCents;
            return sum;
        }

        /// <summary>Orders one case of every product as a single payment (the starter stock).</summary>
        public bool TryOrderOneOfEverything(ProductCatalog catalog)
        {
            if (catalog == null || account == null) return false;
            long cost = OneOfEverythingCostCents(catalog);
            if (!account.TryPay(cost, ExpenseCategory.StockPurchase, $"Stock order: 1 case of every product ({catalog.Products.Count} cases)"))
                return false;
            foreach (var p in catalog.Products)
                if (p != null) pending.Add(new PendingDelivery { Product = p, Cases = 1, SecondsLeft = deliverySeconds });
            Ordered?.Invoke(true);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Restores deliveries on the way (from a save).</summary>
        public void RestorePending(PendingDelivery delivery)
        {
            pending.Add(delivery);
            Changed?.Invoke();
        }

        /// <summary>Creates a stock box (deliveries and loading saves).</summary>
        public StockBox SpawnBox(ProductDefinition product, int units, Vector3 position, Quaternion rotation, bool onTruck)
        {
            var box = Instantiate(stockBoxPrefab, position, rotation, transform);
            box.name = $"StockBox_{product.ProductId}";
            box.Setup(product, units);
            box.OnTruck = onTruck;
            return box;
        }

        /// <summary>Makes sure a truck is parked (for boxes loaded from a save that were still on it).</summary>
        public void EnsureParkedTruck()
        {
            if (truckPrefab == null || truck != null) return;
            truck = Instantiate(truckPrefab, truckParkPosition, Quaternion.identity);
            truck.ParkImmediately(this, truckParkPosition, truckEntryPosition);
        }

        void Unload(PendingDelivery delivery)
        {
            if (stockBoxPrefab == null) return;

            // With a truck: the cases arrive on the truck bed and must be carried in.
            if (truckPrefab != null)
            {
                if (truck == null || truck.IsLeaving)
                {
                    truck = Instantiate(truckPrefab, truckEntryPosition, Quaternion.identity);
                    truck.Arrive(this, truckEntryPosition, truckParkPosition);
                }
                for (int i = 0; i < delivery.Cases; i++) truck.Load(delivery.Product, delivery.Product.UnitsPerCase);
                return;
            }

            if (dropOff == null) return;
            for (int i = 0; i < delivery.Cases; i++)
                SpawnBox(delivery.Product, delivery.Product.UnitsPerCase, NextStoragePosition(), dropOff.rotation, onTruck: false);
        }

        /// <summary>Next free spot in the storage room: a free rack slot, else a small grid beside the drop-off point (stacking).</summary>
        public Vector3 NextStoragePosition()
        {
            // racks first (one case per slot), the floor only when they are full
            if (racks == null) racks = FindAnyObjectByType<StorageRacks>();
            if (racks != null && racks.TryTakeSlot(out Vector3 rackSlot)) return rackSlot;

            int floorSlots = boxesPerRow * 2;
            int slot = unloadIndex % floorSlots;
            int layer = (unloadIndex / floorSlots) % maxStackHeight;
            unloadIndex++;

            Vector3 right = dropOff.right, back = -dropOff.forward;
            Vector3 p = dropOff.position
                        + right * ((slot % boxesPerRow) - (boxesPerRow - 1) * 0.5f) * boxSpacing
                        + back * (slot / boxesPerRow) * boxSpacing;

            // Stack on top of whatever is already there
            int playerLayer = LayerMask.NameToLayer("Player");
            int mask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 4f, mask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            else
                p.y += layer * 0.32f;
            return p;
        }
    }
}

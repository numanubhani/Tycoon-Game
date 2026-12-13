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
        [SerializeField] float deliverySeconds = 30f;
        [Tooltip("Boxes per row when unloading at the drop-off point.")]
        [SerializeField] int boxesPerRow = 4;
        [SerializeField] float boxSpacing = 0.55f;
        [SerializeField] int maxStackHeight = 3;

        readonly List<PendingDelivery> pending = new List<PendingDelivery>();
        BusinessAccount account;
        Transform dropOff;
        int unloadIndex;

        public IReadOnlyList<PendingDelivery> Pending => pending;
        public float DeliverySeconds => deliverySeconds;

        public event Action Changed;
        public event Action<PendingDelivery> Delivered;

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
            Changed?.Invoke();
            return true;
        }

        void Unload(PendingDelivery delivery)
        {
            if (stockBoxPrefab == null || dropOff == null) return;
            for (int i = 0; i < delivery.Cases; i++)
            {
                var box = Instantiate(stockBoxPrefab, NextUnloadPosition(), dropOff.rotation, transform);
                box.name = $"StockBox_{delivery.Product.ProductId}";
                box.Setup(delivery.Product, delivery.Product.UnitsPerCase);
            }
        }

        /// <summary>Lays boxes out in a small grid beside the drop-off point, stacking when the floor spot is taken.</summary>
        Vector3 NextUnloadPosition()
        {
            int floorSlots = boxesPerRow * 2;
            int slot = unloadIndex % floorSlots;
            int layer = (unloadIndex / floorSlots) % maxStackHeight;
            unloadIndex++;

            Vector3 right = dropOff.right, back = -dropOff.forward;
            Vector3 p = dropOff.position
                        + right * ((slot % boxesPerRow) - (boxesPerRow - 1) * 0.5f) * boxSpacing
                        + back * (slot / boxesPerRow) * boxSpacing;

            // Stack on top of whatever is already there
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            else
                p.y += layer * 0.32f;
            return p;
        }
    }
}

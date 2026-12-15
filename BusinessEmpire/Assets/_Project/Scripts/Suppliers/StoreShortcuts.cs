using System.Collections.Generic;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Suppliers
{
    /// <summary>
    /// Quick actions for the start of the game (main-screen buttons):
    /// - Skip unloading: every case on the truck goes straight into the storage room.
    /// - Fast stock: every case in storage is put on its shelf (as far as the shelves have room).
    /// </summary>
    public static class StoreShortcuts
    {
        /// <summary>Returns how many cases were moved.</summary>
        public static int UnloadTruckToStorage(SupplierOrderService supplier)
        {
            if (supplier == null) return 0;
            int moved = 0;
            foreach (var box in new List<StockBox>(StockBox.All))
            {
                if (box == null || !box.OnTruck || box.IsHeld) continue;
                box.OnTruck = false;
                box.ReservedBy = null;
                box.transform.SetPositionAndRotation(supplier.NextStoragePosition(), Quaternion.identity);
                var rb = box.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                Physics.SyncTransforms(); // so the next case stacks on top of this one
                moved++;
            }
            return moved;
        }

        /// <summary>Returns how many units went onto the shelves.</summary>
        public static int StockAllShelves(StoreInventory inventory)
        {
            if (inventory == null) return 0;
            int placed = 0;
            foreach (var box in new List<StockBox>(StockBox.All))
            {
                if (box == null || box.OnTruck || box.IsHeld || box.Product == null) continue;
                int n = inventory.Restock(box.Product, box.Units);
                if (n <= 0) continue;
                box.TakeUnits(n);
                placed += n;
                if (box.Units <= 0) Object.Destroy(box.gameObject);
            }
            return placed;
        }

        public static bool AnyBoxOnTruck()
        {
            foreach (var b in StockBox.All) if (b != null && b.OnTruck && !b.IsHeld) return true;
            return false;
        }

        public static bool AnyBoxInStorageFor(StoreInventory inventory)
        {
            if (inventory == null) return false;
            foreach (var b in StockBox.All)
                if (b != null && !b.OnTruck && !b.IsHeld && b.Product != null && inventory.ShelfSpace(b.Product) > 0) return true;
            return false;
        }
    }
}

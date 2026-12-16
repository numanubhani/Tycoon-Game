using System.Collections.Generic;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Suppliers
{
    /// <summary>
    /// The storage-room racks: a list of box slots (one case each) on the rack shelves.
    /// New deliveries, the loader, "Skip unloading" and anything else that asks
    /// SupplierOrderService.NextStoragePosition() get the first free slot; only when every
    /// slot is full do boxes go on the floor by the drop-off point.
    /// Slots are written by the store graphics builder (Tools > Greybox > Store Graphics).
    /// </summary>
    public class StorageRacks : MonoBehaviour
    {
        [SerializeField] List<Vector3> slots = new List<Vector3>();   // world positions (bottom centre of a box)

        // a slot handed out is kept for a short while so two loaders don't pick the same one
        readonly Dictionary<int, float> reservedUntil = new Dictionary<int, float>();

        public int SlotCount => slots.Count;

        public void SetSlots(List<Vector3> positions) => slots = new List<Vector3>(positions);

        public int FreeSlots
        {
            get
            {
                int free = 0;
                for (int i = 0; i < slots.Count; i++) if (!Occupied(slots[i])) free++;
                return free;
            }
        }

        public bool TryTakeSlot(out Vector3 position)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (reservedUntil.TryGetValue(i, out float until) && Time.time < until) continue;
                if (Occupied(slots[i])) continue;
                reservedUntil[i] = Time.time + 20f;
                position = slots[i];
                return true;
            }
            position = default;
            return false;
        }

        static bool Occupied(Vector3 p)
        {
            foreach (var box in StockBox.All)
            {
                if (box == null || box.IsHeld || box.OnTruck) continue;
                Vector3 d = box.transform.position - p;
                if (Mathf.Abs(d.x) < 0.3f && Mathf.Abs(d.z) < 0.3f && Mathf.Abs(d.y) < 0.2f) return true;
            }
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            foreach (var s in slots) Gizmos.DrawWireCube(s + Vector3.up * 0.15f, new Vector3(0.45f, 0.3f, 0.35f));
        }
    }
}

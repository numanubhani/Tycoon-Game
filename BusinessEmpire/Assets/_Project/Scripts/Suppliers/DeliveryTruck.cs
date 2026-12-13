using System.Collections.Generic;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Suppliers
{
    /// <summary>
    /// Supplier truck: drives into the back alley, parks behind the store with the ordered
    /// cases on its bed, waits until everything has been carried in (by the player or a Loader),
    /// then drives away.
    /// </summary>
    public class DeliveryTruck : MonoBehaviour
    {
        enum State { Arriving, Parked, Leaving }

        [SerializeField] Transform bedOrigin;       // rear-left corner of the cargo bed, at bed height
        [SerializeField] int columns = 3;           // across the bed
        [SerializeField] int rows = 7;              // along the bed
        [SerializeField] int layers = 2;
        [SerializeField] Vector2 slotSpacing = new Vector2(0.55f, 0.6f);
        [SerializeField] float driveSpeed = 5f;
        [SerializeField] float leaveDelay = 3f;

        readonly List<(ProductDefinition product, int units)> waiting = new List<(ProductDefinition, int)>();
        State state;
        Vector3 parkPosition, exitPosition;
        SupplierOrderService service;
        float emptyTimer;
        int slotsUsed;

        public bool IsParked => state == State.Parked;
        public bool IsLeaving => state == State.Leaving;

        public void Arrive(SupplierOrderService owner, Vector3 from, Vector3 park)
        {
            service = owner;
            parkPosition = park;
            exitPosition = from;
            transform.position = from;
            state = State.Arriving;
        }

        /// <summary>Puts cases on the truck (now if parked, otherwise as soon as it parks).</summary>
        public void Load(ProductDefinition product, int units)
        {
            if (state == State.Parked) PlaceBox(product, units);
            else waiting.Add((product, units));
        }

        /// <summary>For loading a save: appears already parked.</summary>
        public void ParkImmediately(SupplierOrderService owner, Vector3 park, Vector3 exit)
        {
            service = owner;
            parkPosition = park;
            exitPosition = exit;
            transform.position = park;
            state = State.Parked;
        }

        void Update()
        {
            switch (state)
            {
                case State.Arriving:
                    transform.position = Vector3.MoveTowards(transform.position, parkPosition, driveSpeed * Time.deltaTime);
                    if ((transform.position - parkPosition).sqrMagnitude < 0.0001f)
                    {
                        state = State.Parked;
                        foreach (var w in waiting) PlaceBox(w.product, w.units);
                        waiting.Clear();
                    }
                    break;

                case State.Parked:
                    emptyTimer = BoxesOnBoard() > 0 ? 0f : emptyTimer + Time.deltaTime;
                    if (emptyTimer >= leaveDelay) state = State.Leaving;
                    break;

                case State.Leaving:
                    transform.position = Vector3.MoveTowards(transform.position, exitPosition, driveSpeed * Time.deltaTime);
                    if ((transform.position - exitPosition).sqrMagnitude < 0.0001f) Destroy(gameObject);
                    break;
            }
        }

        public static int BoxesOnBoard()
        {
            int n = 0;
            foreach (var b in StockBox.All) if (b.OnTruck) n++;
            return n;
        }

        void PlaceBox(ProductDefinition product, int units)
        {
            int perLayer = columns * rows;
            int slot = slotsUsed % (perLayer * layers);
            int layer = slot / perLayer, inLayer = slot % perLayer;
            slotsUsed++;

            Vector3 local = new Vector3((inLayer / columns) * slotSpacing.y + 0.3f, layer * 0.32f, (inLayer % columns) * slotSpacing.x + 0.3f);
            Vector3 world = bedOrigin.TransformPoint(local);
            var box = service.SpawnBox(product, units, world, transform.rotation, onTruck: true);
            box.name = $"TruckBox_{product.ProductId}";
        }
    }
}

using System.Collections.Generic;
using BusinessEmpire.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// A supplier case of one product (e.g. "Milk 1L x12"). Carry it to the matching
    /// shelf section and press Restock. Empty boxes disappear.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class StockBox : PickupItem
    {
        static readonly List<StockBox> all = new List<StockBox>();

        [SerializeField] ProductDefinition product;
        [SerializeField] int units;
        [SerializeField] TextMesh label;

        public static IReadOnlyList<StockBox> All => all;
        public ProductDefinition Product => product;
        public int Units => units;

        /// <summary>Still on the delivery truck (not yet carried into the store).</summary>
        public bool OnTruck { get; set; }

        public override string Prompt => product != null ? $"Pick up {product.DisplayName}" : "Pick up";

        public override void AttachTo(Transform holdPoint)
        {
            OnTruck = false; // once someone picks it up it has left the truck
            base.AttachTo(holdPoint);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public void Setup(ProductDefinition p, int unitCount)
        {
            product = p;
            units = unitCount;
            RefreshLabel();
        }

        /// <summary>Removes units from the box; destroys it when empty. Returns units removed.</summary>
        public int TakeUnits(int count)
        {
            int taken = Mathf.Clamp(count, 0, units);
            units -= taken;
            RefreshLabel();
            return taken;
        }

        void Start() => RefreshLabel();

        void RefreshLabel()
        {
            if (label != null) label.text = product != null ? $"{product.DisplayName}\nx{units}" : string.Empty;
        }
    }
}

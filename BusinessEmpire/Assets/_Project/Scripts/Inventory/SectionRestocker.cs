using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// Lets the player restock a shelf section from a carried stock box of a matching product.
    /// Sits on the ShelfSection object; the shelves' colliders are its children.
    /// </summary>
    [RequireComponent(typeof(ShelfSection))]
    public class SectionRestocker : Interactable
    {
        ShelfSection section;
        StoreInventory inventory;

        void Awake() => section = GetComponent<ShelfSection>();

        void Start() => inventory = GetComponentInParent<StoreInventory>();

        StockBox CarriedBox(PlayerInteractor who) =>
            who.Carry != null ? who.Carry.Carried as StockBox : null;

        public override bool CanInteract(PlayerInteractor who)
        {
            var box = CarriedBox(who);
            return base.CanInteract(who) && inventory != null && box != null && box.Product != null
                   && box.Product.Category == section.Category;
        }

        public override string Prompt => "Restock";

        /// <summary>Button text shown while carrying a box, e.g. "Restock Milk 1L (+8)" or "Shelf full".</summary>
        public override string PromptFor(PlayerInteractor who)
        {
            var box = CarriedBox(who);
            if (box == null || inventory == null) return Prompt;
            int space = inventory.ShelfSpace(box.Product);
            return space <= 0 ? $"{box.Product.DisplayName}: shelf full" : $"Restock {box.Product.DisplayName} (+{Mathf.Min(space, box.Units)})";
        }

        public override void Interact(PlayerInteractor who)
        {
            var box = CarriedBox(who);
            if (box == null || inventory == null) return;

            int placed = inventory.Restock(box.Product, box.Units);
            box.TakeUnits(placed);
            if (placed > 0) BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.ShelfStock, transform.position);
            if (box.Units <= 0) who.Carry.ConsumeCarried();
        }
    }
}

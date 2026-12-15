using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// Stock on the shop floor and the store's own sell prices.
    /// Back-room stock is physical: the StockBox objects in the storage room.
    /// </summary>
    public class StoreInventory : MonoBehaviour
    {
        [SerializeField] ProductCatalog catalog;
        [Tooltip("Fill shelves to this fraction of capacity when the game starts.")]
        [Range(0f, 1f)] [SerializeField] float startShelfFill = 0f; // a new store starts empty

        readonly Dictionary<ProductDefinition, int> shelfStock = new Dictionary<ProductDefinition, int>();
        readonly Dictionary<ProductDefinition, long> sellPrices = new Dictionary<ProductDefinition, long>();
        readonly Dictionary<ProductCategory, int> takenTodayByCategory = new Dictionary<ProductCategory, int>();

        /// <summary>Units customers took off the shelves today (for missions and the first-day guide).</summary>
        public int UnitsTakenToday { get; private set; }

        public ProductCatalog Catalog => catalog;

        /// <summary>Raised when shelf stock or a price changes.</summary>
        public event Action Changed;

        void Awake()
        {
            if (catalog == null) return;
            foreach (var p in catalog.Products)
            {
                if (p == null) continue;
                shelfStock[p] = Mathf.RoundToInt(CapacityOf(p) * startShelfFill);
                sellPrices[p] = p.PriceCents;
            }
        }

        // ---------------- shelf stock ----------------

        public int GetShelfStock(ProductDefinition product) =>
            product != null && shelfStock.TryGetValue(product, out int n) ? n : 0;

        /// <summary>A customer takes one unit. Returns false if it is sold out.</summary>
        public bool TryTakeFromShelf(ProductDefinition product)
        {
            int n = GetShelfStock(product);
            if (n <= 0) return false;
            shelfStock[product] = n - 1;
            UnitsTakenToday++;
            takenTodayByCategory.TryGetValue(product.Category, out int c);
            takenTodayByCategory[product.Category] = c + 1;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Space left on the shelf for this product.</summary>
        public int ShelfSpace(ProductDefinition product) => CapacityOf(product) - GetShelfStock(product);

        BusinessEmpire.Upgrades.UpgradeManager upgrades;
        bool upgradesLooked;

        /// <summary>Shelf capacity of a product, including the "Bigger shelves" upgrade.</summary>
        public int CapacityOf(ProductDefinition product)
        {
            if (!upgradesLooked) { upgrades = BusinessEmpire.Upgrades.UpgradeManager.Find(); upgradesLooked = true; }
            float mult = upgrades != null ? upgrades.ShelfMultiplier : 1f;
            return Mathf.RoundToInt(product.ShelfCapacity * mult);
        }

        /// <summary>Puts up to `units` on the shelf. Returns how many were actually placed.</summary>
        public int Restock(ProductDefinition product, int units)
        {
            int placed = Mathf.Clamp(units, 0, ShelfSpace(product));
            if (placed <= 0) return 0;
            shelfStock[product] = GetShelfStock(product) + placed;
            Changed?.Invoke();
            return placed;
        }

        /// <summary>Shelf fill (0..1) of a whole category, for shelf visuals.</summary>
        public float CategoryFill(ProductCategory category)
        {
            int stock = 0, capacity = 0;
            if (catalog == null) return 0f;
            foreach (var p in catalog.Products)
            {
                if (p == null || p.Category != category) continue;
                stock += GetShelfStock(p);
                capacity += CapacityOf(p);
            }
            return capacity > 0 ? (float)stock / capacity : 0f;
        }

        /// <summary>Units of this product in stock boxes in the storage room (incl. carried boxes).</summary>
        public int GetBackroomStock(ProductDefinition product)
        {
            int units = 0;
            foreach (var box in StockBox.All)
                if (box.Product == product) units += box.Units;
            return units;
        }

        public int TakenToday(ProductCategory category) => takenTodayByCategory.TryGetValue(category, out int n) ? n : 0;

        public void ResetDailyCounters()
        {
            UnitsTakenToday = 0;
            takenTodayByCategory.Clear();
        }

        /// <summary>Shelf fill of the whole store, 0..1.</summary>
        public float TotalShelfFill
        {
            get
            {
                int stock = 0, capacity = 0;
                if (catalog == null) return 0f;
                foreach (var p in catalog.Products)
                {
                    if (p == null) continue;
                    stock += GetShelfStock(p);
                    capacity += CapacityOf(p);
                }
                return capacity > 0 ? (float)stock / capacity : 0f;
            }
        }

        /// <summary>Sets shelf stock directly (new game / loading a save).</summary>
        public void SetShelfStock(ProductDefinition product, int units)
        {
            if (product == null) return;
            shelfStock[product] = Mathf.Clamp(units, 0, CapacityOf(product));
            Changed?.Invoke();
        }

        public ProductDefinition FindProduct(string productId)
        {
            if (catalog == null) return null;
            foreach (var p in catalog.Products) if (p != null && p.ProductId == productId) return p;
            return null;
        }

        // ---------------- prices ----------------

        public long GetSellPrice(ProductDefinition product) =>
            product != null && sellPrices.TryGetValue(product, out long c) ? c : product != null ? product.PriceCents : 0;

        public void SetSellPrice(ProductDefinition product, long cents)
        {
            sellPrices[product] = Math.Max(1, cents);
            Changed?.Invoke();
        }

        /// <summary>
        /// Chance (0..1) that a customer still buys at the store's price.
        /// At or below the recommended price: always. 20% over: ~70%. 50% over: ~25%.
        /// </summary>
        public float BuyChance(ProductDefinition product)
        {
            float ratio = (float)GetSellPrice(product) / Mathf.Max(1, product.PriceCents);
            return Mathf.Clamp(1f - (ratio - 1f) * 1.5f, 0.05f, 1f);
        }
    }
}

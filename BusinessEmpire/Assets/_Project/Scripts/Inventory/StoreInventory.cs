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
        [Range(0f, 1f)] [SerializeField] float startShelfFill = 1f;

        readonly Dictionary<ProductDefinition, int> shelfStock = new Dictionary<ProductDefinition, int>();
        readonly Dictionary<ProductDefinition, long> sellPrices = new Dictionary<ProductDefinition, long>();

        public ProductCatalog Catalog => catalog;

        /// <summary>Raised when shelf stock or a price changes.</summary>
        public event Action Changed;

        void Awake()
        {
            if (catalog == null) return;
            foreach (var p in catalog.Products)
            {
                if (p == null) continue;
                shelfStock[p] = Mathf.RoundToInt(p.ShelfCapacity * startShelfFill);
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
            Changed?.Invoke();
            return true;
        }

        /// <summary>Space left on the shelf for this product.</summary>
        public int ShelfSpace(ProductDefinition product) => product.ShelfCapacity - GetShelfStock(product);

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
                capacity += p.ShelfCapacity;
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

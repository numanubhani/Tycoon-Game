using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// One product the store can sell (e.g. "Milk 1L"). One asset file per product
    /// in Assets/_Project/Data/Products.
    /// </summary>
    [CreateAssetMenu(menuName = "Business Empire/Product", fileName = "Product_New")]
    public class ProductDefinition : ScriptableObject
    {
        [SerializeField] string productId = "new_product";
        [SerializeField] string displayName = "New Product";
        [SerializeField] ProductCategory category;

        [Header("Money (cents: 199 = $1.99)")]
        [Tooltip("Recommended shelf price. The store can set its own price; customers compare against this.")]
        [SerializeField] long priceCents = 100;
        [Tooltip("What the store pays the supplier per unit.")]
        [SerializeField] long costCents = 60;

        [Header("Stock")]
        [Tooltip("Units in one supplier case / stock box.")]
        [SerializeField] int unitsPerCase = 12;
        [Tooltip("How many units fit on the shelf for this product.")]
        [SerializeField] int shelfCapacity = 12;

        public string ProductId => productId;
        public string DisplayName => displayName;
        public ProductCategory Category => category;
        public long PriceCents => priceCents;
        public long CostCents => costCents;
        public int UnitsPerCase => unitsPerCase;
        public int ShelfCapacity => shelfCapacity;
        public long CaseCostCents => costCents * unitsPerCase;
    }
}

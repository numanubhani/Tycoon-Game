using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// One product the store can sell (e.g. "Milk 1L"). One asset file per product
    /// in Assets/_Project/Data/Products. Cost price and stock arrive in M4.
    /// </summary>
    [CreateAssetMenu(menuName = "Business Empire/Product", fileName = "Product_New")]
    public class ProductDefinition : ScriptableObject
    {
        [SerializeField] string productId = "new_product";
        [SerializeField] string displayName = "New Product";
        [SerializeField] ProductCategory category;
        [Tooltip("Shelf price in cents (199 = $1.99).")]
        [SerializeField] long priceCents = 100;

        public string ProductId => productId;
        public string DisplayName => displayName;
        public ProductCategory Category => category;
        public long PriceCents => priceCents;
    }
}

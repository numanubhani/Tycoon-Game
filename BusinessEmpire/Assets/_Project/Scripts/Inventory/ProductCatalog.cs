using System.Collections.Generic;
using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>The list of products a store sells. Customers pick from it.</summary>
    [CreateAssetMenu(menuName = "Business Empire/Product Catalog", fileName = "Catalog_New")]
    public class ProductCatalog : ScriptableObject
    {
        [SerializeField] List<ProductDefinition> products = new List<ProductDefinition>();

        public IReadOnlyList<ProductDefinition> Products => products;

        public List<ProductDefinition> InCategory(ProductCategory category)
        {
            var result = new List<ProductDefinition>();
            foreach (var p in products)
                if (p != null && p.Category == category) result.Add(p);
            return result;
        }
    }
}

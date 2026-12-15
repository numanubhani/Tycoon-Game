using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>A kitchen ingredient. The restaurant orders it in packs from your grocery store.</summary>
    [CreateAssetMenu(menuName = "Business Empire/Ingredient", fileName = "Ingredient_New")]
    public class IngredientDefinition : ScriptableObject
    {
        [SerializeField] string ingredientId = "ingredient";
        [SerializeField] string displayName = "Ingredient";
        [Tooltip("Wholesale cost of one unit (one portion), in cents.")]
        [SerializeField] long costPerUnitCents = 20;
        [SerializeField] int packUnits = 20;
        [Tooltip("Most units the kitchen can store.")]
        [SerializeField] int capacity = 60;

        public string IngredientId => ingredientId;
        public string DisplayName => displayName;
        public long CostPerUnitCents => costPerUnitCents;
        public int PackUnits => packUnits;
        public int Capacity => capacity;
        public long PackCostCents => costPerUnitCents * packUnits;
    }
}

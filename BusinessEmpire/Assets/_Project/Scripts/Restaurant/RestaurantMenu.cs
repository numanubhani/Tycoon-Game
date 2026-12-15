using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>All dishes and ingredients of one restaurant (one asset).</summary>
    [CreateAssetMenu(menuName = "Business Empire/Restaurant Menu", fileName = "Menu_Restaurant")]
    public class RestaurantMenu : ScriptableObject
    {
        [SerializeField] MenuItemDefinition[] items = new MenuItemDefinition[0];
        [SerializeField] IngredientDefinition[] ingredients = new IngredientDefinition[0];

        public MenuItemDefinition[] Items => items;
        public IngredientDefinition[] Ingredients => ingredients;
    }
}

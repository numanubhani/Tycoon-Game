using System;
using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    [Serializable]
    public struct IngredientAmount
    {
        public IngredientDefinition Ingredient;
        public int Units;
    }

    /// <summary>A dish or drink on the menu: price, recipe and cooking time.</summary>
    [CreateAssetMenu(menuName = "Business Empire/Menu Item", fileName = "Menu_New")]
    public class MenuItemDefinition : ScriptableObject
    {
        public enum Course { Main, Side, Drink }

        [SerializeField] string itemId = "item";
        [SerializeField] string displayName = "Dish";
        [SerializeField] Course course = Course.Main;
        [SerializeField] long priceCents = 500;
        [SerializeField] float cookSeconds = 10f;
        [SerializeField] IngredientAmount[] recipe = new IngredientAmount[0];

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public Course Kind => course;
        public long PriceCents => priceCents;
        public float CookSeconds => cookSeconds;
        public IngredientAmount[] Recipe => recipe;
    }
}

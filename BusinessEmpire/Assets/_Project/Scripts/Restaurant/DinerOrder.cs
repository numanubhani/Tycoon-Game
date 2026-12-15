using System.Collections.Generic;

namespace BusinessEmpire.Restaurants
{
    public enum OrderState { Waiting, Cooking, Ready, Served, Cancelled }

    /// <summary>One table's order: what they want, its price and the ingredient cost.</summary>
    public class DinerOrder
    {
        public Diner Guest;
        public RestaurantTable Table;
        public readonly List<MenuItemDefinition> Items = new List<MenuItemDefinition>();
        public OrderState State = OrderState.Waiting;
        public long TotalCents;
        public long FoodCostCents;
        public object Cook;      // chef cooking it
        public object Runner;    // waiter bringing it

        public string Summary
        {
            get
            {
                var names = new List<string>();
                foreach (var i in Items) names.Add(i.DisplayName);
                return string.Join(", ", names);
            }
        }
    }
}

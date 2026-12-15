using BusinessEmpire.Economy;
using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Restaurant manager: sits in the office and re-orders ingredients from your grocery store.</summary>
    public class RestaurantManagerWorker : RestaurantWorker
    {
        [SerializeField] long cashReserveCents = 20000; // keeps $200 in the wallet

        float timer = 5f;
        BusinessAccount wallet;

        protected override void OnHired()
        {
            wallet = FindAnyObjectByType<BusinessAccount>();
            Status = "Walking to the office";
            MoveTo(Business.Point(RestaurantPointType.ManagerDesk));
        }

        protected override void Work()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 15f / Record.SpeedFactor;
            if (wallet == null || wallet.BalanceCents - Business.RestockCostCents(0.4f) < cashReserveCents)
            {
                Status = "Watching the budget";
                return;
            }
            int placed = Business.OrderRestock(0.4f);
            Status = placed > 0 ? $"Ordered {placed} ingredient(s) from the grocery store" : "Kitchen is stocked";
            if (placed > 0) Say("Ordered more ingredients", 1.5f);
        }
    }
}

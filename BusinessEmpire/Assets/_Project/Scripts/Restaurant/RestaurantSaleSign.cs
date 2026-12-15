using BusinessEmpire.Alerts;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Player;

namespace BusinessEmpire.Restaurants
{
    /// <summary>"FOR SALE" board at the restaurant door: walk up and buy it.</summary>
    public class RestaurantSaleSign : Interactable
    {
        RestaurantBusiness business;

        void Awake() => business = GetComponentInParent<RestaurantBusiness>();

        public override string Prompt => business != null ? $"Buy restaurant ({Money.Format(business.PurchasePriceCents)})" : "Buy";

        public override bool CanInteract(PlayerInteractor who) => base.CanInteract(who) && business != null && !business.Owned;

        public override void Interact(PlayerInteractor who)
        {
            if (business == null) return;
            if (!business.Buy(out string message))
            {
                var alerts = FindAnyObjectByType<AlertCenter>();
                if (alerts != null) alerts.Post(AlertKind.Info, message);
            }
        }
    }
}

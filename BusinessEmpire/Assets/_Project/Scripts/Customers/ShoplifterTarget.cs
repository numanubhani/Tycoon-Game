using BusinessEmpire.Core;
using BusinessEmpire.Player;

namespace BusinessEmpire.Customers
{
    /// <summary>Lets the player stop a shoplifter: walk up to them and press "Stop thief!".</summary>
    public class ShoplifterTarget : Interactable
    {
        CustomerController customer;

        void Awake() => customer = GetComponent<CustomerController>();

        public override string Prompt => "Stop thief!";

        public override bool CanInteract(PlayerInteractor who) => base.CanInteract(who) && customer != null && customer.IsStealing;

        public override void Interact(PlayerInteractor who)
        {
            if (customer != null) customer.Catch("You");
        }
    }
}

using BusinessEmpire.Inventory;

namespace BusinessEmpire.Suppliers
{
    /// <summary>An order that has been paid for and is on its way.</summary>
    public class PendingDelivery
    {
        public ProductDefinition Product;
        public int Cases;
        public float SecondsLeft;
    }
}

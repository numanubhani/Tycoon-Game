using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>What the checkout needs to know about a customer (implemented by the customer AI).</summary>
    public interface ICheckoutCustomer
    {
        string CustomerName { get; }
        Transform Transform { get; }
        IReadOnlyList<ProductDefinition> Basket { get; }
        PaymentMethod PaymentMethod { get; }

        /// <summary>Called by the counter when the customer has paid and may leave.</summary>
        void OnCheckoutComplete();
    }
}

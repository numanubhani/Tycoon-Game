namespace BusinessEmpire.Economy
{
    /// <summary>Kinds of money going out of a business account.</summary>
    public enum ExpenseCategory
    {
        Rent,
        Electricity,
        Salaries,
        Maintenance,
        Marketing,
        /// <summary>One-time fee paid when hiring someone.</summary>
        HiringFees,
        /// <summary>Buying stock. Not a cost until the goods are sold (then it is cost of goods).</summary>
        StockPurchase,
        OtherBusiness,   // paid for another business you own (e.g. the restaurant)
        Property         // buying a business / building
    }
}

namespace BusinessEmpire.Missions
{
    /// <summary>Steps of the guided first day, in order.</summary>
    public enum GuideStep
    {
        OrderStarterStock,
        WaitForTruck,
        UnloadTruck,
        StockShelves,
        OpenStore,
        SellHalf,
        Reorder,
        HireCashier,
        HireAssistant,
        HireLoader,
        Done
    }
}

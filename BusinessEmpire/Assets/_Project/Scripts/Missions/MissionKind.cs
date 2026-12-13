namespace BusinessEmpire.Missions
{
    public enum MissionKind
    {
        ServeCustomers,   // number of sales today
        EarnRevenue,      // sales revenue today (cents)
        SellCategory,     // units of one category taken today
        KeepClean,        // cleanliness % at closing (checked at close)
        FewMissedSales    // missed sales at closing must stay at or below the target (checked at close)
    }
}

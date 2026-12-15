namespace BusinessEmpire.UI
{
    /// <summary>What the phone shows: the home screen or one of its apps.</summary>
    public enum PhoneScreen
    {
        Home,
        StoreManager,   // Report / Stock & Prices / Orders / Staff (tabs = PhoneApp)
        Missions,
        Map,
        Settings,
        Alerts,         // notifications (M8)
        CCTV,           // security camera feeds (M8)
        Restaurant,     // Tycoon Burger: overview, menu, kitchen, staff (M9)
        Empire          // all businesses together (M9)
    }
}

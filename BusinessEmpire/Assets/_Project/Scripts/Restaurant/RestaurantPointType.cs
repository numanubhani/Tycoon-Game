namespace BusinessEmpire.Restaurants
{
    public enum RestaurantPointType
    {
        DinerSpawn,     // on the sidewalk: guests arrive and leave here
        Entrance,       // just inside the front door
        WaitingSpot,    // where guests wait for a free table
        Pass,           // dining side of the kitchen window (waiters pick up food)
        Stove,          // where chefs cook
        KitchenPass,    // kitchen side of the window (chefs put food down)
        ManagerDesk,
        StaffDoor,      // back door: staff arrive here
        WaiterPost,     // where idle waiters stand
        BillingCustomer,// guests pay here (the queue forms behind it)
        BillingCashier  // behind the billing counter
    }
}

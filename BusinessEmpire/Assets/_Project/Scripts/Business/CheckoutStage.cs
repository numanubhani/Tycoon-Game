namespace BusinessEmpire.Business
{
    /// <summary>Where a checkout transaction is.</summary>
    public enum CheckoutStage
    {
        Scanning,        // cashier scans items one by one
        AwaitingPayment, // all scanned; customer offers cash / card / phone
        Processing,      // card or NFC terminal is working
        Complete
    }
}

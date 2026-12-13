namespace BusinessEmpire.Customers
{
    /// <summary>Steps of a grocery customer's visit.</summary>
    public enum CustomerState
    {
        WalkingIn,
        GettingBasket,
        AskingForHelp,
        WaitingForAnswer,
        WalkingToSection,
        Browsing,
        JoiningQueue,
        Queuing,
        AtTill,
        Leaving,
        Exiting
    }
}

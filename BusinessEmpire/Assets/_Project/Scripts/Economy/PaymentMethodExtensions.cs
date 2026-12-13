namespace BusinessEmpire.Economy
{
    public static class PaymentMethodExtensions
    {
        /// <summary>Player-facing name of a payment method.</summary>
        public static string DisplayName(this PaymentMethod method) => method switch
        {
            PaymentMethod.Cash      => "Cash",
            PaymentMethod.Card      => "Card",
            PaymentMethod.MobileNfc => "Mobile (NFC)",
            _                       => method.ToString()
        };
    }
}

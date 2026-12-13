using System.Globalization;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// All money in the game is stored as whole cents (long) so totals never drift
    /// the way floating-point numbers do. Use Format() to show it to the player.
    /// </summary>
    public static class Money
    {
        public const string Symbol = "$";

        public static string Format(long cents)
        {
            bool negative = cents < 0;
            if (negative) cents = -cents;
            string text = Symbol + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("00");
            return negative ? "-" + text : text;
        }

        public static long FromDollars(int dollars, int cents = 0) => dollars * 100L + cents;
    }
}

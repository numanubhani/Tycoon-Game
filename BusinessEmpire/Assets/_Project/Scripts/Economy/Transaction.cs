using System;

namespace BusinessEmpire.Economy
{
    /// <summary>One money movement in a business account (a sale for now; expenses in M4).</summary>
    [Serializable]
    public struct Transaction
    {
        public long AmountCents;
        public PaymentMethod Method;
        public string Description;
        public float GameTime;

        public Transaction(long amountCents, PaymentMethod method, string description, float gameTime)
        {
            AmountCents = amountCents;
            Method = method;
            Description = description;
            GameTime = gameTime;
        }
    }
}

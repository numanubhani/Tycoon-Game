using System;

namespace BusinessEmpire.Economy
{
    public enum TransactionKind { Sale, Expense, OtherIncome }

    /// <summary>One money movement in a business account.</summary>
    [Serializable]
    public struct Transaction
    {
        public TransactionKind Kind;
        public long AmountCents;      // always positive; Kind says the direction
        public long CostOfGoodsCents; // sales only: what the sold items cost us
        public PaymentMethod Method;  // sales only
        public ExpenseCategory Expense; // expenses only
        public string Description;
        public int Day;
        public float GameTime;

        public static Transaction Sale(long revenue, long cost, PaymentMethod method, string description, int day, float time) =>
            new Transaction { Kind = TransactionKind.Sale, AmountCents = revenue, CostOfGoodsCents = cost, Method = method, Description = description, Day = day, GameTime = time };

        public static Transaction IncomeOf(long amount, string description, int day, float time) =>
            new Transaction { Kind = TransactionKind.OtherIncome, AmountCents = amount, Description = description, Day = day, GameTime = time };

        public static Transaction ExpenseOf(long amount, ExpenseCategory category, string description, int day, float time) =>
            new Transaction { Kind = TransactionKind.Expense, AmountCents = amount, Expense = category, Description = description, Day = day, GameTime = time };
    }
}

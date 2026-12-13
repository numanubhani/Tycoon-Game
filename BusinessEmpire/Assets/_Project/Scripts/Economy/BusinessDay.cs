using System;
using UnityEngine;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// End-of-day bookkeeping, called by the game day flow after closing:
    /// salaries (via DayEnding), rent and electricity are charged and the report is filed.
    /// </summary>
    [RequireComponent(typeof(BusinessAccount))]
    public class BusinessDay : MonoBehaviour
    {
        [SerializeField] long rentPerDayCents = 2000;        // $20.00
        [SerializeField] long electricityPerDayCents = 800;  // $8.00

        BusinessAccount account;

        /// <summary>Raised at the end of the day before the report is filed (salaries are paid here).</summary>
        public event Action DayEnding;

        public long RentPerDayCents => rentPerDayCents;
        public long ElectricityPerDayCents => electricityPerDayCents;

        void Awake() => account = GetComponent<BusinessAccount>();

        /// <summary>Charges the daily running costs and files the report.</summary>
        public void EndDay()
        {
            DayEnding?.Invoke();
            // Running costs are always paid, even into overdraft (the landlord doesn't wait).
            account.TryPay(rentPerDayCents, ExpenseCategory.Rent, $"Rent day {account.Day}", allowOverdraft: true);
            account.TryPay(electricityPerDayCents, ExpenseCategory.Electricity, $"Electricity day {account.Day}", allowOverdraft: true);
            account.CloseDay();
        }
    }
}

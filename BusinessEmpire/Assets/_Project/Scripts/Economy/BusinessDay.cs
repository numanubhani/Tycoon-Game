using System;
using UnityEngine;

namespace BusinessEmpire.Economy
{
    /// <summary>
    /// Temporary business-day timer until the real clock arrives in M6.
    /// Every `dayLengthSeconds` the day closes: rent and electricity are charged
    /// and the day's report is filed.
    /// </summary>
    [RequireComponent(typeof(BusinessAccount))]
    public class BusinessDay : MonoBehaviour
    {
        [SerializeField] float dayLengthSeconds = 480f;     // 8 real minutes per business day
        [SerializeField] long rentPerDayCents = 4000;       // $40.00
        [SerializeField] long electricityPerDayCents = 1500; // $15.00

        BusinessAccount account;
        float elapsed;

        /// <summary>Raised at the end of the day before the report is filed (salaries are paid here).</summary>
        public event Action DayEnding;

        public float SecondsLeft => Mathf.Max(0f, dayLengthSeconds - elapsed);
        public long RentPerDayCents => rentPerDayCents;
        public long ElectricityPerDayCents => electricityPerDayCents;

        void Awake() => account = GetComponent<BusinessAccount>();

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= dayLengthSeconds) EndDay();
        }

        /// <summary>Charges the daily running costs and files the report.</summary>
        public void EndDay()
        {
            elapsed = 0f;
            DayEnding?.Invoke();
            // Running costs are always paid, even into overdraft (the landlord doesn't wait).
            account.TryPay(rentPerDayCents, ExpenseCategory.Rent, $"Rent day {account.Day}", allowOverdraft: true);
            account.TryPay(electricityPerDayCents, ExpenseCategory.Electricity, $"Electricity day {account.Day}", allowOverdraft: true);
            account.CloseDay();
        }
    }
}

using System;
using System.Collections.Generic;
using BusinessEmpire.Employees;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Everything about the restaurant that goes into the save file.</summary>
    [Serializable]
    public class RestaurantSave
    {
        [Serializable] public class Amount { public string Id; public int Units; }
        [Serializable] public class Price { public string Id; public long Cents; }
        [Serializable] public class Delivery { public string Id; public int Units; public float SecondsLeft; }

        public bool Owned;
        public List<Amount> Pantry = new List<Amount>();
        public List<Price> Prices = new List<Price>();
        public List<Delivery> Pending = new List<Delivery>();
        public List<EmployeeRecord> Staff = new List<EmployeeRecord>();
        public List<EmployeeRecord> Candidates = new List<EmployeeRecord>();
        public int NextEmployeeId = 1000;
        public RestaurantDailyReport Today;
        public List<RestaurantDailyReport> PastDays = new List<RestaurantDailyReport>();
    }
}

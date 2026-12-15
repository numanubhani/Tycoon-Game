using System;
using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using BusinessEmpire.Missions;

namespace BusinessEmpire.SaveSystem
{
    /// <summary>Everything needed to continue a game. Written as JSON (JsonUtility).</summary>
    [Serializable]
    public class SaveData
    {
        public int Version = 2;   // 2 = M7 (player / car location, visited places)
        public string SavedAt;

        // Clock
        public int Day;
        public float MinuteOfDay;
        public bool HasOpenedToday;
        public bool IsStoreOpen;

        // Money
        public long BalanceCents;
        public DailyReport Today;
        public List<DailyReport> PastDays = new List<DailyReport>();

        // Stock
        public List<ShelfEntry> Shelves = new List<ShelfEntry>();
        public List<PriceEntry> Prices = new List<PriceEntry>();
        public List<BoxEntry> Boxes = new List<BoxEntry>();
        public List<DeliveryEntry> Deliveries = new List<DeliveryEntry>();

        // Staff
        public List<EmployeeRecord> Staff = new List<EmployeeRecord>();
        public List<EmployeeRecord> Candidates = new List<EmployeeRecord>();
        public List<string> StaffNotes = new List<string>();
        public int NextEmployeeId;

        // Progress
        public GuideStep GuideStep;
        public List<Mission> Missions = new List<Mission>();
        public List<SerializableVector3> Spills = new List<SerializableVector3>();

        // World (M7)
        public bool HasLocation;
        public SerializableVector3 PlayerPosition;
        public float PlayerYaw;
        public SerializableVector3 CarPosition;
        public float CarYaw;
        public List<int> VisitedPlaces = new List<int>();

        // Restaurant (M9)
        public BusinessEmpire.Restaurants.RestaurantSave Restaurant;

        // Upgrades
        public List<BusinessEmpire.Upgrades.UpgradeManager.SavedLevel> Upgrades = new List<BusinessEmpire.Upgrades.UpgradeManager.SavedLevel>();
    }

    [Serializable] public class ShelfEntry { public string ProductId; public int Units; }
    [Serializable] public class PriceEntry { public string ProductId; public long PriceCents; }
    [Serializable] public class BoxEntry { public string ProductId; public int Units; public SerializableVector3 Position; public float RotationY; public bool OnTruck; }
    [Serializable] public class DeliveryEntry { public string ProductId; public int Cases; public float SecondsLeft; }

    [Serializable]
    public struct SerializableVector3
    {
        public float X, Y, Z;
        public SerializableVector3(UnityEngine.Vector3 v) { X = v.x; Y = v.y; Z = v.z; }
        public UnityEngine.Vector3 ToVector3() => new UnityEngine.Vector3(X, Y, Z);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Missions;
using BusinessEmpire.Suppliers;
using UnityEngine;
using BusinessEmpire.Player;
using BusinessEmpire.Vehicles;
using BusinessEmpire.World;

namespace BusinessEmpire.SaveSystem
{
    /// <summary>
    /// Saves and loads the game as one JSON file in the app's private data folder
    /// (works the same on Android and in the editor). Autosaves every morning after sleeping.
    /// Customers in the store are not saved (they simply leave).
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        const string FileName = "BusinessEmpire_save.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);
        public bool HasSave => File.Exists(SavePath);

        public event Action Saved;

        /// <summary>Day number of the save file without loading it (for the Continue button).</summary>
        public int PeekSavedDay()
        {
            try
            {
                if (!HasSave) return 0;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                return data != null ? data.Day : 0;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Could not read save: " + e.Message);
                return 0;
            }
        }

        public void DeleteSave()
        {
            if (HasSave) File.Delete(SavePath);
        }

        // ------------------------------------------------------------------ save

        public bool Save()
        {
            try
            {
                var data = Capture();
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                string temp = SavePath + ".tmp";
                File.WriteAllText(temp, json);          // write fully first, then swap,
                if (File.Exists(SavePath)) File.Delete(SavePath); // so a crash never leaves half a save
                File.Move(temp, SavePath);
                Saved?.Invoke();
                Debug.Log($"[Save] Day {data.Day} {data.MinuteOfDay / 60:0}:{data.MinuteOfDay % 60:00} saved to {SavePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] Failed: " + e.Message);
                return false;
            }
        }

        SaveData Capture()
        {
            var clock = FindAnyObjectByType<GameClock>();
            var account = FindAnyObjectByType<BusinessAccount>();
            var inventory = FindAnyObjectByType<StoreInventory>();
            var supplier = FindAnyObjectByType<SupplierOrderService>();
            var roster = FindAnyObjectByType<StaffRoster>();
            var guide = FindAnyObjectByType<GuideManager>();
            var missions = FindAnyObjectByType<MissionManager>();
            var cleanliness = FindAnyObjectByType<CleanlinessManager>();

            var d = new SaveData
            {
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Day = clock.Day,
                MinuteOfDay = clock.MinuteOfDay,
                HasOpenedToday = clock.HasOpenedToday,
                IsStoreOpen = clock.IsStoreOpen,
                BalanceCents = account.BalanceCents,
                Today = account.Today,
                PastDays = new List<DailyReport>(account.PastDays),
                GuideStep = guide != null ? guide.Step : GuideStep.Done,
                NextEmployeeId = roster != null ? roster.NextId : 1
            };

            foreach (var p in inventory.Catalog.Products)
            {
                if (p == null) continue;
                d.Shelves.Add(new ShelfEntry { ProductId = p.ProductId, Units = inventory.GetShelfStock(p) });
                d.Prices.Add(new PriceEntry { ProductId = p.ProductId, PriceCents = inventory.GetSellPrice(p) });
            }
            foreach (var b in StockBox.All)
            {
                if (b.Product == null || b.Units <= 0) continue;
                // A box someone is carrying is saved where they stand (not on the truck any more).
                var pos = b.IsHeld ? b.transform.position - Vector3.up * b.transform.position.y : b.transform.position;
                d.Boxes.Add(new BoxEntry { ProductId = b.Product.ProductId, Units = b.Units, Position = new SerializableVector3(pos), RotationY = b.transform.eulerAngles.y, OnTruck = b.OnTruck });
            }
            if (supplier != null)
                foreach (var p in supplier.Pending)
                    d.Deliveries.Add(new DeliveryEntry { ProductId = p.Product.ProductId, Cases = p.Cases, SecondsLeft = p.SecondsLeft });
            if (roster != null)
            {
                d.Staff.AddRange(roster.Staff);
                d.Candidates.AddRange(roster.Candidates);
                d.StaffNotes.AddRange(roster.Notes);
            }
            if (missions != null) d.Missions.AddRange(missions.Missions);
            if (cleanliness != null)
                foreach (var s in cleanliness.Spots) if (s != null) d.Spills.Add(new SerializableVector3(s.transform.position));
            CaptureLocation(d);
            var upgradeManager = BusinessEmpire.Upgrades.UpgradeManager.Find();
            if (upgradeManager != null) d.Upgrades = upgradeManager.Capture();
            var restaurant = FindAnyObjectByType<BusinessEmpire.Restaurants.RestaurantBusiness>();
            if (restaurant != null)
            {
                d.Restaurant = restaurant.Capture();
                if (restaurant.Roster != null)
                {
                    d.Restaurant.Staff.AddRange(restaurant.Roster.Staff);
                    d.Restaurant.Candidates.AddRange(restaurant.Roster.Candidates);
                    d.Restaurant.NextEmployeeId = restaurant.Roster.NextId;
                }
                if (restaurant.Ledger != null)
                {
                    d.Restaurant.Today = restaurant.Ledger.Today;
                    d.Restaurant.PastDays.AddRange(restaurant.Ledger.PastDays);
                }
            }
            return d;
        }

        // ------------------------------------------------------------------ load

        public bool Load()
        {
            try
            {
                if (!HasSave) return false;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                if (data == null) return false;
                Apply(data);
                Debug.Log($"[Save] Loaded day {data.Day} (saved {data.SavedAt}).");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] Load failed: " + e.Message);
                return false;
            }
        }

        void Apply(SaveData d)
        {
            var clock = FindAnyObjectByType<GameClock>();
            var account = FindAnyObjectByType<BusinessAccount>();
            var inventory = FindAnyObjectByType<StoreInventory>();
            var supplier = FindAnyObjectByType<SupplierOrderService>();
            var roster = FindAnyObjectByType<StaffRoster>();
            var guide = FindAnyObjectByType<GuideManager>();
            var missions = FindAnyObjectByType<MissionManager>();
            var cleanliness = FindAnyObjectByType<CleanlinessManager>();

            clock.Restore(d.Day, d.MinuteOfDay, d.HasOpenedToday, d.IsStoreOpen);
            account.Restore(d.BalanceCents, d.Day, d.PastDays, d.Today);

            foreach (var e in d.Shelves) inventory.SetShelfStock(inventory.FindProduct(e.ProductId), e.Units);
            foreach (var e in d.Prices)
            {
                var p = inventory.FindProduct(e.ProductId);
                if (p != null) inventory.SetSellPrice(p, e.PriceCents);
            }

            ClearBoxes();
            bool anyOnTruck = false;
            foreach (var e in d.Boxes)
            {
                var p = inventory.FindProduct(e.ProductId);
                if (p == null || supplier == null) continue;
                supplier.SpawnBox(p, e.Units, e.Position.ToVector3(), Quaternion.Euler(0f, e.RotationY, 0f), e.OnTruck);
                anyOnTruck |= e.OnTruck;
            }
            if (anyOnTruck && supplier != null) supplier.EnsureParkedTruck();
            if (supplier != null)
                foreach (var e in d.Deliveries)
                {
                    var p = inventory.FindProduct(e.ProductId);
                    if (p != null) supplier.RestorePending(new PendingDelivery { Product = p, Cases = e.Cases, SecondsLeft = e.SecondsLeft });
                }

            if (roster != null) roster.Restore(d.Staff, d.Candidates, d.StaffNotes, d.NextEmployeeId);
            if (guide != null) guide.Restore(d.GuideStep);
            if (missions != null) missions.Restore(d.Missions);
            if (cleanliness != null)
            {
                cleanliness.ClearAll();
                foreach (var s in d.Spills) cleanliness.SpawnAt(s.ToVector3());
            }
            ApplyLocation(d);
            var upgradeManager = BusinessEmpire.Upgrades.UpgradeManager.Find();
            if (upgradeManager != null) upgradeManager.Restore(d.Upgrades);
            var restaurant = FindAnyObjectByType<BusinessEmpire.Restaurants.RestaurantBusiness>();
            if (restaurant != null)
            {
                var r = d.Restaurant; // null in saves from before M9: restaurant still for sale
                restaurant.Restore(r);
                if (restaurant.Roster != null) restaurant.Roster.Restore(r?.Staff, r?.Candidates, r != null ? r.NextEmployeeId : 1000);
                if (restaurant.Ledger != null) restaurant.Ledger.Restore(r?.Today, r?.PastDays, d.Day);
            }
        }

        void CaptureLocation(SaveData d)
        {
            var travel = FindAnyObjectByType<TravelService>();
            var player = FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            var car = FindAnyObjectByType<CarController>();
            if (travel == null || player == null) return;

            d.HasLocation = true;
            var driven = CarController.Driven;
            // While driving, the player is saved standing next to the driver door.
            Vector3 playerPos = driven != null ? driven.transform.position - driven.transform.right * 1.6f : player.transform.position;
            float playerYaw = driven != null ? driven.transform.eulerAngles.y : player.transform.eulerAngles.y;
            d.PlayerPosition = new SerializableVector3(playerPos);
            d.PlayerYaw = playerYaw;
            if (car != null)
            {
                d.CarPosition = new SerializableVector3(car.transform.position);
                d.CarYaw = car.transform.eulerAngles.y;
            }
            foreach (var v in travel.Visited) d.VisitedPlaces.Add((int)v);
        }

        void ApplyLocation(SaveData d)
        {
            var travel = FindAnyObjectByType<TravelService>();
            if (travel == null) return;
            if (!d.HasLocation)
            {
                // Saves from before M7: start the day at home.
                travel.ResetVisited(TravelDestination.Home, TravelDestination.GroceryStore);
                travel.MoveTo(TravelDestination.Home, wake: true, bringCar: true);
                return;
            }
            if (CarController.Driven != null) CarController.Driven.Exit();
            travel.RestoreVisited(d.VisitedPlaces);
            travel.PlacePlayer(d.PlayerPosition.ToVector3(), Quaternion.Euler(0f, d.PlayerYaw, 0f));
            if (travel.Car != null) travel.Car.Teleport(d.CarPosition.ToVector3(), Quaternion.Euler(0f, d.CarYaw, 0f));
        }

        /// <summary>Removes every stock box in the world (new game / before loading).</summary>
        public static void ClearBoxes()
        {
            var boxes = new List<StockBox>(StockBox.All);
            foreach (var b in boxes) if (b != null) Destroy(b.gameObject);
        }
    }
}

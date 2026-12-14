using System;
using BusinessEmpire.Core;
using BusinessEmpire.Employees;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using UnityEngine;

namespace BusinessEmpire.Missions
{
    /// <summary>
    /// The guided first day. The player starts with an empty store and just enough money for
    /// the starter stock plus a little cash:
    /// order stock -> truck arrives -> carry it in -> stock the shelves -> open -> sell half ->
    /// reorder -> hire a cashier -> hire a customer assistant -> hire a loader.
    /// Jobs unlock as the guide progresses (stocker/cleaner on day 2, manager on day 3).
    /// </summary>
    public class GuideManager : MonoBehaviour
    {
        [Range(0f, 1f)] [SerializeField] float stockedShelfFill = 0.8f;
        [Range(0f, 1f)] [SerializeField] float halfSoldShelfFill = 0.5f;

        GameClock clock;
        StoreInventory inventory;
        SupplierOrderService supplier;
        StaffRoster roster;
        float checkTimer;

        public GuideStep Step { get; private set; } = GuideStep.OrderStarterStock;
        public bool IsDone => Step == GuideStep.Done;

        public event Action Changed;

        void Start()
        {
            clock = FindAnyObjectByType<GameClock>();
            inventory = FindAnyObjectByType<StoreInventory>();
            supplier = FindAnyObjectByType<SupplierOrderService>();
            roster = FindAnyObjectByType<StaffRoster>();
            if (supplier != null) supplier.Ordered += OnOrdered;
            if (roster != null)
            {
                roster.IsRoleUnlocked = IsUnlocked;
                roster.LockedReason = LockedReason;
            }
        }

        void OnDestroy()
        {
            if (supplier != null) supplier.Ordered -= OnOrdered;
        }

        public void StartNew() => SetStep(GuideStep.OrderStarterStock);
        public void Restore(GuideStep step) => SetStep(step);

        void SetStep(GuideStep step)
        {
            Step = step;
            Changed?.Invoke();
        }

        void Advance() => SetStep(Step + 1);

        void OnOrdered(bool starter)
        {
            if (Step == GuideStep.OrderStarterStock) Advance();
            else if (Step == GuideStep.Reorder) Advance();
        }

        void Update()
        {
            if (IsDone) return;
            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.5f;

            switch (Step)
            {
                case GuideStep.WaitForTruck:
                    if (supplier != null && supplier.ActiveTruck != null && supplier.ActiveTruck.IsParked && DeliveryTruck.BoxesOnBoard() > 0) Advance();
                    break;
                case GuideStep.UnloadTruck:
                    if (DeliveryTruck.BoxesOnBoard() == 0 && supplier != null && supplier.Pending.Count == 0) Advance();
                    break;
                case GuideStep.StockShelves:
                    if (inventory != null && inventory.TotalShelfFill >= stockedShelfFill) Advance();
                    break;
                case GuideStep.OpenStore:
                    if (clock != null && clock.IsStoreOpen) Advance();
                    break;
                case GuideStep.SellHalf:
                    if (inventory != null && inventory.TotalShelfFill <= halfSoldShelfFill) Advance();
                    break;
                case GuideStep.HireCashier:
                    if (roster != null && roster.CountOf(EmployeeRole.Cashier) > 0) Advance();
                    break;
                case GuideStep.HireAssistant:
                    if (roster != null && roster.CountOf(EmployeeRole.CustomerAssistant) > 0) Advance();
                    break;
                case GuideStep.HireLoader:
                    if (roster != null && roster.CountOf(EmployeeRole.Loader) > 0) Advance();
                    break;
            }
        }

        // ---------------- job unlocks ----------------

        int Day => clock != null ? clock.Day : 1;

        public bool IsUnlocked(EmployeeRole role) => role switch
        {
            EmployeeRole.Cashier => Step >= GuideStep.HireCashier,
            EmployeeRole.CustomerAssistant => Step >= GuideStep.HireCashier,
            EmployeeRole.Loader => Step >= GuideStep.HireLoader,
            EmployeeRole.ShelfStocker => IsDone && Day >= 2,
            EmployeeRole.Cleaner => IsDone && Day >= 2,
            EmployeeRole.SecurityGuard => IsDone && Day >= 2,
            EmployeeRole.StoreManager => IsDone && Day >= 3,
            _ => true
        };

        public string LockedReason(EmployeeRole role) => role switch
        {
            EmployeeRole.Cashier or EmployeeRole.CustomerAssistant => "unlocks after your first reorder",
            EmployeeRole.Loader => "unlocks after hiring a cashier and an assistant",
            EmployeeRole.StoreManager => IsDone ? "unlocks on day 3" : "unlocks on day 3, after the guide",
            _ => IsDone ? "unlocks on day 2" : "unlocks on day 2, after the guide"
        };

        // ---------------- text for the HUD ----------------

        public string Title => Step switch
        {
            GuideStep.OrderStarterStock => "Order your first stock",
            GuideStep.WaitForTruck => "Wait for the delivery truck",
            GuideStep.UnloadTruck => "Unload the truck",
            GuideStep.StockShelves => "Stock the shelves",
            GuideStep.OpenStore => "Open the store",
            GuideStep.SellHalf => "Serve your first customers",
            GuideStep.Reorder => "Reorder stock",
            GuideStep.HireCashier => "Hire a cashier",
            GuideStep.HireAssistant => "Hire a customer assistant",
            GuideStep.HireLoader => "Hire a loader",
            _ => "Your store is up and running!"
        };

        public string Hint
        {
            get
            {
                switch (Step)
                {
                    case GuideStep.OrderStarterStock:
                        return "Phone > Store Manager > Orders > \"Order 1 case of everything\". You can order from home - then drive to your store.";
                    case GuideStep.WaitForTruck:
                        return "Drive to your store (walk to your car and press Drive). The supplier truck is coming to the back alley.";
                    case GuideStep.UnloadTruck:
                        return $"Carry the boxes from the truck into the storage room. {DeliveryTruck.BoxesOnBoard()} left on the truck.";
                    case GuideStep.StockShelves:
                        return $"Carry boxes to the matching shelves and press Restock. Shelves {Percent(inventory?.TotalShelfFill ?? 0f)} full (goal {Percent(stockedShelfFill)}).";
                    case GuideStep.OpenStore:
                        return "At the store, press \"Open the store\" at the top of the screen (opening time 09:00). Then run the till yourself.";
                    case GuideStep.SellHalf:
                        return $"Serve customers at the till until about half the stock is sold. Shelves {Percent(inventory?.TotalShelfFill ?? 0f)} full.";
                    case GuideStep.Reorder:
                        return "Stock is running low - order more on Phone > Store Manager > Orders.";
                    case GuideStep.HireCashier:
                        return "Phone > Store Manager > Staff: hire a cashier to run the till (one-time hiring fee + daily salary).";
                    case GuideStep.HireAssistant:
                        return "Phone > Store Manager > Staff: hire a customer assistant to help shoppers find products.";
                    case GuideStep.HireLoader:
                        return "Phone > Store Manager > Staff: hire a loader to unload delivery trucks for you.";
                    default:
                        return "Daily missions start tomorrow. More jobs unlock on day 2 and 3.";
                }
            }
        }

        static string Percent(float f) => $"{Mathf.RoundToInt(f * 100f)}%";
    }
}

using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Inventory;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Customers
{
    /// <summary>
    /// Sends customers into the store at intervals while the store is open.
    /// Later the rate will depend on time of day, reputation and marketing.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        [SerializeField] CustomerController customerPrefab;
        [SerializeField] ProductCatalog catalog;
        [SerializeField] CheckoutCounter checkout;
        [SerializeField] int maxCustomers = 15;
        [SerializeField] Vector2 spawnIntervalSeconds = new Vector2(3.5f, 6.5f);  // balanced (v0.3): ~110-130 customers a day
        [SerializeField] float firstSpawnDelay = 2f;
        [Tooltip("Extra customers on the first day (the opening rush).")]
        [SerializeField] float firstDayBoost = 1f;

        readonly List<CustomerController> active = new List<CustomerController>();
        Transform spawnPoint;
        GameClock clock;
        float timer;
        int customerNumber;

        public int ActiveCount => active.Count;

        void Start()
        {
            spawnPoint = StorePoint.Find(StorePointType.CustomerSpawn)?.transform;
            if (checkout == null) checkout = FindAnyObjectByType<CheckoutCounter>();
            clock = FindAnyObjectByType<GameClock>();
            if (clock != null)
            {
                clock.CustomersInside = () => active.Count > 0;
                clock.StoreOpened += () => timer = firstSpawnDelay;
            }
            timer = firstSpawnDelay;
        }

        void Update()
        {
            if (customerPrefab == null || spawnPoint == null) return;
            if (clock != null && !clock.IsStoreOpen) return; // nobody comes while the store is closed
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(spawnIntervalSeconds.x, spawnIntervalSeconds.y);
            if (clock != null)
            {
                float traffic = clock.TrafficMultiplier * (clock.Day == 1 ? firstDayBoost : 1f);
                timer /= Mathf.Max(0.1f, traffic);
            }
            // A messy store attracts fewer shoppers.
            var cleanliness = checkout != null ? checkout.GetComponentInParent<CleanlinessManager>() : null;
            if (cleanliness != null) timer *= cleanliness.SpawnIntervalMultiplier;
            var upgrades = BusinessEmpire.Upgrades.UpgradeManager.Find();
            if (upgrades != null) timer /= upgrades.StoreTrafficMultiplier; // Neighbourhood ads
            if (active.Count < maxCustomers) Spawn();
        }

        /// <summary>Spawns one customer immediately (also used for testing).</summary>
        public CustomerController Spawn()
        {
            Vector3 position = spawnPoint.position;
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas)) position = hit.position;

            var customer = Instantiate(customerPrefab, position, spawnPoint.rotation, transform);
            customer.name = $"Customer_{++customerNumber:000}";
            customer.Exited += OnCustomerExited;
            active.Add(customer);
            customer.Begin($"Customer {customerNumber}", catalog, checkout, spawnPoint);
            return customer;
        }

        void OnCustomerExited(CustomerController customer)
        {
            active.Remove(customer);
            customer.Exited -= OnCustomerExited;
            Destroy(customer.gameObject);
        }
    }
}

using System.Collections.Generic;
using BusinessEmpire.Core;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Sends guests to the restaurant while it is open (busier at lunch and dinner time).</summary>
    public class DinerSpawner : MonoBehaviour
    {
        [SerializeField] Diner dinerPrefab;
        [SerializeField] int maxDiners = 10;
        [SerializeField] Vector2 spawnIntervalSeconds = new Vector2(6f, 11f);

        readonly List<Diner> active = new List<Diner>();
        RestaurantBusiness business;
        GameClock clock;
        float timer = 3f;
        bool hooked;
        int number;

        public int ActiveCount => active.Count;

        void Awake() => business = GetComponent<RestaurantBusiness>();
        void Start() => clock = FindAnyObjectByType<GameClock>();

        void Update()
        {
            if (!hooked && clock != null)
            {
                // The day only ends once grocery shoppers AND restaurant guests have left.
                var shoppers = clock.CustomersInside;
                clock.CustomersInside = () => (shoppers != null && shoppers()) || active.Count > 0;
                hooked = true;
            }
            if (dinerPrefab == null || business == null || !business.IsOpen) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(spawnIntervalSeconds.x, spawnIntervalSeconds.y) / Mathf.Max(0.1f, clock != null ? clock.TrafficMultiplier : 1f);
            var upgrades = BusinessEmpire.Upgrades.UpgradeManager.Find();
            if (upgrades != null) timer /= upgrades.RestaurantTrafficMultiplier; // Food ads
            if (active.Count < maxDiners) Spawn();
        }

        public Diner Spawn()
        {
            var spawn = business.Point(RestaurantPointType.DinerSpawn);
            Vector3 pos = spawn.position;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = hit.position;
            var d = Instantiate(dinerPrefab, pos, spawn.rotation, transform);
            d.name = $"Diner_{++number:000}";
            d.Exited += OnExited;
            active.Add(d);
            d.Begin(business, spawn);
            return d;
        }

        void OnExited(Diner d)
        {
            active.Remove(d);
            d.Exited -= OnExited;
            Destroy(d.gameObject);
        }

        public void RemoveAll()
        {
            foreach (var d in active) if (d != null) Destroy(d.gameObject);
            active.Clear();
        }
    }
}

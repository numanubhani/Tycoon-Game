using System;
using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Employees;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Restaurants
{
    /// <summary>
    /// Restaurant staff: Chef (cooks orders), Waiter (takes orders, serves, clears tables, covers the
    /// billing counter when there is no cashier), Cashier (billing counter) and Restaurant Manager (keeps the kitchen stocked). Separate from the grocery store's staff;
    /// salaries and hiring fees are booked in the restaurant report.
    /// </summary>
    public class RestaurantRoster : MonoBehaviour
    {
        [SerializeField] EmployeeRoleDefinition[] roles = new EmployeeRoleDefinition[0];
        [SerializeField] EmployeeLook workerPrefab;
        [SerializeField] int candidatesPerRole = 2;

        readonly List<EmployeeRecord> staff = new List<EmployeeRecord>();
        readonly List<EmployeeRecord> candidates = new List<EmployeeRecord>();
        readonly Dictionary<EmployeeRecord, RestaurantWorker> workers = new Dictionary<EmployeeRecord, RestaurantWorker>();
        RestaurantBusiness business;
        int nextId = 1000;

        public IReadOnlyList<EmployeeRecord> Staff => staff;
        public IReadOnlyList<EmployeeRecord> Candidates => candidates;
        public IReadOnlyList<EmployeeRoleDefinition> Roles => roles;
        public int NextId => nextId;
        public string LastHireError { get; private set; }

        public event Action Changed;

        void Awake() => business = GetComponent<RestaurantBusiness>();

        void Start() => RefreshCandidates();

        public EmployeeRoleDefinition RoleDef(EmployeeRole role)
        {
            foreach (var r in roles) if (r != null && r.Role == role) return r;
            return null;
        }

        public int CountOf(EmployeeRole role)
        {
            int n = 0;
            foreach (var e in staff) if (e.Role == role) n++;
            return n;
        }

        /// <summary>The restaurant can open with at least one chef and one waiter.</summary>
        public bool HasCrew => CountOf(EmployeeRole.Chef) > 0 && CountOf(EmployeeRole.Waiter) > 0;

        public long TotalDailySalariesCents
        {
            get { long s = 0; foreach (var e in staff) s += e.DailySalaryCents; return s; }
        }

        public RestaurantWorker WorkerOf(EmployeeRecord e) => workers.TryGetValue(e, out var w) ? w : null;

        public bool Hire(EmployeeRecord candidate)
        {
            var def = RoleDef(candidate.Role);
            if (business == null || !business.Owned) { LastHireError = "Buy the restaurant first."; return false; }
            if (def == null || !candidates.Contains(candidate)) { LastHireError = "That candidate is no longer available."; return false; }
            if (CountOf(candidate.Role) >= def.MaxPerStore) { LastHireError = $"You already have the maximum {def.DisplayName}s ({def.MaxPerStore})."; return false; }
            if (business.Ledger == null || !business.Ledger.PayHiringFee(def.HiringFeeCents, $"Hiring fee: {candidate.Name} ({def.DisplayName}, restaurant)"))
            {
                LastHireError = $"Not enough money for the {Money.Format(def.HiringFeeCents)} hiring fee.";
                return false;
            }
            candidates.Remove(candidate);
            staff.Add(candidate);
            SpawnWorker(candidate);
            Changed?.Invoke();
            return true;
        }

        public void Fire(EmployeeRecord e)
        {
            if (!staff.Remove(e)) return;
            if (workers.TryGetValue(e, out var w) && w != null) Destroy(w.gameObject);
            workers.Remove(e);
            Changed?.Invoke();
        }

        public void RefreshCandidates()
        {
            candidates.Clear();
            foreach (var r in roles)
            {
                if (r == null) continue;
                for (int i = 0; i < candidatesPerRole; i++) candidates.Add(CandidateGenerator.Create(r, nextId++));
            }
            Changed?.Invoke();
        }

        /// <summary>Day closed: everyone worked a day, new candidates.</summary>
        public void OnDayClosed()
        {
            foreach (var e in staff) e.DaysWorked++;
            RefreshCandidates();
        }

        public void Restore(List<EmployeeRecord> savedStaff, List<EmployeeRecord> savedCandidates, int savedNextId)
        {
            foreach (var w in workers.Values) if (w != null) Destroy(w.gameObject);
            workers.Clear();
            staff.Clear();
            candidates.Clear();
            nextId = Mathf.Max(1000, savedNextId);
            if (savedCandidates != null) candidates.AddRange(savedCandidates);
            if (savedStaff != null) foreach (var e in savedStaff) { staff.Add(e); SpawnWorker(e); }
            if (candidates.Count == 0) RefreshCandidates();
            Changed?.Invoke();
        }

        void SpawnWorker(EmployeeRecord record)
        {
            if (workerPrefab == null || business == null) return;
            Vector3 pos = business.Point(RestaurantPointType.StaffDoor).position;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 3f, NavMesh.AllAreas)) pos = hit.position;
            var look = Instantiate(workerPrefab, pos, Quaternion.identity, transform);
            look.name = $"RestaurantStaff_{record.Role}_{record.Name}";
            RestaurantWorker w = record.Role switch
            {
                EmployeeRole.Chef => look.gameObject.AddComponent<ChefWorker>(),
                EmployeeRole.Waiter => look.gameObject.AddComponent<WaiterWorker>(),
                EmployeeRole.Cashier => look.gameObject.AddComponent<RestaurantCashierWorker>(),
                _ => look.gameObject.AddComponent<RestaurantManagerWorker>()
            };
            w.Init(record, business, RoleDef(record.Role), look);
            workers[record] = w;
        }
    }
}

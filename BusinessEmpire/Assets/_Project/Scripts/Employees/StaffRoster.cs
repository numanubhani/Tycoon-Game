using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// The store's staff: job candidates, hiring and firing, daily salaries, and a short
    /// log of staff notes (e.g. what the manager ordered).
    /// New hires arrive through the delivery door at the back.
    /// </summary>
    public class StaffRoster : MonoBehaviour
    {
        [SerializeField] EmployeeRoleDefinition[] roles = new EmployeeRoleDefinition[0];
        [SerializeField] EmployeeLook workerPrefab;
        [SerializeField] int candidatesPerRole = 2;
        [SerializeField] int maxNotes = 12;

        readonly List<EmployeeRecord> staff = new List<EmployeeRecord>();
        readonly List<EmployeeRecord> candidates = new List<EmployeeRecord>();
        readonly Dictionary<EmployeeRecord, EmployeeWorker> workers = new Dictionary<EmployeeRecord, EmployeeWorker>();
        readonly List<string> notes = new List<string>();
        BusinessAccount account;
        BusinessDay businessDay;
        int nextId = 1;

        public IReadOnlyList<EmployeeRecord> Staff => staff;
        public IReadOnlyList<EmployeeRecord> Candidates => candidates;
        public IReadOnlyList<string> Notes => notes;
        public IReadOnlyList<EmployeeRoleDefinition> Roles => roles;
        public BusinessAccount Account => account;

        /// <summary>Set by the progression system: is this job unlocked yet? (default: yes)</summary>
        public Func<EmployeeRole, bool> IsRoleUnlocked = _ => true;

        /// <summary>Set by the progression system: why a job is still locked ("Unlocks on day 2").</summary>
        public Func<EmployeeRole, string> LockedReason = _ => "Locked";

        /// <summary>Why the last Hire() failed.</summary>
        public string LastHireError { get; private set; }

        public int NextId => nextId;

        /// <summary>Raised when staff, candidates or notes change.</summary>
        public event Action Changed;

        void Start()
        {
            account = GetComponentInParent<BusinessAccount>();
            businessDay = GetComponentInParent<BusinessDay>();
            if (businessDay != null) businessDay.DayEnding += PaySalaries;
            if (account != null) account.DayClosed += OnDayClosed;
            RefreshCandidates();
        }

        void OnDestroy()
        {
            if (businessDay != null) businessDay.DayEnding -= PaySalaries;
            if (account != null) account.DayClosed -= OnDayClosed;
        }

        // ---------------- queries ----------------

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

        public bool CanHire(EmployeeRecord candidate)
        {
            var def = RoleDef(candidate.Role);
            return def != null && candidates.Contains(candidate) && IsRoleUnlocked(candidate.Role)
                   && CountOf(candidate.Role) < def.MaxPerStore
                   && account != null && account.CanAfford(def.HiringFeeCents);
        }

        public long TotalDailySalariesCents
        {
            get
            {
                long sum = 0;
                foreach (var e in staff) sum += e.DailySalaryCents;
                return sum;
            }
        }

        /// <summary>The first hired worker with this behaviour, or null.</summary>
        public T FindWorker<T>() where T : EmployeeWorker
        {
            foreach (var w in workers.Values) if (w is T t) return t;
            return null;
        }

        // ---------------- hiring ----------------

        public bool Hire(EmployeeRecord candidate)
        {
            var def = RoleDef(candidate.Role);
            if (def == null || !candidates.Contains(candidate)) { LastHireError = "That candidate is no longer available."; return false; }
            if (!IsRoleUnlocked(candidate.Role)) { LastHireError = $"{def.DisplayName}: {LockedReason(candidate.Role)}"; return false; }
            if (CountOf(candidate.Role) >= def.MaxPerStore) { LastHireError = $"You already have the maximum {def.DisplayName}s ({def.MaxPerStore})."; return false; }
            if (account == null || !account.TryPay(def.HiringFeeCents, ExpenseCategory.HiringFees, $"Hiring fee: {candidate.Name} ({def.DisplayName})"))
            {
                LastHireError = $"Not enough money for the {Money.Format(def.HiringFeeCents)} hiring fee.";
                return false;
            }

            candidates.Remove(candidate);
            staff.Add(candidate);
            SpawnWorker(candidate);
            AddNote($"Hired {candidate.Name} as {def.DisplayName} (fee {Money.Format(def.HiringFeeCents)}, {Money.Format(candidate.DailySalaryCents)}/day).");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Restores staff from a save: no hiring fee, workers walk in again.</summary>
        public void Restore(List<EmployeeRecord> savedStaff, List<EmployeeRecord> savedCandidates, List<string> savedNotes, int savedNextId)
        {
            foreach (var w in workers.Values) if (w != null) Destroy(w.gameObject);
            workers.Clear();
            staff.Clear();
            candidates.Clear();
            notes.Clear();
            if (savedNotes != null) notes.AddRange(savedNotes);
            if (savedCandidates != null) candidates.AddRange(savedCandidates);
            nextId = Mathf.Max(1, savedNextId);
            if (savedStaff != null)
                foreach (var e in savedStaff) { staff.Add(e); SpawnWorker(e); }
            Changed?.Invoke();
        }

        public void Fire(EmployeeRecord employee)
        {
            if (!staff.Remove(employee)) return;
            if (workers.TryGetValue(employee, out var worker) && worker != null) Destroy(worker.gameObject);
            workers.Remove(employee);
            AddNote($"{employee.Name} ({RoleDef(employee.Role).DisplayName}) was let go.");
            Changed?.Invoke();
        }

        public void RefreshCandidates()
        {
            candidates.Clear();
            foreach (var role in roles)
            {
                if (role == null) continue;
                for (int i = 0; i < candidatesPerRole; i++) candidates.Add(CandidateGenerator.Create(role, nextId++));
            }
            Changed?.Invoke();
        }

        void SpawnWorker(EmployeeRecord record)
        {
            if (workerPrefab == null) return;
            var arrival = StorePoint.Find(StorePointType.DeliveryPoint);
            Vector3 pos = arrival != null ? arrival.transform.position : transform.position;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = hit.position;

            var look = Instantiate(workerPrefab, pos, Quaternion.identity, transform);
            look.name = $"Employee_{record.Role}_{record.Name}";
            var go = look.gameObject;
            EmployeeWorker behaviour = record.Role switch
            {
                EmployeeRole.Cashier           => go.AddComponent<CashierWorker>(),
                EmployeeRole.ShelfStocker      => go.AddComponent<ShelfStockerWorker>(),
                EmployeeRole.CustomerAssistant => go.AddComponent<CustomerAssistantWorker>(),
                EmployeeRole.Cleaner           => go.AddComponent<CleanerWorker>(),
                EmployeeRole.Loader            => go.AddComponent<LoaderWorker>(),
                EmployeeRole.SecurityGuard     => go.AddComponent<SecurityGuardWorker>(),
                _                              => go.AddComponent<StoreManagerWorker>()
            };
            // The prefab carries the shared look; the role component does the work.
            behaviour.Init(record, this, RoleDef(record.Role), look);
            workers[record] = behaviour;
        }

        // ---------------- money & notes ----------------

        void PaySalaries()
        {
            long total = TotalDailySalariesCents;
            if (total <= 0 || account == null) return;
            account.TryPay(total, ExpenseCategory.Salaries, $"Salaries day {account.Day} ({staff.Count} staff)", allowOverdraft: true);
        }

        void OnDayClosed(DailyReport report)
        {
            foreach (var e in staff) e.DaysWorked++;
            RefreshCandidates();
        }

        public void AddNote(string text)
        {
            int day = account != null ? account.Day : 1;
            notes.Insert(0, $"Day {day}: {text}");
            if (notes.Count > maxNotes) notes.RemoveAt(notes.Count - 1);
            Changed?.Invoke();
        }
    }
}

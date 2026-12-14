using BusinessEmpire.Business;
using BusinessEmpire.Core;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Base for all employee behaviours: walking on the NavMesh, speech, and unplanned
    /// breaks (less reliable staff take more). Each role overrides Work().
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class EmployeeWorker : MonoBehaviour
    {
        const float BreakCheckSeconds = 90f;
        const float BreakSeconds = 15f;

        protected NavMeshAgent Agent { get; private set; }
        protected StaffRoster Roster { get; private set; }
        protected EmployeeLook Look { get; private set; }
        protected Store Store { get; private set; }
        protected SpeechBubble Speech { get; private set; }

        public EmployeeRecord Record { get; private set; }
        public EmployeeRoleDefinition RoleDefinition { get; private set; }

        /// <summary>What the employee is doing, for the staff app ("Restocking Milk 1L").</summary>
        public string Status { get; protected set; } = "Arriving";
        public bool OnBreak { get; private set; }

        float breakCheckTimer;
        float breakTimer;

        public void Init(EmployeeRecord record, StaffRoster roster, EmployeeRoleDefinition role, EmployeeLook look)
        {
            Record = record;
            Roster = roster;
            RoleDefinition = role;
            Look = look;
            Agent = GetComponent<NavMeshAgent>();
            Store = roster.GetComponentInParent<Store>();
            Speech = GetComponent<SpeechBubble>();
            if (Speech == null) Speech = gameObject.AddComponent<SpeechBubble>();
            look.Apply($"{record.Name} · {role.DisplayName}", role.UniformColor);
            // Body trigger so cars stop for staff (interaction ignores it: no Interactable).
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                col.radius = 0.35f;
                col.height = 1.8f;
                col.center = new Vector3(0f, 0.9f, 0f);
            }
            Agent.speed = 1.3f * Mathf.Lerp(0.9f, 1.15f, (record.Efficiency - 1) / 4f);
            breakCheckTimer = BreakCheckSeconds;
            OnHired();
        }

        protected virtual void OnHired() { }

        void Update()
        {
            if (Record == null) return;
            if (UpdateBreak()) return;
            Work();
        }

        /// <summary>The role's job, called every frame while not on break.</summary>
        protected abstract void Work();

        /// <summary>Called when a break starts so the role can leave its post cleanly.</summary>
        protected virtual void OnBreakStarted() { }

        bool UpdateBreak()
        {
            if (OnBreak)
            {
                breakTimer -= Time.deltaTime;
                if (breakTimer > 0f) return true;
                OnBreak = false;
                Say("Back to work!");
                return false;
            }

            breakCheckTimer -= Time.deltaTime;
            if (breakCheckTimer > 0f) return false;
            breakCheckTimer = BreakCheckSeconds;

            // Reliability 5: never; reliability 1: 20% chance every 90 s.
            float chance = (5 - Record.Reliability) * 0.05f;
            if (Random.value >= chance || !CanTakeBreakNow()) return false;

            OnBreak = true;
            breakTimer = BreakSeconds;
            Status = "On a break";
            OnBreakStarted();
            MoveTo(StorePoint.Find(StorePointType.OfficeDesk)?.transform);
            Say("Taking a short break...");
            return true;
        }

        /// <summary>Roles can refuse a break mid-task (e.g. while carrying a box).</summary>
        protected virtual bool CanTakeBreakNow() => true;

        // ---------------- movement helpers ----------------

        protected void MoveTo(Transform t)
        {
            if (t != null) MoveTo(t.position);
        }

        protected void MoveTo(Vector3 position)
        {
            if (Agent.isOnNavMesh) Agent.SetDestination(position);
        }

        /// <summary>Flat distance to a point (ignores height), for targets that sit off the NavMesh.</summary>
        protected float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        protected bool Arrived(float tolerance = 0.15f)
        {
            if (!Agent.isOnNavMesh || Agent.pathPending) return false;
            return Agent.remainingDistance <= Agent.stoppingDistance + tolerance;
        }

        protected void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        }

        protected void Say(string text, float seconds = 2.5f)
        {
            if (Speech != null) Speech.Say(text, seconds);
        }
    }
}

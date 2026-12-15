using BusinessEmpire.Core;
using BusinessEmpire.Employees;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Restaurants
{
    /// <summary>Base for restaurant staff: walking, facing, speech and a status line for the phone.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class RestaurantWorker : MonoBehaviour
    {
        protected NavMeshAgent Agent { get; private set; }
        protected RestaurantBusiness Business { get; private set; }
        protected SpeechBubble Speech { get; private set; }

        public EmployeeRecord Record { get; private set; }
        public EmployeeRoleDefinition RoleDefinition { get; private set; }
        public string Status { get; protected set; } = "Arriving";

        public void Init(EmployeeRecord record, RestaurantBusiness business, EmployeeRoleDefinition role, EmployeeLook look)
        {
            Record = record;
            Business = business;
            RoleDefinition = role;
            Agent = GetComponent<NavMeshAgent>();
            Speech = GetComponent<SpeechBubble>();
            if (Speech == null) Speech = gameObject.AddComponent<SpeechBubble>();
            if (role != null) look.Apply($"{record.Name} · {role.DisplayName}", role.UniformColor);
            Agent.speed = 1.4f * Mathf.Lerp(0.9f, 1.15f, (record.Efficiency - 1) / 4f);
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>(); // cars stop for people
                col.isTrigger = true;
                col.radius = 0.35f;
                col.height = 1.8f;
                col.center = new Vector3(0f, 0.9f, 0f);
            }
            OnHired();
        }

        protected virtual void OnHired() { }

        void Update()
        {
            if (Record == null || Business == null) return;
            Work();
        }

        protected abstract void Work();

        protected void MoveTo(Vector3 p) { if (Agent.isOnNavMesh) Agent.SetDestination(p); }
        protected void MoveTo(Transform t) { if (t != null) MoveTo(t.position); }

        protected bool Arrived(float tolerance = 0.2f)
        {
            if (!Agent.isOnNavMesh || Agent.pathPending) return false;
            return Agent.remainingDistance <= Agent.stoppingDistance + tolerance;
        }

        protected float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        protected void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        }

        protected void Say(string text, float seconds = 2f) { if (Speech != null) Speech.Say(text, seconds); }
    }
}

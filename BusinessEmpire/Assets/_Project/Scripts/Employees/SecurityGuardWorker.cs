using BusinessEmpire.Business;
using BusinessEmpire.Customers;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Security guard: stands by the entrance watching customers. When someone walks out
    /// without paying, the guard spots them (faster with a higher Speed skill), runs over and
    /// stops them - the goods go back on the shelves.
    /// </summary>
    public class SecurityGuardWorker : EmployeeWorker
    {
        const float SpotRange = 14f;
        const float CatchRange = 1.5f;
        const float ChaseSpeedMultiplier = 1.9f;

        Transform post;
        CustomerController suspect;
        float spotTimer;
        float repathTimer;
        float walkSpeed;
        bool atPost;

        protected override void OnHired()
        {
            post = StorePoint.Find(StorePointType.SecurityPost)?.transform ?? StorePoint.Find(StorePointType.Entrance)?.transform;
            walkSpeed = Agent.speed;
            Status = "Walking to the entrance";
            MoveTo(post);
        }

        protected override bool CanTakeBreakNow() => suspect == null;

        protected override void OnBreakStarted() => StopChase();

        protected override void Work()
        {
            if (suspect != null)
            {
                Chase();
                return;
            }

            // Look for anyone leaving with unpaid goods.
            spotTimer -= Time.deltaTime;
            if (spotTimer <= 0f)
            {
                spotTimer = Mathf.Lerp(1.2f, 0.3f, (Record.Efficiency - 1) / 4f); // reaction time
                var thief = FindThief();
                if (thief != null)
                {
                    suspect = thief;
                    Agent.speed = walkSpeed * ChaseSpeedMultiplier;
                    Status = "Chasing a shoplifter!";
                    Say("Hey! Stop right there!");
                    return;
                }
            }

            if (post == null) return;
            if (!atPost)
            {
                if (Arrived(0.3f)) { atPost = true; Status = "Watching the entrance"; }
                else if (!Agent.hasPath) MoveTo(post);
            }
            else Face(post.forward);
        }

        CustomerController FindThief()
        {
            CustomerController best = null;
            float bestDistance = SpotRange;
            foreach (var c in FindObjectsByType<CustomerController>())
            {
                if (!c.IsStealing) continue;
                float d = FlatDistance(c.transform.position);
                if (d < bestDistance) { bestDistance = d; best = c; }
            }
            return best;
        }

        void Chase()
        {
            if (suspect == null || !suspect.IsStealing) { StopChase(); return; }
            if (FlatDistance(suspect.transform.position) <= CatchRange)
            {
                suspect.Catch(Record.Name);
                Say("Gotcha. Put it all back, please.");
                StopChase();
                return;
            }
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = 0.25f;
                MoveTo(suspect.transform.position);
            }
        }

        void StopChase()
        {
            suspect = null;
            Agent.speed = walkSpeed;
            atPost = false;
            Status = "Back to the entrance";
            MoveTo(post);
        }
    }
}

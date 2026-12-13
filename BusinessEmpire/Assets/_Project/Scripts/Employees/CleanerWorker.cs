using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>Walks to the nearest mess on the floor and cleans it. Faster with higher efficiency.</summary>
    public class CleanerWorker : EmployeeWorker
    {
        CleanlinessManager cleanliness;
        DirtSpot target;
        Transform idlePost;
        bool cleaning;
        bool idle;
        float timer;

        protected override void OnHired()
        {
            cleanliness = Store != null ? Store.GetComponent<CleanlinessManager>() : null;
            idlePost = StorePoint.Find(StorePointType.StorageDropOff)?.transform;
            Status = "Looking for mess";
        }

        protected override bool CanTakeBreakNow() => target == null;

        protected override void Work()
        {
            if (cleanliness == null) return;

            if (target == null)
            {
                timer -= Time.deltaTime;
                if (timer > 0f) return;
                timer = 1.5f;
                target = cleanliness.ClosestFreeSpot(transform.position);
                if (target != null)
                {
                    target.ReservedBy = this;
                    cleaning = false;
                    idle = false;
                    MoveTo(target.transform.position);
                    Status = "Going to clean a spill";
                }
                else if (!idle)
                {
                    idle = true;
                    MoveTo(idlePost);
                    Status = "Store is clean";
                }
                return;
            }

            if (!cleaning)
            {
                if (FlatDistance(target.transform.position) < 0.9f || Arrived(0.5f))
                {
                    cleaning = true;
                    timer = 3f / Record.SpeedFactor;
                    Status = "Cleaning";
                    Say("Cleaning up!");
                }
                return;
            }

            Face(target.transform.position - transform.position);
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            target.Clean();
            target = null;
            cleaning = false;
            timer = 0.5f;
        }

        void OnDestroy()
        {
            if (target != null) target.ReservedBy = null;
        }
    }
}

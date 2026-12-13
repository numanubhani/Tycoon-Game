using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Stands near the entrance and tells customers where products are
    /// ("Milk is in the Dairy fridges"). Better customer service = clearer, friendlier answers.
    /// </summary>
    public class CustomerAssistantWorker : EmployeeWorker
    {
        Transform post;
        bool atPost;
        bool heading;
        float busyTimer;
        Vector3 lookAt;

        /// <summary>Free to answer a question right now.</summary>
        public bool IsAvailable => atPost && busyTimer <= 0f && !OnBreak;

        protected override void OnHired()
        {
            post = StorePoint.Find(StorePointType.AssistantPost)?.transform;
            Status = "Walking to the shop floor";
        }

        protected override void Work()
        {
            if (post == null) return;
            if (!atPost)
            {
                if (!heading) { MoveTo(post); heading = true; }
                if (Arrived()) { atPost = true; heading = false; Status = "Helping customers"; }
                return;
            }

            if (busyTimer > 0f)
            {
                busyTimer -= Time.deltaTime;
                Face(lookAt - transform.position);
            }
            else
            {
                Face(post.forward);
                Status = "Helping customers";
            }
        }

        /// <summary>A customer asks where to find a product. Returns the answer spoken.</summary>
        public string Answer(string productName, ShelfSection section, Vector3 customerPosition)
        {
            busyTimer = 2.5f;
            lookAt = customerPosition;
            Status = $"Showing the way to {section.DisplayName}";
            string reply = Record.CustomerService >= 4 ? $"{productName} is in the {section.DisplayName}. This way!"
                         : Record.CustomerService >= 2 ? $"{productName}? {section.DisplayName}."
                         : $"Try the {section.DisplayName}, I think.";
            Say(reply, 2.5f);
            return reply;
        }

        protected override void OnBreakStarted()
        {
            atPost = false;
            heading = false;
        }
    }
}

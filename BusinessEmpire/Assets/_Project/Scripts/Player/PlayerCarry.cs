using UnityEngine;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// Lets the player carry one item at a time (e.g. a product box) and drop it in front of them.
    /// </summary>
    public class PlayerCarry : MonoBehaviour
    {
        [SerializeField] Transform holdPoint;
        [SerializeField] float dropDistance = 0.8f;

        public PickupItem Carried { get; private set; }
        public bool IsCarrying => Carried != null;

        void Awake()
        {
            if (holdPoint == null)
            {
                holdPoint = new GameObject("HoldPoint").transform;
                holdPoint.SetParent(transform, false);
                holdPoint.localPosition = new Vector3(0f, 1.0f, 0.55f);
            }
        }

        public bool TryPickUp(PickupItem item)
        {
            if (IsCarrying || item == null) return false;
            Carried = item;
            item.AttachTo(holdPoint);
            return true;
        }

        /// <summary>Stops carrying the item and destroys it (e.g. an emptied stock box).</summary>
        public void ConsumeCarried()
        {
            if (!IsCarrying) return;
            var item = Carried;
            Carried = null;
            Destroy(item.gameObject);
        }

        public void Drop()
        {
            if (!IsCarrying) return;

            Vector3 ahead = transform.position + transform.forward * dropDistance;
            Vector3 dropPosition = ahead;
            if (Physics.Raycast(ahead + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                dropPosition = hit.point;

            Carried.Detach(dropPosition, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            Carried = null;
        }
    }
}

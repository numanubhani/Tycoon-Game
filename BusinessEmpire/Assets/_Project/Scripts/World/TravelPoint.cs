using UnityEngine;

namespace BusinessEmpire.World
{
    /// <summary>
    /// Marks a destination in the city (placed by the M7 builder):
    /// - arriveSpot: where the player stands after fast travel
    /// - carSpot: where the car parks (garage / parking bay)
    /// - wakeSpot (home only): next to the bed, where each morning starts
    /// The player "has been here" once within arriveRadius of this transform.
    /// </summary>
    public class TravelPoint : MonoBehaviour
    {
        [SerializeField] TravelDestination destination;
        [SerializeField] string displayName = "Place";
        [SerializeField] Transform arriveSpot;
        [SerializeField] Transform carSpot;
        [SerializeField] Transform wakeSpot;
        [SerializeField] float arriveRadius = 22f;

        public TravelDestination Destination => destination;
        public string DisplayName => displayName;
        public Transform ArriveSpot => arriveSpot != null ? arriveSpot : transform;
        public Transform CarSpot => carSpot;
        public Transform WakeSpot => wakeSpot != null ? wakeSpot : ArriveSpot;
        public float ArriveRadius => arriveRadius;

        public bool Contains(Vector3 worldPosition)
        {
            Vector3 d = worldPosition - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= arriveRadius * arriveRadius;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = destination == TravelDestination.Home ? new Color(0.4f, 0.8f, 1f) : new Color(0.4f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, arriveRadius);
        }
    }
}

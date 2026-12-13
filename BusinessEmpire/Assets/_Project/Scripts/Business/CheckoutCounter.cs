using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// A checkout counter: where the cashier stands, where the paying customer stands,
    /// and the queue spots behind them (index 0 = next in line).
    /// The scanning/payment logic arrives in M3.
    /// </summary>
    public class CheckoutCounter : MonoBehaviour
    {
        [SerializeField] Transform cashierPoint;
        [SerializeField] Transform customerPayPoint;
        [SerializeField] Transform[] queuePoints = new Transform[0];

        public Transform CashierPoint => cashierPoint;
        public Transform CustomerPayPoint => customerPayPoint;
        public Transform[] QueuePoints => queuePoints;
        public int QueueCapacity => queuePoints.Length;

        void OnDrawGizmos()
        {
            if (cashierPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(cashierPoint.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            }
            if (customerPayPoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(customerPayPoint.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            }
            Gizmos.color = new Color(0.3f, 1f, 0.3f, 0.6f);
            Vector3 previous = customerPayPoint != null ? customerPayPoint.position : transform.position;
            foreach (var q in queuePoints)
            {
                if (q == null) continue;
                Gizmos.DrawWireSphere(q.position + Vector3.up * 0.05f, 0.25f);
                Gizmos.DrawLine(previous + Vector3.up * 0.05f, q.position + Vector3.up * 0.05f);
                previous = q.position;
            }
        }
    }
}

using UnityEngine;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// Orbiting third-person camera. Follows the player, turns with touch/mouse look,
    /// and pulls in when a wall is between the camera and the player.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] PlayerInputReader input;

        [Header("Framing")]
        [SerializeField] float pivotHeight = 1.6f;
        [SerializeField] float distance = 4f;
        [SerializeField] float minDistance = 0.4f;
        [SerializeField] float startPitch = 15f;
        [SerializeField] float minPitch = -30f;
        [SerializeField] float maxPitch = 70f;

        [Header("Smoothing")]
        [SerializeField] float followSharpness = 20f;
        [SerializeField] float distanceRecoverSpeed = 6f;

        [Header("Collision")]
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] LayerMask collisionMask = ~0;

        float yaw;
        float pitch;
        float currentDistance;
        Vector3 pivot;

        void Start()
        {
            if (target == null)
            {
                var motor = FindAnyObjectByType<PlayerMotor>();
                if (motor != null) target = motor.transform;
            }
            if (input == null) input = FindAnyObjectByType<PlayerInputReader>();

            pitch = startPitch;
            currentDistance = distance;
            if (target != null)
            {
                yaw = target.eulerAngles.y;
                pivot = target.position + Vector3.up * pivotHeight;
            }
        }

        void LateUpdate()
        {
            if (target == null) return;

            if (input != null)
            {
                Vector2 look = input.ConsumeLookDegrees();
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }

            Vector3 desiredPivot = target.position + Vector3.up * pivotHeight;
            pivot = Vector3.Lerp(pivot, desiredPivot, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rotation * Vector3.back;

            float allowed = distance;
            if (Physics.SphereCast(pivot, collisionRadius, back, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(minDistance, hit.distance);

            // Snap in instantly (never show through a wall), ease back out.
            currentDistance = allowed < currentDistance
                ? allowed
                : Mathf.MoveTowards(currentDistance, allowed, distanceRecoverSpeed * Time.deltaTime);

            transform.SetPositionAndRotation(pivot + back * currentDistance, rotation);
        }
    }
}

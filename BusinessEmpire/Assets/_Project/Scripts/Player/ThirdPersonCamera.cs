using UnityEngine;
using UnityEngine.Rendering;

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

        [Header("Close-up")]
        [Tooltip("When the camera is pushed closer than this (e.g. back against a shelf), the character is hidden " +
                 "so the camera never shows the inside of the body. Its shadow stays visible.")]
        [SerializeField] float hideTargetDistance = 1.0f;

        [Header("Driving")]
        [SerializeField] float vehiclePivotHeight = 2.3f;
        [SerializeField] float vehicleDistance = 6.5f;
        [SerializeField] float vehiclePitch = 12f;
        [Tooltip("Seconds after the last look-drag before the camera swings back behind the car.")]
        [SerializeField] float vehicleRecenterDelay = 1.2f;

        Transform vehicle;
        float lastLookTime;
        readonly RaycastHit[] castHits = new RaycastHit[16];

        float yaw;
        float pitch;
        float currentDistance;
        Vector3 pivot;
        bool targetHidden;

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

        /// <summary>Follow a car instead of the player (higher and further back, swings behind it).</summary>
        public void SetVehicleTarget(Transform car)
        {
            vehicle = car;
            lastLookTime = -100f;
        }

        public void ClearVehicleTarget()
        {
            vehicle = null;
            if (target != null) yaw = target.eulerAngles.y;
        }

        void LateUpdate()
        {
            Transform follow = vehicle != null ? vehicle : target;
            if (follow == null) return;
            float height = vehicle != null ? vehiclePivotHeight : pivotHeight;
            float maxDistance = vehicle != null ? vehicleDistance : distance;

            if (input != null)
            {
                Vector2 look = input.ConsumeLookDegrees();
                if (look.sqrMagnitude > 0.0001f) lastLookTime = Time.unscaledTime;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }

            if (vehicle != null && Time.unscaledTime - lastLookTime > vehicleRecenterDelay)
            {
                float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, vehicle.eulerAngles.y, k);
                pitch = Mathf.Lerp(pitch, vehiclePitch, k);
            }

            Vector3 desiredPivot = follow.position + Vector3.up * height;
            pivot = Vector3.Lerp(pivot, desiredPivot, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rotation * Vector3.back;

            float allowed = maxDistance;
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, castHits, maxDistance, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = castHits[i];
                if (h.distance <= 0f || h.collider.transform.IsChildOf(follow)) continue; // never collide with the car itself
                allowed = Mathf.Min(allowed, Mathf.Max(minDistance, h.distance));
            }

            // Snap in instantly (never show through a wall), ease back out.
            currentDistance = allowed < currentDistance
                ? allowed
                : Mathf.MoveTowards(currentDistance, allowed, distanceRecoverSpeed * Time.deltaTime);

            transform.SetPositionAndRotation(pivot + back * currentDistance, rotation);

            if (vehicle == null) SetTargetHidden(currentDistance < hideTargetDistance);
        }

        void SetTargetHidden(bool hidden)
        {
            if (hidden == targetHidden) return;
            targetHidden = hidden;
            // Includes anything the player carries (it is parented to the player).
            foreach (var r in target.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}

using UnityEngine;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// Moves the player with a CharacterController, relative to where the camera faces.
    /// The character turns to face the direction it walks.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 3.6f;    // m/s, relaxed walk
        [SerializeField] float turnSpeed = 720f;    // deg/s
        [SerializeField] float gravity = -20f;      // m/s^2
        [SerializeField] Transform cameraTransform;
        [SerializeField] PlayerInputReader input;

        CharacterController controller;
        float verticalVelocity;

        /// <summary>Current horizontal speed in m/s (for animation later).</summary>
        public float CurrentSpeed { get; private set; }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null) input = GetComponent<PlayerInputReader>();
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            Vector2 move = input != null ? input.Move : Vector2.zero;

            Vector3 forward = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 direction = forward * move.y + right * move.x;

            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f; // keep snapped to the floor
            else verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = direction * moveSpeed;
            CurrentSpeed = velocity.magnitude;
            velocity.y = verticalVelocity;
            controller.Move(velocity * Time.deltaTime);
        }
    }
}

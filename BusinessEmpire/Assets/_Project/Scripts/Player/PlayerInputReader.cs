using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// Single place that reads player input.
    /// - Move:     WASD / arrow keys, gamepad left stick, on-screen joystick (it drives the virtual gamepad stick)
    /// - Look:     touch drag on the look area, or hold right mouse button and move the mouse
    /// - Interact: E key, gamepad south button, or the on-screen Interact button
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        [Tooltip("Degrees of camera turn per pixel of mouse movement.")]
        [SerializeField] float mouseLookScale = 0.12f;

        [Tooltip("Degrees of camera turn per pixel of touch drag, at 1080p. Scaled for other screen heights.")]
        [SerializeField] float touchLookScale = 0.18f;

        InputAction moveAction;
        InputAction mouseLookAction;
        InputAction mouseLookHoldAction;
        InputAction interactAction;
        Vector2 pendingTouchLook;

        /// <summary>Movement input, magnitude 0..1.</summary>
        public Vector2 Move { get; private set; }

        /// <summary>Settings key for the camera look sensitivity (1 = default).</summary>
        public const string LookSensitivityKey = "Settings.LookSensitivity";

        /// <summary>Multiplier for touch and mouse look (Phone > Settings).</summary>
        public float LookSensitivity { get; set; } = 1f;

        /// <summary>Raised on the frame the interact input is pressed.</summary>
        public event Action InteractPressed;

        void Awake()
        {
            moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");

            mouseLookAction = new InputAction("MouseLook", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            mouseLookHoldAction = new InputAction("MouseLookHold", InputActionType.Button, "<Mouse>/rightButton");

            interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonSouth");
        }

        void Start() => LookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(LookSensitivityKey, 1f), 0.4f, 2.5f);

        void OnEnable()
        {
            moveAction.Enable();
            mouseLookAction.Enable();
            mouseLookHoldAction.Enable();
            interactAction.Enable();
        }

        void OnDisable()
        {
            moveAction.Disable();
            mouseLookAction.Disable();
            mouseLookHoldAction.Disable();
            interactAction.Disable();
        }

        void OnDestroy()
        {
            moveAction.Dispose();
            mouseLookAction.Dispose();
            mouseLookHoldAction.Dispose();
            interactAction.Dispose();
        }

        void Update()
        {
            Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            if (interactAction.WasPressedThisFrame()) InteractPressed?.Invoke();
        }

        /// <summary>Called by the touch look area with the drag delta in pixels.</summary>
        public void AddTouchLook(Vector2 pixels) => pendingTouchLook += pixels;

        /// <summary>Returns the look change since last call, in degrees (x = yaw, y = pitch).</summary>
        public Vector2 ConsumeLookDegrees()
        {
            float screenScale = 1080f / Mathf.Max(Screen.height, 1);
            Vector2 degrees = pendingTouchLook * (touchLookScale * screenScale);
            pendingTouchLook = Vector2.zero;

            if (mouseLookHoldAction.IsPressed())
                degrees += mouseLookAction.ReadValue<Vector2>() * mouseLookScale;

            return degrees * LookSensitivity;
        }
    }
}

using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Audio
{
    /// <summary>Footsteps for the player: one step sound every stride while walking on the ground.</summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class FootstepAudio : MonoBehaviour
    {
        [SerializeField] float strideLength = 0.75f;   // metres per step
        [SerializeField, Range(0f, 1f)] float volume = 0.35f;

        PlayerMotor motor;
        CharacterController controller;
        float travelled;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            controller = GetComponent<CharacterController>();
        }

        void Update()
        {
            bool grounded = controller == null || controller.isGrounded;
            if (!grounded || motor.CurrentSpeed < 0.3f) { travelled = strideLength * 0.6f; return; } // first step comes quickly
            travelled += motor.CurrentSpeed * Time.deltaTime;
            if (travelled < strideLength) return;
            travelled = 0f;
            AudioManager.PlayAt(Sfx.Footstep, transform.position, volume);
        }
    }
}

using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Audio
{
    /// <summary>
    /// Quiet footsteps for customers, staff and diners (added automatically to every NavMeshAgent).
    /// Only people near the camera make a sound, and they use their own small voice pool,
    /// so a busy store never drowns out the till or the alerts.
    /// </summary>
    [DisallowMultipleComponent]
    public class NpcFootsteps : MonoBehaviour
    {
        const float Stride = 0.7f;
        const float HearingDistance = 14f;

        NavMeshAgent agent;
        float travelled;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            travelled = Random.Range(0f, Stride); // people don't step in sync
        }

        void Update()
        {
            if (agent == null || !agent.enabled) return;
            float speed = agent.velocity.magnitude;
            if (speed < 0.25f) return;
            travelled += speed * Time.deltaTime;
            if (travelled < Stride) return;
            travelled = 0f;
            AudioManager.NpcStep(transform.position, HearingDistance);
        }
    }
}

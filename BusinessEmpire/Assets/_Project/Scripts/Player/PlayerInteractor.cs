using System;
using BusinessEmpire.Core;
using UnityEngine;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// Finds the best Interactable in front of the player and uses it when Interact is pressed.
    /// With nothing to use but something carried, Interact drops the carried item.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] float reach = 1.0f;
        [SerializeField] float probeRadius = 0.9f;
        [SerializeField] LayerMask mask = ~0;
        [SerializeField] PlayerInputReader input;

        readonly Collider[] hits = new Collider[16];
        Interactable lastTarget;
        bool lastCarrying;

        public PlayerCarry Carry { get; private set; }
        public Interactable Target { get; private set; }

        /// <summary>True when pressing Interact would do something.</summary>
        public bool CanAct => Target != null || (Carry != null && Carry.IsCarrying);

        /// <summary>Label for the interact button.</summary>
        public string ActionLabel => Target != null ? Target.PromptFor(this) : (Carry != null && Carry.IsCarrying ? "Drop" : string.Empty);

        /// <summary>Raised when the target or carry state changes (UI listens to this).</summary>
        public event Action Changed;

        void Awake()
        {
            Carry = GetComponent<PlayerCarry>();
            if (input == null) input = GetComponent<PlayerInputReader>();
        }

        void OnEnable()  { if (input != null) input.InteractPressed += TryInteract; }
        void OnDisable() { if (input != null) input.InteractPressed -= TryInteract; }

        void Update()
        {
            Target = FindBestTarget();
            bool carrying = Carry != null && Carry.IsCarrying;
            if (Target != lastTarget || carrying != lastCarrying)
            {
                lastTarget = Target;
                lastCarrying = carrying;
                Changed?.Invoke();
            }
        }

        public void TryInteract()
        {
            if (Target != null) Target.Interact(this);
            else if (Carry != null && Carry.IsCarrying) Carry.Drop();
        }

        Vector3 ProbeCenter => transform.position + Vector3.up + transform.forward * (reach * 0.6f);

        Interactable FindBestTarget()
        {
            int count = Physics.OverlapSphereNonAlloc(ProbeCenter, probeRadius, hits, mask, QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i].GetComponentInParent<Interactable>();
                if (candidate == null || !candidate.CanInteract(this)) continue;

                Vector3 toCandidate = candidate.transform.position - transform.position;
                toCandidate.y = 0f;
                // Prefer close objects that are in front of the player.
                float score = toCandidate.magnitude - Vector3.Dot(transform.forward, toCandidate.normalized) * 0.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(ProbeCenter, probeRadius);
        }
    }
}

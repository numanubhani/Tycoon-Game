using BusinessEmpire.Core;
using UnityEngine;

namespace BusinessEmpire.Player
{
    /// <summary>
    /// An object the player can pick up and carry (product boxes for now).
    /// Expects its pivot at the bottom of the object.
    /// </summary>
    public class PickupItem : Interactable
    {
        [SerializeField] float heldHeightOffset = -0.15f;

        Transform originalParent;
        Collider[] colliders;

        public bool IsHeld { get; private set; }

        /// <summary>Set by an employee who is about to fetch this item, so nobody else takes it.</summary>
        public Object ReservedBy { get; set; }

        public override string Prompt => "Pick up";

        void Awake()
        {
            colliders = GetComponentsInChildren<Collider>(true);
            originalParent = transform.parent;
        }

        public override bool CanInteract(PlayerInteractor who) =>
            base.CanInteract(who) && !IsHeld && ReservedBy == null && who.Carry != null && !who.Carry.IsCarrying;

        public override void Interact(PlayerInteractor who) => who.Carry.TryPickUp(this);

        public virtual void AttachTo(Transform holdPoint)
        {
            IsHeld = true;
            BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.BoxPickup, transform.position, 0.8f);
            SetCollidersEnabled(false);
            transform.SetParent(holdPoint, false);
            transform.localPosition = new Vector3(0f, heldHeightOffset, 0f);
            transform.localRotation = Quaternion.identity;
        }

        public void Detach(Vector3 position, Quaternion rotation)
        {
            transform.SetParent(originalParent, true);
            transform.SetPositionAndRotation(position, rotation);
            SetCollidersEnabled(true);
            IsHeld = false;
            BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.BoxDrop, position, 0.8f);
        }

        void SetCollidersEnabled(bool value)
        {
            foreach (var c in colliders) c.enabled = value;
        }
    }
}

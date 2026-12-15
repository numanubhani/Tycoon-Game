using BusinessEmpire.Core;
using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>A spill or mess on the floor. Cleaners clean it; the player can too ("Clean").</summary>
    public class DirtSpot : Interactable
    {
        CleanlinessManager manager;

        /// <summary>Set by a cleaner who is on the way, so two cleaners don't pick the same spot.</summary>
        public Object ReservedBy { get; set; }

        public override string Prompt => "Clean";

        public void Init(CleanlinessManager owner) => manager = owner;

        public override bool CanInteract(PlayerInteractor who) => base.CanInteract(who) && ReservedBy == null;

        public override void Interact(PlayerInteractor who) => Clean();

        public void Clean()
        {
            BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.Mop, transform.position);
            if (manager != null) manager.Remove(this);
            Destroy(gameObject);
        }
    }
}

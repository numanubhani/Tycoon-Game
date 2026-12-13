using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Base class for anything the player can use with the Interact button
    /// (pick up a box, open a door, use a till...).
    /// Put it on the object's root; colliders can be on children.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [SerializeField] string prompt = "Use";

        /// <summary>Text shown on the interact button.</summary>
        public virtual string Prompt => prompt;

        /// <summary>Text for this player's interact button; can depend on what they carry.</summary>
        public virtual string PromptFor(PlayerInteractor who) => Prompt;

        /// <summary>Whether this player may interact with it right now.</summary>
        public virtual bool CanInteract(PlayerInteractor who) => isActiveAndEnabled;

        public abstract void Interact(PlayerInteractor who);
    }
}

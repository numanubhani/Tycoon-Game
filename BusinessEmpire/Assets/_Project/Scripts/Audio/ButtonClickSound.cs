using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BusinessEmpire.Audio
{
    /// <summary>Soft click when a UI button is pressed (added automatically by the AudioManager).</summary>
    [DisallowMultipleComponent]
    public class ButtonClickSound : MonoBehaviour, IPointerClickHandler
    {
        Button button;

        void Awake() => button = GetComponent<Button>();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (button != null && button.interactable && button.transition != Selectable.Transition.None)
                AudioManager.Play(Sfx.UiClick, 0.5f);
        }
    }
}

using BusinessEmpire.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Invisible screen area (right side) that turns the camera when the player drags a finger on it.
    /// Tracks one finger at a time so the joystick thumb doesn't interfere.
    /// </summary>
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const int NoPointer = int.MinValue;

        PlayerInputReader input;
        int activePointer = NoPointer;

        void Start() => input = FindAnyObjectByType<PlayerInputReader>();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointer == NoPointer) activePointer = eventData.pointerId;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer || input == null) return;
            input.AddTouchLook(eventData.delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointer) activePointer = NoPointer;
        }
    }
}

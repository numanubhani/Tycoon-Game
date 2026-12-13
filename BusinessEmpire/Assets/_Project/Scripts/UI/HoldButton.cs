using UnityEngine;
using UnityEngine.EventSystems;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// A touch button that reports whether it is being held down (gas and brake pedals).
    /// Multi-touch friendly: each finger is tracked by its pointer id.
    /// </summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        int pointerId = int.MinValue;

        public bool IsHeld => pointerId != int.MinValue;

        public void OnPointerDown(PointerEventData eventData) => pointerId = eventData.pointerId;

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId) pointerId = int.MinValue;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // A finger sliding off the pedal releases it (mouse leaving does too).
            if (eventData.pointerId == pointerId) pointerId = int.MinValue;
        }

        void OnDisable() => pointerId = int.MinValue;
    }
}

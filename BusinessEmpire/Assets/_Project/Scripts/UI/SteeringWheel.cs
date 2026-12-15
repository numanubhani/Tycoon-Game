using UnityEngine;
using UnityEngine.EventSystems;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// On-screen steering wheel: put a finger on it and turn it (up to 135 degrees each way).
    /// Let go and it springs back to the centre. Value is -1 (full left) .. +1 (full right).
    /// </summary>
    public class SteeringWheel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] float maxAngle = 135f;
        [SerializeField] float returnSpeed = 360f; // degrees per second back to centre

        RectTransform rect;
        float angle;        // positive = turned right (clockwise)
        float lastPointerAngle;
        int pointerId = int.MinValue;

        public float Value => Mathf.Clamp(angle / maxAngle, -1f, 1f);
        public bool IsHeld => pointerId != int.MinValue;

        void Awake() => rect = (RectTransform)transform;

        float PointerAngle(PointerEventData e)
        {
            Vector2 center = RectTransformUtility.WorldToScreenPoint(e.pressEventCamera, rect.position);
            Vector2 d = e.position - center;
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        public void OnPointerDown(PointerEventData e)
        {
            pointerId = e.pointerId;
            lastPointerAngle = PointerAngle(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            float a = PointerAngle(e);
            angle = Mathf.Clamp(angle - Mathf.DeltaAngle(lastPointerAngle, a), -maxAngle, maxAngle); // clockwise = right
            lastPointerAngle = a;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) pointerId = int.MinValue;
        }

        void OnDisable()
        {
            pointerId = int.MinValue;
            angle = 0f;
        }

        void Update()
        {
            if (!IsHeld) angle = Mathf.MoveTowards(angle, 0f, returnSpeed * Time.unscaledDeltaTime);
            rect.localEulerAngles = new Vector3(0f, 0f, -angle);
        }
    }
}

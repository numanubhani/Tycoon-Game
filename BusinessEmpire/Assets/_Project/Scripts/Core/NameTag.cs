using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>Small always-on label above a character (e.g. "Ayesha K. · Cashier"), facing the camera.</summary>
    public class NameTag : MonoBehaviour
    {
        [SerializeField] float height = 2.0f;

        TextMesh text;

        public void Set(string label, Color color)
        {
            if (text == null)
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var go = new GameObject("NameTag");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * height;
                text = go.AddComponent<TextMesh>();
                text.font = font;
                text.fontSize = 40;
                text.characterSize = 0.025f;
                text.anchor = TextAnchor.LowerCenter;
                text.alignment = TextAlignment.Center;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            text.text = label;
            text.color = color;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (text != null && cam != null) text.transform.rotation = Quaternion.LookRotation(text.transform.position - cam.transform.position);
        }
    }
}

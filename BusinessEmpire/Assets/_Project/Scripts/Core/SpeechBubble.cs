using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Short text above a character's head ("Where is the milk?") that faces the camera
    /// and hides itself after a few seconds. Creates its own TextMesh.
    /// </summary>
    public class SpeechBubble : MonoBehaviour
    {
        [SerializeField] float height = 2.25f;
        [SerializeField] Color color = new Color(1f, 0.95f, 0.55f);

        TextMesh text;
        float hideAt;

        void Awake()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("SpeechBubble");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * height;
            text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 48;
            text.characterSize = 0.035f;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            go.SetActive(false);
        }

        float lastTalk = -10f;

        public void Say(string message, float seconds = 2.5f)
        {
            text.text = message;
            text.gameObject.SetActive(true);
            if (Time.time - lastTalk > 1.2f)   // a little gibberish voice, not for every line
            {
                lastTalk = Time.time;
                BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.Talk, transform.position, 0.5f);
            }
            hideAt = Time.time + seconds;
        }

        void LateUpdate()
        {
            if (!text.gameObject.activeSelf) return;
            if (Time.time >= hideAt) { text.gameObject.SetActive(false); return; }
            var cam = Camera.main;
            if (cam != null) text.transform.rotation = Quaternion.LookRotation(text.transform.position - cam.transform.position);
        }
    }
}

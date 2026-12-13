using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Small FPS readout for device testing. Green at 55+, yellow at 30+, red below.
    /// </summary>
    public class FpsCounter : MonoBehaviour
    {
        [SerializeField] Text label;
        [SerializeField] float sampleSeconds = 0.5f;

        int frames;
        float elapsed;

        void Update()
        {
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < sampleSeconds || label == null) return;

            float fps = frames / elapsed;
            label.text = $"{fps:0} FPS";
            label.color = fps >= 55f ? Color.green : fps >= 30f ? Color.yellow : Color.red;
            frames = 0;
            elapsed = 0f;
        }
    }
}

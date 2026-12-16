using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Phone > Settings > Graphics: "High" turns on glow (bloom) and colour grading,
    /// "Low" turns them off for weaker phones. Saved on the device.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        public const string EffectsKey = "Settings.GraphicsEffects";

        public static bool EffectsOn => PlayerPrefs.GetInt(EffectsKey, 1) == 1;

        void Start() => Apply();

        public static void SetEffects(bool on)
        {
            PlayerPrefs.SetInt(EffectsKey, on ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        public static void Apply()
        {
            foreach (var cam in Camera.allCameras)
            {
                if (cam.targetTexture != null) continue; // CCTV feeds stay cheap
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = EffectsOn;
            }
        }
    }
}

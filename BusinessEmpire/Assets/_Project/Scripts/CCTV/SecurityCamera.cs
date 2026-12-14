using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BusinessEmpire.CCTV
{
    /// <summary>
    /// One CCTV camera in a business. Its Camera stays switched off; the CCTV manager turns it on
    /// only while someone watches it, rendering into a small texture a few times a second.
    /// </summary>
    public class SecurityCamera : MonoBehaviour
    {
        [SerializeField] string displayName = "Camera";
        [SerializeField] int order;
        [SerializeField] Camera feedCamera;

        public string DisplayName => displayName;
        public int Order => order;
        public Camera FeedCamera => feedCamera;

        void Awake()
        {
            if (feedCamera == null) feedCamera = GetComponentInChildren<Camera>(true);
            if (feedCamera == null) return;
            feedCamera.enabled = false;
            feedCamera.fieldOfView = 72f;
            feedCamera.nearClipPlane = 0.1f;
            feedCamera.farClipPlane = 45f;
            feedCamera.cullingMask &= ~(1 << 5); // no UI layer
            var data = feedCamera.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                // Cheap feed for phones: no shadows, no post-processing, no anti-aliasing.
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
            }
        }
    }
}

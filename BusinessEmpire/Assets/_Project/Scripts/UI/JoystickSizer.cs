using System;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Scales the on-screen joystick by the player's saved preference.
    /// The future Settings screen only needs to call JoystickSizer.SetScale(value).
    /// </summary>
    [AutoStaticsCleanup]
    public partial class JoystickSizer : MonoBehaviour
    {
        public const string PrefsKey = "Settings.JoystickScale";
        public const float DefaultScale = 1f;
        public const float MinScale = 0.7f;
        public const float MaxScale = 1.5f;

        static event Action<float> ScaleChanged;

        /// <summary>Current saved joystick scale (1 = default size).</summary>
        public static float CurrentScale => Mathf.Clamp(PlayerPrefs.GetFloat(PrefsKey, DefaultScale), MinScale, MaxScale);

        /// <summary>Save a new joystick scale and apply it immediately.</summary>
        public static void SetScale(float scale)
        {
            scale = Mathf.Clamp(scale, MinScale, MaxScale);
            PlayerPrefs.SetFloat(PrefsKey, scale);
            PlayerPrefs.Save();
            ScaleChanged?.Invoke(scale);
        }

        void OnEnable()
        {
            ScaleChanged += Apply;
            Apply(CurrentScale);
        }

        void OnDisable() => ScaleChanged -= Apply;

        void Apply(float scale) => transform.localScale = Vector3.one * scale;
    }
}

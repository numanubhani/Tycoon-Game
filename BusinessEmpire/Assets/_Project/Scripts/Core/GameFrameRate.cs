using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Sets the target frame rate once when the game starts.
    /// Android defaults to 30 fps; we target 60 and measure with the FPS counter.
    /// Also keeps the game running in the editor when its window is not focused.
    /// </summary>
    public static class GameFrameRate
    {
        public const int Target = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Target;
            // Keep simulating when the Unity editor window loses focus (ignored on phones).
            Application.runInBackground = true;
        }
    }
}

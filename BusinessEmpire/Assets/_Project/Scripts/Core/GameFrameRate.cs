using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Sets the target frame rate once when the game starts.
    /// Android defaults to 30 fps; we target 60 and measure with the FPS counter.
    /// </summary>
    public static class GameFrameRate
    {
        public const int Target = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Target;
        }
    }
}

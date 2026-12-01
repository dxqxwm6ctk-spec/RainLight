using UnityEngine;

namespace Tiny
{
    /// <summary>
    /// Ensures mobile-friendly frame pacing and LOD selection from the very first frame,
    /// including scenes like TinyFarmIntro that don't have a TinyGame controller.
    /// </summary>
    public static class TinyRuntimeBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            if (Application.isMobilePlatform)
                QualitySettings.lodBias = 0.7f;
        }
    }
}

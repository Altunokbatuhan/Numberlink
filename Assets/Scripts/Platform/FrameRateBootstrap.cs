using UnityEngine;

namespace NumberLink.Platform
{
    /// Mobilde varsayılan 30 FPS yerine 60 FPS hedefler.
    /// Android/iOS'ta QualitySettings.vSyncCount göz ardı edildiği için
    /// kare hızı yalnızca Application.targetFrameRate ile ayarlanabilir.
    internal static class FrameRateBootstrap
    {
        private const int TargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = TargetFps;
        }
    }
}

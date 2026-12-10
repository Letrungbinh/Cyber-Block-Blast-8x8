using UnityEngine;

namespace CyberBlockBlast.Core
{
    /// <summary>
    /// Applies Unity WebGL runtime frame pacing defaults on browser startup:
    /// lets the browser's <c>requestAnimationFrame</c> drive frame rate (<c>targetFrameRate = -1</c>,
    /// <c>vSyncCount = 0</c>) to prevent erratic timing and Safari stutter.
    /// </summary>
    public static class WebGLRuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyWebGLFramePacing()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
#endif
        }
    }
}

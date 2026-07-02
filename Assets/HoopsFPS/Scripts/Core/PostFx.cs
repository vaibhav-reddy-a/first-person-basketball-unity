using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// URP post-processing (bloom + vignette + ACES tonemapping), compiled
    /// only when the project actually has URP. To enable: use a URP project
    /// (Universal 3D template) and add HOOPS_URP to Project Settings >
    /// Player > Scripting Define Symbols. Without the define this is a no-op,
    /// so the same code compiles on Built-in.
    /// </summary>
    public static class PostFx
    {
#if HOOPS_URP
        public static void TrySetup(Camera cam)
        {
            var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (camData == null)
                camData = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            var volGo = new GameObject("PostFX");
            var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>();
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>();
            vig.intensity.Override(0.22f);
            var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>();
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
            vol.profile = profile;
        }
#else
        public static void TrySetup(Camera cam) { }
#endif
    }
}

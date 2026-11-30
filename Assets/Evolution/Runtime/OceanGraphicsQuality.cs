using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Evolution.Runtime
{
    internal static class OceanGraphicsQuality
    {
        const string Preference = "OceanGraphics.Performance";
        const float PerformanceScale = .5f;
        static UniversalRenderPipelineAsset source, reduced;
        static RenderPipelineAsset previousOverride;

        public static bool Available => source && source.renderScale > PerformanceScale;
        public static bool PerformanceMode => reduced && QualitySettings.renderPipeline == reduced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-evolution-visual-preview") >= 0) return;
            source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!Available) return;
            previousOverride = QualitySettings.renderPipeline;
            Application.quitting += Release;
            string device = SystemInfo.graphicsDeviceName ?? string.Empty;
            bool software = device.IndexOf("llvmpipe", StringComparison.OrdinalIgnoreCase) >= 0
                || device.IndexOf("softpipe", StringComparison.OrdinalIgnoreCase) >= 0
                || device.IndexOf("SwiftShader", StringComparison.OrdinalIgnoreCase) >= 0
                || device.IndexOf("Microsoft Basic Render", StringComparison.OrdinalIgnoreCase) >= 0;
            Apply(PlayerPrefs.GetInt(Preference, software ? 1 : 0) == 1);
        }

        public static void Toggle()
        {
            if (!Available) return;
            bool enable = !PerformanceMode;
            Apply(enable);
            PlayerPrefs.SetInt(Preference, enable ? 1 : 0);
            PlayerPrefs.Save();
        }

        static void Apply(bool enable)
        {
            Shader.SetGlobalFloat("_OceanPerformanceMode", enable ? 1f : 0f);
            if (!enable) {
                if (PerformanceMode) QualitySettings.renderPipeline = previousOverride;
                return;
            }

            if (!reduced) {
                // The shared asset stays untouched and the overlay keeps its screen resolution.
                reduced = UnityEngine.Object.Instantiate(source);
                reduced.hideFlags = HideFlags.HideAndDontSave;
                reduced.renderScale = PerformanceScale;
            }
            QualitySettings.renderPipeline = reduced;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Release()
        {
            Application.quitting -= Release;
            Shader.SetGlobalFloat("_OceanPerformanceMode", 0f);
            if (PerformanceMode) QualitySettings.renderPipeline = previousOverride;
            if (reduced) UnityEngine.Object.Destroy(reduced);
            source = reduced = null;
            previousOverride = null;
        }
    }
}

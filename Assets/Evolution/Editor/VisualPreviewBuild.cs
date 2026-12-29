using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Evolution.Editor
{
    // Builds the enabled gameplay scenes for Linux verification.
    public static class VisualPreviewBuild
    {
        public static void Build()
        {
            if (UnityEngine.Application.unityVersion != "6000.6.9f1")
                throw new BuildFailedException("Linux verification requires Unity 6000.6.9f1.");
            PrototypeSetup.CreatePrototype();
            ConfigurePlayerGraphics();
            var arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, "-customBuildPath");
            if (index < 0 || index + 1 >= arguments.Length)
                throw new BuildFailedException("Missing -customBuildPath.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length != 1 || scenes[0] != "Assets/Evolution/Scenes/CellPrototype.unity")
                throw new BuildFailedException("Linux player must contain only the main simulation scene.");

            PlayerSettings.productName = "EVOLUTION_BUILD_TMP_20261124";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = arguments[index + 1],
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Linux player build failed.");
        }

        // Keep runtime-instanced shader variants through build stripping on every desktop target.
        internal static void ConfigurePlayerInstancing()
        {
            var graphics = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings());
            var instancing = graphics.FindProperty("m_InstancingStripping") ?? graphics.FindProperty("m_InstancingVariants");
            if (instancing == null)
                throw new BuildFailedException("Cannot locate Unity instancing stripping settings.");
            int keepAll = Array.FindIndex(instancing.enumDisplayNames,
                name => name.Replace(" ", "").Equals("KeepAll", StringComparison.OrdinalIgnoreCase));
            if (keepAll < 0)
                throw new BuildFailedException("Cannot locate Keep All instancing option: " + string.Join(", ", instancing.enumDisplayNames));
            instancing.enumValueIndex = keepAll;
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        // Linux CI uses a software OpenGL context; Windows keeps its project-default graphics APIs.
        internal static void ConfigurePlayerGraphics()
        {
            ConfigurePlayerInstancing();
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore });
        }
    }
}
using System;
using System.IO;
using System.Linq;
using Evolution.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Evolution.Editor
{
    public static class LocalWindowsPackage
    {
        public static void Build()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException("Windows x64 build module is unavailable.");

            PrototypeSetup.CreatePrototype();
            VisualPreviewBuild.ConfigurePlayerGraphics();
            PlayerSettings.companyName = "Evolution";
            PlayerSettings.productName = "Evolution";
            PlayerSettings.bundleVersion = "0.9";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;

            // One simulation scene only. 3D is a camera mode for inspecting the selected cell.
            var scenes = new[] { "Assets/Evolution/Scenes/CellPrototype.unity" };
            ValidateWindowsScene(scenes[0], "Evolution Simulation");
            AssetDatabase.SaveAssets();

            var args = Environment.GetCommandLineArgs();
            int outputIndex = Array.IndexOf(args, "-evolutionOutput");
            if (outputIndex < 0 || outputIndex + 1 >= args.Length)
                throw new BuildFailedException("Windows output path is missing.");
            string outputPath = args[outputIndex + 1];

            // Opt-in provenance for the existing morphology evidence format.
            string sourceCommit = null, sourceTree = null;
            if (Array.IndexOf(args, "-evolutionCaptureProvenance") >= 0) {
                sourceCommit = GitObject("HEAD");
                sourceTree = GitObject("HEAD^{tree}");
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes, locationPathName = outputPath, target = target, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows build failed: " + report.summary.result);

            var missing = report.steps.SelectMany(step => step.messages).FirstOrDefault(message =>
                message.content != null &&
                (message.content.Contains("missing or no valid script") || message.content.Contains("referenced script")));
            if (missing.content != null)
                throw new BuildFailedException("Build contains a missing script: " + missing.content);

            string initializerPath = Path.Combine(Path.GetDirectoryName(outputPath),
                Path.GetFileNameWithoutExtension(outputPath) + "_Data", "RuntimeInitializeOnLoads.json");
            if (!File.Exists(initializerPath) ||
                !File.ReadAllText(initializerPath).Contains("EvolutionPlayerBootstrap"))
                throw new BuildFailedException("EvolutionPlayerBootstrap was not included in the Windows player.");

            if (sourceCommit != null) {
                string dataDirectory = Path.GetDirectoryName(initializerPath);
                File.WriteAllText(Path.Combine(dataDirectory, "morphology-source.json"),
                    JsonUtility.ToJson(new MorphologySource { sourceCommit = sourceCommit, sourceTree = sourceTree }));
            }

            Debug.Log("EVOLUTION_WINDOWS_BUILD_VALIDATED " + report.summary.totalSize + " bytes; single simulation scene; bootstrap registered.");
        }

        [Serializable]
        sealed class MorphologySource
        {
            public string sourceCommit, sourceTree;
        }

        static string GitObject(string revision)
        {
            using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                FileName = "git", Arguments = "rev-parse " + revision,
                WorkingDirectory = Path.GetDirectoryName(Application.dataPath),
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
            });
            string value = git.StandardOutput.ReadToEnd().Trim();
            git.WaitForExit();
            if (git.ExitCode != 0 || !System.Text.RegularExpressions.Regex.IsMatch(value, "^[0-9a-f]{40}$"))
                throw new BuildFailedException("Cannot record morphology build source: " + revision);
            return value;
        }

        static void ValidateWindowsScene(string path, string objectName)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().SingleOrDefault(obj => obj.name == objectName);
            if (root == null)
                throw new BuildFailedException("Windows scene root is missing: " + path);

            int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root);
            if (missingCount != 0)
                throw new BuildFailedException("Windows scene contains missing scripts: " + path);
            if (typeof(EvolutionRunner) == null || typeof(EvolutionPlayerBootstrap) == null)
                throw new BuildFailedException("Evolution runtime bootstrap types are unavailable.");

            Debug.Log("EVOLUTION_SCENE_BOOTSTRAP_VALIDATED " + path);
        }
    }
}
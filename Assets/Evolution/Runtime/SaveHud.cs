using System;
using System.IO;
using System.Threading.Tasks;
using Evolution.Core;
using UnityEngine;

namespace Evolution.Runtime
{
    // Finds the saved world at the start and keeps saving the current one. Files are handled by WorldFile.
    public sealed partial class EvolutionRunner
    {
        const float AutosaveSeconds = 60;
        // Automated runs must neither open nor replace the player's world.
        internal static bool SavesAllowed { get; set; } = true;
        bool savesOn;
        Simulation offeredWorld;
        uint offeredSeed;
        float nextAutosave;
        long savedTick = -1;
        Task<string> saving;
        string saveError;
        static string SavePath => Path.Combine(Application.persistentDataPath, "world.save");
        static bool AutomatedRun()
        {
            if (Application.isBatchMode) return true;
            foreach (string argument in Environment.GetCommandLineArgs())
                if (argument == "-evolution-no-saves" || argument == "-evolution-soak" || argument == "-evolution-interface-tour" || argument == "-evolution-morphology-preview" || argument == "-runTests") return true;
            return false;
        }
        void StartSaves()
        {
            savesOn = SavesAllowed && !DirectControl && !AutomatedRun();
            nextAutosave = Time.unscaledTime + AutosaveSeconds;
            if (!savesOn) return;
            CopyEarlierSave();
            offeredWorld = WorldFile.TryRead(SavePath, out offeredSeed);
        }
        // Builds before 0.9 had a temporary name and so another data folder. Its world is copied once and left in place.
        static void CopyEarlierSave()
        {
            try {
                string root = Path.GetDirectoryName(Path.GetDirectoryName(Application.persistentDataPath));
                if (root == null) return;
                string earlier = Path.Combine(root, "DefaultCompany", "EVOLUTION_BUILD_TMP_20261124", "world.save");
                if (!File.Exists(SavePath) && File.Exists(earlier)) File.Copy(earlier, SavePath);
            } catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { Debug.LogWarning("The earlier world was not copied: " + error.Message); }
        }
        void ContinueWorld()
        {
            Seed = unchecked((int)offeredSeed);
            activeSettings = offeredWorld.Config; simulation = offeredWorld; offeredWorld = null;
            savedTick = simulation.Tick;
            ShowWorld();
        }
        void BeginNewWorld()
        {
            offeredWorld = null;
            Seed = UnityEngine.Random.Range(1, int.MaxValue);
            ResetWorld();
        }
        void Autosave()
        {
            if (saving != null && saving.IsCompleted) { saveError = saving.Result; saving = null; }
            if (!savesOn || !worldStarted || saving != null || Time.unscaledTime < nextAutosave) return;
            nextAutosave = Time.unscaledTime + AutosaveSeconds;
            // An empty ocean never replaces the last living one.
            if (simulation.Count == 0 || simulation.Tick == savedTick) return;
            byte[] bytes = WorldSave.Write(simulation, unchecked((uint)Seed)); string path = SavePath;
            savedTick = simulation.Tick;
            saving = Task.Run(() => WriteWorld(path, bytes));
        }
        static string WriteWorld(string path, byte[] bytes)
        {
            try { WorldFile.Write(path, bytes); return null; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return error.Message; }
        }
        void OnApplicationQuit()
        {
            saving?.Wait();
            if (savesOn && worldStarted && simulation != null && simulation.Count > 0)
                WriteWorld(SavePath, WorldSave.Write(simulation, unchecked((uint)Seed)));
        }
    }
}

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
                if (argument == "-evolution-no-saves" || argument == "-evolution-soak" || argument == "-evolution-morphology-preview" || argument == "-runTests") return true;
            return false;
        }
        void StartSaves()
        {
            savesOn = SavesAllowed && !DirectControl && !AutomatedRun();
            nextAutosave = Time.unscaledTime + AutosaveSeconds;
            if (savesOn) offeredWorld = WorldFile.TryRead(SavePath, out offeredSeed);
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

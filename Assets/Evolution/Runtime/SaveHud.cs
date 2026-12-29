using System;
using System.IO;
using System.Threading.Tasks;
using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // Offers the saved world at the start and keeps saving the current one. Files are handled by WorldFile.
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
        bool ChoosingWorld => offeredWorld != null;
        static string SavePath => Path.Combine(Application.persistentDataPath, "world.save");
        static bool AutomatedRun()
        {
            if (Application.isBatchMode) return true;
            foreach (string argument in Environment.GetCommandLineArgs())
                if (argument == "-evolution-no-saves" || argument == "-evolution-morphology-preview" || argument == "-runTests") return true;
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
            if (!savesOn || ChoosingWorld || saving != null || Time.unscaledTime < nextAutosave) return;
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
            if (savesOn && !ChoosingWorld && simulation != null && simulation.Count > 0)
                WriteWorld(SavePath, WorldSave.Write(simulation, unchecked((uint)Seed)));
        }
        void DrawWorldChoice()
        {
            GUILayout.BeginArea(new Rect(UiWidth * .5f - 220, UiHeight * .5f - 130, 440, 260), panelStyle);
            GUILayout.Label(GameText.Get(TextKey.Title), titleStyle);
            int minutes = (int)(offeredWorld.Tick * offeredWorld.StepSeconds / 60);
            GUILayout.Label(GameText.Format(TextKey.SavedWorld, minutes, GameText.Count(offeredWorld.Count, TextKey.CellForms)));
            GUILayout.FlexibleSpace();
            bool resume = GUILayout.Button(GameText.Get(TextKey.ContinueWorld), GUILayout.Height(48));
            bool fresh = GUILayout.Button(GameText.Get(TextKey.NewWorld));
            GUILayout.Label(GameText.Get(TextKey.NewWorldWarning), hintStyle);
            GUILayout.EndArea();
            if (resume) ContinueWorld();
            else if (fresh) BeginNewWorld();
        }
    }
}

using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Evolution.Core;
using UnityEngine;

namespace Evolution.Runtime
{
    // Photographs every panel of the built game over a world that has really lived for a while:
    // -evolution-interface-tour <folder> <world minutes>. The player's world is not touched.
    public sealed partial class EvolutionRunner
    {
        void StartInterfaceTour()
        {
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-evolution-interface-tour");
            if (at < 0) return;
            if (at + 2 >= args.Length || !int.TryParse(args[at + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) || minutes < 1) {
                Debug.LogError("Interface tour: expected -evolution-interface-tour <folder> <world minutes>."); Application.Quit(1); return;
            }
            Application.runInBackground = true;
            Application.logMessageReceived += CountSoakErrors;
            StartCoroutine(InterfaceTour(args[at + 1], minutes));
        }
        IEnumerator InterfaceTour(string folder, int minutes)
        {
            Directory.CreateDirectory(folder);
            SoundVolume = MusicVolume = 0; IsPaused = true;
            OpenMenu(); yield return Photograph(folder, "ui-01-menu");
            menuSettings = true; yield return Photograph(folder, "ui-02-settings");
            CloseMenu(); IsPaused = true;
            long target = (long)(minutes * 60 / activeSettings.StepSeconds);
            while (simulation.Tick < target && simulation.Count > 0) {
                for (int i = 0; i < 100; i++) { organismRenderer.Capture(simulation); simulation.Step(); }
                organismRenderer.ObserveTick(simulation);
                yield return null;
            }
            if (simulation.Count == 0) { Debug.LogError("Interface tour: the world died out."); Application.Quit(1); yield break; }
            yield return Photograph(folder, "ui-03-world");
            // The card of a hunter if there is one: it has the most to tell.
            int chosen = 0;
            for (int i = 1; i < simulation.Count; i++) if (simulation.GetCell(i).Genes.Predation > simulation.GetCell(chosen).Genes.Predation) chosen = i;
            simulation.ChooseFavourite(simulation.GetCell(chosen).SpeciesId); SelectCell(simulation.GetCell(chosen).Id); FocusSelected(false);
            yield return Photograph(folder, "ui-04-card");
            showSelectionDetails = true; yield return Photograph(folder, "ui-05-details");
            ClearSelection(); rig.Overview();
            showJournal = true; yield return null; environmentScroll.y = 10000; yield return Photograph(folder, "ui-06-journal");
            showJournal = false; environmentScroll.y = 0;
            treeOpen = true; yield return Photograph(folder, "ui-07-tree-living");
            treeEverybody = true; yield return Photograph(folder, "ui-08-tree-everybody");
            treeOpen = false;
            hint = 0; yield return Photograph(folder, "ui-09-hint");
            StartCinema(); yield return new WaitForSecondsRealtime(4); yield return Photograph(folder, "ui-10-cinema"); StopCinema();
            memoryOpen = true; yield return Photograph(folder, "ui-11-memory"); memoryOpen = false;
            StartStory(); yield return new WaitForSecondsRealtime(3); yield return Photograph(folder, "ui-12-story"); StopCinema();
            Debug.Log("EVOLUTION_INTERFACE_TOUR_FINISHED errors=" + soakErrors);
            Application.Quit(soakErrors == 0 ? 0 : 1);
        }
        static IEnumerator Photograph(string folder, string name)
        {
            // Panels measure themselves in one frame and settle in the next; the camera needs a moment to arrive.
            yield return new WaitForSecondsRealtime(1.5f);
            yield return null; yield return null;
            string file = Path.Combine(folder, name + ".png");
            ScreenCapture.CaptureScreenshot(file);
            for (float until = Time.realtimeSinceStartup + 10; !File.Exists(file) && Time.realtimeSinceStartup < until;) yield return null;
            if (!File.Exists(file)) Debug.LogError("Interface tour: no picture " + name);
            yield return null;
        }
    }
}

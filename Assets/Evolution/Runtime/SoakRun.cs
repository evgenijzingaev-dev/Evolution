using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Evolution.Core;
using UnityEngine;
using UnityEngine.Profiling;

namespace Evolution.Runtime
{
    // A long unattended run of the built game: -evolution-soak <world minutes> <report file>.
    // It plays at x10 and writes the real frame rate, speed and memory once a real minute. The player's world is not touched.
    public sealed partial class EvolutionRunner
    {
        int soakErrors;
        void StartSoak()
        {
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-evolution-soak");
            if (at < 0) return;
            if (at + 2 >= args.Length || !int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) || minutes < 1) {
                Debug.LogError("Soak: expected -evolution-soak <world minutes> <report file>."); Application.Quit(1); return;
            }
            Application.runInBackground = true;
            Application.logMessageReceived += CountSoakErrors;
            StartCoroutine(Soak(minutes, args[at + 2]));
        }
        void CountSoakErrors(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) soakErrors++;
        }
        IEnumerator Soak(int minutes, string path)
        {
            SetSpeed(10);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, "real_s,world_min,cells,world_seconds_per_second,fps,worst_frame_ms,managed_mb,unity_mb,depths_open,floor_open,errors\n");
            // Loading is not part of the measurement.
            yield return new WaitForSecondsRealtime(5);
            float began = Time.realtimeSinceStartup, reported = began, worst = 0; int frames = 0; long tick = simulation.Tick;
            long target = (long)(minutes * 60 / activeSettings.StepSeconds);
            while (true) {
                yield return null;
                frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                bool finished = simulation.Tick >= target || simulation.Count == 0;
                float now = Time.realtimeSinceStartup, passed = now - reported;
                if (passed < 60 && !finished) continue;
                File.AppendAllText(path, string.Format(CultureInfo.InvariantCulture, "{0:F0},{1:F1},{2},{3:F2},{4:F1},{5:F0},{6:F1},{7:F1},{8},{9},{10}\n",
                    now - began, simulation.Tick * activeSettings.StepSeconds / 60, simulation.Count, (simulation.Tick - tick) * activeSettings.StepSeconds / passed,
                    frames / passed, worst * 1000, GC.GetTotalMemory(false) / 1048576f, Profiler.GetTotalAllocatedMemoryLong() / 1048576f,
                    simulation.Regions[WorldRegion.Depths].Open, simulation.Regions[WorldRegion.OrganicFloor].Open, soakErrors));
                reported = now; frames = 0; worst = 0; tick = simulation.Tick;
                if (finished) break;
            }
            Debug.Log("EVOLUTION_SOAK_FINISHED errors=" + soakErrors);
            Application.Quit(soakErrors == 0 && simulation.Count > 0 ? 0 : 1);
        }
    }
}

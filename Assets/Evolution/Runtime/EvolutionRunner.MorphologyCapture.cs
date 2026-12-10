using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using Evolution.Core;
using UnityEngine;

namespace Evolution.Runtime
{
    public sealed partial class EvolutionRunner
    {
        [Serializable]
        sealed class MorphologySource
        {
            public string sourceCommit, sourceTree, commit;
            public MorphologyFrame[] frames;
        }

        [Serializable]
        struct MorphologyFrame
        {
            public string file, family;
            public int id, pickOwner;
            public long tick;
        }

        void StartMorphologyCapture()
        {
            var args = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args, "-evolution-morphology-preview");
            if (option < 0) return;
            if (Application.platform != RuntimePlatform.WindowsPlayer || option + 1 >= args.Length) {
                Debug.LogError("Morphology capture requires a Windows Player and an output directory.");
                Application.Quit(1);
                return;
            }
            StartCoroutine(CaptureMorphology(args[option + 1]));
        }

        IEnumerator CaptureMorphology(string directory)
        {
            IsPaused = true;
            HudVisible = false;
            SoundVolume = 0;
            var families = new[] { "Amoeba", "Ciliate", "Rod" };
            var subjects = new Cell[families.Length];
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                int form = OrganismRenderer.IsAmoeba(cell) ? 0 : OrganismRenderer.IsCiliate(cell) ? 1
                    : OrganismRenderer.IsRod(cell) ? 2 : -1;
                if (form >= 0 && subjects[form].Id == 0) subjects[form] = cell;
            }

            MorphologySource source;
            try {
                source = JsonUtility.FromJson<MorphologySource>(
                    File.ReadAllText(Path.Combine(Application.dataPath, "morphology-source.json")));
                if (source == null || !Regex.IsMatch(source.sourceCommit ?? "", "^[0-9a-f]{40}$")
                    || !Regex.IsMatch(source.sourceTree ?? "", "^[0-9a-f]{40}$"))
                    throw new InvalidDataException("Missing source commit or tree.");
                for (int i = 0; i < subjects.Length; i++)
                    if (subjects[i].Id == 0) throw new InvalidDataException("Missing live form: " + families[i]);
                if (Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length != 0)
                    throw new IOException("Capture directory must be empty.");
                Directory.CreateDirectory(directory);
            } catch (Exception error) {
                Debug.LogError(error.Message);
                Application.Quit(1);
                yield break;
            }

            source.commit = source.sourceCommit;
            source.frames = new MorphologyFrame[subjects.Length * 2];
            long captureTick = simulation.Tick;
            for (int i = 0; i < subjects.Length; i++) {
                var cell = subjects[i];
                SelectCell(cell.Id);
                rig.FrameCapture(organismRenderer.Position(cell));
                for (int mode = 0; mode < 2; mode++) {
                    if (mode == 1 && !InspectSelected()) {
                        Application.Quit(1);
                        yield break;
                    }
                    yield return new WaitForEndOfFrame();
                    Vector3 screen = view.WorldToScreenPoint(rig.NearestImage(organismRenderer.Position(cell)));
                    int picked = Pick(new Vector2(screen.x, screen.y));
                    if (simulation.Tick != captureTick || picked != cell.Id || IsInspecting != (mode == 1)) {
                        Debug.LogError("Morphology capture did not retain the expected live subject or camera.");
                        Application.Quit(1);
                        yield break;
                    }
                    string file = $"{i + 1:D2}-{families[i].ToLowerInvariant()}-{(mode == 0 ? "overview" : "microscope")}.png";
                    var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
                    try {
                        File.WriteAllBytes(Path.Combine(directory, file), screenshot.EncodeToPNG());
                    } finally {
                        Destroy(screenshot);
                    }
                    source.frames[i * 2 + mode] = new MorphologyFrame {
                        file = file, family = families[i], id = cell.Id, pickOwner = picked, tick = simulation.Tick
                    };
                    // Allow the next camera pose to render in a new frame.
                    yield return null;
                }
                CloseInspection();
            }
            File.WriteAllText(Path.Combine(directory, "morphology.json"), JsonUtility.ToJson(source, true));
            Application.Quit(0);
        }
    }
}

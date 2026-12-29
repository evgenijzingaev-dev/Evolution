using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Evolution.Core;
using Evolution.Presentation;
using UnityEngine;

namespace Evolution.Runtime
{
    public sealed partial class EvolutionRunner
    {
        [Serializable] sealed class MorphologyFrame
        {
            public string file, family;
            public int id, visibleBodies, population, pickOwner, colonyCells, colonyId;
            public float largestBondGapDegrees;
            public long tick;
        }

        [Serializable] sealed class MorphologyEvidence
        {
            public string commit, sourceCommit, sourceTree;
            public int seed, width, height, overviewFamilies;
            public float liveFrameMsP95;
            public MorphologyFrame[] frames;
        }

        // LocalWindowsPackage can embed this file, so a downloaded player still knows its source.
        [Serializable] sealed class MorphologySource
        {
            public string sourceCommit = "", sourceTree = "";
        }

        static MorphologySource ReadMorphologySource()
        {
            var source = new MorphologySource();
            string file = Path.Combine(Application.dataPath, "morphology-source.json");
            if (File.Exists(file)) source = JsonUtility.FromJson<MorphologySource>(File.ReadAllText(file)) ?? source;
            string commit = Environment.GetEnvironmentVariable("EVOLUTION_BUILD_COMMIT");
            string tree = Environment.GetEnvironmentVariable("EVOLUTION_BUILD_TREE");
            if (!string.IsNullOrEmpty(commit)) source.sourceCommit = commit;
            if (!string.IsNullOrEmpty(tree)) source.sourceTree = tree;
            return source;
        }

        void StartMorphologyCapture()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-evolution-morphology-preview");
            if (index < 0) return;
            if (index + 1 == args.Length) {
                Debug.LogError("Visual Preview: missing morphology capture destination.");
                Application.Quit(1);
                return;
            }
            bool morphologyOnly = Array.IndexOf(args, "-evolution-morphology-only") >= 0;
            StartCoroutine(CaptureMorphology(args[index + 1], morphologyOnly));
        }

        IEnumerator CaptureMorphology(string directory, bool morphologyOnly)
        {
            Directory.CreateDirectory(directory);
            IsPaused = true;
            HudVisible = false;
            SoundVolume = MusicVolume = 0;
            var examples = new SortedDictionary<MorphologyFamily, Cell>();
            var scores = new Dictionary<MorphologyFamily, float>();
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                var family = CellMorphology.Describe(cell.Genes).Family;
                float score = cell.Genes.Size;
                for (int j = 0; j < simulation.Count; j++) {
                    if (i == j) continue;
                    var other = simulation.GetCell(j);
                    float dx = Observation.PeriodicDelta(cell.X - other.X, simulation.WorldSize);
                    float dz = Observation.PeriodicDelta(cell.Z - other.Z, simulation.WorldSize);
                    if (dx * dx + dz * dz < 4) score -= 2;
                }
                if (scores.TryGetValue(family, out float high) && score <= high) continue;
                examples[family] = cell;
                scores[family] = score;
            }
            if (examples.Count != (int)MorphologyFamily.Coccus + 1) {
                Debug.LogError("Visual Preview: missing morphology family in the live population.");
                Application.Quit(1);
                yield break;
            }

            var frames = new List<MorphologyFrame>();
            // Cells are photographed wherever they live, including the regions that are still closed.
            ocean.ShowVeil = false;
            // Find a dense area that already has different organisms in the live world.
            yield return null;
            ViewDiversity(out Vector3 focus);
            // Framing should work without window focus or a minimum render frame rate.
            rig.FrameImmediately(focus, 18);
            yield return null;
            int overviewFamilies = FamiliesInView();
            if (overviewFamilies < 5) {
                Debug.LogError("Visual Preview: fewer than five morphology families in the overview.");
                Application.Quit(1);
                yield break;
            }
            yield return CaptureMorphologyFrame(directory, "01-ocean.png", default, frames);
            foreach (var pair in examples) {
                var cell = pair.Value;
                string family = pair.Key.ToString().ToLowerInvariant();
                string prefix = ((int)pair.Key + 2).ToString("00");
                SelectCell(cell.Id);
                rig.FrameImmediately(organismRenderer.InspectionPoint(cell), 3.9f);
                yield return null;
                yield return CaptureMorphologyFrame(directory, prefix + "-" + family + "-overview.png", cell, frames);
                if (!InspectSelected()) {
                    Debug.LogError("Visual Preview: could not enter the live-cell microscope.");
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
                yield return CaptureMorphologyFrame(directory, prefix + "-" + family + "-microscope.png", cell, frames);
                CloseInspection();
            }

            if (!morphologyOnly) {
                // Balance changes move this moment (tick 197 for seed 42 now). Stop as soon as it comes.
                for (int i = 0; i < 1200 && simulation.LargestColony < 4; i++) {
                    organismRenderer.Capture(simulation);
                    simulation.Step();
                    organismRenderer.ObserveTick(simulation);
                }
                if (simulation.LargestColony < 4 || !FindColonyExample(out Cell colony)) {
                    Debug.LogError("Visual Preview: no naturally formed colony of at least four cells.");
                    Application.Quit(1);
                    yield break;
                }
                // The simulation has moved on, so let the renderer place the cells before aiming at them.
                yield return null;
                SelectCell(colony.Id);
                OrganismFrame(colony, out Vector3 colonyCenter, out float colonyRadius);
                rig.FrameImmediately(colonyCenter, Mathf.Max(3.9f, colonyRadius * 3.2f));
                yield return null;
                yield return CaptureMorphologyFrame(directory, "10-colony.png", colony, frames);
    
                Cell hub = default;
                float largestGap = 0;
                var liveCells = new Dictionary<int, Cell>();
                var children = new Dictionary<int, (Cell First, Cell Second)>();
                for (int batch = 0; batch < 60 && hub.Id == 0; batch++) {
                    for (int i = 0; i < 20; i++) {
                        organismRenderer.Capture(simulation);
                        simulation.Step();
                        organismRenderer.ObserveTick(simulation);
                    }
                    TryFindRosette(liveCells, children, out hub, out largestGap);
                }
                if (hub.Id == 0) {
                    Debug.LogError("Visual Preview: no naturally formed radial colony.");
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
                SelectCell(hub.Id);
                rig.FrameImmediately(organismRenderer.Position(hub), 3.9f);
                yield return null;
                yield return CaptureMorphologyFrame(directory, "11-rosette-overview.png", hub, frames, largestGap);
                if (!InspectSelected()) {
                    Debug.LogError("Visual Preview: could not enter the radial colony microscope.");
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
                yield return CaptureMorphologyFrame(directory, "11-rosette-microscope.png", hub, frames, largestGap);
                CloseInspection();
                // Extra pictures of the region borders. They are not cell evidence, so morphology.json omits them.
                ClearSelection();
                float world = activeSettings.WorldSize;
                rig.FrameImmediately(new Vector3(world * .5f, .54f, world * .62f), world);
                foreach (bool closed in new[] { true, false }) {
                    ocean.ShowVeil = closed;
                    yield return null;
                    yield return CaptureMorphologyFrame(directory, closed ? "12-regions-closed.png" : "13-regions-open.png",
                        default, new List<MorphologyFrame>());
                }
            }

            rig.FrameImmediately(focus, 18);
            IsPaused = false;
            yield return new WaitForSecondsRealtime(.65f);
            var frameMs = new float[72];
            for (int i = 0; i < frameMs.Length; i++) {
                yield return null;
                frameMs[i] = Time.unscaledDeltaTime * 1000;
            }
            Array.Sort(frameMs);

            var source = ReadMorphologySource();
            string previewCommit = Environment.GetEnvironmentVariable("EVOLUTION_PREVIEW_SHA");
            var evidence = new MorphologyEvidence {
                commit = string.IsNullOrEmpty(previewCommit) ? source.sourceCommit : previewCommit,
                sourceCommit = source.sourceCommit, sourceTree = source.sourceTree,
                seed = Seed, width = Screen.width, height = Screen.height,
                overviewFamilies = overviewFamilies, liveFrameMsP95 = frameMs[68], frames = frames.ToArray()
            };
            File.WriteAllText(Path.Combine(directory, "morphology.json"), JsonUtility.ToJson(evidence, true));
            Application.Quit(0);
        }

        bool FindColonyExample(out Cell colony)
        {
            var members = new Dictionary<int, int>();
            for (int i = 0; i < simulation.Count; i++) {
                int id = simulation.GetCell(i).ColonyId;
                if (id == 0) continue;
                members.TryGetValue(id, out int size);
                members[id] = size + 1;
            }
            for (int i = 0; i < simulation.Count; i++) {
                colony = simulation.GetCell(i);
                if (members.TryGetValue(colony.Id, out int size) && size >= 4) return true;
            }
            colony = default;
            return false;
        }

        void TryFindRosette(Dictionary<int, Cell> liveCells, Dictionary<int, (Cell First, Cell Second)> children,
            out Cell hub, out float largestGap)
        {
            liveCells.Clear();
            children.Clear();
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                liveCells.Add(cell.Id, cell);
                if (cell.BondParentId == 0) continue;
                children.TryGetValue(cell.BondParentId, out var pair);
                if (pair.First.Id == 0) pair.First = cell;
                else pair.Second = cell;
                children[cell.BondParentId] = pair;
            }
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                if (!liveCells.TryGetValue(cell.BondParentId, out var parent) ||
                    !children.TryGetValue(cell.Id, out var pair) || pair.Second.Id == 0) continue;
                float a = BondBearing(cell, parent);
                float b = BondBearing(cell, pair.First);
                float c = BondBearing(cell, pair.Second);
                float first = Mathf.Min(a, Mathf.Min(b, c));
                float last = Mathf.Max(a, Mathf.Max(b, c));
                float middle = a + b + c - first - last;
                float gap = Mathf.Max(middle - first, Mathf.Max(last - middle, 360 + first - last));
                if (gap > 155) continue;
                hub = cell;
                largestGap = gap;
                return;
            }
            hub = default;
            largestGap = 0;
        }

        float BondBearing(Cell origin, Cell destination)
        {
            float dx = Observation.PeriodicDelta(destination.X - origin.X, simulation.WorldSize);
            float dz = Observation.PeriodicDelta(destination.Z - origin.Z, simulation.WorldSize);
            return Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
        }

        void ViewDiversity(out Vector3 focus)
        {
            focus = rig.RenderedFocus;
            int highest = 0;
            for (int i = 0; i < simulation.Count; i += 4) {
                var candidate = simulation.GetCell(i);
                int seen = 0, count = 0;
                for (int j = 0; j < simulation.Count; j++) {
                    var cell = simulation.GetCell(j);
                    float dx = Observation.PeriodicDelta(cell.X - candidate.X, simulation.WorldSize);
                    float dz = Observation.PeriodicDelta(cell.Z - candidate.Z, simulation.WorldSize);
                    if (Mathf.Abs(dx) > 11 || Mathf.Abs(dz) > 7) continue;
                    seen |= 1 << (int)CellMorphology.Describe(cell.Genes).Family;
                    count++;
                }
                int score = 0;
                for (int bit = 0; bit < 8; bit++) score += (seen >> bit) & 1;
                score = score * 100 + count;
                if (score <= highest) continue;
                highest = score;
                focus = OrganismRenderer.Center(candidate);
            }
        }

        int FamiliesInView()
        {
            var visible = new HashSet<MorphologyFamily>();
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                Vector3 p = view.WorldToViewportPoint(rig.NearestImage(organismRenderer.Position(cell)));
                if (p.z > 0 && p.x > .05f && p.x < .95f && p.y > .05f && p.y < .95f)
                    visible.Add(CellMorphology.Describe(cell.Genes).Family);
            }
            return visible.Count;
        }

        IEnumerator CaptureMorphologyFrame(string directory, string file, Cell cell, List<MorphologyFrame> frames,
            float largestBondGapDegrees = 0)
        {
            yield return new WaitForEndOfFrame();
            var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
            try {
                File.WriteAllBytes(Path.Combine(directory, file), screenshot.EncodeToPNG());
            } finally {
                Destroy(screenshot);
            }
            int pickOwner = 0;
            if (cell.Id != 0) {
                var point = view.WorldToScreenPoint(rig.NearestImage(organismRenderer.InspectionPoint(cell)));
                pickOwner = Pick(new Vector2(point.x, point.y));
            }
            int colonyCells = 0;
            if (cell.ColonyId > 0) {
                for (int i = 0; i < simulation.Count; i++)
                    if (simulation.GetCell(i).ColonyId == cell.ColonyId) colonyCells++;
            }
            frames.Add(new MorphologyFrame {
                file = file, id = cell.Id, pickOwner = pickOwner, colonyCells = colonyCells, colonyId = cell.ColonyId,
                largestBondGapDegrees = largestBondGapDegrees, population = simulation.Count, visibleBodies = organismRenderer.LastBodyCount,
                family = cell.Id == 0 ? "" : CellMorphology.Describe(cell.Genes).Family.ToString(), tick = simulation.Tick
            });
        }
    }
}

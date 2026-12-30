using System.Collections.Generic;
using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // A quiet film about the living world: no panels, only the water and one line that says what is going on.
    // Any key or click gives the game back exactly as it was, with its speed.
    public sealed partial class EvolutionRunner
    {
        const float ShotSeconds = 10, ChapterSeconds = 7, LostSeconds = 1.5f;
        readonly Director director = new Director();
        bool cinemaOn;
        Shot shot;
        string shotText;
        float shotUntil, speedBefore, cinemaDistance;
        Vector3 cinemaPoint;
        void StartCinema()
        {
            treeOpen = memoryOpen = false; PutBrushAway(); ClearSelection();
            speedBefore = speed; SetSpeed(1); paused = false;
            cinemaOn = true; cinemaPoint = rig.FocusPoint; cinemaDistance = rig.Distance; shot = default; shotText = null; shotUntil = 0;
            story = null; director.Begin(simulation);
        }
        // First the turning points of this world, one place after another, then the usual film about today.
        List<EvolutionRecord> story;
        int chapter;
        void StartStory() { StartCinema(); story = Director.Story(simulation); chapter = -1; }
        bool PlayStory()
        {
            if (story == null) return false;
            if (chapter < 0 || Time.unscaledTime >= shotUntil) {
                if (++chapter > story.Count) { story = null; shotUntil = 0; return false; }
                shotUntil = Time.unscaledTime + ChapterSeconds;
                shotText = chapter < story.Count ? GameText.Format(TextKey.JournalLine, Clock(story[chapter].Tick), RecordText(story[chapter]))
                    : GameText.Format(TextKey.StoryEnd, Clock(simulation.Tick), GameText.Count(simulation.Count, TextKey.CellForms), simulation.Species.Living);
            }
            bool last = chapter == story.Count;
            Glide(last ? cinemaPoint : new Vector3(story[chapter].X, 0, story[chapter].Z), last ? 34 : 13);
            return true;
        }
        // Slower than the player's own camera: it glides to the next scene in a couple of seconds.
        void Glide(Vector3 center, float distance)
        {
            float blend = 1 - Mathf.Exp(-1.6f * Mathf.Min(Time.unscaledDeltaTime, .1f)), world = activeSettings.WorldSize;
            cinemaPoint += new Vector3(Observation.PeriodicDelta(center.x - cinemaPoint.x, world), 0, Observation.PeriodicDelta(center.z - cinemaPoint.z, world)) * blend;
            cinemaDistance = Mathf.Lerp(cinemaDistance, distance, blend * .7f);
            rig.FocusOn(cinemaPoint, false, cinemaDistance);
        }
        void StopCinema() { cinemaOn = false; SetSpeed(speedBefore); }
        void PlayCinema()
        {
            if (!cinemaOn || PlayStory()) return;
            bool alive = Observation.TryFind(simulation, shot.CellId, out var star);
            if (!alive) shotUntil = Mathf.Min(shotUntil, Time.unscaledTime + LostSeconds);
            if (Time.unscaledTime >= shotUntil) {
                if (!director.TryNext(simulation, out shot)) { StopCinema(); return; }
                shotUntil = Time.unscaledTime + ShotSeconds;
                alive = Observation.TryFind(simulation, shot.CellId, out star); shotText = ShotText(star);
            }
            if (!alive) return;
            OrganismFrame(star, out var center, out float radius);
            float wide = shot.Kind == ShotKind.Epidemic || shot.Kind == ShotKind.Region || shot.Kind == ShotKind.Place || shot.Kind == ShotKind.Sleep ? 14 : shot.Kind == ShotKind.NewSpecies ? 9 : Mathf.Max(6, radius * 4.5f);
            Glide(center, wide);
        }
        string ShotText(Cell c)
        {
            string name = SpeciesName(c.SpeciesId);
            switch (shot.Kind) {
                case ShotKind.NewSpecies: return GameText.Format(TextKey.ShotNewSpecies, name);
                case ShotKind.Region: return GameText.Format(TextKey.ShotRegion, GameText.Get(RegionKeys[shot.Subject]));
                case ShotKind.Epidemic: return GameText.Format(TextKey.ShotEpidemic, GameText.VirusName(shot.Subject));
                case ShotKind.Place: return GameText.Get(shot.Subject == (int)PlaceKind.Ice ? TextKey.ShotIce : TextKey.ShotSpring);
                case ShotKind.Sleep: return GameText.Get(TextKey.ShotSleep);
                case ShotKind.Hunt: return GameText.Format(TextKey.ShotHunt, name);
                case ShotKind.Birth: return GameText.Format(TextKey.ShotBirth, name, c.Generation);
                case ShotKind.Colony: return GameText.Format(TextKey.ShotColony, name, GameText.Count(shot.Subject, TextKey.CellForms));
                case ShotKind.Illness: return GameText.Format(TextKey.ShotIllness, name, GameText.VirusName(shot.Subject));
                case ShotKind.Pair: return GameText.Format(TextKey.ShotPair, name);
                case ShotKind.Elder: return GameText.Format(TextKey.ShotElder, name, c.Age);
                default: return GameText.Format(TextKey.ShotGiant, name);
            }
        }
        void DrawCinema()
        {
            if (shotText == null) return;
            float height = story == null ? 84 : 116; // Lines of the chronicle may take two rows.
            GUILayout.BeginArea(new Rect(UiWidth * .5f - 380, UiHeight - height - 24, 760, height), headerStyle);
            GUILayout.Label(GameText.Format(TextKey.CinemaLine, shotText), shotStyle ??= new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Label(GameText.Get(TextKey.CinemaLeave), shotHintStyle ??= new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleCenter });
            GUILayout.EndArea();
        }
        GUIStyle shotStyle, shotHintStyle;
    }
}

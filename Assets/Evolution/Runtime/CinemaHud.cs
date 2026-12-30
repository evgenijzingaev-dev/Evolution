using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // A quiet film about the living world: no panels, only the water and one line that says what is going on.
    // Any key or click gives the game back exactly as it was, with its speed.
    public sealed partial class EvolutionRunner
    {
        const float ShotSeconds = 10, LostSeconds = 1.5f;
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
            director.Begin(simulation);
        }
        void StopCinema() { cinemaOn = false; SetSpeed(speedBefore); }
        void PlayCinema()
        {
            if (!cinemaOn) return;
            bool alive = Observation.TryFind(simulation, shot.CellId, out var star);
            if (!alive) shotUntil = Mathf.Min(shotUntil, Time.unscaledTime + LostSeconds);
            if (Time.unscaledTime >= shotUntil) {
                if (!director.TryNext(simulation, out shot)) { StopCinema(); return; }
                shotUntil = Time.unscaledTime + ShotSeconds;
                alive = Observation.TryFind(simulation, shot.CellId, out star); shotText = ShotText(star);
            }
            if (!alive) return;
            OrganismFrame(star, out var center, out float radius);
            // Slower than the player's own camera: it glides to the next scene in a couple of seconds.
            float blend = 1 - Mathf.Exp(-1.6f * Mathf.Min(Time.unscaledDeltaTime, .1f)), world = activeSettings.WorldSize;
            cinemaPoint += new Vector3(Observation.PeriodicDelta(center.x - cinemaPoint.x, world), 0, Observation.PeriodicDelta(center.z - cinemaPoint.z, world)) * blend;
            float wide = shot.Kind == ShotKind.Epidemic || shot.Kind == ShotKind.Region ? 14 : shot.Kind == ShotKind.NewSpecies ? 9 : Mathf.Max(6, radius * 4.5f);
            cinemaDistance = Mathf.Lerp(cinemaDistance, wide, blend * .7f);
            rig.FocusOn(cinemaPoint, false, cinemaDistance);
        }
        string ShotText(Cell c)
        {
            string name = SpeciesName(c.SpeciesId);
            switch (shot.Kind) {
                case ShotKind.NewSpecies: return GameText.Format(TextKey.ShotNewSpecies, name);
                case ShotKind.Region: return GameText.Format(TextKey.ShotRegion, GameText.Get(RegionKeys[shot.Subject]));
                case ShotKind.Epidemic: return GameText.Format(TextKey.ShotEpidemic, GameText.VirusName(shot.Subject));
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
            GUILayout.BeginArea(new Rect(UiWidth * .5f - 380, UiHeight - 108, 760, 84), headerStyle);
            GUILayout.Label(GameText.Format(TextKey.CinemaLine, shotText), shotStyle ??= new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Label(GameText.Get(TextKey.CinemaLeave), shotHintStyle ??= new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleCenter });
            GUILayout.EndArea();
        }
        GUIStyle shotStyle, shotHintStyle;
    }
}

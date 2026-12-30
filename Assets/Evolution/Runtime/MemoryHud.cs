using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // The story of the whole world on one page: records on the left, turning points on the right.
    public sealed partial class EvolutionRunner
    {
        bool memoryOpen;
        Vector2 memoryScroll;
        string Clock(long tick) { int s = (int)(tick * activeSettings.StepSeconds); return s < 3600 ? $"{s / 60}:{s % 60:00}" : $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}"; }
        void DrawMemory()
        {
            var memory = simulation.Memory; var species = simulation.Species;
            GUILayout.BeginArea(TreePanel, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Get(TextKey.MemoryTitle), titleStyle);
            GUILayout.FlexibleSpace();
            if (simulation.Count > 0 && simulation.Journal.Milestones.Count > 0 && GUILayout.Button(GameText.Get(TextKey.StoryStart), GUILayout.Width(280))) StartStory();
            if (GUILayout.Button(GameText.Get(TextKey.TreeClose), GUILayout.Width(110))) memoryOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(GameText.Format(TextKey.MemoryAge, Clock(simulation.Tick), simulation.Day), hintStyle);
            if (memory.Since > 0) GUILayout.Label(GameText.Format(TextKey.MemorySince, Clock(memory.Since)), hintStyle);
            memoryScroll = GUILayout.BeginScrollView(memoryScroll);
            float half = (TreePanel.width - 80) * .5f;
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(half));
            GUILayout.Label(GameText.Get(TextKey.MemoryRecords), titleStyle);
            GUILayout.Label(GameText.Format(TextKey.MemoryDeaths, simulation.Births, simulation.Deaths));
            if (memory.Most > 0) GUILayout.Label(GameText.Format(TextKey.MemoryPeople, memory.Most, Clock(memory.MostTick)));
            if (memory.Least > 0) GUILayout.Label(GameText.Format(TextKey.MemoryLeast, GameText.Count(memory.Least, TextKey.CellForms), Clock(memory.LeastTick)));
            GUILayout.Label(GameText.Format(TextKey.MemorySpecies, species.Total, species.Total - species.Living));
            if (species.TryFindLongest(simulation.Tick, out var longest))
                GUILayout.Label(GameText.Format(TextKey.MemoryLongest, SpeciesName(longest.Id), Clock((longest.Alive ? simulation.Tick : longest.ExtinctTick) - longest.AppearedTick)));
            GUILayout.Label(GameText.Format(TextKey.MemoryGeneration, memory.Generation));
            if (memory.OldestAge > 0) GUILayout.Label(GameText.Format(TextKey.MemoryOldest, memory.OldestAge, SpeciesName(memory.OldestSpecies)));
            if (memory.Colony > 1) GUILayout.Label(GameText.Format(TextKey.MemoryColony, GameText.Count(memory.Colony, TextKey.CellForms), SpeciesName(memory.ColonySpecies)));
            if (memory.Pairs > 0) GUILayout.Label(GameText.Format(TextKey.MemoryPairs, memory.Pairs));
            if (memory.WorstVirus != 0) GUILayout.Label(GameText.Format(TextKey.MemoryEpidemic, GameText.VirusName(memory.WorstVirus), Clock(memory.WorstTick),
                GameText.Count(memory.WorstSick, TextKey.CellForms), memory.WorstVictims));
            GUILayout.EndVertical();
            GUILayout.Space(20);
            GUILayout.BeginVertical(GUILayout.Width(half));
            GUILayout.Label(GameText.Get(TextKey.MemoryEvents), titleStyle);
            var events = simulation.Journal.Milestones;
            GUILayout.Label(GameText.Get(events.Count == 0 ? TextKey.MemoryNoEvents : TextKey.JournalPlaceHint), hintStyle);
            for (int i = 0; i < events.Count; i++) DrawRecord(events[i], RecordText(events[i]));
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}

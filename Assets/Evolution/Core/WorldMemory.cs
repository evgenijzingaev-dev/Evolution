using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    // Records of the whole life of a world. It only observes, like the chronicle, but never forgets.
    public sealed class WorldMemory
    {
        public const float SettlingSeconds = 300; // The first founders always die back; that is not a hard time.
        long since, mostTick, leastTick, worstTick;
        int most, least, generation, oldestSpecies, colony, colonySpecies, pairs, worstVirus, worstSick, worstVictims;
        float oldestAge;
        readonly Dictionary<int, int> sizes = new Dictionary<int, int>();
        public long Since => since; // Worlds from older saves are remembered only from the moment they were opened.
        public int Most => most;
        public long MostTick => mostTick;
        public int Least => least; // Zero until the world has settled.
        public long LeastTick => leastTick;
        public int Generation => generation;
        public float OldestAge => oldestAge;
        public int OldestSpecies => oldestSpecies;
        public int Colony => colony;
        public int ColonySpecies => colonySpecies;
        public int Pairs => pairs;
        public int WorstVirus => worstVirus; // Zero if there was no epidemic.
        public int WorstSick => worstSick;
        public int WorstVictims => worstVictims;
        public long WorstTick => worstTick;
        internal void Begin(long tick) { since = tick; }
        internal void Survey(Simulation world, Cell[] cells, int count, float stepSeconds)
        {
            long tick = world.Tick; sizes.Clear();
            if (count > most) { most = count; mostTick = tick; }
            if (tick * stepSeconds >= SettlingSeconds && (least == 0 || count < least)) { least = count; leastTick = tick; }
            for (int i = 0; i < count; i++) {
                ref Cell c = ref cells[i];
                generation = Math.Max(generation, c.Generation);
                if (c.Age > oldestAge) { oldestAge = c.Age; oldestSpecies = c.SpeciesId; }
                if (c.ColonyId == 0) continue;
                sizes.TryGetValue(c.ColonyId, out int size); sizes[c.ColonyId] = ++size;
                if (size > colony) { colony = size; colonySpecies = c.SpeciesId; }
            }
            pairs = Math.Max(pairs, world.Pairs);
            for (int i = 0; i < world.Viruses.Count; i++) {
                var v = world.Viruses[i];
                if (!v.Noticed || v.Id != worstVirus && v.Peak <= worstSick) continue;
                if (v.Id != worstVirus) worstTick = v.AppearedTick;
                worstVirus = v.Id; worstSick = v.Peak; worstVictims = v.Victims;
            }
        }
        internal void Archive(SaveArchive a)
        {
            a.Value(ref since); a.Value(ref most); a.Value(ref mostTick); a.Value(ref least); a.Value(ref leastTick); a.Value(ref generation);
            a.Value(ref oldestAge); a.Value(ref oldestSpecies); a.Value(ref colony); a.Value(ref colonySpecies); a.Value(ref pairs);
            a.Value(ref worstVirus); a.Value(ref worstSick); a.Value(ref worstVictims); a.Value(ref worstTick);
        }
    }
}

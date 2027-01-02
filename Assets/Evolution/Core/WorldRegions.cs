using System;
namespace Evolution.Core
{
    public enum WorldRegion { Shallows, Depths, OrganicFloor }
    // Three parts of one ocean. The dark band has two halves; cells may swim anywhere, open or not.
    public static class RegionMap
    {
        public const int Count = 3;
        public const float DarkLight = .3f;
        public static WorldRegion At(float x, float z, float world)
        {
            if (Light(z, world) >= DarkLight) return WorldRegion.Shallows;
            return x < world * .5f ? WorldRegion.Depths : WorldRegion.OrganicFloor;
        }
        static double Light(float z, float world) => .08 + .92 * (.5 + .5 * Wave.Sin(z / world)); // As in OceanEnvironment.
        static double Dark(float z, float world) => Math.Max(0, Math.Min(1, (DarkLight - Light(z, world)) * 10));
        // How much a place belongs to the organic floor, from 0 to 1. Its edge is soft.
        public static float Floor(float x, float z, float world) =>
            (float)(Dark(z, world) * Math.Max(0, Math.Min(1, -Wave.Sin(x / world) * 4)));
        // The depths are rich in minerals, the floor lives on what sinks from above and has few of its own.
        internal static float Minerals(float x, float z, float world)
        {
            double dark = Dark(z, world);
            if (dark == 0) return 1;
            double floor = Math.Max(0, Math.Min(1, -Wave.Sin(x / world) * 4));
            return (float)(1 + dark * (.7 * (1 - floor) - .85 * floor));
        }
        // Fog over the closed regions, from 0 to 1. Only the view uses it.
        public static float Fog(float x, float z, float world, bool depthsOpen, bool floorOpen)
        {
            double floor = Math.Max(0, Math.Min(1, .5 - Wave.Sin(x / world) * 4));
            return (float)(Dark(z, world) * ((floorOpen ? 0 : floor) + (depthsOpen ? 0 : 1 - floor)));
        }
    }
    public struct RegionState
    {
        // Settlers were born here, and so were their ancestors for several generations.
        public int Population, Settlers;
        public float HeldSeconds;
        public bool Open;
        public long OpenedTick;
        public float Progress => Open ? 1 : Math.Min(1, HeldSeconds / RegionProgress.HoldSeconds);
    }
    // A region opens when life has really taken root in it, never by a timer or a button.
    public sealed class RegionProgress
    {
        public const int SettledGenerations = 6, SettlersNeeded = 12;
        public const float HoldSeconds = 330;
        readonly RegionState[] states = new RegionState[RegionMap.Count];
        internal RegionProgress() => states[(int)WorldRegion.Shallows].Open = true;
        public RegionState this[WorldRegion region] => states[(int)region];
        internal void Survey(Cell[] cells, int count, float world, float seconds, long tick, EvolutionJournal journal)
        {
            // Keep the first native settler for each opening's location and lineage.
            Span<int> firstSettler = stackalloc int[RegionMap.Count];
            for (int i = 0; i < states.Length; i++) states[i].Population = states[i].Settlers = 0;
            for (int i = 0; i < count; i++) {
                var region = RegionMap.At(cells[i].X, cells[i].Z, world); ref RegionState here = ref states[(int)region];
                here.Population++;
                if (cells[i].BirthRegion != region || cells[i].RegionGenerations < SettledGenerations) continue;
                if (here.Settlers == 0) firstSettler[(int)region] = i;
                here.Settlers++;
            }
            for (int i = 1; i < states.Length; i++) {
                ref RegionState s = ref states[i];
                if (s.Open) continue;
                // A bad spell sets the settlers back, half as fast as a good one moves them on.
                if (s.Settlers < SettlersNeeded) {
                    s.HeldSeconds = Math.Max(0, s.HeldSeconds - .5f * seconds);
                    continue;
                }
                s.HeldSeconds += seconds;
                if (s.HeldSeconds < HoldSeconds) continue;
                s.Open = true; s.OpenedTick = tick;
                ref Cell settler = ref cells[firstSettler[i]];
                journal.AddAt(settler.X, settler.Z, tick, EvolutionRecordKind.RegionOpened, settler.LineageId, i);
            }
        }
        internal void Archive(SaveArchive a)
        {
            for (int i = 0; i < states.Length; i++) {
                ref RegionState s = ref states[i];
                a.Value(ref s.Population); a.Value(ref s.Settlers); a.Value(ref s.HeldSeconds); a.Value(ref s.Open); a.Value(ref s.OpenedTick);
            }
        }
    }
}

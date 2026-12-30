using System;
namespace Evolution.Core
{
    public struct Skeleton
    {
        public float X, Z, Heading, Size; // Size of the cell that left it.
        public long From;
    }
    // Armoured members of colonies leave hard shells on the bottom. Small cells hide among them from hunters.
    // A shell gives cover and nothing else: no food, no energy. In time it crumbles.
    public sealed class Skeletons
    {
        public const int Limit = 48, Room = 5; // Shells in the whole sea, and cells that one can hide.
        public const float Membrane = .3f, Seconds = 300, Radius = 2, Spacing = 3, Small = 1; // Largest size that fits in.
        public const int RefreshTicks = 10;
        readonly Skeleton[] items = new Skeleton[Limit];
        public int Count { get; private set; }
        public Skeleton this[int i] => i >= 0 && i < Count ? items[i] : throw new ArgumentOutOfRangeException(nameof(i));
        // How much of it is left, 1 at first and 0 when it has crumbled.
        public float Left(int i, long tick, float step) => Math.Max(0, Math.Min(1, 1 - (tick - items[i].From) * step / Seconds));
        internal int Nearest(float x, float z, float world, float reach)
        {
            int nearest = -1; float best = reach * reach;
            for (int i = 0; i < Count; i++) {
                float dx = Observation.PeriodicDelta(items[i].X - x, world), dz = Observation.PeriodicDelta(items[i].Z - z, world), d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; nearest = i; }
            }
            return nearest;
        }
        internal bool Leave(in Cell c, long tick, float world)
        {
            if (Nearest(c.X, c.Z, world, Spacing) >= 0) return false;
            if (Count == Limit) RemoveFirst(); // The oldest stands first.
            items[Count++] = new Skeleton { X = c.X, Z = c.Z, Heading = c.Heading, Size = c.Genes.Size, From = tick }; return true;
        }
        void RemoveFirst() { Count--; Array.Copy(items, 1, items, 0, Count); }
        internal void Crumble(long tick, float step) { while (Count > 0 && (tick - items[0].From) * step >= Seconds) RemoveFirst(); }
        internal void Archive(SaveArchive a)
        {
            Count = a.Length(Count, Limit);
            for (int i = 0; i < Count; i++) {
                ref Skeleton s = ref items[i]; a.Value(ref s.X); a.Value(ref s.Z); a.Value(ref s.Heading); a.Value(ref s.Size); a.Value(ref s.From);
            }
        }
    }
    public sealed partial class Simulation
    {
        public Skeletons Skeletons { get; } = new Skeletons();
        public int Hidden { get; private set; }
        internal static bool FitsShell(in Cell c) => c.ColonyId == 0 && c.Genes.Size <= Skeletons.Small && c.Genes.Predation < .3f;
        void LeaveSkeleton(in Cell c)
        {
            if (c.ColonyId == 0 || c.Genes.Membrane < Skeletons.Membrane || !Skeletons.Leave(c, Tick + 1, config.WorldSize)) return;
            if (!skeletonsTold) { skeletonsTold = true; Journal.AddAt(c.X, c.Z, Tick + 1, EvolutionRecordKind.SkeletonLeft, c.SpeciesId); }
        }
        bool skeletonsTold;
        // Before the hunt, on the index that steering has built.
        void TakeCover()
        {
            if (Tick % Skeletons.RefreshTicks != 0) return;
            Skeletons.Crumble(Tick, config.StepSeconds); Hidden = 0;
            for (int i = 0; i < Count; i++) cells[i].Hidden = false;
            for (int s = 0; s < Skeletons.Count; s++) {
                var shell = Skeletons[s]; int room = Skeletons.Room;
                var query = ecologyIndex.Nearby(new Cell { X = shell.X, Z = shell.Z }, Skeletons.Radius);
                while (room > 0 && query.Next(out int j, out _, out _)) {
                    ref Cell c = ref cells[j];
                    if (c.Hidden || !FitsShell(c)) continue;
                    float dx = Observation.PeriodicDelta(c.X - shell.X, config.WorldSize), dz = Observation.PeriodicDelta(c.Z - shell.Z, config.WorldSize);
                    if (dx * dx + dz * dz > Skeletons.Radius * Skeletons.Radius) continue;
                    c.Hidden = true; room--; Hidden++;
                }
            }
        }
    }
}

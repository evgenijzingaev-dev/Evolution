using System;
namespace Evolution.Core
{
    public enum PlaceKind { Ice, HotSpring }
    public struct NaturalPlace
    {
        public PlaceKind Kind;
        public float X, Z;
        public long From, Until;
    }
    // Places that come and go by themselves. The water there is rich in minerals but too cold or too hot for most:
    // cells either leave, or those that bear it win the food. They act on the water, never on cells or genes.
    public sealed class NaturalPlaces
    {
        public const int Limit = 2;
        public const float Radius = 14, Seconds = 240, FadeSeconds = 20,
            Heat = 10, // Degrees added by a spring and taken away by ice.
            Minerals = 1.5f, // Extra minerals that rise there, as a share of the usual.
            IceShade = .3f; // Share of the light that ice keeps out.
        readonly NaturalPlace[] items = new NaturalPlace[Limit];
        internal RandomSource Random;
        internal long Next;
        public int Count { get; private set; }
        public NaturalPlace this[int i] => i >= 0 && i < Count ? items[i] : throw new ArgumentOutOfRangeException(nameof(i));
        internal void Add(in NaturalPlace place) => items[Count++] = place;
        internal void RemoveAt(int index) { Count--; for (int i = index; i < Count; i++) items[i] = items[i + 1]; }
        // How far the place has grown or melted, 0..1.
        public float Presence(int i, long tick, float step) =>
            Math.Max(0, Math.Min(1, Math.Min(tick - items[i].From, items[i].Until - tick) * step / FadeSeconds));
        // Full in the middle, fading over the outer third.
        internal float Strength(int i, float x, float z, float world, long tick, float step)
        {
            float dx = Observation.PeriodicDelta(x - items[i].X, world), dz = Observation.PeriodicDelta(z - items[i].Z, world), d2 = dx * dx + dz * dz;
            return d2 >= Radius * Radius ? 0 : Math.Min(1, (1 - (float)Math.Sqrt(d2) / Radius) * 3) * Presence(i, tick, step);
        }
        internal void Act(ref OceanSample sample, float x, float z, float world, long tick, float step)
        {
            for (int i = 0; i < Count; i++) {
                float strength = Strength(i, x, z, world, tick, step);
                if (strength <= 0) continue;
                sample.Fertility += Minerals * strength;
                if (items[i].Kind == PlaceKind.HotSpring) sample.Temperature += Heat * strength;
                else { sample.Temperature -= Heat * strength; sample.Light *= 1 - IceShade * strength; }
            }
        }
        internal void Feed(float[] nutrients, int grid, float world, float capacity, float amount, long tick, float step)
        {
            float tile = world / grid; int reach = Math.Min(grid / 2, (int)(Radius / tile) + 1);
            for (int i = 0; i < Count; i++) {
                int centerX = (int)(items[i].X / tile), centerZ = (int)(items[i].Z / tile), end = reach * 2 >= grid ? grid - reach - 1 : reach;
                for (int dz = -reach; dz <= end; dz++) for (int dx = -reach; dx <= end; dx++) {
                    int tx = ((centerX + dx) % grid + grid) % grid, tz = ((centerZ + dz) % grid + grid) % grid;
                    float strength = Strength(i, (tx + .5f) * tile, (tz + .5f) * tile, world, tick, step);
                    if (strength <= 0) continue;
                    ref float stock = ref nutrients[tz * grid + tx]; stock = Math.Max(stock, Math.Min(capacity, stock + amount * Minerals * strength));
                }
            }
        }
        internal void Archive(SaveArchive a)
        {
            Count = a.Length(Count, Limit); a.Value(ref Random.State); a.Value(ref Next);
            for (int i = 0; i < Count; i++) {
                ref NaturalPlace p = ref items[i]; p.Kind = (PlaceKind)a.Value((int)p.Kind);
                a.Value(ref p.X); a.Value(ref p.Z); a.Value(ref p.From); a.Value(ref p.Until);
            }
        }
    }
    public sealed partial class Simulation
    {
        public NaturalPlaces Places { get; } = new NaturalPlaces();
        internal void Form(PlaceKind kind, float x, float z)
        {
            Places.Add(new NaturalPlace { Kind = kind, X = x, Z = z, From = Tick, Until = Tick + (long)(NaturalPlaces.Seconds / config.StepSeconds) });
            Journal.AddAt(x, z, Tick, EvolutionRecordKind.PlaceAppeared, (int)kind);
        }
        void UpdatePlaces()
        {
            for (int i = Places.Count - 1; i >= 0; i--) {
                if (Tick < Places[i].Until) continue;
                var gone = Places[i]; Places.RemoveAt(i); Journal.AddAt(gone.X, gone.Z, Tick, EvolutionRecordKind.PlaceGone, (int)gone.Kind);
            }
            if (!config.Places || Tick < Places.Next) return;
            // The first comes once the founders have settled.
            bool first = Places.Next == 0; ref var random = ref Places.Random;
            Places.Next = Tick + (long)((first ? 180 : random.Range(100, 220)) / config.StepSeconds);
            if (first || Places.Count == NaturalPlaces.Limit) return;
            var kind = random.Next() < .5f ? PlaceKind.Ice : PlaceKind.HotSpring;
            for (int n = 0; n < 12; n++) {
                float x = random.Next() * config.WorldSize, z = random.Next() * config.WorldSize;
                if (FogAt(x, z) > 0 || Places.Count > 0 && Close(Places[0], x, z)) continue; // Where the player can see it.
                Form(kind, Wrap(x), Wrap(z)); return;
            }
        }
        bool Close(in NaturalPlace p, float x, float z)
        {
            float dx = Observation.PeriodicDelta(x - p.X, config.WorldSize), dz = Observation.PeriodicDelta(z - p.Z, config.WorldSize);
            return dx * dx + dz * dz < 4 * NaturalPlaces.Radius * NaturalPlaces.Radius;
        }
    }
}

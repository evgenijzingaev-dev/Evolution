using System;
namespace Evolution.Core
{
    public enum InterventionKind { Food, Light, Current }
    public struct Intervention
    {
        public InterventionKind Kind;
        public float X, Z, DirectionX, DirectionZ; // The direction matters only for a current.
    }
    // Places where the player changes the water. They act on the environment, never on cells or genes.
    public sealed class Interventions
    {
        public const int Limit = 12;
        public const float Radius = 10;
        // Food is the only one that brings matter in, so the world counts it in FoodAdded.
        const float FoodPerSecond = .3f, ExtraLight = .9f, Flow = .9f;
        readonly Intervention[] items = new Intervention[Limit];
        public int Count { get; private set; }
        // Substrate that food springs have added since the start.
        public double FoodAdded { get; private set; }
        public Intervention this[int i] => i >= 0 && i < Count ? items[i] : throw new ArgumentOutOfRangeException(nameof(i));
        internal void Archive(SaveArchive a)
        {
            Count = a.Length(Count, Limit); FoodAdded = a.Value(FoodAdded);
            for (int i = 0; i < Count; i++) {
                ref Intervention item = ref items[i]; item.Kind = (InterventionKind)a.Value((int)item.Kind);
                a.Value(ref item.X); a.Value(ref item.Z); a.Value(ref item.DirectionX); a.Value(ref item.DirectionZ);
            }
        }
        internal bool Add(in Intervention item)
        {
            if (Count == Limit) return false;
            items[Count++] = item; return true;
        }
        internal bool RemoveAt(float x, float z, float world)
        {
            int nearest = -1; float best = Radius * Radius;
            for (int i = 0; i < Count; i++) {
                float d2 = DistanceSquared(items[i], x, z, world);
                if (d2 <= best) { best = d2; nearest = i; }
            }
            if (nearest < 0) return false;
            Count--;
            for (int i = nearest; i < Count; i++) items[i] = items[i + 1];
            return true;
        }
        internal void Clear() => Count = 0;
        static float DistanceSquared(in Intervention item, float x, float z, float world)
        {
            float dx = Observation.PeriodicDelta(x - item.X, world), dz = Observation.PeriodicDelta(z - item.Z, world);
            return dx * dx + dz * dz;
        }
        // Full strength inside, a soft but narrow edge outside.
        static float Strength(in Intervention item, float x, float z, float world)
        {
            float d2 = DistanceSquared(item, x, z, world);
            return d2 >= Radius * Radius ? 0 : Math.Min(1, (1 - (float)Math.Sqrt(d2) / Radius) * 5);
        }
        internal void AddLight(ref OceanSample sample, float x, float z, float world)
        {
            for (int i = 0; i < Count; i++) if (items[i].Kind == InterventionKind.Light)
                sample.Light = Math.Max(sample.Light, Math.Min(1, sample.Light + ExtraLight * Strength(items[i], x, z, world)));
            if (sample.Zone == OceanZone.Deep && sample.Light >= .3f) sample.Zone = OceanZone.Illuminated;
        }
        internal void AddCurrent(ref OceanSample sample, float x, float z, float world)
        {
            for (int i = 0; i < Count; i++) if (items[i].Kind == InterventionKind.Current) {
                float flow = Flow * Strength(items[i], x, z, world);
                sample.CurrentX += items[i].DirectionX * flow; sample.CurrentZ += items[i].DirectionZ * flow;
            }
        }
        internal void Feed(float[] nutrients, int grid, float world, float capacity, float dt)
        {
            float tile = world / grid; int reach = Math.Min(grid / 2, (int)(Radius / tile) + 1);
            for (int i = 0; i < Count; i++) {
                if (items[i].Kind != InterventionKind.Food) continue;
                int centerX = (int)(items[i].X / tile), centerZ = (int)(items[i].Z / tile);
                // An even grid narrower than the spring would otherwise visit its last column twice.
                int end = reach * 2 >= grid ? grid - reach - 1 : reach;
                for (int dz = -reach; dz <= end; dz++) for (int dx = -reach; dx <= end; dx++) {
                    int tx = ((centerX + dx) % grid + grid) % grid, tz = ((centerZ + dz) % grid + grid) % grid;
                    float amount = FoodPerSecond * dt * Strength(items[i], (tx + .5f) * tile, (tz + .5f) * tile, world);
                    ref float stock = ref nutrients[tz * grid + tx];
                    amount = Math.Min(amount, Math.Max(0, capacity - stock));
                    stock += amount; FoodAdded += amount;
                }
            }
        }
    }
    public sealed partial class Simulation
    {
        public Interventions Interventions { get; } = new Interventions();
        // Call between steps, like SetEnvironment: the same calls at the same ticks repeat the same world.
        public bool Intervene(InterventionKind kind, float x, float z, float directionX = 1, float directionZ = 0)
        {
            float length = (float)Math.Sqrt(directionX * directionX + directionZ * directionZ), sum = x + z + length;
            if (float.IsNaN(sum) || float.IsInfinity(sum)) throw new ArgumentException("Invalid intervention");
            if (length < .0001f) { directionX = 1; directionZ = 0; length = 1; }
            return Interventions.Add(new Intervention { Kind = kind, X = Wrap(x), Z = Wrap(z),
                DirectionX = directionX / length, DirectionZ = directionZ / length });
        }
        public bool RemoveIntervention(float x, float z) => Interventions.RemoveAt(Wrap(x), Wrap(z), config.WorldSize);
        public void ClearInterventions() => Interventions.Clear();
    }
}

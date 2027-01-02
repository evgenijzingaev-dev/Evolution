using System;
namespace Evolution.Core
{
    // Used on the simulation thread only. The file writer receives just the encoded bytes.
    public sealed class AutosaveTracker
    {
        // A reset can reuse both the seed and tick. Don't keep a discarded simulation alive.
        sealed class Snapshot
        {
            readonly WeakReference<Simulation> world;
            readonly long tick;
            public Snapshot(Simulation source)
            {
                world = new WeakReference<Simulation>(source);
                tick = source.Tick;
            }
            public bool Matches(Simulation current) =>
                current.Tick == tick && world.TryGetTarget(out var source) && ReferenceEquals(source, current);
        }

        Snapshot saved, pending;
        public void Loaded(Simulation world) => saved = new Snapshot(world);

        public bool TryPrepare(Simulation world, uint seed, out byte[] bytes)
        {
            bytes = null;
            // An empty ocean never replaces the last living one.
            if (pending != null || world.Count == 0 || (saved != null && saved.Matches(world))) return false;
            bytes = WorldSave.Write(world, seed);
            pending = new Snapshot(world);
            return true;
        }

        public void Complete(bool success)
        {
            if (success && pending != null) saved = pending;
            pending = null;
        }
    }
}

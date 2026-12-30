using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    // Fine grains that hang in the water around the camera. A passing body pushes them aside and drags them
    // along, and they drift back. Only a picture: the simulation never sees them.
    public sealed class Plankton
    {
        public const int Side = 22, Count = Side * Side;
        const int Half = Side / 2;
        readonly float world, spacing;
        readonly int tiles;
        readonly int[] tileX = new int[Count], tileZ = new int[Count];
        readonly float[] homeX = new float[Count], homeZ = new float[Count], offX = new float[Count], offZ = new float[Count], speedX = new float[Count], speedZ = new float[Count];
        float middleX, middleZ, driftX, driftZ; // Everything but the drift is counted in the water that carries the grains.
        // Distance from the middle of the patch to its edge. Grains must have faded out before it.
        public float Reach => (Half - 1) * spacing;
        public Plankton(float world)
        {
            this.world = world; tiles = Math.Max(Side, (int)Math.Round(world / .9f)); spacing = world / tiles;
            for (int i = 0; i < Count; i++) tileX[i] = int.MinValue;
        }
        public float X(int i) => homeX[i] + offX[i] + driftX;
        public float Z(int i) => homeZ[i] + offZ[i] + driftZ;
        public static float Chance(int i, int salt)
        {
            uint h = unchecked((uint)i * 2654435761u ^ (uint)salt * 40503u); h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13;
            return (h & 0xffff) / 65536f;
        }
        // Keeps the patch around the focus. A grain that leaves at one side comes back at rest at the other.
        // The drift is how far the current has carried the water so far.
        public void Follow(float focusX, float focusZ, float seconds, float carriedX = 0, float carriedZ = 0)
        {
            driftX = carriedX; driftZ = carriedZ; focusX -= driftX; focusZ -= driftZ;
            middleX = focusX; middleZ = focusZ;
            int left = (int)Math.Floor(focusX / spacing) - Half, near = (int)Math.Floor(focusZ / spacing) - Half;
            float drag = (float)Math.Exp(-1.8f * seconds), rest = (float)Math.Exp(-.4f * seconds);
            for (int z = near; z < near + Side; z++) for (int x = left; x < left + Side; x++) {
                int i = Wrap(z, Side) * Side + Wrap(x, Side);
                if (tileX[i] != x || tileZ[i] != z) {
                    tileX[i] = x; tileZ[i] = z; int place = Wrap(z, tiles) * tiles + Wrap(x, tiles);
                    homeX[i] = (x + Chance(place, 1)) * spacing; homeZ[i] = (z + Chance(place, 2)) * spacing;
                    offX[i] = offZ[i] = speedX[i] = speedZ[i] = 0;
                }
                speedX[i] *= drag; speedZ[i] *= drag;
                offX[i] = (offX[i] + speedX[i] * seconds) * rest; offZ[i] = (offZ[i] + speedZ[i] * seconds) * rest;
            }
        }
        // A body of this radius moves through the grains.
        public void Stir(float x, float z, float velocityX, float velocityZ, float radius, float seconds)
        {
            if (seconds <= 0) return;
            float reach = radius * 2.2f; x -= driftX; z -= driftZ;
            // The copy of the body nearest to the patch, which may lie across the edge of the world.
            float centreX = middleX + Observation.PeriodicDelta(x - middleX, world), centreZ = middleZ + Observation.PeriodicDelta(z - middleZ, world);
            float pull = Math.Min(1, 7 * seconds), speed = (float)Math.Sqrt(velocityX * velocityX + velocityZ * velocityZ);
            // A pushed grain can be a tile away from its own.
            int span = (int)Math.Ceiling(reach / spacing) + 1, tx = (int)Math.Floor(centreX / spacing), tz = (int)Math.Floor(centreZ / spacing);
            for (int cz = tz - span; cz <= tz + span; cz++) for (int cx = tx - span; cx <= tx + span; cx++) {
                int i = Wrap(cz, Side) * Side + Wrap(cx, Side);
                if (tileX[i] != cx || tileZ[i] != cz) continue;
                float dx = homeX[i] + offX[i] - centreX, dz = homeZ[i] + offZ[i] - centreZ, away = (float)Math.Sqrt(dx * dx + dz * dz);
                if (away >= reach) continue;
                float near = 1 - away / reach, force = near * near * (3 - 2 * near), push = speed * .9f * near / Math.Max(.05f, away);
                speedX[i] += (velocityX * .8f + dx * push - speedX[i]) * force * pull;
                speedZ[i] += (velocityZ * .8f + dz * push - speedZ[i]) * force * pull;
            }
        }
        static int Wrap(int value, int size) { int r = value % size; return r < 0 ? r + size : r; }
    }
}

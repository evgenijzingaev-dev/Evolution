using System;
namespace Evolution.Core
{
    // Reused buckets on a torus. Queries bound both candidate work and duplicate buckets.
    // Positions sit beside the indices, so distant cells are rejected without reading their records.
    internal sealed class SpatialIndex
    {
        readonly int[] start, tile, items;
        readonly float[] xs, zs;
        readonly int grid;
        readonly float width;
        public SpatialIndex(int capacity, float world)
        {
            grid = Math.Max(2, Math.Min(256, (int)(world / 3)));
            width = world / grid; start = new int[grid * grid + 1];
            tile = new int[capacity]; items = new int[capacity]; xs = new float[capacity]; zs = new float[capacity];
        }
        public void Build(Cell[] cells, int count, long tick)
        {
            Array.Clear(start, 0, start.Length);
            for (int i = 0; i < count; i++) {
                int t = Bucket(cells[i].Z) * grid + Bucket(cells[i].X);
                tile[i] = t; start[t + 1]++;
            }
            for (int t = 0; t < grid * grid; t++) start[t + 1] += start[t];
            // Rotate priority so dense buckets do not permanently hide the youngest cells.
            int first = count == 0 ? 0 : (int)(tick % count);
            for (int n = count - 1; n >= 0; n--) {
                int i = first + n; if (i >= count) i -= count;
                int slot = start[tile[i]]++; items[slot] = i; xs[slot] = cells[i].X; zs[slot] = cells[i].Z;
            }
            for (int t = grid * grid; t > 0; t--) start[t] = start[t - 1];
            start[0] = 0;
        }
        int Bucket(float p) => Math.Min(grid - 1, Math.Max(0, (int)(p / width)));
        public Query Nearby(in Cell c, float radius) => new Query(this, c, radius);
        internal struct Query
        {
            readonly SpatialIndex index;
            readonly int x, z, radius, span;
            int bucket, slot, end, examined;
            internal Query(SpatialIndex index, in Cell cell, float distance)
            {
                this.index = index; x = index.Bucket(cell.X); z = index.Bucket(cell.Z);
                radius = (int)Math.Ceiling(distance / index.width); span = Math.Min(index.grid, radius * 2 + 1);
                bucket = slot = end = examined = 0;
            }
            public bool Next(out int result, out float px, out float pz)
            {
                while (slot == end && bucket < span * span) {
                    int tx = ((x - radius + bucket % span) % index.grid + index.grid) % index.grid;
                    int tz = ((z - radius + bucket / span) % index.grid + index.grid) % index.grid;
                    slot = index.start[tz * index.grid + tx]; end = index.start[tz * index.grid + tx + 1]; bucket++;
                }
                if (slot == end || examined++ >= 96) { result = -1; px = pz = 0; return false; }
                result = index.items[slot]; px = index.xs[slot]; pz = index.zs[slot++]; return true;
            }
        }
    }
}

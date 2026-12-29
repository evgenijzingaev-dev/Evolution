using System;
namespace Evolution.Core
{
    // Cells sorted by tile on a torus, positions stored side by side: a neighbour search reads
    // short runs of memory instead of jumping between large cell records. Rebuilt every use.
    internal sealed class TileGrid
    {
        readonly int size;
        readonly float width, inverse;
        readonly int[] start, tile;
        public readonly int[] Items;
        public readonly float[] X, Z;
        public TileGrid(int capacity, int size, float world)
        {
            this.size = size; width = world / size; inverse = 1 / width;
            start = new int[size * size + 1]; tile = new int[capacity];
            Items = new int[capacity]; X = new float[capacity]; Z = new float[capacity];
        }
        int Bucket(float position) => Math.Min(size - 1, Math.Max(0, (int)(position / width)));
        public void Build(float[] x, float[] z, int count)
        {
            Array.Clear(start, 0, start.Length);
            for (int i = 0; i < count; i++) { int t = Bucket(z[i]) * size + Bucket(x[i]); tile[i] = t; start[t + 1]++; }
            for (int t = 0; t < size * size; t++) start[t + 1] += start[t];
            // start[t] doubles as the write cursor and is shifted back afterwards.
            for (int i = 0; i < count; i++) { int slot = start[tile[i]]++; Items[slot] = i; X[slot] = x[i]; Z[slot] = z[i]; }
            for (int t = size * size; t > 0; t--) start[t] = start[t - 1];
            start[0] = 0;
        }
        public Tiles Around(float x, float z, float reach) => new Tiles(this, x, z, reach);
        // Occupied tiles that can hold a point within reach, row by row.
        internal struct Tiles
        {
            readonly TileGrid grid;
            readonly int firstX, firstZ, columns, rows;
            int column, row;
            internal Tiles(TileGrid grid, float x, float z, float reach)
            {
                this.grid = grid; column = row = 0;
                Range(x, reach, grid, out firstX, out columns); Range(z, reach, grid, out firstZ, out rows);
            }
            static void Range(float position, float reach, TileGrid grid, out int first, out int count)
            {
                // The small margin absorbs float rounding at tile borders.
                first = (int)Math.Floor((position - reach) * grid.inverse - .001f);
                count = (int)Math.Floor((position + reach) * grid.inverse + .001f) - first + 1;
                if (count >= grid.size) { first = 0; count = grid.size; }
                else if (first < 0) first += grid.size;
            }
            public bool NextTile(out int slot, out int end)
            {
                while (row < rows) {
                    int tx = firstX + column, tz = firstZ + row;
                    if (tx >= grid.size) tx -= grid.size;
                    if (tz >= grid.size) tz -= grid.size;
                    if (++column == columns) { column = 0; row++; }
                    int t = tz * grid.size + tx;
                    slot = grid.start[t]; end = grid.start[t + 1];
                    if (slot < end) return true;
                }
                slot = end = 0; return false;
            }
        }
    }
}

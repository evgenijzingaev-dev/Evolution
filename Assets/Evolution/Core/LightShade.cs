using System;
namespace Evolution.Core
{
    // Light feeders shade their neighbours, so a crowded bright spot feeds each of them less.
    internal sealed class LightShade
    {
        const float BlockSize = 5, Strength = 3.5f;
        internal const int RefreshTicks = 4;
        readonly float[] light;
        readonly int blocks;
        readonly float worldSize;
        internal LightShade(float worldSize)
        {
            this.worldSize = worldSize; blocks = Math.Max(1, (int)(worldSize / BlockSize));
            light = new float[blocks * blocks];
            for (int i = 0; i < light.Length; i++) light[i] = 1;
        }
        int Block(float x, float z) => Index(z) * blocks + Index(x);
        int Index(float value) => Math.Max(0, Math.Min(blocks - 1, (int)(value / worldSize * blocks)));
        // Share of the sunlight that is left at this place, from 0 to 1.
        internal float At(float x, float z) => light[Block(x, z)];
        internal void Archive(SaveArchive a) => a.Values(light);
        internal void Build(Cell[] cells, int count)
        {
            Array.Clear(light, 0, light.Length);
            for (int i = 0; i < count; i++)
                light[Block(cells[i].X, cells[i].Z)] += cells[i].Genes.Photosynthesis * cells[i].Genes.Size;
            float area = worldSize * worldSize / light.Length;
            for (int i = 0; i < light.Length; i++) light[i] = 1 / (1 + Strength * light[i] / area);
        }
    }
}

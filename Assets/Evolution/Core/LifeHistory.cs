using System;
namespace Evolution.Core
{
    // How many cells lived by each source, from the first day to now. It never affects the world.
    public sealed class LifeHistory
    {
        public const int Kinds = 5, Capacity = 240;
        readonly int[] counts = new int[Kinds * Capacity];
        readonly int[] current = new int[Kinds];
        int stride = 1, skipped;
        public int Length { get; private set; }
        // Changes whenever a stored sample changes, so a chart knows when to redraw.
        public int Version { get; private set; }
        public int Get(int sample, Livelihood kind)
        {
            if (sample < 0 || sample >= Length) throw new ArgumentOutOfRangeException(nameof(sample));
            return counts[sample * Kinds + (int)kind];
        }
        public int Now(Livelihood kind) => current[(int)kind];
        // Use the entire latest census, including cells that have not eaten yet.
        public float ShareNow(Livelihood kind)
        {
            int total = 0;
            for (int i = 0; i < Kinds; i++) total += current[i];
            return total == 0 ? 0f : (float)Now(kind) / total;
        }
        internal void Archive(SaveArchive a)
        {
            Length = a.Length(Length, Capacity); a.Value(ref stride); a.Value(ref skipped); Version = a.Value(Version);
            a.Values(counts, Length * Kinds); a.Values(current, Kinds);
        }
        internal void Take(Cell[] cells, int count)
        {
            Array.Clear(current, 0, Kinds);
            for (int i = 0; i < count; i++) current[(int)LifeReadout.Source(cells[i])]++;
            Version++;
            if (++skipped < stride) return;
            skipped = 0;
            if (Length == Capacity) {
                // Keep the whole story: drop every second sample and take new ones half as often.
                Length = Capacity / 2; stride *= 2;
                for (int i = 0; i < Length; i++) Array.Copy(counts, i * 2 * Kinds, counts, i * Kinds, Kinds);
            }
            Array.Copy(current, 0, counts, Length++ * Kinds, Kinds);
        }
    }
}

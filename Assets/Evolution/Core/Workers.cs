using System;
using System.Threading.Tasks;
namespace Evolution.Core
{
    // Splits work on independent items between processor cores.
    // Every item may write only its own data, so the result never depends on the number of cores.
    internal static class Workers
    {
        // Sharing a small world costs more than it saves. Tests lower this to compare both ways.
        internal static int ShareFrom = 384;
        internal static readonly int Parts = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1));
        // The body gets a part number and its range of items. Parts keep the order of the items.
        // Returns how many parts there were. Ask only here: tests in other threads may change ShareFrom meanwhile.
        internal static int Run(int count, Action<int, int, int> body)
        {
            if (Parts == 1 || count < ShareFrom) { body(0, 0, count); return 1; }
            Parallel.For(0, Parts, part => body(part, (int)((long)count * part / Parts), (int)((long)count * (part + 1) / Parts)));
            return Parts;
        }
    }
}

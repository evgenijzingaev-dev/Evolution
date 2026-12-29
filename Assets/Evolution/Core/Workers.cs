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
        internal static bool Shares(int count) => Parts > 1 && count >= ShareFrom;
        // The body gets a part number and its range of items. Parts keep the order of the items.
        internal static void Run(int count, Action<int, int, int> body)
        {
            if (!Shares(count)) { body(0, 0, count); return; }
            Parallel.For(0, Parts, part => body(part, (int)((long)count * part / Parts), (int)((long)count * (part + 1) / Parts)));
        }
    }
}

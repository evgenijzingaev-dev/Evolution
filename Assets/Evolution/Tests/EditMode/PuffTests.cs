using Evolution.Presentation;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class PuffTests
    {
        [Test] public void ATraceAppearsSmoothlySpreadsAndEndsInNothing([Values] PuffKind kind)
        {
            var puff = new Puff { Kind = kind, Size = 1, Seed = 7, Began = 3 };
            Assert.That(puff.Age(3), Is.Zero);
            Assert.That(puff.Age(6), Is.GreaterThan(1));
            puff.Glow(0, out float first, out float none); puff.Glow(.2f, out _, out float bright); puff.Glow(1, out float last, out float gone);
            Assert.That(none, Is.Zero); Assert.That(gone, Is.Zero.Within(.0001f));
            Assert.That(bright, Is.GreaterThan(.05f)); Assert.That(last, Is.GreaterThan(first));
            for (int i = 0; i < Puff.Crumbs; i++) {
                puff.Crumb(i, .05f, out float x, out float z, out _, out _); puff.Crumb(i, 1, out float farX, out float farZ, out _, out gone);
                Assert.That(gone, Is.Zero.Within(.0001f));
                Assert.That(farX * farX + farZ * farZ, Is.GreaterThan(x * x + z * z).And.LessThan(3));
            }
        }
    }
}

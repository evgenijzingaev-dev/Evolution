using Evolution.Presentation;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class PlanktonTests
    {
        const float World = 40, Step = .02f;
        static float Moved(Plankton grains, float[] x, float[] z)
        {
            float most = 0;
            for (int i = 0; i < Plankton.Count; i++) most = System.Math.Max(most, System.Math.Abs(grains.X(i) - x[i]) + System.Math.Abs(grains.Z(i) - z[i]));
            return most;
        }
        // The second case swims across the edge of the world.
        [TestCase(20)] [TestCase(0)] public void ABodyDragsGrainsAlongAndTheyDriftBack(float focus)
        {
            var grains = new Plankton(World); grains.Follow(focus, 20, Step);
            var x = new float[Plankton.Count]; var z = new float[Plankton.Count];
            for (int i = 0; i < x.Length; i++) { x[i] = grains.X(i); z[i] = grains.Z(i); }
            float forward = 0;
            for (int n = 0; n < 100; n++) {
                float at = focus - 1 + n * Step; at -= (float)System.Math.Floor(at / World) * World;
                grains.Stir(at, 20, 1, 0, .6f, Step); grains.Follow(focus, 20, Step);
            }
            for (int i = 0; i < x.Length; i++) {
                Assert.That(System.Math.Abs(grains.X(i) - x[i]) + System.Math.Abs(grains.Z(i) - z[i]), Is.LessThan(2), "grain " + i);
                if (System.Math.Abs(z[i] - 20) < .4f) forward += grains.X(i) - x[i];
            }
            Assert.That(forward, Is.GreaterThan(.1f));
            Assert.That(Moved(grains, x, z), Is.GreaterThan(.1f));
            for (int n = 0; n < 1000; n++) grains.Follow(focus, 20, Step);
            Assert.That(Moved(grains, x, z), Is.LessThan(.02f));
        }
        [Test] public void GrainsStayAroundTheCameraAndKeepTheirPlaces()
        {
            var grains = new Plankton(World); grains.Follow(10, 10, 0);
            var x = new float[Plankton.Count];
            for (int i = 0; i < x.Length; i++) x[i] = grains.X(i);
            grains.Follow(30, 10, 0);
            for (int i = 0; i < x.Length; i++) Assert.That(System.Math.Abs(grains.X(i) - 30), Is.LessThan(grains.Reach * 1.3f));
            grains.Follow(10, 10, 0);
            for (int i = 0; i < x.Length; i++) Assert.That(grains.X(i), Is.EqualTo(x[i]).Within(.0001f));
        }
    }
}

using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class StarterPopulationTests
    {
        static SimulationConfig Config(int capacity, float world = 120) => new SimulationConfig {
            OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = world, GridSize = (int)(world * .8f), Capacity = capacity };

        [Test]
        public void StartsAsOneSmallSpeciesInTheLight()
        {
            var config = Config(4096);
            var world = new Simulation(config, 42, StarterPopulation.Create(config, 42));
            Assert.That(world.Count, Is.InRange(20, 30));
            var genes = world.GetCell(0).Genes;
            for (int i = 0; i < world.Count; i++) {
                var cell = world.GetCell(i);
                Assert.AreEqual(genes, cell.Genes);
                Assert.That(world.EnvironmentAt(cell.X, cell.Z).Light, Is.GreaterThan(.6f));
                for (int j = 0; j < i; j++) Assert.That(world.BodyGap(i, j), Is.GreaterThan(0), "Founders must start apart.");
            }
        }

        [Test]
        public void SameSeedCreatesTheSameFounders()
        {
            var config = Config(4096);
            CollectionAssert.AreEqual(StarterPopulation.Create(config, 7), StarterPopulation.Create(config, 7));
        }

        [TestCase(42u)]
#if !UNITY_5_3_OR_NEWER
        // Pure C#: the core run covers every seed before each merge. One full life is
        // enough to check the same code on Unity's runtime, where it is much slower.
        [TestCase(7u)] [TestCase(3u)]
#endif
        public void LivesTenMinutesWithoutHelp(uint seed)
        {
            // The game's food density on a quarter of its area, so that ten minutes stay a short test.
            var config = Config(160, 60);
            var world = new Simulation(config, seed, StarterPopulation.Create(config, seed));
            for (int tick = 0; tick < 10 * 60 / config.StepSeconds; tick++) {
                world.Step();
                if (world.Count == 0) Assert.Fail("The world died out at tick " + tick);
            }
            Assert.That(world.Births, Is.GreaterThan(0));
        }
    }
}

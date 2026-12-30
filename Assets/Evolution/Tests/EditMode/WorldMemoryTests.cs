using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class WorldMemoryTests
    {
        [Test] public void AWorldRemembersItsRecordsAndTurningPoints()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42)); int most = world.Count, generation = 0;
            for (int i = 0; i < 9000; i++) {
                world.Step();
                if (i % 100 != 99) continue;
                most = System.Math.Max(most, world.Count);
                for (int n = 0; n < world.Count; n++) generation = System.Math.Max(generation, world.GetCell(n).Generation);
            }
            var memory = world.Memory;
            Assert.AreEqual(0, memory.Since); Assert.GreaterOrEqual(most, memory.Most * .9f); Assert.GreaterOrEqual(memory.Most, most * .9f);
            Assert.LessOrEqual(memory.Least, memory.Most); Assert.Greater(memory.Least, 0); Assert.GreaterOrEqual(memory.LeastTick * cfg.StepSeconds, WorldMemory.SettlingSeconds);
            Assert.GreaterOrEqual(memory.Generation, generation - 1); Assert.Greater(memory.OldestAge, 60); Assert.Greater(memory.Colony, 1);
            Assert.IsTrue(world.Species.TryFindLongest(world.Tick, out var longest)); Assert.LessOrEqual(longest.AppearedTick, world.Tick);
            int firsts = 0; long before = 0;
            foreach (var e in world.Journal.Milestones) {
                Assert.GreaterOrEqual(e.Tick, before); before = e.Tick;
                if (e.Kind == EvolutionRecordKind.SpeciesAppeared) firsts++;
            }
            Assert.AreEqual(1, firsts, "Only the first new species is a turning point.");
        }
    }
}

using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class AutosaveTrackerTests
    {
        const uint Seed = 42;
        static Simulation World(int population = 1) => new Simulation(
            new SimulationConfig { Capacity = 16, GridSize = 4, InitialPopulation = population }, Seed);

        [Test] public void FailedWriteCanRetryWhilePaused()
        {
            var saves = new AutosaveTracker();
            var world = World();
            Assert.IsTrue(saves.TryPrepare(world, Seed, out var first));
            saves.Complete(false);
            Assert.IsTrue(saves.TryPrepare(world, Seed, out var retry));
            CollectionAssert.AreEqual(first, retry);
            saves.Complete(true);
            Assert.IsFalse(saves.TryPrepare(world, Seed, out _));
        }

        [Test] public void ResetAtTheSameTickWaitsForOldWriteThenSavesTheNewWorld()
        {
            var saves = new AutosaveTracker();
            var original = World();
            Assert.IsTrue(saves.TryPrepare(original, Seed, out _));
            var replacement = World();
            Assert.AreEqual(original.Tick, replacement.Tick);
            Assert.IsFalse(saves.TryPrepare(replacement, Seed, out _));
            saves.Complete(true);
            Assert.IsTrue(saves.TryPrepare(replacement, Seed, out _));
        }

        [Test] public void CompletionConfirmsTheEncodedTickEvenIfTheWorldAdvanced()
        {
            var saves = new AutosaveTracker();
            var world = World();
            Assert.IsTrue(saves.TryPrepare(world, Seed, out var snapshot));
            world.Step();
            saves.Complete(true);
            Assert.IsTrue(saves.TryPrepare(world, Seed, out var next));
            Assert.AreEqual(0, WorldSave.Read(snapshot, out _).Tick);
            Assert.AreEqual(world.Tick, WorldSave.Read(next, out _).Tick);
        }

        [Test] public void LoadedWorldStaysSavedAcrossEmptyWorldAndFailedReplacement()
        {
            var saves = new AutosaveTracker();
            var loaded = World();
            saves.Loaded(loaded);
            Assert.IsFalse(saves.TryPrepare(loaded, Seed, out _));
            Assert.IsFalse(saves.TryPrepare(World(0), Seed, out _));
            Assert.IsTrue(saves.TryPrepare(World(), Seed, out _));
            saves.Complete(false);
            Assert.IsFalse(saves.TryPrepare(loaded, Seed, out _));
            loaded.Step();
            Assert.IsTrue(saves.TryPrepare(loaded, Seed, out _));
        }
    }
}

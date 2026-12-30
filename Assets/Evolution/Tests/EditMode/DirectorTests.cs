using System.Collections.Generic;
using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class DirectorTests
    {
        [Test] public void AFilmShowsDifferentLivingScenesAndNews()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42)); var twin = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42));
            var director = new Director(); director.Begin(world);
            var kinds = new HashSet<ShotKind>(); int previous = 0;
            for (int i = 0; i < 40; i++) {
                for (int t = 0; t < 200; t++) { world.Step(); twin.Step(); }
                Assert.IsTrue(director.TryNext(world, out var shot));
                Assert.IsTrue(Observation.TryFind(world, shot.CellId, out var star)); Assert.AreNotEqual(previous, shot.CellId); previous = shot.CellId;
                if (shot.Kind == ShotKind.NewSpecies) Assert.AreEqual(shot.Subject, star.SpeciesId);
                if (shot.Kind == ShotKind.Illness || shot.Kind == ShotKind.Epidemic) Assert.AreEqual(shot.Subject, star.VirusId);
                kinds.Add(shot.Kind);
            }
            foreach (var kind in new[] { ShotKind.NewSpecies, ShotKind.Epidemic, ShotKind.Hunt, ShotKind.Birth, ShotKind.Elder, ShotKind.Giant }) Assert.Contains(kind, new List<ShotKind>(kinds));
            CollectionAssert.AreEqual(WorldSave.Write(twin, 1), WorldSave.Write(world, 1), "Watching changes nothing.");
        }
        [Test] public void TheStoryOfAWorldRunsInOrderAndIsShort()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42)); Assert.LessOrEqual(Director.Story(world).Count, Director.Chapters);
            for (int i = 0; i < 16000; i++) world.Step();
            var story = Director.Story(world); long before = 0; bool region = false;
            Assert.Greater(story.Count, 3); Assert.LessOrEqual(story.Count, Director.Chapters);
            foreach (var e in story) { Assert.IsTrue(e.HasPlace); Assert.GreaterOrEqual(e.Tick, before); before = e.Tick; region |= e.Kind == EvolutionRecordKind.RegionOpened; }
            Assert.IsTrue(region, "The opening of a region belongs to the story.");
        }
        [Test] public void AnEmptyWorldHasNothingToShow()
        {
            Assert.IsFalse(new Director().TryNext(new Simulation(new SimulationConfig { InitialPopulation = 0 }, 1), out _));
        }
    }
}

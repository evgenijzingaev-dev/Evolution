using System.Collections.Generic;
using Evolution.Core;
using Evolution.Localization;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class LifeReadoutTests
    {
        static readonly OceanSample Calm = new OceanSample { Temperature = 22, Light = 1, Fertility = 1 };
        static Cell Healthy()
        {
            var genes = new Genome { Size = 1, Speed = .7f, Uptake = 1, PreferredTemperature = 22, Photosynthesis = .6f };
            return new Cell { Id = 1, LineageId = 1, Genes = genes, Energy = Biology.Capacity(genes), Integrity = 1, Growth = 1, X = 5, Z = 5 };
        }
        [Test] public void NamesTheLargestRecentSourceOfEnergy()
        {
            var c = Healthy(); Assert.AreEqual(Livelihood.Unfed, LifeReadout.Source(c));
            c.Diet = new RecentDiet { Light = 2, Substrate = 1 }; Assert.AreEqual(Livelihood.Light, LifeReadout.Source(c));
            c.Diet.Substrate = 3; Assert.AreEqual(Livelihood.Minerals, LifeReadout.Source(c));
            c.Diet.Organic = 4; Assert.AreEqual(Livelihood.Remains, LifeReadout.Source(c));
            c.Diet.Prey = 5; Assert.AreEqual(Livelihood.Prey, LifeReadout.Source(c));
        }
        [Test] public void ReportsTheMostUrgentProblem()
        {
            var c = Healthy(); Assert.AreEqual(Hindrance.None, LifeReadout.Problem(c, Calm));
            c.Growth = .5f; Assert.AreEqual(Hindrance.Growing, LifeReadout.Problem(c, Calm));
            c.Energy = 1; Assert.AreEqual(Hindrance.Hunger, LifeReadout.Problem(c, Calm));
            var place = Calm; place.Light = .1f; Assert.AreEqual(Hindrance.Darkness, LifeReadout.Problem(c, place));
            place.Temperature = 45; Assert.AreEqual(Hindrance.Temperature, LifeReadout.Problem(c, place));
            place.Toxicity = 1; Assert.AreEqual(Hindrance.Toxins, LifeReadout.Problem(c, place));
            c.Activity = CellActivity.Fleeing; Assert.AreEqual(Hindrance.Predator, LifeReadout.Problem(c, place));
        }
        [Test] public void TheSimulationRemembersMealsAndNewbornsStartEmpty()
        {
            var cfg = new SimulationConfig { Ecosystem = true, Capacity = 8, InitialPopulation = 0, GridSize = 4, WorldSize = 20, MutationProbability = 0 };
            var founder = Healthy(); founder.Energy = 5;
            var world = new Simulation(cfg, 1, new[] { founder });
            for (int i = 0; i < 20; i++) world.Step();
            Assert.AreEqual(Livelihood.Light, LifeReadout.Source(world.GetCell(0)));
            for (int i = 0; i < 2000 && world.Births == 0; i++) world.Step();
            Assert.Greater(world.Births, 0);
            for (int i = 0; i < world.Count; i++) if (world.GetCell(i).Age == 0) Assert.AreEqual(0, world.GetCell(i).Diet.Total);
        }
        [Test] public void CurrentSharesIncludeUnfedCells()
        {
            var history = new LifeHistory();
            var light = Healthy(); light.Diet.Light = 2;
            var hunter = Healthy(); hunter.Diet.Prey = 3;
            history.Take(new[] { light, light, hunter, Healthy() }, 4);
            Assert.AreEqual(.5f, history.ShareNow(Livelihood.Light));
            Assert.AreEqual(.25f, history.ShareNow(Livelihood.Prey));
            Assert.AreEqual(.25f, history.ShareNow(Livelihood.Unfed));
            Assert.AreEqual(0f, history.ShareNow(Livelihood.Minerals));
        }
        [Test] public void AnUnfedPopulationIsDistinctFromAnEmptyOne()
        {
            var history = new LifeHistory();
            history.Take(new[] { Healthy(), Healthy() }, 2);
            Assert.AreEqual(1f, history.ShareNow(Livelihood.Unfed));
            Assert.AreEqual(0f, history.ShareNow(Livelihood.Light));
            history.Take(new Cell[0], 0);
            for (int i = 0; i < LifeHistory.Kinds; i++)
                Assert.AreEqual(0f, history.ShareNow((Livelihood)i));
        }
        [Test] public void TheChartKeepsTheWholeHistoryInBoundedMemory()
        {
            // One census every tick; far more of them than the chart can store.
            var cfg = new SimulationConfig { Ecosystem = true, Capacity = 4, InitialPopulation = 0, GridSize = 4, WorldSize = 20,
                MutationProbability = 0, StepSeconds = 5, MaxAge = 100000 };
            var world = new Simulation(cfg, 1, new Cell[0]); var history = world.LifeHistory;
            Assert.AreEqual(1, history.Length);
            for (int i = 0; i < 1000; i++) {
                world.Step();
                Assert.LessOrEqual(history.Length, LifeHistory.Capacity);
            }
            Assert.GreaterOrEqual(history.Length, LifeHistory.Capacity / 2);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => history.Get(history.Length, Livelihood.Light));
            cfg.StepSeconds = .05f; cfg.Capacity = 8;
            world = new Simulation(cfg, 1, new[] { Healthy(), Healthy() });
            Assert.AreEqual(2, world.LifeHistory.Get(0, Livelihood.Unfed));
            for (int i = 0; i < 101; i++) world.Step();
            int fed = 0;
            for (int kind = 1; kind < LifeHistory.Kinds; kind++) fed += world.LifeHistory.Now((Livelihood)kind);
            Assert.Greater(fed, 0);
        }
        [Test] public void EveryStarterLineageHasItsOwnStableName([Values(3u, 7u, 42u)] uint seed)
        {
            var names = new HashSet<string>();
            for (int id = 1; id <= StarterPopulation.Size; id++) {
                string name = GameText.LineageName(id, seed);
                Assert.IsNotEmpty(name); Assert.AreEqual(name, GameText.LineageName(id, seed));
                Assert.IsTrue(names.Add(name), "Two starter lineages share the name " + name);
            }
            Assert.AreNotEqual(GameText.LineageName(1, seed), GameText.LineageName(33, seed), "Later rounds of names carry a number.");
        }
    }
}

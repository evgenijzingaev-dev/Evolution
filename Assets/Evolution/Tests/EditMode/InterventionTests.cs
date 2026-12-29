using System;
using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class InterventionTests
    {
        static SimulationConfig Config(float world = 60) => new SimulationConfig {
            OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = world, GridSize = (int)(world * .8f), Capacity = 1024 }.WithScarceFood();
        static Simulation Empty() { var cfg = Config(); cfg.NaturalEvents = false; return new Simulation(cfg, 1, new Cell[0]); }

        [Test] public void LightAndCurrentChangeOnlyTheirCircle()
        {
            var world = Empty(); const float x = 58, z = 45; // The dark side, across the periodic edge.
            var before = world.EnvironmentAt(x, z); var beside = world.EnvironmentAt(x - 11, z);
            Assert.IsTrue(world.Intervene(InterventionKind.Light, x, z));
            Assert.IsTrue(world.Intervene(InterventionKind.Current, x, z, 0, 5));
            var after = world.EnvironmentAt(x, z);
            Assert.Greater(after.Light, before.Light + .5f); Assert.LessOrEqual(after.Light, 1);
            Assert.AreEqual(before.CurrentZ + .9f, after.CurrentZ, .001f); Assert.AreEqual(before.CurrentX, after.CurrentX, .001f);
            Assert.Greater(world.EnvironmentAt(3, z).CurrentZ, .5f, "The circle continues on the other side of the world.");
            Assert.AreEqual(beside, world.EnvironmentAt(x - 11, z));
            Assert.IsTrue(world.RemoveIntervention(2, z)); Assert.IsTrue(world.RemoveIntervention(2, z));
            Assert.IsFalse(world.RemoveIntervention(2, z)); Assert.AreEqual(before, world.EnvironmentAt(x, z));
        }
        [Test] public void FoodSpringAccountsForEveryUnitItAdds()
        {
            var cfg = Config(); cfg.NaturalEvents = false; cfg.NutrientRegeneration = 0; cfg.OrganicDecayRate = 0;
            var world = new Simulation(cfg, 1, new Cell[0]); double start = Food(world);
            world.Intervene(InterventionKind.Food, 1, 1);
            for (int i = 0; i < 400; i++) world.Step();
            Assert.Greater(world.Interventions.FoodAdded, 50);
            Assert.AreEqual(start + world.Interventions.FoodAdded, Food(world), .05);
            double added = world.Interventions.FoodAdded; world.ClearInterventions(); world.Step();
            Assert.AreEqual(added, world.Interventions.FoodAdded);
        }
        static double Food(Simulation world)
        {
            double sum = 0; int grid = world.Config.GridSize;
            for (int i = 0; i < grid * grid; i++) sum += world.GetNutrient(i);
            return sum;
        }
        [Test] public void NumberOfInterventionsIsLimitedAndBadInputIsRejected()
        {
            var world = Empty();
            for (int i = 0; i < Interventions.Limit; i++) Assert.IsTrue(world.Intervene(InterventionKind.Food, i, i));
            Assert.IsFalse(world.Intervene(InterventionKind.Food, 1, 1));
            Assert.Throws<ArgumentException>(() => world.Intervene(InterventionKind.Light, float.NaN, 1));
        }
        [Test] public void CurrentCarriesCells()
        {
            var cfg = Config(); var genes = StarterPopulation.Species(22); genes.Speed = .1f;
            var cell = new Cell { Genes = genes, Energy = 10, X = 25, Z = 15, Integrity = 1 };
            var still = new Simulation(cfg, 3, new[] { cell }); var pushed = new Simulation(cfg, 3, new[] { cell });
            pushed.Intervene(InterventionKind.Current, 25, 15, 1, 0);
            for (int i = 0; i < 100; i++) { still.Step(); pushed.Step(); }
            Assert.Greater(pushed.GetCell(0).X, still.GetCell(0).X + 2);
        }
        [TestCase(InterventionKind.Food)] [TestCase(InterventionKind.Light)]
        public void FiveMinutesOfInterventionChangeTheWorldMeasurably(InterventionKind kind)
        {
            // One world is too noisy: any change in behaviour shifts its ratio between 1.1 and 2.5.
            var seeds = new uint[] { 42, 7, 3 }; int without = 0, with = 0;
            System.Threading.Tasks.Parallel.ForEach(seeds, seed => {
                var cfg = Config();
                var control = new Simulation(cfg, seed, StarterPopulation.Create(cfg, seed));
                var changed = new Simulation(cfg, seed, StarterPopulation.Create(cfg, seed));
                // The dark half of the world, where few cells can live without help.
                foreach (float x in new[] { 10f, 30f, 50f }) changed.Intervene(kind, x, 45);
                for (int i = 0; i < 6000; i++) { control.Step(); changed.Step(); }
                System.Threading.Interlocked.Add(ref without, InDark(control)); System.Threading.Interlocked.Add(ref with, InDark(changed));
            });
            Console.WriteLine($"{kind}: {without} cells in the dark halves without, {with} with");
            Assert.Greater(with, without * 1.3f);
        }
        static int InDark(Simulation world)
        {
            int count = 0;
            for (int i = 0; i < world.Count; i++) if (world.GetCell(i).Z > world.WorldSize / 2) count++;
            return count;
        }
    }
}

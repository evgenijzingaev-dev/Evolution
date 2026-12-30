using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class DormancyTests
    {
        // A dark, empty sea with one hungry cell in it.
        static Simulation Hungry(float membrane, bool dormancy = true)
        {
            var cfg = new SimulationConfig { Ecosystem = true, WorldSize = 40, GridSize = 16, InitialNutrients = 0, NutrientRegeneration = 0, OrganicRain = 0, MutationProbability = 0, Dormancy = dormancy };
            var g = StarterPopulation.Species(22); g.Membrane = membrane; g.Photosynthesis = g.Predation = g.Adhesion = 0;
            return new Simulation(cfg, 1, new[] { new Cell { Genes = g, Energy = Biology.Capacity(g) * .12f, X = 20, Z = 20 } });
        }
        static int Lifetime(Simulation world) { int steps = 0; while (world.Count > 0 && steps < 6000) { world.Step(); steps++; } return steps; }
        [Test] public void ASporeOutlivesACellThatStaysAwake()
        {
            int asleep = Lifetime(Hungry(.5f)), awake = Lifetime(Hungry(.5f, false)), thin = Lifetime(Hungry(.1f));
            Assert.Greater(asleep, awake * 3); Assert.Less(asleep, 6000, "Sleep is not eternal."); Assert.Less(thin, asleep / 2, "A thin membrane holds no spore.");
        }
        [Test] public void ASporeStaysPutGainsNothingAndWakesToFood()
        {
            var world = Hungry(.5f);
            for (int i = 0; i < 60; i++) world.Step();
            var spore = world.GetCell(0); Assert.IsTrue(spore.Spore);
            for (int i = 0; i < 100; i++) { world.Step(); Assert.Less(world.GetCell(0).Energy, spore.Energy); Assert.AreEqual(0, world.GetCell(0).Budget.Intake); }
            Assert.Less(world.GetCell(0).Age - spore.Age, 100 * world.Config.StepSeconds * .5f);
            world.Intervene(InterventionKind.Food, 20, 20); int waited = 0;
            while (world.GetCell(0).Spore && waited < 200) { world.Step(); waited++; }
            Assert.IsFalse(world.GetCell(0).Spore); float hungry = world.GetCell(0).Energy;
            for (int i = 0; i < 200; i++) world.Step();
            Assert.Greater(world.GetCell(0).Energy, hungry);
        }
    }
}

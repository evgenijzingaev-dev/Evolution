using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class SkeletonTests
    {
        static Cell Prey(float size) { var g = StarterPopulation.Species(22); g.Size = size; g.Predation = 0; g.Adhesion = 0; return new Cell { Genes = g, Energy = Biology.Capacity(g) * .5f, X = 20, Z = 20 }; }
        static SimulationConfig Sea => new SimulationConfig { Ecosystem = true, WorldSize = 40, GridSize = 16, MutationProbability = 0, Skeletons = true };
        [Test] public void SmallCellsAreOutOfReachInAShell()
        {
            var world = new Simulation(Sea, 1, new[] { Prey(.7f) }); world.Skeletons.Leave(world.GetCell(0), 0, 40);
            for (int i = 0; i <= Skeletons.RefreshTicks; i++) world.Step();
            var hidden = world.GetCell(0); Assert.IsTrue(hidden.Hidden); Assert.AreEqual(1, world.Hidden);
            var hunter = Prey(1.4f); hunter.Id = 99; hunter.LineageId = 99; hunter.Genes.Predation = .9f;
            Assert.IsFalse(Ecology.CanHunt(hunter, hidden)); hidden.Hidden = false; Assert.IsTrue(Ecology.CanHunt(hunter, hidden));
            var large = new Simulation(Sea, 1, new[] { Prey(1.5f) }); large.Skeletons.Leave(large.GetCell(0), 0, 40);
            for (int i = 0; i <= Skeletons.RefreshTicks; i++) large.Step();
            Assert.IsFalse(large.GetCell(0).Hidden, "A large cell does not fit.");
        }
        [Test] public void ShellsKeepApartAndCrumble()
        {
            var shells = new Skeletons(); var c = Prey(1);
            Assert.IsTrue(shells.Leave(c, 0, 400)); c.X += 1; Assert.IsFalse(shells.Leave(c, 0, 400), "Too close to the first.");
            for (int i = 0; i < Skeletons.Limit + 5; i++) { c.X = 30 + i * 4; Assert.IsTrue(shells.Leave(c, 100, 400)); }
            Assert.AreEqual(Skeletons.Limit, shells.Count); Assert.AreEqual(100, shells[0].From, "The oldest makes room.");
            shells.Crumble(100 + (long)(Skeletons.Seconds / .05f) - 10, .05f); Assert.AreEqual(Skeletons.Limit, shells.Count);
            shells.Crumble(100 + (long)(Skeletons.Seconds / .05f) + 10, .05f); Assert.AreEqual(0, shells.Count);
        }
        [Test] public void ALivingSeaGathersShells()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42)); int most = 0, hidden = 0;
            for (int i = 0; i < 12000; i++) { world.Step(); most = System.Math.Max(most, world.Skeletons.Count); hidden = System.Math.Max(hidden, world.Hidden); }
            Assert.Greater(most, 0); Assert.Greater(hidden, 0);
        }
    }
}

using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class OldAgeTests
    {
        [Test] public void StrengthFailsOnlyTowardsTheEnd()
        {
            Assert.AreEqual(0, OldAge.Frailty(0, 180)); Assert.AreEqual(0, OldAge.Frailty(180 * OldAge.From, 180), .0001f);
            Assert.AreEqual(OldAge.Weakest / 2, OldAge.Frailty(180 * (1 + OldAge.From) / 2, 180), .0001f); Assert.AreEqual(OldAge.Weakest, OldAge.Frailty(180, 180), .0001f);
        }
        [Test] public void TheOldSwimAndFeedWorseAndAreEasierPrey()
        {
            var g = StarterPopulation.Species(22); g.Predation = 0; var young = new Cell { Id = 1, LineageId = 1, Genes = g, Energy = 5, Integrity = 1 }; var old = young; old.Frailty = .5f;
            Assert.Less(Multicellularity.Motor(old), Multicellularity.Motor(young)); Assert.Less(Multicellularity.Feeding(old), Multicellularity.Feeding(young));
            var h = g; h.Predation = 1; h.Size = 1.6f; var hunter = new Cell { Id = 2, LineageId = 2, Genes = h, Energy = 10, Integrity = 1 }; var other = hunter;
            Ecology.Bite(ref hunter, ref young, 0, .05f, out _); Ecology.Bite(ref other, ref old, 0, .05f, out _);
            Assert.Less(young.Integrity, 1); Assert.Less(old.Integrity, young.Integrity);
        }
        [Test] public void OnlyWorldsWithAgeingGrowFrail()
        {
            foreach (bool ageing in new[] { false, true }) {
                var g = StarterPopulation.Species(22); g.Adhesion = 0;
                var world = new Simulation(new SimulationConfig { WorldSize = 20, GridSize = 8, Ageing = ageing }, 1, new[] { new Cell { Genes = g, Energy = 5, Age = 160, X = 5, Z = 5 } });
                world.Step(); Assert.AreEqual(ageing, world.GetCell(0).Frailty > 0);
            }
        }
    }
}

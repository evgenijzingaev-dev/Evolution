using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class SymbiosisTests
    {
        static Cell One(float photosynthesis, float x)
        {
            var g = StarterPopulation.Species(22); g.Photosynthesis = photosynthesis; g.Predation = 0; g.Adhesion = 0; g.OrganicSpecialization = photosynthesis > .3f ? 0 : .6f;
            return new Cell { Genes = g, Energy = Biology.Capacity(g) * .4f, X = x, Z = 15 };
        }
        static Simulation Two(bool together, float second = .05f) => new Simulation(new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 60, GridSize = 24,
            MutationProbability = 0, Symbiosis = together }, 1, new[] { One(.7f, 20), One(second, 21.2f) });
        [Test] public void BothCellsOfAPairGainFromIt()
        {
            var pair = Two(true); var strangers = Two(false); float hostGain = 0, guestGain = 0;
            for (int i = 0; i < 200; i++) {
                pair.Step(); strangers.Step();
                if (pair.GetCell(0).PartnerId == 0) continue;
                Assert.AreEqual(1, pair.Pairs); Assert.AreEqual(pair.GetCell(1).Id, pair.GetCell(0).PartnerId); Assert.AreEqual(pair.GetCell(0).Id, pair.GetCell(1).PartnerId);
                hostGain += pair.GetCell(0).Budget.Partner; guestGain += pair.GetCell(1).Budget.Partner;
            }
            Assert.Greater(hostGain, 0); Assert.Greater(guestGain, hostGain); Assert.AreEqual(0, strangers.Pairs);
            Assert.IsFalse(Ecology.CanHunt(pair.GetCell(0), pair.GetCell(1)));
        }
        [Test] public void AlikeCellsDoNotPairAndALostPartnerIsForgotten()
        {
            var alike = Two(true, .7f); for (int i = 0; i < 100; i++) alike.Step();
            Assert.AreEqual(0, alike.Pairs);
            var founders = new[] { One(.7f, 20), One(.05f, 21.2f) }; founders[1].Age = 175; // It dies of age soon.
            var world = new Simulation(new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 60, GridSize = 24, Symbiosis = true }, 1, founders);
            bool met = false; int host = world.GetCell(0).Id;
            for (int i = 0; i < 140; i++) { world.Step(); met |= world.Pairs > 0; }
            Assert.IsTrue(met); Assert.IsTrue(Observation.TryFind(world, host, out var left)); Assert.AreNotEqual(2, left.PartnerId);
        }
    }
}

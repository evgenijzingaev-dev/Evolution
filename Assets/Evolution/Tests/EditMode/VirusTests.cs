using Evolution.Core;
using Evolution.Localization;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class VirusTests
    {
        // Still, well-fed cells in a grid: only the virus can make a difference.
        static Simulation Crowd(int kinds, uint seed)
        {
            var cfg = new SimulationConfig { Ecosystem = true, WorldSize = 24, GridSize = 8, MutationProbability = 0, InitialNutrients = 8, NutrientRegeneration = 2, Capacity = 512 };
            var cells = new Cell[100]; var random = new RandomSource(seed + 77);
            for (int i = 0; i < cells.Length; i++) {
                int kind = i == 40 ? 0 : (int)(random.Next() * kinds); // Kinds stand mixed, not in rows.
                var g = StarterPopulation.Species(22); g.Adhesion = 0; g.Predation = 0;
                if (kind != 0) { g.Photosynthesis = 1 - g.Photosynthesis; g.OrganicSpecialization = kind % 2; g.Sensitivity = kind / 2 % 2; g.ToxinResistance = 1; }
                cells[i] = new Cell { Genes = g, Energy = Biology.Capacity(g) * .7f, X = i % 10 * 2.4f + random.Next() * .2f, Z = i / 10 * 2.4f };
            }
            return new Simulation(cfg, seed, cells);
        }
        static int Infections(int kinds)
        {
            int sum = 0;
            for (uint seed = 1; seed <= 4; seed++) {
                var world = Crowd(kinds, seed); world.Sicken(40);
                for (int i = 0; i < 400; i++) world.Step();
                for (int i = 0; i < world.Viruses.Count; i++) sum += world.Viruses[i].Infections;
            }
            return sum;
        }
        [Test] public void AVirusSpreadsFurtherAmongKinThanInAMixedCrowd()
        {
            int same = Infections(1), mixed = Infections(5);
            Assert.Greater(same, 60); Assert.Greater(same, mixed * 2, $"same {same}, mixed {mixed}");
        }
        [Test] public void IllnessCostsEnergyAndSurvivorsPassImmunityOn()
        {
            var world = Crowd(1, 1); var twin = Crowd(1, 1); int strain = world.Sicken(0), id = world.GetCell(0).Id;
            world.Step(); twin.Step();
            Assert.Greater(world.GetCell(0).Budget.Illness, 0); Assert.Less(world.GetCell(0).Energy, twin.GetCell(0).Energy);
            Assert.AreEqual(Hindrance.Illness, LifeReadout.Problem(world.GetCell(0), world.EnvironmentAt(0, 0)));
            int survivors = 0, children = 0;
            for (int i = 0; i < 1400; i++) world.Step();
            for (int i = 0; i < world.Count; i++) {
                var c = world.GetCell(i);
                if (c.ImmuneTo != strain) continue;
                survivors++; if (c.Generation > 0) children++;
                Assert.IsFalse(Viruses.CanCatch(c, strain)); Assert.IsTrue(c.VirusId != 0 || Viruses.CanCatch(c, strain + 1));
            }
            Assert.Greater(survivors, 0); Assert.Greater(children, 0);
        }
        [Test] public void EpidemicsBeginByThemselvesAndEnterTheChronicle()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42)); bool told = false;
            for (int i = 0; i < 4000 && !told; i++) { world.Step(); told = world.Journal.Count > 0 && world.Journal.GetRecent(0).Kind == EvolutionRecordKind.VirusSpread; }
            Assert.IsTrue(told); Assert.GreaterOrEqual(world.Viruses.Sick, Viruses.Outbreak); Assert.Greater(world.Count, world.Viruses.Sick);
            cfg.Viruses = false; world = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42));
            for (int i = 0; i < 1500; i++) world.Step();
            Assert.AreEqual(0, world.Viruses.Total);
        }
        [Test] public void EveryStrainHasAName()
        {
            Assert.AreEqual("вирус «Рябь»", GameText.VirusName(1)); Assert.AreEqual("вирус «Рябь-2»", GameText.VirusName(17));
        }
    }
}

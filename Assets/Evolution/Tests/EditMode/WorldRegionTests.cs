using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class WorldRegionTests
    {
        [Test] public void DarkWaterHoldsTwoRegionsAndFogLeavesWithTheirOpening()
        {
            Assert.AreEqual(WorldRegion.Shallows, RegionMap.At(30, 30, 120));
            Assert.AreEqual(WorldRegion.Depths, RegionMap.At(30, 90, 120));
            Assert.AreEqual(WorldRegion.OrganicFloor, RegionMap.At(90, 90, 120));
            Assert.AreEqual(1, RegionMap.Floor(90, 90, 120)); Assert.AreEqual(0, RegionMap.Floor(30, 90, 120)); Assert.AreEqual(0, RegionMap.Floor(90, 30, 120));
            Assert.AreEqual(0, RegionMap.Fog(30, 30, 120, false, false));
            Assert.AreEqual(1, RegionMap.Fog(30, 90, 120, false, false), .001f); Assert.AreEqual(0, RegionMap.Fog(30, 90, 120, true, false), .001f);
            Assert.AreEqual(1, RegionMap.Fog(90, 90, 120, true, false), .001f); Assert.AreEqual(0, RegionMap.Fog(90, 90, 120, true, true), .001f);
        }
        static Cell[] Settlers(int count, int generations, WorldRegion birth)
        {
            var cells = new Cell[count];
            for (int i = 0; i < count; i++) cells[i] = new Cell { X = 30, Z = 90, BirthRegion = birth, RegionGenerations = generations };
            return cells;
        }
        [Test] public void OnlyALastingPopulationOfNativesOpensARegion()
        {
            const int enough = RegionProgress.SettlersNeeded, old = RegionProgress.SettledGenerations;
            Assert.IsTrue(Held(Settlers(enough, old, WorldRegion.Depths), RegionProgress.HoldSeconds));
            Assert.IsFalse(Held(Settlers(enough - 1, old, WorldRegion.Depths), 1000), "Too few settlers.");
            Assert.IsFalse(Held(Settlers(1000, old - 1, WorldRegion.Depths), 1000), "Too few generations.");
            Assert.IsFalse(Held(Settlers(1000, 50, WorldRegion.Shallows), 1000), "Visitors from the shallows do not count.");
            Assert.IsFalse(Held(Settlers(enough, old, WorldRegion.Depths), RegionProgress.HoldSeconds - 10), "Too short.");
        }
        static bool Held(Cell[] cells, float seconds)
        {
            var progress = new RegionProgress(); var journal = new EvolutionJournal();
            for (float t = 0; t < seconds; t += 5) progress.Survey(cells, cells.Length, 120, 5, (long)t, journal);
            Assert.IsFalse(progress[WorldRegion.OrganicFloor].Open);
            return progress[WorldRegion.Depths].Open;
        }
        [Test] public void AnInterruptedSettlementLosesGroundAndAnOpenRegionStaysOpen()
        {
            var progress = new RegionProgress(); var settled = Settlers(20, 8, WorldRegion.Depths); var nobody = new Cell[0];
            var journal = new EvolutionJournal();
            for (int i = 0; i < 3; i++) progress.Survey(settled, 20, 120, 5, i, journal);
            progress.Survey(nobody, 0, 120, 5, 17, journal); Assert.AreEqual(12.5f, progress[WorldRegion.Depths].HeldSeconds);
            for (int i = 0; i < 5; i++) progress.Survey(nobody, 0, 120, 5, 18, journal); Assert.AreEqual(0, progress[WorldRegion.Depths].HeldSeconds);
            const int rounds = (int)(RegionProgress.HoldSeconds / 5);
            for (int i = 0; i < rounds; i++) progress.Survey(settled, 20, 120, 5, 100 + i, journal);
            Assert.IsTrue(progress[WorldRegion.Depths].Open); Assert.AreEqual(99 + rounds, progress[WorldRegion.Depths].OpenedTick);
            progress.Survey(nobody, 0, 120, 5, 200, journal); Assert.IsTrue(progress[WorldRegion.Depths].Open);
        }
        static Cell[] BothRegions()
        {
            var cells = Settlers(24, 6, WorldRegion.Depths);
            for (int i = 0; i < cells.Length; i++) {
                cells[i].LineageId = i + 1;
                if (i >= 12) { cells[i].X = 90; cells[i].BirthRegion = WorldRegion.OrganicFloor; }
            }
            return cells;
        }
        [Test] public void BothRegionsCanOpenAndEnterTheJournalInTheSameCensus()
        {
            var progress = new RegionProgress(); var journal = new EvolutionJournal(); var cells = BothRegions();
            for (int round = 1; round <= 65; round++) progress.Survey(cells, cells.Length, 120, 5, round * 100, journal);
            Assert.AreEqual(0, journal.Count);
            progress.Survey(cells, cells.Length, 120, 5, 6600, journal);
            Assert.AreEqual(2, journal.Count);
            foreach (var region in new[] { WorldRegion.Depths, WorldRegion.OrganicFloor }) {
                var state = progress[region];
                Assert.IsTrue(state.Open); Assert.AreEqual(330, state.HeldSeconds); Assert.AreEqual(6600, state.OpenedTick);
                var entry = journal.GetRecent(region == WorldRegion.Depths ? 1 : 0);
                Assert.AreEqual(EvolutionRecordKind.RegionOpened, entry.Kind); Assert.AreEqual(6600, entry.Tick);
                Assert.AreEqual((int)region, entry.Value); Assert.AreEqual(region == WorldRegion.Depths ? 1 : 13, entry.Subject);
                Assert.IsTrue(entry.HasPlace); Assert.AreEqual(region, RegionMap.At(entry.X, entry.Z, 120));
            }
            progress.Survey(cells, cells.Length, 120, 5, 6700, journal);
            Assert.AreEqual(2, journal.Count, "Open regions must not be announced twice.");
        }
        [Test] public void TheFloorStillLosesGroundWhenTheDepthsOpen()
        {
            var progress = new RegionProgress(); var journal = new EvolutionJournal(); var cells = BothRegions();
            progress.Survey(cells, cells.Length, 120, 325, 6500, journal);
            progress.Survey(cells, cells.Length - 1, 120, 5, 6600, journal);
            Assert.IsTrue(progress[WorldRegion.Depths].Open);
            Assert.IsFalse(progress[WorldRegion.OrganicFloor].Open);
            Assert.AreEqual(322.5f, progress[WorldRegion.OrganicFloor].HeldSeconds);
            Assert.AreEqual(1, journal.Count); Assert.AreEqual((int)WorldRegion.Depths, journal.GetRecent(0).Value);
        }
        [Test] public void RainFeedsOnlyTheFloorAndIsCounted()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 60, GridSize = 48, OrganicDecayRate = 0 }.WithScarceFood();
            var world = new Simulation(cfg, 1, new Cell[0]);
            for (int i = 0; i < 400; i++) world.Step();
            double stored = 0; for (int i = 0; i < 48 * 48; i++) stored += world.GetOrganicEnergy(i);
            Assert.Greater(world.OrganicRained, 100); Assert.AreEqual(world.OrganicRained, stored, .1);
            Assert.Greater(world.GetOrganicEnergy(36 * 48 + 36), 1); Assert.Less(world.GetOrganicEnergy(12 * 48 + 12), .01f);
            Assert.Less(world.EnvironmentAt(45, 45).Fertility, world.EnvironmentAt(15, 45).Fertility + .5f);
        }
        [Test] public void ChildrenRememberTheirNativeWaters()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 60, GridSize = 48, Capacity = 512, InitialNutrients = 8, NutrientRegeneration = .5f };
            var world = new Simulation(cfg, 3, StarterPopulation.Create(cfg, 3)); int deepest = 0;
            for (int i = 0; i < 1600; i++) world.Step();
            for (int i = 0; i < world.Count; i++) {
                var c = world.GetCell(i); deepest = System.Math.Max(deepest, c.RegionGenerations);
                Assert.LessOrEqual(c.RegionGenerations, c.Generation); Assert.AreEqual(c.Generation == 0, c.RegionGenerations == 0);
            }
            Assert.Greater(deepest, 1);
        }
    }
}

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
            var progress = new RegionProgress();
            for (float t = 0; t < seconds; t += 5) progress.Survey(cells, cells.Length, 120, 5, (long)t);
            Assert.IsFalse(progress[WorldRegion.OrganicFloor].Open);
            return progress[WorldRegion.Depths].Open;
        }
        [Test] public void AnInterruptedSettlementLosesGroundAndAnOpenRegionStaysOpen()
        {
            var progress = new RegionProgress(); var settled = Settlers(20, 8, WorldRegion.Depths); var nobody = new Cell[0];
            for (int i = 0; i < 3; i++) progress.Survey(settled, 20, 120, 5, i);
            progress.Survey(nobody, 0, 120, 5, 17); Assert.AreEqual(12.5f, progress[WorldRegion.Depths].HeldSeconds);
            for (int i = 0; i < 5; i++) progress.Survey(nobody, 0, 120, 5, 18); Assert.AreEqual(0, progress[WorldRegion.Depths].HeldSeconds);
            const int rounds = (int)(RegionProgress.HoldSeconds / 5);
            for (int i = 0; i < rounds; i++) progress.Survey(settled, 20, 120, 5, 100 + i);
            Assert.IsTrue(progress[WorldRegion.Depths].Open); Assert.AreEqual(99 + rounds, progress[WorldRegion.Depths].OpenedTick);
            progress.Survey(nobody, 0, 120, 5, 200); Assert.IsTrue(progress[WorldRegion.Depths].Open);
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

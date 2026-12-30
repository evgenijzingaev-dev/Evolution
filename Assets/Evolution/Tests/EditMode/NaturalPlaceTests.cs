using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class NaturalPlaceTests
    {
        static SimulationConfig Water(bool places) => new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 120, GridSize = 96, InitialPopulation = 0, Places = places };
        [TestCase(PlaceKind.Ice)] [TestCase(PlaceKind.HotSpring)] public void APlaceGrowsChangesItsWaterAndGoesAway(PlaceKind kind)
        {
            var world = new Simulation(Water(false), 1); var twin = new Simulation(Water(false), 1);
            world.Form(kind, 118, 40); Assert.AreEqual(1, world.Places.Count);
            Assert.AreEqual(twin.EnvironmentAt(118, 40).Temperature, world.EnvironmentAt(118, 40).Temperature, .001f, "It begins from nothing.");
            void Run(float seconds) { for (int i = 0; i < seconds / world.Config.StepSeconds; i++) { world.Step(); twin.Step(); } }
            Run(NaturalPlaces.FadeSeconds + 1);
            var there = world.EnvironmentAt(1, 40); var usual = twin.EnvironmentAt(1, 40); // Across the border of the map.
            Assert.AreEqual(kind == PlaceKind.Ice ? -NaturalPlaces.Heat : NaturalPlaces.Heat, there.Temperature - usual.Temperature, .01f);
            Assert.AreEqual(kind == PlaceKind.Ice, there.Light < usual.Light); Assert.Greater(there.Fertility, usual.Fertility);
            Assert.AreEqual(twin.EnvironmentAt(60, 40), world.EnvironmentAt(60, 40), "The rest of the water stays as it was.");
            Run(NaturalPlaces.Seconds);
            Assert.AreEqual(0, world.Places.Count); Assert.AreEqual(twin.EnvironmentAt(118, 40), world.EnvironmentAt(118, 40));
            Assert.AreEqual(EvolutionRecordKind.PlaceGone, world.Journal.GetRecent(0).Kind); Assert.AreEqual((int)kind, world.Journal.GetRecent(0).Subject);
        }
        [Test] public void PlacesComeByThemselvesOnlyWhereTheyAreAllowed()
        {
            var world = new Simulation(Water(true), 5); var still = new Simulation(Water(false), 5); int most = 0;
            for (int i = 0; i < 12000; i++) {
                world.Step(); still.Step(); most = System.Math.Max(most, world.Places.Count);
                if (i * world.Config.StepSeconds < 170) Assert.AreEqual(0, world.Places.Count);
                for (int p = 0; p < world.Places.Count; p++) if (world.Places[p].From == world.Tick - 1) Assert.AreEqual(0, world.FogAt(world.Places[p].X, world.Places[p].Z));
            }
            Assert.Greater(most, 0); Assert.LessOrEqual(most, NaturalPlaces.Limit); Assert.AreEqual(0, still.Places.Count);
        }
    }
}

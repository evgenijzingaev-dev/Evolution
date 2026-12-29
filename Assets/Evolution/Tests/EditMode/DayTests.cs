using Evolution.Core;
using Evolution.Localization;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class DayTests
    {
        static Simulation World(float day) => new Simulation(new SimulationConfig { OceanZones = true, Ecosystem = true, WorldSize = 60, GridSize = 24, InitialPopulation = 0, DayLength = day }, 1);
        [Test] public void NightDimsTheLightAndADayGivesAsMuchAsBefore()
        {
            var turning = World(40); var still = World(0); float usual = still.EnvironmentAt(20, 15).Light;
            float sum = 0, least = 9, most = 0; const int steps = 800; // One whole day.
            for (int i = 0; i < steps; i++) {
                float light = turning.EnvironmentAt(20, 15).Light; sum += light;
                least = System.Math.Min(least, light); most = System.Math.Max(most, light);
                if (i == steps / 4) Assert.AreEqual("день", GameText.DayPhase(turning.DayTime));
                if (i == steps * 3 / 4) Assert.AreEqual("ночь", GameText.DayPhase(turning.DayTime));
                turning.Step(); still.Step();
            }
            Assert.AreEqual(usual, sum / steps, usual * .01f); Assert.Less(least, usual * .5f); Assert.Greater(most, usual * 1.5f);
            Assert.AreEqual(2, turning.Day); Assert.AreEqual(1, still.Day); Assert.AreEqual(usual, still.EnvironmentAt(20, 15).Light);
        }
    }
}

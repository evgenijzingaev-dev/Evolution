using Evolution.Presentation;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class SimulationClockTests
    {
        [Test]
        public void MicroscopeLimitsCatchUpAfterAStallAtTenTimesSpeed()
        {
            var clock = new MicroscopeFrameClock();
            clock.BeginFrame(1.5, .05, 10, false);
            int ticks = 0;
            while (clock.TryTakeTick(0)) ticks++;
            Assert.AreEqual(8, ticks);
            Assert.IsTrue(clock.Limited);
            clock.BeginFrame(0, .05, 10, false);
            Assert.IsFalse(clock.TryTakeTick(0), "A dropped real-time burst cannot queue hidden ticks.");
        }
        [Test]
        public void MicroscopeYieldsAfterAnExpensiveTickAndRespectsPauseAndSpeed()
        {
            var clock = new MicroscopeFrameClock();
            clock.BeginFrame(.2, .05, 10, false);
            Assert.IsTrue(clock.TryTakeTick(0));
            Assert.IsFalse(clock.TryTakeTick(15));
            Assert.IsTrue(clock.Limited);
            clock.BeginFrame(30, .05, 10, true);
            Assert.IsFalse(clock.TryTakeTick(0));
            clock.ChangePace();
            Assert.AreEqual(1, clock.Blend, .0001);
            clock.BeginFrame(.016, .05, 1, false);
            Assert.IsTrue(clock.TryTakeTick(0));
            Assert.IsFalse(clock.TryTakeTick(0));
            Assert.AreEqual(.32, clock.Blend, .0001);
        }
    }
}

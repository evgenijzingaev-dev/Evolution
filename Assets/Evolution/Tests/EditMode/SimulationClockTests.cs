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
            Assert.IsFalse(clock.TryTakeTick(18));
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
        [Test]
        public void TenTimesSpeedIsReachedAboveThirtyFramesWhenTheWorldIsFullOfCells()
        {
            // The slowest minute of the sandbox takes 3.4 ms a tick; drawing is assumed to take 8 ms.
            const double tick = 3.4, drawing = 8;
            var clock = new MicroscopeFrameClock();
            double frame = drawing, elapsed = 0; int ticks = 0, frames = 0;
            while (elapsed < 20000) {
                clock.BeginFrame(frame / 1000, .05, 10, false);
                double spent = 0;
                while (clock.TryTakeTick(spent)) { spent += tick; ticks++; }
                frame = drawing + spent; elapsed += frame; frames++;
            }
            Assert.That(ticks / (elapsed / 1000), Is.GreaterThan(195), "x10 must really be ten times x1.");
            Assert.That(frames / (elapsed / 1000), Is.GreaterThan(30));
        }
    }
}

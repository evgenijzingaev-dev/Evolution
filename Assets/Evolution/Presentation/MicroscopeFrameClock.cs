using System;

namespace Evolution.Presentation
{
    // Only committed ticks advance the world. When the computer can't keep up, the
    // requested pace slows down instead of carrying a long burst into later frames.
    public struct MicroscopeFrameClock
    {
        const int MaxTicksPerFrame = 8;
        // x10 needs 200 ticks a second. A 30 fps frame lasts 33 ms, and drawing needs the rest of it.
        const double FrameBudgetMilliseconds = 18;
        double pending, step;
        int ticksThisFrame;
        bool paused;

        public bool Limited { get; private set; }
        public float Blend => step > 0 ? (float)Math.Min(1, pending / step) : 0;

        public void BeginFrame(double realSeconds, double stepSeconds, float speed, bool isPaused)
        {
            step = stepSeconds;
            ticksThisFrame = 0;
            paused = isPaused;
            Limited = false;
            if (paused) return;

            double requested = pending + realSeconds * speed;
            double maximum = step * MaxTicksPerFrame;
            Limited = requested > maximum;
            pending = Math.Min(requested, maximum);
        }

        public bool TryTakeTick(double elapsedMilliseconds)
        {
            if (paused || step <= 0 || pending + step * 1e-8 < step) return false;
            if (ticksThisFrame >= MaxTicksPerFrame || (ticksThisFrame > 0 && elapsedMilliseconds >= FrameBudgetMilliseconds)) {
                Limited = true;
                return false;
            }
            ticksThisFrame++;
            pending = Math.Max(0, pending - step);
            return true;
        }

        // Keep interpolation when changing speed, but stop chasing the old speed.
        public void ChangePace()
        {
            if (step > 0) pending = Math.Min(pending, step);
            Limited = false;
        }
    }
}

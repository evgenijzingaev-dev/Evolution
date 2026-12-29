using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    // Quiet, deterministic DSP. All ambience frequencies complete integer cycles in 12 seconds.
    public static class OceanSound
    {
        public const float LoopSeconds = 12;
        public static float Ambience(double time, int channel, WorldRegion region = WorldRegion.Shallows)
        {
            if (region == WorldRegion.Depths) return Depths(time, channel);
            if (region == WorldRegion.OrganicFloor) return Floor(time, channel);
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : .65;
            double swell = .6 + .16 * Math.Sin(phase / LoopSeconds + side);
            double body = .045 * Math.Sin(phase * 44 + side) + .025 * Math.Sin(phase * 61 - side);
            double water = .012 * Math.Sin(phase * 131 + Math.Sin(phase * 2 / LoopSeconds) * 2 + side)
                + .008 * Math.Sin(phase * 229 + Math.Sin(phase / LoopSeconds) * 3 - side);
            return (float)((body + water) * swell);
        }
        // Hollow and slow: a wide fifth that breathes, and a far call that comes twice in a loop.
        static float Depths(double time, int channel)
        {
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : 1.1, slow = phase / LoopSeconds;
            double hum = .030 * Math.Sin(phase * 55 + side) + .022 * Math.Sin(phase * 82.5 - side) + .008 * Math.Sin(phase * 110.25 + side);
            double call = Math.Pow(.5 + .5 * Math.Sin(2 * slow + side * .3), 8);
            double voice = .012 * call * Math.Sin(phase * 165 + 1.6 * Math.Sin(3 * slow));
            return (float)(hum * (.62 + .3 * Math.Sin(slow + side)) + voice);
        }
        // Soft and close: a muffled bed with small bubbles that leave the mud.
        static float Floor(double time, int channel)
        {
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : .8, slow = phase / LoopSeconds;
            double sum = (.030 * Math.Sin(phase * 49 + side) + .014 * Math.Sin(phase * 73.5 + 2 * Math.Sin(2 * slow) - side)) * (.6 + .2 * Math.Sin(2 * slow + side));
            const int Bubbles = 18;
            for (int i = 0; i < Bubbles; i++) {
                double start = LoopSeconds * (i + .7 * Scatter(i)) / Bubbles, length = .09 + .12 * Scatter(i + 40);
                if (time <= start || time >= start + length) continue;
                double pan = channel == 0 ? Scatter(i + 80) : 1 - Scatter(i + 80);
                sum += Interaction(time - start, length, 170 + 210 * Scatter(i + 120), 900) * (.05 + .16 * pan);
            }
            return (float)sum;
        }
        static double Scatter(int i) { double x = Math.Sin(i * 12.9898 + 4.1) * 43758.5453; return x - Math.Floor(x); }
        public static float Interaction(double time, double duration, double frequency, double sweep)
        {
            if (time <= 0 || time >= duration) return 0;
            double t = time / duration;
            double envelope = Math.Pow(Math.Sin(Math.PI * t), 2) * Math.Exp(-2.5 * t);
            double phase = 2 * Math.PI * (frequency * time + sweep * time * time * .5);
            return (float)((Math.Sin(phase) + .2 * Math.Sin(phase * 2)) * envelope * .18);
        }
    }
}

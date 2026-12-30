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
        // Laid over every region after sunset: a warm still tone and a few glassy chimes, far apart.
        public static float Night(double time, int channel)
        {
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : .9, slow = phase / LoopSeconds;
            double sum = (.016 * Math.Sin(phase * 98 + side) + .009 * Math.Sin(phase * 147 - side)) * (.6 + .3 * Math.Sin(slow + side));
            for (int i = 0; i < Chimes.Length; i++) {
                double at = time - LoopSeconds * (i + .3 * Scatter(i + 200)) / Chimes.Length, length = 1.35;
                if (at <= 0 || at >= length) continue;
                double rise = Math.Min(1, at / .06), fall = 1 - at / length, tone = 2 * Math.PI * Chimes[i] * at;
                double pan = channel == 0 ? Scatter(i + 240) : 1 - Scatter(i + 240);
                sum += rise * rise * (3 - 2 * rise) * fall * fall * Math.Exp(-1.8 * at) * (Math.Sin(tone) + .25 * Math.Sin(2 * tone)) * (.010 + .018 * pan);
            }
            return (float)sum;
        }
        // Natural places, laid over the region while the camera looks at them.
        public static float Place(double time, int channel, PlaceKind kind) => kind == PlaceKind.Ice ? Ice(time, channel) : Spring(time, channel);
        // A thin glassy breath, and plates that creak and tick as they rub against each other.
        static float Ice(double time, int channel)
        {
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : 1.3, slow = phase / LoopSeconds;
            double sum = (.007 * Math.Sin(phase * 523 + 2 * Math.Sin(slow) + side) + .005 * Math.Sin(phase * 784 + 3 * Math.Sin(2 * slow) - side)) * (.5 + .4 * Math.Sin(2 * slow + side));
            const int Creaks = 7;
            for (int i = 0; i < Creaks; i++) {
                double start = LoopSeconds * (i + .6 * Scatter(i + 300)) / Creaks, pan = channel == 0 ? Scatter(i + 340) : 1 - Scatter(i + 340);
                bool tick = i % 3 != 0;
                double length = tick ? .05 + .05 * Scatter(i + 320) : .7;
                sum += tick ? Interaction(time - start, length, 900 + 700 * Scatter(i + 360), -4000) * (.06 + .14 * pan)
                    : Interaction(time - start, length, 260 + 90 * Scatter(i + 360), -170) * (.08 + .20 * pan);
            }
            return (float)(1.6 * sum);
        }
        // A low simmer under a crowd of round bubbles.
        static float Spring(double time, int channel)
        {
            double phase = 2 * Math.PI * time, side = channel == 0 ? 0 : .7, slow = phase / LoopSeconds;
            double sum = (.022 * Math.Sin(phase * 58 + 3 * Math.Sin(5 * slow) + side) + .012 * Math.Sin(phase * 87 + 4 * Math.Sin(7 * slow) - side)) * (.6 + .2 * Math.Sin(3 * slow + side));
            const int Bubbles = 54;
            for (int i = 0; i < Bubbles; i++) {
                double start = LoopSeconds * (i + .8 * Scatter(i + 400)) / Bubbles, length = .06 + .10 * Scatter(i + 460);
                if (time <= start || time >= start + length) continue;
                double pan = channel == 0 ? Scatter(i + 520) : 1 - Scatter(i + 520);
                sum += Interaction(time - start, length, 220 + 380 * Scatter(i + 580), 1600) * (.04 + .13 * pan);
            }
            return (float)sum;
        }
        // A deep roar that swells and sinks: many close low tones that never line up.
        public static float Storm(double time, int channel)
        {
            double phase = 2 * Math.PI * time, slow = phase / LoopSeconds, sum = 0;
            const int Tones = 26;
            for (int i = 0; i < Tones; i++) {
                double tone = Math.Round((34 + 6.5 * i + 5 * Scatter(i + 700)) * LoopSeconds) / LoopSeconds, turn = 2 * Math.PI * Scatter(i + 740 + 40 * channel);
                double gust = .55 + .45 * Math.Sin((1 + i % 4) * slow + 2 * Math.PI * Scatter(i + 820));
                sum += gust * Math.Sin(phase * tone + turn) / (1 + .05 * i);
            }
            return (float)(.0075 * sum);
        }
        // One pentatonic scale, so that no two chimes ever clash.
        static readonly double[] Chimes = { 587.33, 440, 659.25, 392, 523.25, 783.99 };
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

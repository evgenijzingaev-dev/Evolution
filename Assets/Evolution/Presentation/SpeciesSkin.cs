using System;

namespace Evolution.Presentation
{
    // The markings that tell species apart: the same rules as Markings in CellMembrane.shader, for the panels.
    public static class SpeciesSkin
    {
        public const int BadgeWidth = 60, BadgeHeight = 32, Kinds = 60;
        // The first species is plain. After sixty more the markings repeat.
        public static int Pattern(int species) => species < 2 ? 1 : 2 + (species - 2) % Kinds;
        static float Seed(int pattern) => Fraction(pattern * .618034f);
        // How strongly the accent colour covers this place of the body, from zero to one.
        public static float Marking(float x, float z, int pattern)
        {
            if (pattern < 2) return 0;
            float seed = Seed(pattern), wide = 8 + 6 * seed, mark;
            float qx = x + .16f * (Noise(x * 5 + seed * 40, z * 5 + seed * 40) - .5f), qz = z + .16f * (Noise(z * 5 + seed * 70, x * 5 + seed * 70) - .5f);
            switch ((pattern - 2) % 5) {
                case 0: mark = (float)Math.Cos(qx * wide); break;
                case 1: mark = (float)Math.Cos(qz * wide * 1.4f); break;
                case 2:
                    float row = qz * wide * .30f, across = Fraction(qx * wide * .30f + (float)Math.Floor(row) * .5f) - .5f, along = Fraction(row) - .5f;
                    mark = 1.1f - 9 * (across * across + along * along); break;
                case 3: mark = 1 - 5 * Math.Abs(qx + .3f - .6f * seed); break;
                default: mark = 4 * (Noise(qx * wide * .45f + seed * 40, qz * wide * .45f + seed * 40) - .5f); break;
            }
            float t = Clamp((mark + .35f) / 1.2f);
            return t * t * (3 - 2 * t);
        }
        // A small lit body with the markings, as rows of RGBA bytes from the bottom up.
        public static byte[] Badge(int pattern)
        {
            var pixels = new byte[BadgeWidth * BadgeHeight * 4]; float seed = Seed(pattern);
            for (int i = 0; i < BadgeWidth * BadgeHeight; i++) {
                float x = (i % BadgeWidth + .5f) / BadgeWidth * 2 - 1, z = (i / BadgeWidth + .5f) / BadgeHeight * 2 - 1;
                float edge = (float)Math.Sqrt(x * x + z * z), rim = Clamp((edge - .62f) / .3f), mark = .8f * Marking(x * .9f, z * .45f, pattern);
                for (int c = 0; c < 3; c++) {
                    float plain = c == 0 ? .16f : c == 1 ? .66f : .74f, accent = .66f + .34f * (float)Math.Cos(2 * Math.PI * (seed + c * .335f));
                    pixels[i * 4 + c] = (byte)(255 * Clamp((plain + (accent - plain) * mark) * (.86f + .12f * z) + .28f * rim * rim));
                }
                pixels[i * 4 + 3] = (byte)(255 * Clamp((.97f - edge) * 14));
            }
            return pixels;
        }
        // OceanNoise of the shader.
        static float Noise(float x, float y)
        {
            float ax = (float)Math.Floor(x), ay = (float)Math.Floor(y), fx = x - ax, fy = y - ay;
            fx *= fx * (3 - 2 * fx); fy *= fy * (3 - 2 * fy);
            float low = Hash(ax, ay) * (1 - fx) + Hash(ax + 1, ay) * fx, high = Hash(ax, ay + 1) * (1 - fx) + Hash(ax + 1, ay + 1) * fx;
            return low * (1 - fy) + high * fy;
        }
        static float Hash(float x, float y) => Fraction((float)Math.Sin(x * 127.1f + y * 311.7f) * 43758.5453f);
        static float Fraction(float x) => x - (float)Math.Floor(x);
        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}

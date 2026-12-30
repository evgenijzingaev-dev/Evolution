using System;

namespace Evolution.Presentation
{
    public enum PuffKind { Birth, Bite, Death }
    // A short trace in the water: a soft light around a birth, warm crumbs from a bite, a slow cloud after a death.
    public struct Puff
    {
        public const int Crumbs = 6;
        public PuffKind Kind;
        public float X, Z, Size;
        public int Seed;
        public double Began;
        float Seconds => Kind == PuffKind.Birth ? 1.4f : Kind == PuffKind.Bite ? .8f : 2.4f;
        public float Age(double time) => (float)((time - Began) / Seconds);
        // The light in the middle: its width and strength. It opens fast and fades slowly.
        public void Glow(float age, out float width, out float strength)
        {
            float open = 1 - (1 - age) * (1 - age);
            width = Size * (Kind == PuffKind.Birth ? 1.6f + 1.8f * open : Kind == PuffKind.Bite ? .8f + .8f * open : 1.4f + 1.4f * open);
            strength = (1 - age) * (1 - age) * Math.Min(1, age * 8) * (Kind == PuffKind.Birth ? .50f : Kind == PuffKind.Bite ? .60f : .32f);
        }
        // One of the crumbs. A birth has none.
        public void Crumb(int i, float age, out float x, out float z, out float width, out float strength)
        {
            float angle = (i + Plankton.Chance(Seed, i)) * (float)(2 * Math.PI / Crumbs), far = .5f + .8f * Plankton.Chance(Seed, i + 20);
            float way = Size * (.25f + far * (1 - (1 - age) * (1 - age)));
            x = X + way * (float)Math.Cos(angle); z = Z + way * (float)Math.Sin(angle);
            width = Size * (.20f + .20f * Plankton.Chance(Seed, i + 40)) * (1 - .5f * age);
            strength = Kind == PuffKind.Birth ? 0 : (1 - age) * Math.Min(1, age * 10) * .95f;
        }
    }
}

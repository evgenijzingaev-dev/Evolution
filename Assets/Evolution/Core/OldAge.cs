using System;
namespace Evolution.Core
{
    // In the last part of its life a cell swims and feeds worse and is easier prey, so the old make way for the young.
    public static class OldAge
    {
        public const float From = .7f, Weakest = .5f; // Share of the longest life at which strength begins to fail, and what is lost by its end.
        public static float Frailty(float age, float maxAge) => Weakest * Math.Max(0, Math.Min(1, (age / maxAge - From) / (1 - From)));
    }
}

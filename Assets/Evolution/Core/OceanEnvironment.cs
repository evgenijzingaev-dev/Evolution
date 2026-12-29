using System;

namespace Evolution.Core
{
    public enum OceanZone { Illuminated, Deep, NutrientRich, Hydrothermal, Hazardous }
    public struct OceanSample
    {
        public float Temperature, Fertility, CurrentX, CurrentZ, Light, Toxicity;
        public OceanZone Zone;
        internal float Vent; // Hydrothermal strength, 0..1.
    }
    // The slow drift of temperature, toxins and currents. Shared by every sample of one moment.
    public readonly struct OceanPhase
    {
        internal readonly double Sin, Cos, ToxinSin, ToxinCos;
        public OceanPhase(float time)
        {
            double phase = time * .025;
            Sin = Math.Sin(phase); Cos = Math.Cos(phase); ToxinSin = Math.Sin(phase * .3); ToxinCos = Math.Cos(phase * .3);
        }
    }
    // Smooth periodic zones share the world's toroidal boundaries. No PRNG or engine state.
    public static class OceanEnvironment
    {
        public static OceanSample Sample(float x, float z, float world, float time, float temperature, bool enabled) =>
            Sample(x, z, world, new OceanPhase(time), temperature, enabled);
        // Sampled thousands of times per step: four trigonometric calls, the rest follows from angle sums.
        public static OceanSample Sample(float x, float z, float world, in OceanPhase phase, float temperature, bool enabled)
        {
            if (!enabled) return new OceanSample { Temperature = temperature, Fertility = 1, Light = 1 };
            double a = x / world * Math.PI * 2, b = z / world * Math.PI * 2;
            double sinA = Math.Sin(a), cosA = Math.Cos(a), sinB = Math.Sin(b), cosB = Math.Cos(b);
            double sinDiff = sinA * cosB - cosA * sinB, cosDiff = cosA * cosB + sinA * sinB;
            float light = .08f + .92f * (float)(.5 + .5 * sinB);
            double v = .5 + .5 * (cosA * cosB - sinA * sinB), v4 = v * v * v * v;
            float vent = (float)(v4 * v4 * v4);
            double t = .5 + .5 * (sinDiff * phase.ToxinCos + cosDiff * phase.ToxinSin), t2 = t * t, t4 = t2 * t2;
            float toxin = (float)(t4 * t4 * t2);
            float fertility = .3f + (float)(1.2 * (.5 + .5 * cosDiff));
            return new OceanSample {
                Vent = vent,
                Light = light, Toxicity = toxin * .8f,
                Zone = toxin > .65f ? OceanZone.Hazardous : vent > .65f ? OceanZone.Hydrothermal
                    : light < .3f ? OceanZone.Deep : fertility > 1.2f ? OceanZone.NutrientRich : OceanZone.Illuminated,
                Temperature = temperature + (float)(6 * (sinA * phase.Cos + cosA * phase.Sin) * cosB),
                Fertility = fertility,
                CurrentX = (float)(.18 * sinA * (cosB * phase.Cos - sinB * phase.Sin)),
                CurrentZ = (float)(-.18 * cosA * (sinB * phase.Cos + cosB * phase.Sin))
            };
        }
    }
}

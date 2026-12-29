using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    public static class VisualMotion
    {
        public static float Heading(float previous,float target,double seconds,double rate = 16) =>
            previous+CellMotion.AngleDelta(target-previous)*(float)(1-Math.Exp(-rate*Math.Max(0,seconds)));
        public const double RemainsSeconds = 2.6, SwallowSeconds = .55;
        // A dead cell stays whole at first, then shrivels to nothing. Caught prey is drawn into its hunter much faster.
        // Zero means that nothing is left to draw.
        public static float RemainsScale(double age, bool swallowed)
        {
            double t = age / (swallowed ? SwallowSeconds : RemainsSeconds);
            return t < 0 || t >= 1 ? 0 : (float)(1 - (swallowed ? t * t : t * t * t));
        }
        // Bodies are solid in the XZ plane. A larger height difference makes touching cells look overlapped
        // through the tilted camera, so keep it well below the width of the thinnest body.
        public static float Depth(int organismId,int tissueSlot,double time) =>
            (float)(.02*Math.Sin(organismId*2.39996)+.012*Math.Sin(time*1.3+organismId*.7+tissueSlot*.2));
    }
}

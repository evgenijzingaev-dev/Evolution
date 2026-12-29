using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    public static class VisualMotion
    {
        public static float Heading(float previous,float target,double seconds) =>
            previous+CellMotion.AngleDelta(target-previous)*(float)(1-Math.Exp(-16*Math.Max(0,seconds)));
        // Bodies are solid in the XZ plane. A larger height difference makes touching cells look overlapped
        // through the tilted camera, so keep it well below the width of the thinnest body.
        public static float Depth(int organismId,int tissueSlot,double time) =>
            (float)(.02*Math.Sin(organismId*2.39996)+.012*Math.Sin(time*1.3+organismId*.7+tissueSlot*.2));
    }
}

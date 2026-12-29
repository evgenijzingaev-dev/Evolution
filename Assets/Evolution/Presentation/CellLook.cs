using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    // Everything about the drawn body that follows from the genes alone, worked out once per life.
    public sealed class CellLook
    {
        public readonly MorphologyDescriptor Shape, Mesh;
        public readonly int Variant;
        public readonly float ScaleX, ScaleY, ScaleZ; // From the shared mesh to this body at unit size.
        public readonly float HairLength, HairDensity, TailLength;
        readonly float halfLength, depth, suppleness, rollAxis;

        public CellLook(in Genome genes) : this(CellMorphology.Describe(genes), genes) { }

        CellLook(MorphologyDescriptor shape, in Genome genes)
        {
            Shape = shape; Variant = CellMorphology.Variant(shape); Mesh = CellMorphology.DescribeVariant(Variant);
            ScaleX = shape.Length / Mesh.Length; ScaleY = shape.Height / Mesh.Height; ScaleZ = shape.Width / Mesh.Width;
            halfLength = Mesh.Length * .5f; depth = shape.Arc / ScaleZ;
            suppleness = shape.Family == MorphologyFamily.Amoeba ? 0 : (shape.Family == MorphologyFamily.Ciliate ? .05f : .17f) * (1 - .6f * genes.Membrane) * shape.Length / ScaleZ;
            rollAxis = -CellMorphology.SpiralLift(Mesh);
            // Ciliates earn a denser coat by a stronger uptake and lose it gradually, rods by stickiness.
            bool ciliate = shape.Family == MorphologyFamily.Ciliate;
            HairLength = ciliate ? Mix(.4f, 2.2f, (genes.Sensitivity - .4f) / .6f) : Mix(.3f, 2.4f, genes.Adhesion);
            HairDensity = ciliate ? Mix(.35f, 1, (genes.Uptake - 1.04f) / .41f) : Mix(.1f, 1, genes.Adhesion);
            TailLength = Mix(.6f, 1.35f, (genes.Speed - .6f) / 1.4f);
        }

        // Taper, arc and shift in the units of the shared mesh. A turning cell bends: both of its ends lean into the turn.
        public (float Taper, float Arc, float Shift) Curve(float turn = 0)
        {
            float bent = depth - suppleness * turn;
            return (Shape.Taper / halfLength, bent / (halfLength * halfLength), bent * .5f);
        }

        public float PseudopodAmplitude(float activity) => Shape.Family == MorphologyFamily.Amoeba ? .32f + Shape.Protrusion * .36f + activity * .04f : 0;

        // Thrust, steering, then the roll of a spiral or the direction in which an amoeba crawls,
        // and the axis of that roll, the lag of the amoeba's rear or the length of a tail.
        public (float Drive, float Turn, float Angle, float Extra) Motion(CellAnimation animation, float phase)
        {
            if (Shape.Family == MorphologyFamily.Amoeba)
                return animation == null ? (0, 0, 0, 0) : (animation.Drive, animation.Turn, animation.Aim, animation.Lag);
            bool spiral = Shape.Family == MorphologyFamily.Spiral;
            float extra = spiral ? rollAxis : TailLength;
            if (animation == null) return (0, 0, 0, extra);
            return (animation.Drive, animation.Turn, spiral ? phase * .5f : 0, extra);
        }

        public MembraneDeformation Deform(CellAnimation animation, float phase, float pinch)
        {
            var curve = Curve(animation == null ? 0 : animation.Turn); var motion = Motion(animation, phase);
            return new MembraneDeformation(phase, PseudopodAmplitude(animation == null ? 0 : animation.Activity), pinch,
                curve.Taper, curve.Arc, curve.Shift, motion.Drive, motion.Turn, motion.Angle, motion.Extra, Shape.Family == MorphologyFamily.Spiral);
        }

        static float Mix(float a, float b, float t) => a + (b - a) * Math.Max(0, Math.Min(1, t));
    }
}

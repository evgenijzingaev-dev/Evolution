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
        public (float Taper, float Arc, float Shift) Curve(float turn = 0, float rest = 0)
        {
            float bent = (depth - suppleness * turn) * (1 - rest);
            return (Shape.Taper / halfLength, bent / (halfLength * halfLength), bent * .5f);
        }

        // A spore draws in its pseudopods, hairs and tail.
        public float PseudopodAmplitude(float activity, float rest = 0) =>
            Shape.Family == MorphologyFamily.Amoeba ? (.32f + Shape.Protrusion * .36f + activity * .04f) * (1 - .9f * rest) : 0;
        public float Hair(float rest) => HairLength * (1 - .9f * rest);

        // How a body changes its measures as it closes into a spore: towards a small ball. A spiral only pulls its turns together.
        public (float X, float Y, float Z) Close(float rest)
        {
            float ball = .85f * (float)Math.Pow(Shape.Length * Shape.Height * Shape.Width, 1 / 3.0), full = rest * (Shape.Family == MorphologyFamily.Spiral ? .5f : .9f);
            return (1 + (ball / Shape.Length - 1) * full, 1 + (ball / Shape.Height - 1) * full, 1 + (ball / Shape.Width - 1) * full);
        }

        // Thrust, steering, then the roll of a spiral or the direction in which an amoeba crawls,
        // and the axis of that roll, the lag of the amoeba's rear or the length of a tail.
        public (float Drive, float Turn, float Angle, float Extra) Motion(CellAnimation animation, float phase)
        {
            if (Shape.Family == MorphologyFamily.Amoeba)
                return animation == null ? (0, 0, 0, 0) : (animation.Drive, animation.Turn, animation.Aim, animation.Lag);
            bool spiral = Shape.Family == MorphologyFamily.Spiral;
            float extra = spiral ? rollAxis : TailLength;
            if (animation == null) return (0, 0, 0, extra);
            if (!spiral) extra *= 1 - .9f * animation.Rest;
            return (animation.Drive, animation.Turn, spiral ? phase * .5f : 0, extra);
        }

        public MembraneDeformation Deform(CellAnimation animation, float phase, float pinch)
        {
            float rest = animation == null ? 0 : animation.Rest;
            var curve = Curve(animation == null ? 0 : animation.Turn, rest); var motion = Motion(animation, phase);
            return new MembraneDeformation(phase, PseudopodAmplitude(animation == null ? 0 : animation.Activity, rest), pinch,
                curve.Taper, curve.Arc, curve.Shift, motion.Drive, motion.Turn, motion.Angle, motion.Extra, Shape.Family == MorphologyFamily.Spiral,
                Shape.Family == MorphologyFamily.Spiral ? 0 : .9f * rest, new MorphologyPoint(Mesh.Length * .5f, Mesh.Height * .5f, Mesh.Width * .5f));
        }

        static float Mix(float a, float b, float t) => a + (b - a) * Math.Max(0, Math.Min(1, t));
    }
}

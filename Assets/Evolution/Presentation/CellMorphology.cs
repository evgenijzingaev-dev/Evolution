using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    public readonly struct MorphologyPoint
    {
        public readonly float X, Y, Z;

        public MorphologyPoint(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    public readonly struct MorphologyDescriptor
    {
        public readonly MorphologyFamily Family;
        public readonly float Length, Height, Width, Protrusion, Bend;
        public readonly float Arc, Taper; // Drawn by MembraneDeformation, so one mesh serves every curvature.
        internal readonly float Detail;

        internal MorphologyDescriptor(MorphologyFamily family, float length, float height, float width, float detail, float protrusion, float bend, float arc, float taper)
        {
            Family = family;
            Length = length;
            Height = height;
            Width = width;
            Detail = detail;
            Protrusion = protrusion;
            Bend = bend;
            Arc = arc;
            Taper = taper;
        }

        // A conservative ellipsoid for organelles, including the offset of a bent cell.
        public MorphologyPoint InteriorCenter => new MorphologyPoint(0, 0,
            Family == MorphologyFamily.CurvedRod ? CellMorphology.CurvedRodArc * Bend * Width * .5f : 0);

        public MorphologyPoint InteriorRadii => Family == MorphologyFamily.Spiral
            ? new MorphologyPoint(.017f * Length, .11f * Height, .09f * Width)
            : new MorphologyPoint(.2f * Length, .24f * Height, .24f * Width);
    }

    // The family and form are visual expressions of the same inherited traits used by gameplay.
    // Mesh variants quantize only contour details. Renderers can still scale each axis continuously.
    public static partial class CellMorphology
    {
        const int VariantsPerFamily = 3;
        internal const float CurvedRodArc = 1.2f;
        public const int VariantCount = ((int)MorphologyFamily.Coccus + 1) * VariantsPerFamily;

        public static int FlagellumSegments(MorphologyFamily family, bool detailed)
            => family != MorphologyFamily.Flagellate ? 0 : detailed ? 10 : 5;

        public static MorphologyDescriptor Describe(Genome genes)
        {
            var shape = CellShape.Of(genes);
            float speed = Unit((genes.Speed - .6f) / 1.2f);
            float uptake = Unit((genes.Uptake - .65f) / 1.05f);
            float sensitivity = Unit(genes.Sensitivity);
            float organic = Unit(genes.OrganicSpecialization);
            float detail = Unit(.30f * sensitivity + .28f * organic + .22f * uptake + .20f * speed);
            return Descriptor(shape.Family, shape.Length, shape.Height, shape.Width, detail, shape.Bend, shape.Taper);
        }

        public static int Variant(MorphologyDescriptor descriptor)
        {
            int level = Math.Min(VariantsPerFamily - 1, (int)(descriptor.Detail * VariantsPerFamily));
            return (int)descriptor.Family * VariantsPerFamily + level;
        }

        public static MorphologyDescriptor DescribeVariant(int variant)
        {
            if (variant < 0 || variant >= VariantCount) throw new ArgumentOutOfRangeException(nameof(variant));
            var family = (MorphologyFamily)(variant / VariantsPerFamily);
            float detail = (variant % VariantsPerFamily + .5f) / VariantsPerFamily;
            CellShape.Dimensions(family, out float length, out float height, out float width);
            return Descriptor(family, length, height, width, detail);
        }

        // Taper, arc and shift for MembraneDeformation, in the units of the shared mesh.
        // A turning cell leans: both of its ends lag behind on the inner side.
        public static (float Taper, float Arc, float Shift) Curvature(MorphologyDescriptor exact, MorphologyDescriptor mesh, float lean = 0)
        {
            float half = mesh.Length * .5f;
            float depth = (exact.Arc - lean * exact.Length) * mesh.Width / exact.Width;
            return (exact.Taper / half, depth / (half * half), depth * .5f);
        }

        static MorphologyDescriptor Descriptor(MorphologyFamily family, float length, float height, float width, float detail,
            float arc = 0, float taper = 0)
        {
            float protrusion = .12f + .25f * detail;
            float bend = .65f + .46f * detail;
            return new MorphologyDescriptor(family, length, height, width, detail, protrusion, bend, arc, taper);
        }

        static float Unit(float value) => Math.Max(0, Math.Min(1, value));
    }
}

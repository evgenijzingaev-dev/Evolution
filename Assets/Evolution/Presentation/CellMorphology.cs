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
        internal readonly float Detail;

        internal MorphologyDescriptor(MorphologyFamily family, float length, float height, float width, float detail, float protrusion, float bend)
        {
            Family = family;
            Length = length;
            Height = height;
            Width = width;
            Detail = detail;
            Protrusion = protrusion;
            Bend = bend;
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

        public static (int Bands, int Around, int Segments) CiliumLayout(float sensitivity, bool detailed)
        {
            int around = 12 + 2 * (int)Math.Round(Unit(sensitivity) * 2);
            return detailed ? (4, around, 2) : (2, around / 2, 1);
        }

        public static MorphologyDescriptor Describe(Genome genes)
        {
            var shape = CellShape.Of(genes);
            float speed = Unit((genes.Speed - .6f) / 1.2f);
            float uptake = Unit((genes.Uptake - .65f) / 1.05f);
            float sensitivity = Unit(genes.Sensitivity);
            float organic = Unit(genes.OrganicSpecialization);
            float detail = Unit(.30f * sensitivity + .28f * organic + .22f * uptake + .20f * speed);
            return Descriptor(shape.Family, shape.Length, shape.Height, shape.Width, detail);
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

        static MorphologyDescriptor Descriptor(MorphologyFamily family, float length, float height, float width, float detail)
        {
            float protrusion = .12f + .25f * detail;
            float bend = .65f + .46f * detail;
            return new MorphologyDescriptor(family, length, height, width, detail, protrusion, bend);
        }

        static float Unit(float value) => Math.Max(0, Math.Min(1, value));
    }
}

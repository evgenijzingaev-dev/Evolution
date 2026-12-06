using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    public enum MorphologyFamily { Amoeba, Ciliate, Flagellate, Rod, CurvedRod, Spiral, Diatom, Coccus }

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
            var family = FamilyOf(genes);
            float speed = Unit((genes.Speed - .6f) / 1.2f);
            float uptake = Unit((genes.Uptake - .65f) / 1.05f);
            float membrane = Unit(genes.Membrane);
            float sensitivity = Unit(genes.Sensitivity);
            float organic = Unit(genes.OrganicSpecialization);
            float detail = Unit(.30f * sensitivity + .28f * organic + .22f * uptake + .20f * speed);
            Dimensions(family, out float length, out float height, out float width);
            return Descriptor(family, length * (.91f + .18f * speed), height * (.90f + .20f * membrane),
                width * (.88f + .24f * uptake), detail);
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
            Dimensions(family, out float length, out float height, out float width);
            return Descriptor(family, length, height, width, detail);
        }

        static MorphologyFamily FamilyOf(Genome g)
        {
            if (g.Membrane >= .69f && (g.Photosynthesis >= .37f || g.Membrane >= .88f)) return MorphologyFamily.Diatom;
            if (g.Speed >= 1.2f && (g.Sensitivity >= .56f || g.Predation >= .43f)) return MorphologyFamily.Flagellate;
            if (g.Uptake >= 1.04f && g.Sensitivity >= .42f && g.Speed >= .83f) return MorphologyFamily.Ciliate;
            if (g.Speed <= .96f && g.Membrane < .62f && g.Uptake >= .9f
                && (g.OrganicSpecialization >= .45f || g.Adhesion >= .60f)) return MorphologyFamily.Amoeba;
            if (g.Speed <= .94f && g.Uptake < 1.05f
                && (g.Adhesion >= .48f || g.Sensitivity <= .34f)) return MorphologyFamily.Coccus;
            if (g.Speed >= 1.18f && (g.Sensitivity >= .34f || g.OrganicSpecialization >= .66f)) return MorphologyFamily.Spiral;
            if (g.Speed >= .99f && (g.Sensitivity >= .46f || g.OrganicSpecialization >= .54f)) return MorphologyFamily.CurvedRod;
            return MorphologyFamily.Rod;
        }

        static MorphologyDescriptor Descriptor(MorphologyFamily family, float length, float height, float width, float detail)
        {
            float protrusion = .12f + .25f * detail;
            float bend = .65f + .46f * detail;
            return new MorphologyDescriptor(family, length, height, width, detail, protrusion, bend);
        }

        static void Dimensions(MorphologyFamily family, out float length, out float height, out float width)
        {
            switch (family) {
                case MorphologyFamily.Amoeba: length = 1.02f; height = .57f; width = .94f; break;
                case MorphologyFamily.Ciliate: length = 1.82f; height = .61f; width = .82f; break;
                case MorphologyFamily.Flagellate: length = 1.66f; height = .58f; width = .68f; break;
                case MorphologyFamily.Rod: length = 1.7f; height = .47f; width = .49f; break;
                case MorphologyFamily.CurvedRod: length = 1.62f; height = .46f; width = .61f; break;
                case MorphologyFamily.Spiral: length = 1.96f; height = .34f; width = .39f; break;
                case MorphologyFamily.Diatom: length = 1.61f; height = .43f; width = .85f; break;
                default: length = .98f; height = .91f; width = .98f; break;
            }
        }

        static float Unit(float value) => Math.Max(0, Math.Min(1, value));
    }
}

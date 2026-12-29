using System;
namespace Evolution.Core
{
    public enum MorphologyFamily { Amoeba, Ciliate, Flagellate, Rod, CurvedRod, Spiral, Diatom, Coccus }

    // Inherited body proportions at unit size, shared by physical contacts and the drawn membrane.
    public readonly struct CellShape
    {
        public readonly MorphologyFamily Family;
        public readonly float Length, Height, Width;
        public readonly float Bend;  // Depth of the arc of the whole body along +Z, at unit size; negative bends the other way.
        public readonly float Taper; // How much wider the front is than the middle; negative makes the rear wider.
        CellShape(MorphologyFamily family, float length, float height, float width, float bend, float taper)
        { Family = family; Length = length; Height = height; Width = width; Bend = bend; Taper = taper; }

        public static CellShape Of(in Genome genes)
        {
            var family = FamilyOf(genes);
            float speed = Unit((genes.Speed - .6f) / 1.2f);
            float uptake = Unit((genes.Uptake - .65f) / 1.05f);
            Dimensions(family, out float length, out float height, out float width);
            if (family != MorphologyFamily.Spiral && family != MorphologyFamily.CurvedRod) {
                // A thickening wall in the light brings the body closer to a diatom before it becomes one.
                float armour = .7f * Unit((genes.Membrane - .42f) / .27f) * Unit((genes.Photosynthesis - .17f) / .20f);
                Dimensions(MorphologyFamily.Diatom, out float shell, out _, out float valve);
                length += (shell - length) * armour; width += (valve - width) * armour;
            }
            length *= .78f + .44f * speed; width *= .70f + .60f * uptake;
            // A stiff wall keeps a cell straight.
            float bend = Lean(genes.RolePattern) * .28f * length * (1 - .6f * Unit(genes.Membrane)) * Suppleness(family);
            return new CellShape(family, length, height * (.84f + .32f * Unit(genes.Membrane)), width,
                bend, family == MorphologyFamily.Amoeba ? 0 : Lean(genes.Transport) * .40f);
        }

        // From -1 to 1, steepest around the middle, so that small mutations already show.
        static float Lean(float gene)
        {
            float x = 2 * Unit(gene) - 1;
            return x * (1.6f - .6f * Math.Abs(x));
        }

        static float Suppleness(MorphologyFamily family)
        {
            switch (family) {
                case MorphologyFamily.CurvedRod: return .2f; // Already bent: more would leave the solid outline.
                case MorphologyFamily.Amoeba: return 0; // It has no lasting front to bend or to widen.
                case MorphologyFamily.Coccus: case MorphologyFamily.Diatom: return .6f;
                case MorphologyFamily.Spiral: return .7f;
                default: return 1;
            }
        }

        public static MorphologyFamily FamilyOf(in Genome g)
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

        public static void Dimensions(MorphologyFamily family, out float length, out float height, out float width)
        {
            switch (family) {
                case MorphologyFamily.Amoeba: length = 1.18f; height = .56f; width = 1.05f; break;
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

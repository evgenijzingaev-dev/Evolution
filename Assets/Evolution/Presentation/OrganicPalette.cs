using UnityEngine;

namespace Evolution.Presentation
{
    /// <summary>
    /// Shared art direction palette for the organic biological semi-realism look.
    /// Keep colors muted and let lighting/material response provide most of the depth.
    /// </summary>
    public static class OrganicPalette
    {
        // Water: cool teal, with enough luminance separation to keep small organisms readable.
        public static readonly Color WaterDeep = Hex(0x102B38);
        public static readonly Color WaterMid = Hex(0x24505A);
        public static readonly Color WaterLight = Hex(0x477A78);
        public static readonly Color WaterHaze = Hex(0x91B6A9);
        public static readonly Color SuspendedMatter = Hex(0xB4C9B5);

        // Living tissue: restrained pigments, not a rigid species-to-color mapping.
        public static readonly Color Cytoplasm = Hex(0xD6B98A);
        public static readonly Color Membrane = Hex(0xE5D6AE);
        public static readonly Color WarmPigment = Hex(0xC77F61);
        public static readonly Color GreenPigment = Hex(0x779B70);
        public static readonly Color CoolPigment = Hex(0x6E9FA0);
        public static readonly Color Nucleus = Hex(0x785F69);
        public static readonly Color Organelle = Hex(0xD89B68);

        // Gameplay signals are deliberately distinct from natural tissue colors.
        public static readonly Color FoodSignal = Hex(0xD9B76D);
        public static readonly Color DangerSignal = Hex(0xD77967);
        public static readonly Color SelectionSignal = Hex(0xE8D59A);

        static Color Hex(uint rgb)
        {
            return new Color(
                ((rgb >> 16) & 0xff) / 255f,
                ((rgb >> 8) & 0xff) / 255f,
                (rgb & 0xff) / 255f,
                1f);
        }
    }
}

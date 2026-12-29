using UnityEngine;

namespace Evolution.Runtime
{
    /// <summary>
    /// Pigments of living cells, chosen to glow in the blue lagoon.
    /// Most are sea colours. The glowing rim, not a loud hue, sets a cell apart from the water.
    /// </summary>
    public static class OrganicPalette
    {
        public static readonly Color Membrane = Hex(0xFFCB5C);
        public static readonly Color WarmPigment = Hex(0xFF7A62);
        public static readonly Color GreenPigment = Hex(0x86EC8A);
        public static readonly Color CoolPigment = Hex(0x6FDCEB);
        // Lineages lean towards one of these, so relatives look alike and strangers do not.
        // Sea colours fill the list. Lilac and amber close it, so they stay a rare accent.
        public static readonly Color[] Lineages = {
            Hex(0x52E6E6), Hex(0x5CF09A), Hex(0x7FB4FF), Hex(0xB4F070), Hex(0x3FE0BE), Hex(0x6FD0FF),
            Hex(0x5CF09A), Hex(0x7FB4FF), Hex(0xB4F070), Hex(0x52E6E6), Hex(0xC0A4FF), Hex(0xFFB43C)
        };

        // Mixed pigments turn grey, so bring the mixture back to a clean colour of the same hue.
        public static Color Clean(Color color)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out _);
            return Color.HSVToRGB(hue, Mathf.Max(.48f, saturation), 1);
        }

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

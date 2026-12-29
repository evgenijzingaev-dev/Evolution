using UnityEngine;

namespace Evolution.Runtime
{
    /// <summary>
    /// Pigments of living cells, chosen to glow in the blue lagoon.
    /// None of them is a plain blue, so a cell never sinks into the water.
    /// </summary>
    public static class OrganicPalette
    {
        public static readonly Color Membrane = Hex(0xFFCB5C);
        public static readonly Color WarmPigment = Hex(0xFF5F50);
        public static readonly Color GreenPigment = Hex(0x86E85A);
        public static readonly Color CoolPigment = Hex(0x6FEAD8);
        // Lineages lean towards one of these, so relatives look alike and strangers do not.
        public static readonly Color[] Lineages = { Hex(0xD79BFF), Hex(0xFF93BC), Hex(0xFFD24D), Hex(0x7DF5B8), Hex(0xFF9A62) };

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

using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Evolution.Localization;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class LocalizationTests
    {
        [Test] public void DefaultLanguageIsRussianAndEveryKeyHasLocalizedText()
        {
            Assert.AreSame(GameText.Russian, GameText.Current);
            foreach (TextKey key in Enum.GetValues(typeof(TextKey))) {
                string text = GameText.Get(key);
                Assert.IsNotEmpty(text, key.ToString());
                // Keep the EVOLUTION brand, standard temperature unit and format placeholders.
                string visible = Regex.Replace(text, @"\{\d+(?::[^}]+)?\}", "").Replace("EVOLUTION", "").Replace("°C", "");
                // The 3D notation and standard keycap labels are shared across languages.
                visible = Regex.Replace(visible, @"\b(?:3D|WASD|E|F|G|H|P|Q|R|T|X|Y|Z|Home|Esc|Tab)\b", "");
                Assert.IsFalse(Regex.IsMatch(visible, "[A-Za-z]"), $"Untranslated UI string: {key}");
            }
        }

        [TestCase(1, "1 клетка")] [TestCase(2, "2 клетки")] [TestCase(5, "5 клеток")] [TestCase(11, "11 клеток")] [TestCase(14, "14 клеток")]
        [TestCase(21, "21 клетка")] [TestCase(112, "112 клеток")] [TestCase(2251, "2251 клетка")] [TestCase(0, "0 клеток")]
        public void CountsUseTheRightRussianForm(int number, string expected) =>
            Assert.AreEqual(expected, GameText.Count(number, TextKey.CellForms));

        [Test] public void RussianNumberFormattingDoesNotDependOnSystemLanguage()
        {
            var previous = CultureInfo.CurrentCulture;
            try {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                Assert.AreEqual("Температура: 22,5 °C", GameText.Format(TextKey.Temperature, 22.5f));
                Assert.AreEqual("10×", GameText.Format(TextKey.TimeScale, 10));
                foreach (TextKey key in Enum.GetValues(typeof(TextKey)))
                    Assert.DoesNotThrow(() => GameText.Format(key, 1, 2, 3, 4, 5, 6, 7, 8), key.ToString());
            } finally { CultureInfo.CurrentCulture = previous; }
        }
    }
}

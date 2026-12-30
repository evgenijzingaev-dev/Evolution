using Evolution.Presentation;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class SpeciesSkinTests
    {
        [Test] public void TheFirstSpeciesIsPlainAndEveryLaterOneIsMarked()
        {
            for (int species = 0; species < 200; species++) {
                int pattern = SpeciesSkin.Pattern(species); float most = 0, least = 1;
                for (float x = -.8f; x <= .8f; x += .05f) for (float z = -.4f; z <= .4f; z += .05f) {
                    float mark = SpeciesSkin.Marking(x, z, pattern);
                    most = System.Math.Max(most, mark); least = System.Math.Min(least, mark);
                }
                if (species < 2) Assert.That(most, Is.Zero);
                else Assert.That(most - least, Is.GreaterThan(.3f), "species " + species);
            }
        }
        [Test] public void EachPatternHasItsOwnBadgeOnAClearBackground()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int species = 1; species <= SpeciesSkin.Kinds + 1; species++) {
                var badge = SpeciesSkin.Badge(SpeciesSkin.Pattern(species));
                Assert.That(badge[3], Is.Zero);
                Assert.That(badge[(SpeciesSkin.BadgeHeight / 2 * SpeciesSkin.BadgeWidth + SpeciesSkin.BadgeWidth / 2) * 4 + 3], Is.EqualTo(255));
                Assert.That(seen.Add(System.Convert.ToBase64String(badge)), "species " + species);
            }
        }
    }
}

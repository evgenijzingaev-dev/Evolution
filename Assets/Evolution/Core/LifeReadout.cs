using System;
namespace Evolution.Core
{
    // Energy a cell gained recently. Older meals fade, so a single tick does not decide the answer.
    public struct RecentDiet
    {
        const float MemorySeconds = 20;
        public float Light, Substrate, Organic, Prey;
        public float Total => Light + Substrate + Organic + Prey;
        internal void Add(in EnergyBudget meal, float dt)
        {
            float keep = Math.Max(0, 1 - dt / MemorySeconds);
            Light = Light * keep + meal.Light; Substrate = Substrate * keep + meal.Substrate;
            Organic = Organic * keep + meal.Organic; Prey = Prey * keep + meal.Prey;
        }
    }
    public enum Livelihood { Unfed, Light, Minerals, Remains, Prey }
    public enum Hindrance { None, Predator, Toxins, Temperature, Darkness, Hunger, Growing, Illness }
    // Explains a cell in two answers: what feeds it and what holds it back. It never affects the world.
    public static class LifeReadout
    {
        public static Livelihood Source(in Cell c)
        {
            var d = c.Diet; float best = Math.Max(Math.Max(d.Light, d.Substrate), Math.Max(d.Organic, d.Prey));
            if (best <= 0) return Livelihood.Unfed;
            if (best == d.Light) return Livelihood.Light;
            if (best == d.Substrate) return Livelihood.Minerals;
            return best == d.Organic ? Livelihood.Remains : Livelihood.Prey;
        }
        // The most urgent problem wins.
        public static Hindrance Problem(in Cell c, in OceanSample place)
        {
            if (c.DamageSourceId != 0 || c.Activity == CellActivity.Fleeing) return Hindrance.Predator;
            if (c.VirusId != 0) return Hindrance.Illness;
            if (Ecology.Stress(c, place) > .08f) return Hindrance.Toxins;
            if (Biology.Efficiency(c.Genes, place.Temperature) < .8f) return Hindrance.Temperature;
            bool hungry = c.Energy < Biology.Capacity(c.Genes) * .35f;
            if (hungry && c.Genes.Photosynthesis > .3f && place.Light < .3f) return Hindrance.Darkness;
            if (hungry) return Hindrance.Hunger;
            return c.Growth < 1 ? Hindrance.Growing : Hindrance.None;
        }
    }
}

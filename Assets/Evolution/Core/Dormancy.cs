using System;
namespace Evolution.Core
{
    // A lone starving cell with a thick enough membrane shrinks into a spore and drifts until there is something to live on.
    // It gains nothing meanwhile: it only spends less, and dies if better times do not come.
    public static class Dormancy
    {
        public const float Membrane = .3f, // Least membrane that holds a spore together.
            Hunger = .15f, // Share of the full reserve at which a cell gives up feeding.
            Upkeep = .04f, Ageing = .25f, Stress = .3f, // Shares of the usual.
            Shell = .8f, // Added defense.
            PoorFood = .2f, GoodFood = .6f; // Energy within reach that keeps a cell awake and that wakes a spore.
        public const int CheckTicks = 20;
        public static bool CanRest(in Cell c) => c.ColonyId == 0 && c.Genes.Membrane >= Membrane && c.Genes.Predation < .3f && !c.Consumed;
    }
    public sealed partial class Simulation
    {
        public int Spores { get; private set; }
        bool sporesTold;
        bool FoodWithin(in Cell c, int tile, in OceanSample water, float needed)
        {
            float efficiency = Biology.Efficiency(c.Genes, water.Temperature);
            return nutrients[tile] * Biology.SubstrateYieldAt(c.Genes, efficiency)
                + organicEnergy[tile] * Biology.OrganicAssimilationAt(c.Genes, efficiency) * (.2f + .8f * c.Genes.OrganicSpecialization) >= needed
                || Ecology.PhotoRateAt(c, water, efficiency) > Multicellularity.Cost(c, water.Temperature) * (needed > Dormancy.PoorFood ? 1.2f : 1);
        }
        // True when the cell spends this step as a spore: it neither eats nor swims.
        bool Rest(ref Cell c, int tile, in OceanSample water, float dt)
        {
            bool check = (Tick + c.Id) % Dormancy.CheckTicks == 0;
            if (!c.Spore) {
                if (!check || c.Energy >= Biology.Capacity(c.Genes) * Dormancy.Hunger || c.Id == ControlledId || !Dormancy.CanRest(c)
                    || FoodWithin(c, tile, water, Dormancy.PoorFood)) return false;
                c.Spore = true;
            } else if (!Dormancy.CanRest(c) || check && FoodWithin(c, tile, water, Dormancy.GoodFood)) { c.Spore = false; return false; }
            c.Age -= dt * (1 - Dormancy.Ageing);
            c.Budget.Upkeep = Multicellularity.Cost(c, water.Temperature) * Dormancy.Upkeep * dt; c.Budget.Stress = Ecology.Stress(c, water) * Dormancy.Stress * dt;
            c.Energy -= c.Budget.Upkeep + c.Budget.Stress; c.FoodLastStep = 0; c.Digestion = Math.Max(0, c.Digestion - dt * .6f);
            c.Activity = CellActivity.Wandering; c.TargetId = 0;
            return true;
        }
        void SurveySpores()
        {
            Spores = 0; int someone = -1;
            for (int i = 0; i < Count; i++) if (cells[i].Spore) { Spores++; someone = i; }
            if (Spores < 20 || sporesTold) return;
            sporesTold = true; Journal.AddAt(cells[someone].X, cells[someone].Z, Tick, EvolutionRecordKind.SporesFormed, cells[someone].SpeciesId, Spores);
        }
    }
}

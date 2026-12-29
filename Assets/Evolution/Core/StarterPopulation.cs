using System;
namespace Evolution.Core
{
    // The sandbox opens with one small, simple species. Everything after that comes from the simulation.
    public static class StarterPopulation
    {
        public const int Size = 24;
        const float Spread = 9;

        // A plain light-feeding drifter: no hunting, no colonies, moderate everything else.
        // Offspring reach other ways of life only through ordinary inherited mutations.
        public static Genome Species(float temperature) => new Genome {
            Speed = .9f, Size = .9f, Uptake = 1, PreferredTemperature = temperature, OrganicSpecialization = .1f,
            Adhesion = .2f, ColonySize = .1f, Branching = .3f, Differentiation = .2f, Transport = .3f, RolePattern = .5f,
            Photosynthesis = .55f, Predation = .02f, Membrane = .35f, Sensitivity = .5f,
            ThermalTolerance = .5f, ToxinResistance = .3f, EnergyEfficiency = .5f };

        // Founders share one genome and start apart, around the brightest place of the world.
        public static Cell[] Create(SimulationConfig config, uint seed)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var random = new RandomSource(seed);
            float world = config.WorldSize, bestX = world * .5f, bestZ = world * .5f, bestLight = -1;
            for (int z = 0; z < 12; z++) for (int x = 0; x < 12; x++) {
                float px = (x + .5f) / 12 * world, pz = (z + .5f) / 12 * world;
                var sample = OceanEnvironment.Sample(px, pz, world, 0, config.Temperature, config.OceanZones);
                float light = sample.Light - sample.Toxicity;
                if (light > bestLight) { bestLight = light; bestX = px; bestZ = pz; }
            }
            int count = Math.Min(Size, config.Capacity);
            float radius = Math.Min(Spread, world * .4f);
            var genes = Species(config.Temperature);
            var founders = new Cell[count];
            for (int i = 0; i < count; i++) {
                // Sunflower spacing keeps the bodies apart without a retry loop.
                float angle = i * 2.3999632f, distance = radius * (float)Math.Sqrt((i + .5f) / count);
                founders[i] = new Cell { Genes = genes, Energy = Biology.Capacity(genes) * .6f,
                    X = Wrap(bestX + (float)Math.Cos(angle) * distance, world),
                    Z = Wrap(bestZ + (float)Math.Sin(angle) * distance, world),
                    Heading = random.Range(0, 6.283185f) };
            }
            return founders;
        }
        static float Wrap(float value, float world)
        {
            value %= world; if (value < 0) value += world;
            return value < world ? value : 0;
        }
    }
}

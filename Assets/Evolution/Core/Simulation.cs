using System;
namespace Evolution.Core
{
    [Serializable]
    public sealed class SimulationConfig
    {
        public bool OceanZones, Ecosystem, NaturalEvents,
            Viruses, Symbiosis, Places, Dormancy, Skeletons, Storms, Ageing; // Only in ecosystem worlds.
        public int Capacity = 4096, InitialPopulation = 160, GridSize = 32, MaxColonyCells = 16;
        public float WorldSize = 40, StepSeconds = .05f, InitialNutrients = 4,
            NutrientRegeneration = .12f, NutrientCapacity = 8, Temperature = 22,
            MutationProbability = .15f, MutationStrength = .06f, MaxAge = 180,
            InitialOrganicEnergy = 0, OrganicDecayRate = .02f,
            OrganicRain = 0, // Remains sinking to the organic floor from outside, energy per tile and second.
            DayLength = 0; // Seconds from noon to noon; zero is an endless day.
        public void Validate()
        {
            if (MaxColonyCells < 2 || MaxColonyCells > 64 || Capacity < 1 || InitialPopulation < 0 || InitialPopulation > Capacity || GridSize < 2 || GridSize > 512 ||
                !Positive(WorldSize) || !Positive(StepSeconds) || !Positive(MaxAge) || !Positive(NutrientCapacity) ||
                !Nonnegative(InitialNutrients) || !Nonnegative(NutrientRegeneration) ||
                !Nonnegative(InitialOrganicEnergy) || !Nonnegative(OrganicRain) || !Nonnegative(DayLength) || !Nonnegative(OrganicDecayRate) ||
                !Nonnegative(MutationStrength) || !Nonnegative(MutationProbability) || MutationProbability > 1 ||
                float.IsNaN(Temperature) || float.IsInfinity(Temperature)) throw new ArgumentException("Invalid simulation configuration");
        }
        static bool Positive(float x) => x > 0 && !float.IsInfinity(x);
        static bool Nonnegative(float x) => x >= 0 && !float.IsInfinity(x);
        // The observer world: food runs out long before Capacity does, so selection decides who lives.
        public SimulationConfig WithScarceFood()
        {
            var copy = Copy();
            copy.InitialNutrients = 1; copy.NutrientRegeneration = .028f; copy.NutrientCapacity = 2; copy.OrganicRain = .12f; copy.DayLength = 240; copy.Viruses = copy.Symbiosis = copy.Places = copy.Dormancy = copy.Skeletons = copy.Storms = copy.Ageing = true;
            copy.MutationProbability = .3f; copy.MutationStrength = .12f;
            return copy;
        }
        public SimulationConfig Copy() => (SimulationConfig)MemberwiseClone();
    }
    public struct Cell
    {
        public int Id, ParentId, Generation, LineageId, TargetId;
        // Observational contact IDs for the last committed tick; never used by gameplay.
        public int AttackTargetId, DamageSourceId;
        public float Integrity, AttackLastStep, DamageLastStep, TransportLastStep;
        public bool Consumed;
        public CellActivity Activity;
        // Where it was born, and how many generations in a row were born there. Founders have none.
        public WorldRegion BirthRegion;
        public int RegionGenerations;
        public int SpeciesId; // Observational only, see SpeciesTree.
        // The strain it is ill with, how far the illness has gone (0..1), and the strain that it or an ancestor survived.
        public int VirusId, ImmuneTo;
        public float Infection;
        public float Frailty; // Strength lost to old age, see OldAge.
        public bool Hidden; // Among the shells of a dead colony, where hunters do not reach it.
        public bool Spore; // Asleep until there is food, see Dormancy.
        public int PartnerId; // The other cell of a pair, see Symbiosis.
        public int BirthMutationMask; // Actual changed traits relative to the parent at birth.
        public Genome Genes, ParentGenes;
        public float X, Z, Heading, Energy, Age;
        public float AssimilatedEnergy, FoodLastStep;
        public float TargetHeading, AngularVelocity, VelocityX, VelocityZ, SwimSpeed;
        public float Growth, Digestion, RepairLastStep;
        public bool Boosting, Defending, Attacking;
        public EnergyBudget Budget;
        public RecentDiet Diet; // Observational only.
        // Persistent tree edge uses IDs, never dense array indices. ColonyId is derived.
        public int BondParentId, ColonyId, TissueSlot;
        public float BondAngle, Specialization;
        public BodyStage Stage;
        public bool TissueCommitted, Somatic;
        public float HungerSignal;
        public CellRole Role;
    }
    // Dense storage, stable iteration and deferred births. No engine references or per-cell objects.
    public sealed partial class Simulation
    {
        readonly SimulationConfig config;
        readonly Cell[] cells;
        readonly ColonySystem colonies;
        readonly float[] nutrients, organicEnergy, pendingRemains;
        readonly float[] tileRain; // Null without an organic floor.
        public double OrganicRained { get; private set; }
        readonly float[] tileFertility; // Without natural events; the zones themselves never move.
        RandomSource random;
        int nextId;
        public int Count { get; private set; }
        public long Tick { get; private set; }
        public long Births { get; private set; }
        public long Deaths { get; private set; }
        public int ColonyCount => colonies.ColonyCount;
        public int ColonialCells => colonies.ColonialCells;
        public int LargestColony => colonies.LargestColony;
        public float EnergyTransferred { get; private set; }
        public float Temperature { get; private set; }
        public float NutrientRegeneration { get; private set; }
        public SimulationConfig Config => config.Copy();
        public float StepSeconds => config.StepSeconds;
        public float WorldSize => config.WorldSize;
        public uint RandomState => random.State;
        public LineageHistory History { get; } = new LineageHistory();
        public Cell GetCell(int i) { if (i < 0 || i >= Count) throw new ArgumentOutOfRangeException(nameof(i)); return cells[i]; }
        internal int IndexOf(int id)
        {
            if (id > 0) for (int i = 0; i < Count; i++) if (cells[i].Id == id) return i; // Zero means nobody.
            return -1;
        }
        // Free distance between the solid outlines of two cells; negative when they overlap.
        public float BodyGap(int i, int j) => colonies.Gap(cells, i, j, config.WorldSize);
        public OceanSample EnvironmentAt(float x, float z)
        {
            var sample = OceanEnvironment.Sample(x, z, config.WorldSize, PhaseNow(), Temperature, config.OceanZones);
            if (config.OrganicRain > 0 && config.OceanZones) sample.Fertility *= RegionMap.Minerals(x, z, config.WorldSize);
            if (Interventions.Count > 0) Interventions.AddLight(ref sample, x, z, config.WorldSize);
            if (Places.Count > 0) Places.Act(ref sample, x, z, config.WorldSize, Tick, config.StepSeconds);
            sample = ApplyEcology(sample, shade == null ? 1 : shade.At(x, z));
            if (Interventions.Count > 0) Interventions.AddCurrent(ref sample, x, z, config.WorldSize);
            return sample;
        }
        float FloorAt(float x, float z) => config.OceanZones ? RegionMap.Floor(x, z, config.WorldSize) : 0;
        readonly LightShade shade; // Only in ecosystem worlds.
        OceanPhase phase;
        long phaseTick = -1;
        OceanPhase PhaseNow()
        {
            if (phaseTick != Tick) { phase = new OceanPhase(Tick * config.StepSeconds); phaseTick = Tick; }
            return phase;
        }
        public float GetNutrient(int i) => nutrients[i];
        public float GetOrganicEnergy(int i) => organicEnergy[i];
        public Simulation(SimulationConfig settings, uint seed) : this(settings, seed, null) { }
        // Explicit founders support reproducible biological experiments. IDs/links start fresh.
        public Simulation(SimulationConfig settings, uint seed, Cell[] founders)
        {
            settings.Validate(); config = settings.Copy(); random = new RandomSource(seed);
            if (founders != null && founders.Length > config.Capacity) throw new ArgumentException("Too many founders");
            if (config.Ecosystem) shade = new LightShade(config.WorldSize);
            ecologyIndex = new SpatialIndex(config.Capacity, config.WorldSize);
            cells = new Cell[config.Capacity]; colonies = new ColonySystem(config.Capacity, config.WorldSize);
            nutrients = new float[config.GridSize * config.GridSize];
            organicEnergy = new float[nutrients.Length]; tileFertility = new float[nutrients.Length]; pendingRemains = new float[nutrients.Length];
            Temperature = config.Temperature; NutrientRegeneration = config.NutrientRegeneration;
            if (config.OrganicRain > 0 && config.OceanZones) tileRain = new float[nutrients.Length];
            for (int i = 0; i < nutrients.Length; i++) {
                tileFertility[i] = SampleTile(i).Fertility;
                if (tileRain != null) tileRain[i] = config.OrganicRain * FloorAt((i % config.GridSize + .5f) * config.WorldSize / config.GridSize,
                    (i / config.GridSize + .5f) * config.WorldSize / config.GridSize);
                nutrients[i] = Math.Min(config.InitialNutrients * tileFertility[i], config.NutrientCapacity);
                organicEnergy[i] = config.InitialOrganicEnergy;
            }
            for (int i = 0; i < (founders == null ? config.InitialPopulation : founders.Length); i++) {
                if (founders != null) {
                    Cell f = founders[i];
                    if (!Multicellularity.ValidFounder(f, config)) throw new ArgumentException("Invalid founder");
                    f.AttackTargetId = f.DamageSourceId = 0;
                    f.Id = ++nextId; f.LineageId = f.Id; f.Integrity = 1; f.Consumed = false; f.TargetId = 0; f.AttackLastStep = f.DamageLastStep = f.TransportLastStep = 0; f.Activity = CellActivity.Wandering; f.ParentId = -1; f.BondParentId = f.ColonyId = f.TissueSlot = 0;
                    f.TargetHeading = f.Heading; f.AngularVelocity = f.VelocityX = f.VelocityZ = f.SwimSpeed = 0; f.Growth = 1; f.Digestion = 0; f.Budget = default; f.Diet = default;
                    f.BirthMutationMask = 0; f.VirusId = f.ImmuneTo = 0; f.Infection = 0; f.PartnerId = 0; f.Spore = f.Hidden = false; f.Frailty = 0; f.AssimilatedEnergy = f.FoodLastStep = 0; f.TissueCommitted = f.Somatic = false; f.HungerSignal = 0; f.Specialization = 0; f.Role = CellRole.Generalist; f.BondAngle = 0; f.Generation = 0;
                    cells[Count++] = f; continue;
                }
                var g = Genome.Founder(ref random);
                if (config.Ecosystem) g = Genome.EcologicalFounder(g, random.State);
                cells[Count++] = new Cell { Id = ++nextId, ParentId = -1, LineageId = nextId, Integrity = 1, Growth = 1, Genes = g, Energy = Biology.Capacity(g) * .6f,
                    X = random.Range(0, config.WorldSize), Z = random.Range(0, config.WorldSize), Heading = random.Range(0, 6.283185f) };
            }
            for (int i = 0; i < Count; i++) {
                cells[i].BirthRegion = RegionMap.At(cells[i].X, cells[i].Z, config.WorldSize); cells[i].RegionGenerations = 0;
                cells[i].TargetHeading = cells[i].Heading; History.Birth(cells[i], 0);
            }
            colonies.Prepare(cells, Count, config);
            // Explicit founders keep their exact experimental positions; the first ticks part them.
            if (founders == null) colonies.MakeRoom(cells, Count, config);
            if (config.Ecosystem) InitializeEcology(seed);
        }
        // Apply environmental commands at tick boundaries for replay.
        public void SetEnvironment(float temperature, float regeneration)
        {
            if (float.IsNaN(temperature) || float.IsInfinity(temperature) || float.IsNaN(regeneration) || float.IsInfinity(regeneration) || regeneration < 0)
                throw new ArgumentException("Invalid environment");
            Temperature = temperature; NutrientRegeneration = regeneration;
        }
        public void Step()
        {
            float dt = config.StepSeconds;
            var requestedDivision = divisionRequest;
            divisionRequest = null;
            PrepareActions();
            if (shade != null && Tick % LightShade.RefreshTicks == 0) shade.Build(cells, Count);
            if (config.Ecosystem) { UpdateNaturalEvents(); UpdatePlaces(); }
            float eventFertility = EventFertility;
            for (int i = 0; i < nutrients.Length; i++) {
                nutrients[i] = Math.Min(config.NutrientCapacity, nutrients[i] + NutrientRegeneration * (tileFertility[i] * eventFertility) * dt);
                // Decomposition dissipates energy; ecology recovers only part of the loss.
                float decayed = organicEnergy[i] * Math.Min(1, config.OrganicDecayRate * dt);
                organicEnergy[i] -= decayed;
                // Mineralization retains a quarter of the decayed chemical energy, dissipating the rest.
                if (config.Ecosystem) nutrients[i] = Math.Min(config.NutrientCapacity, nutrients[i] + decayed * .125f);
            }
            if (tileRain != null) for (int i = 0; i < tileRain.Length; i++) {
                float fallen = tileRain[i] * dt; organicEnergy[i] += fallen; OrganicRained += fallen;
            }
            if (Interventions.Count > 0) Interventions.Feed(nutrients, config.GridSize, config.WorldSize, config.NutrientCapacity, dt);
            if (Places.Count > 0) Places.Feed(nutrients, config.GridSize, config.WorldSize, config.NutrientCapacity, NutrientRegeneration * eventFertility * dt, Tick, dt);
            if (config.Ecosystem && Tick % 4 == 0) DiffuseResources();
            colonies.Prepare(cells, Count, config);
            colonies.Contact(cells, Count, config, ref random);
            colonies.Prepare(cells, Count, config);
            if (config.Ecosystem) SteerEcology();
            colonies.Move(cells, Count, config, ref random, PhaseNow(), ControlledId, controlX, controlZ, config.Ecosystem, CurrentScale, Interventions);
            // Feed and pay upkeep first, then transport can rescue a hungry living neighbour.
            for (int n = 0; n < Count; n++) {
                int i = config.Ecosystem ? (int)((n + Tick) % Count) : n;
                ref Cell c = ref cells[i]; c.Age += dt; if (config.Ageing) c.Frailty = OldAge.Frailty(c.Age, config.MaxAge); c.AttackLastStep = c.DamageLastStep = c.TransportLastStep = 0;
                c.AttackTargetId = c.DamageSourceId = 0;
                colonies.Develop(ref c, i, dt);
                int tile = Tile(c);
                var local = EnvironmentAt(c.X, c.Z);
                float localTemperature = local.Temperature;
                if (config.Dormancy && Rest(ref c, tile, local, dt)) continue;
                float beforeFood = c.Energy;
                if (config.Ecosystem) {
                    c.Budget.Light = Ecology.Photosynthesize(ref c, ref nutrients[tile], local, dt);
                    SunlightEnergy += c.Budget.Light;
                }
                Biology.Feed(ref c, ref nutrients[tile], ref organicEnergy[tile], localTemperature, dt);
                c.FoodLastStep = Math.Max(0, c.Energy - beforeFood); c.AssimilatedEnergy += c.FoodLastStep;
                c.Budget.Upkeep = Multicellularity.Cost(c, localTemperature, colonies.Protection(i)) * dt;
                c.Budget.Movement = CellMotion.Cost(c) * dt;
                c.Budget.Swimming = CellMotion.SwimmingCost(c) * dt;
                c.Budget.Turning = CellMotion.TurningCost(c) * dt;
                c.Budget.Boost = Math.Max(0, c.Budget.Movement - c.Budget.Swimming - c.Budget.Turning);
                c.Budget.Defense = c.Defending ? (.3f + .5f * c.Genes.Membrane) * dt : 0;
                c.Energy -= c.Budget.Upkeep + c.Budget.Movement + c.Budget.Defense;
                if (config.Ecosystem) {
                    c.Budget.Stress = Ecology.Stress(c, local) * dt; c.Energy -= c.Budget.Stress;

                    if (c.Integrity < 1 && c.Energy > Biology.Capacity(c.Genes) * .25f) {
                        float repair = Math.Min(1 - c.Integrity, .025f * dt);
                        c.RepairLastStep = repair; c.Integrity += repair; c.Budget.Repair = repair * c.Genes.Size * 2; c.Energy -= c.Budget.Repair;
                    }
                }
                if (c.Growth < 1 && c.Energy > Biology.Capacity(c.Genes) * .35f) {
                    float growth = Math.Min(1 - c.Growth, .15f * dt);
                    c.Growth += growth; c.Budget.Growth = growth * c.Genes.Size * .8f; c.Energy -= c.Budget.Growth;
                }
                c.Digestion = Math.Min(1, Math.Max(0, c.Digestion - dt * .6f) + c.FoodLastStep * .7f);
            }
            if (config.Skeletons) TakeCover();
            if (config.Ecosystem) { Hunt(); SpreadViruses(); if (config.Symbiosis) LiveTogether(); }
            EnergyTransferred = colonies.Exchange(cells, Count, dt, config.MaxAge);
            int originalCount = Count, survivors = 0, births = 0;
            // Births use the free tail; stable compaction below cannot overwrite it.
            for (int i = 0; i < originalCount; i++) {
                Cell c = cells[i]; c.Diet.Add(c.Budget, dt);
                bool controlled = c.Id == ControlledId;
                int tile = Tile(c);
                if (c.Energy <= 0 || c.Age >= config.MaxAge || (c.ColonyId == 0 && c.TissueCommitted)) {
                    if (controlled && requestedDivision.HasValue) LastDivisionBlock = DivisionBlock.NoControl;
                    if (c.VirusId != 0 && c.Energy <= 0 && !c.Consumed) Viruses.Lost(c.VirusId);
                    History.Death(c.Id, Tick + 1);
                    if (config.Skeletons) LeaveSkeleton(c);
                    if (!c.Consumed) pendingRemains[tile] += Biology.CarcassEnergy(c); Deaths++; continue;
                }
                if (controlled && requestedDivision.HasValue) {
                    var block = BirthBlock(c, originalCount + births);
                    LastDivisionBlock = block == DivisionBlock.None
                        ? Divide(ref c, i, originalCount, ref births, requestedDivision.Value) : block;
                } else if (!controlled && Biology.CanDivide(c) && originalCount + births < cells.Length) {
                    Divide(ref c, i, originalCount, ref births, DivisionConnection.Natural);
                }
                cells[survivors++] = c;
            }
            Array.Copy(cells, originalCount, cells, survivors, births);
            // Every cell sees only remains from previous ticks, independent of death order.
            for (int i = 0; i < organicEnergy.Length; i++) {
                organicEnergy[i] += pendingRemains[i]; pendingRemains[i] = 0;
            }
            Count = survivors + births;
            bool bondedBirths = false;
            for (int i = survivors; i < Count && !bondedBirths; i++) bondedBirths = cells[i].BondParentId != 0;
            colonies.Prepare(cells, Count, config);
            colonies.Layout(cells, Count, config.WorldSize);
            // A bonded bud takes its place in the colony at once, so neighbours make room for it.
            // Detached newborns already appear in open water.
            if (bondedBirths) colonies.MakeRoom(cells, Count, config);
            Tick++;
            if (config.Ecosystem && Tick >= nextCensusTick) Census();
            if (ControlledId != 0 && !colonies.TryGetIndex(ControlledId, out _)) ClearControl();
        }

        DivisionBlock Divide(ref Cell parent, int parentIndex, int tail, ref int births, DivisionConnection choice)
        {
            var candidate = parent;
            var birthRandom = random;
            var child = new Cell {
                ParentId = parent.Id, ParentGenes = parent.Genes, Generation = parent.Generation + 1,
                LineageId = parent.LineageId, SpeciesId = parent.SpeciesId, ImmuneTo = parent.ImmuneTo, Integrity = 1,
                Genes = parent.Genes.Inherit(ref birthRandom, config.MutationProbability, config.MutationStrength, config.Ecosystem),
                X = Wrap(parent.X + .3f), Z = parent.Z, Heading = birthRandom.Range(0, 6.283185f)
            };
            // Legacy births consume their normal random draws even when provisioning fails.
            if (choice == DivisionConnection.Natural) random = birthRandom;
            if (!Biology.TryDivide(ref candidate, ref child)) return DivisionBlock.Energy;

            child.TargetHeading = child.Heading;
            child.Budget.Start = child.Energy;
            candidate.Budget.Division = Biology.StructureEnergy(child.Genes) + Biology.BirthOverhead(child.Genes) + child.Energy;
            if (choice == DivisionConnection.Retain) {
                var block = colonies.Attach(ref candidate, ref child, parentIndex, config);
                if (block != DivisionBlock.None) return block;
            } else if (choice == DivisionConnection.Separate) {
                // Give a detached bud enough room to swim away before natural adhesion can reconnect it.
                if (!colonies.TryPlaceNewborn(candidate, parentIndex, ref child, CellBody.TouchGap(candidate.Genes, child.Genes) + .25f, config.WorldSize))
                    return DivisionBlock.PopulationFull;
            } else {
                colonies.Retain(ref candidate, ref child, parentIndex, config, ref random);
                // Without open water the parent keeps its energy and tries again later.
                if (child.BondParentId == 0 && !colonies.TryPlaceNewborn(candidate, parentIndex, ref child, 0, config.WorldSize))
                    return DivisionBlock.PopulationFull;
            }

            if (choice != DivisionConnection.Natural) random = birthRandom;
            child.BirthMutationMask = Observation.MutationMask(candidate.Genes, child.Genes);
            child.BirthRegion = RegionMap.At(child.X, child.Z, config.WorldSize);
            child.RegionGenerations = child.BirthRegion == candidate.BirthRegion ? candidate.RegionGenerations + 1 : 1;
            child.Id = ++nextId;
            if (config.Ecosystem) RecordAdaptation(candidate, child);
            if (candidate.Id == ControlledId) {
                LastOffspringId = child.Id;
                LastDivisionParentId = candidate.Id;
                LastDivisionTick = Tick + 1;
                LastDivisionConnection = child.BondParentId == candidate.Id ? DivisionConnection.Retain : DivisionConnection.Separate;
            }
            History.Birth(child, Tick + 1);
            cells[tail + births++] = child;
            Births++;
            parent = candidate;
            return DivisionBlock.None;
        }
        OceanSample SampleTile(int i) => EnvironmentAt((i % config.GridSize + .5f) * config.WorldSize / config.GridSize,
            (i / config.GridSize + .5f) * config.WorldSize / config.GridSize);
        int Tile(in Cell c) => TileAt(c.X, c.Z);
        int TileAt(float x, float z) => Math.Min(config.GridSize - 1, (int)(z / config.WorldSize * config.GridSize)) * config.GridSize
            + Math.Min(config.GridSize - 1, (int)(x / config.WorldSize * config.GridSize));
        float Wrap(float x)
        {
            float wrapped = x - (float)Math.Floor(x / config.WorldSize) * config.WorldSize;
            return wrapped >= config.WorldSize ? 0 : Math.Max(0, wrapped);
        }
    }
}

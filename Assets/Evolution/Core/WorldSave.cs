using System;
using System.Collections.Generic;
using System.IO;
namespace Evolution.Core
{
    // A whole world as bytes. A loaded world continues exactly like the one that was saved.
    // A cell under direct control is released: that mode is not part of the saved game.
    public static class WorldSave
    {
        const uint Magic = 0x4c4f5645; // "EVOL"
        public const int FormatVersion = 13;
        const int HeaderSize = 20; // Magic, version, payload length, checksum.
        public static byte[] Write(Simulation world, uint seed) => Write(world, seed, FormatVersion);
        // Older formats are written only to test that they stay readable.
        internal static byte[] Write(Simulation world, uint seed, int version)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream)) {
                stream.Position = HeaderSize;
                var archive = new SaveArchive(writer, version);
                archive.Value(ref seed); Config(archive, world.Config); world.Archive(archive);
                writer.Flush();
                byte[] bytes = stream.ToArray();
                stream.Position = 0;
                writer.Write(Magic); writer.Write(version); writer.Write(bytes.Length - HeaderSize); writer.Write(Checksum(bytes)); writer.Flush();
                return stream.ToArray();
            }
        }
        // True when the bytes are complete and undamaged. It does not build the world.
        public static bool IsIntact(byte[] bytes) => bytes != null && bytes.Length > HeaderSize && BitConverter.ToUInt32(bytes, 0) == Magic
            && BitConverter.ToInt32(bytes, 8) == bytes.Length - HeaderSize && BitConverter.ToUInt64(bytes, 12) == Checksum(bytes);
        // Throws InvalidDataException for anything that is not a complete readable world.
        public static Simulation Read(byte[] bytes, out uint seed)
        {
            if (!IsIntact(bytes)) throw new InvalidDataException("The saved world is damaged");
            int version = BitConverter.ToInt32(bytes, 4);
            if (version < 1 || version > FormatVersion) throw new InvalidDataException("The saved world has an unknown format");
            seed = 0;
            try {
                using (var stream = new MemoryStream(bytes, HeaderSize, bytes.Length - HeaderSize)) using (var reader = new BinaryReader(stream)) {
                    var archive = new SaveArchive(reader, version);
                    archive.Value(ref seed);
                    var world = new Simulation(Config(archive, new SimulationConfig()), seed, new Cell[0]);
                    world.Archive(archive);
                    if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected data after the saved world");
                    return world;
                }
            } catch (Exception error) when (error is EndOfStreamException || error is ArgumentException || error is IndexOutOfRangeException) {
                throw new InvalidDataException("The saved world cannot be read", error);
            }
        }
        static ulong Checksum(byte[] bytes)
        {
            ulong hash = 14695981039346656037;
            for (int i = HeaderSize; i < bytes.Length; i++) hash = unchecked((hash ^ bytes[i]) * 1099511628211);
            return hash;
        }
        static SimulationConfig Config(SaveArchive a, SimulationConfig c)
        {
            a.Value(ref c.OceanZones); a.Value(ref c.Ecosystem); a.Value(ref c.NaturalEvents);
            a.Value(ref c.Capacity); a.Value(ref c.InitialPopulation); a.Value(ref c.GridSize); a.Value(ref c.MaxColonyCells);
            a.Value(ref c.WorldSize); a.Value(ref c.StepSeconds); a.Value(ref c.InitialNutrients); a.Value(ref c.NutrientRegeneration);
            a.Value(ref c.NutrientCapacity); a.Value(ref c.Temperature); a.Value(ref c.MutationProbability); a.Value(ref c.MutationStrength);
            a.Value(ref c.MaxAge); a.Value(ref c.InitialOrganicEnergy); a.Value(ref c.OrganicDecayRate);
            if (a.Version >= 2) a.Value(ref c.OrganicRain);
            else if (a.Loading && c.Ecosystem && c.OceanZones) c.OrganicRain = new SimulationConfig().WithScarceFood().OrganicRain; // The floor appears in old worlds too.
            if (a.Version >= 4) a.Value(ref c.DayLength);
            if (a.Version >= 5) a.Value(ref c.Viruses);
            if (a.Version >= 6) a.Value(ref c.Symbiosis);
            if (a.Version >= 9) a.Value(ref c.Places);
            if (a.Version >= 10) a.Value(ref c.Dormancy);
            if (a.Version >= 11) a.Value(ref c.Skeletons);
            if (a.Version >= 12) a.Value(ref c.Storms);
            if (a.Version >= 13) a.Value(ref c.Ageing);
            if (a.Loading && c.Capacity > 100000) throw new InvalidDataException("Invalid capacity in a saved world");
            return c;
        }
        internal static void Genes(SaveArchive a, ref Genome g)
        {
            a.Value(ref g.Speed); a.Value(ref g.Size); a.Value(ref g.Uptake); a.Value(ref g.PreferredTemperature); a.Value(ref g.OrganicSpecialization);
            a.Value(ref g.Adhesion); a.Value(ref g.ColonySize); a.Value(ref g.Branching); a.Value(ref g.Differentiation); a.Value(ref g.Transport); a.Value(ref g.RolePattern);
            a.Value(ref g.Photosynthesis); a.Value(ref g.Predation); a.Value(ref g.Membrane); a.Value(ref g.Sensitivity);
            a.Value(ref g.ThermalTolerance); a.Value(ref g.ToxinResistance); a.Value(ref g.EnergyEfficiency);
        }
        internal static void Body(SaveArchive a, ref Cell c)
        {
            a.Value(ref c.Id); a.Value(ref c.ParentId); a.Value(ref c.Generation); a.Value(ref c.LineageId); a.Value(ref c.TargetId);
            a.Value(ref c.AttackTargetId); a.Value(ref c.DamageSourceId);
            a.Value(ref c.Integrity); a.Value(ref c.AttackLastStep); a.Value(ref c.DamageLastStep); a.Value(ref c.TransportLastStep);
            a.Value(ref c.Consumed); c.Activity = (CellActivity)a.Value((int)c.Activity); a.Value(ref c.BirthMutationMask);
            Genes(a, ref c.Genes); Genes(a, ref c.ParentGenes);
            a.Value(ref c.X); a.Value(ref c.Z); a.Value(ref c.Heading); a.Value(ref c.Energy); a.Value(ref c.Age);
            a.Value(ref c.AssimilatedEnergy); a.Value(ref c.FoodLastStep);
            a.Value(ref c.TargetHeading); a.Value(ref c.AngularVelocity); a.Value(ref c.VelocityX); a.Value(ref c.VelocityZ); a.Value(ref c.SwimSpeed);
            a.Value(ref c.Growth); a.Value(ref c.Digestion); a.Value(ref c.RepairLastStep);
            a.Value(ref c.Boosting); a.Value(ref c.Defending); a.Value(ref c.Attacking);
            ref EnergyBudget b = ref c.Budget;
            a.Value(ref b.Start); a.Value(ref b.Substrate); a.Value(ref b.Organic); a.Value(ref b.Light); a.Value(ref b.Prey); a.Value(ref b.Upkeep);
            a.Value(ref b.Movement); a.Value(ref b.Defense); a.Value(ref b.Stress); a.Value(ref b.Repair); a.Value(ref b.Growth); a.Value(ref b.Attack);
            a.Value(ref b.Division); a.Value(ref b.Contact); a.Value(ref b.Transport); a.Value(ref b.PredationLoss);
            a.Value(ref b.Swimming); a.Value(ref b.Turning); a.Value(ref b.Boost);
            a.Value(ref c.Diet.Light); a.Value(ref c.Diet.Substrate); a.Value(ref c.Diet.Organic); a.Value(ref c.Diet.Prey);
            a.Value(ref c.BondParentId); a.Value(ref c.ColonyId); a.Value(ref c.TissueSlot); a.Value(ref c.BondAngle); a.Value(ref c.Specialization);
            c.Stage = (BodyStage)a.Value((int)c.Stage); a.Value(ref c.TissueCommitted); a.Value(ref c.Somatic);
            a.Value(ref c.HungerSignal); c.Role = (CellRole)a.Value((int)c.Role);
            if (a.Version >= 2) { c.BirthRegion = (WorldRegion)a.Value((int)c.BirthRegion); a.Value(ref c.RegionGenerations); }
            if (a.Version >= 3) a.Value(ref c.SpeciesId);
            if (a.Version >= 5) { a.Value(ref c.VirusId); a.Value(ref c.ImmuneTo); a.Value(ref c.Infection); a.Value(ref b.Illness); }
            if (a.Version >= 6) { a.Value(ref c.PartnerId); a.Value(ref b.Partner); }
            if (a.Version >= 10) a.Value(ref c.Spore);
            if (a.Version >= 11) a.Value(ref c.Hidden);
            if (a.Version >= 13) a.Value(ref c.Frailty);
        }
    }
    public sealed partial class Simulation
    {
        internal void Archive(SaveArchive a)
        {
            Count = a.Length(Count, cells.Length);
            Tick = a.Value(Tick); Births = a.Value(Births); Deaths = a.Value(Deaths); a.Value(ref nextId); a.Value(ref random.State);
            EnergyTransferred = a.Value(EnergyTransferred); Temperature = a.Value(Temperature); NutrientRegeneration = a.Value(NutrientRegeneration);
            for (int i = 0; i < Count; i++) WorldSave.Body(a, ref cells[i]);
            a.Values(nutrients); a.Values(organicEnergy);
            History.Archive(a, WorldSave.Genes); Interventions.Archive(a);
            shade?.Archive(a);
            if (config.Ecosystem) ArchiveEcology(a);
            if (!a.Loading) return;
            // Indices and colony sizes are derived. The cells themselves must stay exactly as saved.
            var saved = new Cell[Count]; Array.Copy(cells, saved, Count);
            colonies.Prepare(cells, Count, config);
            Array.Copy(saved, cells, Count);
        }
        void ArchiveEcology(SaveArchive a)
        {
            ActiveEvent = (NaturalEvent)a.Value((int)ActiveEvent); PredationDeaths = a.Value(PredationDeaths);
            SunlightEnergy = a.Value(SunlightEnergy); PredatorCount = a.Value(PredatorCount); a.Value(ref climateRandom.State);
            a.Value(ref eventStartTick); a.Value(ref eventEndTick); a.Value(ref nextEventTick); a.Value(ref nextCensusTick);
            a.Value(ref seenStrategies); a.Value(ref lastPopulation);
            // Sorted by lineage, because the order inside a dictionary depends on its past.
            Map(a, lineageCounts, (int v) => a.Value(v)); Map(a, adaptationMasks, (int v) => a.Value(v));
            Map(a, lineagePlaces, ((float X, float Z) v) => (a.Value(v.X), a.Value(v.Z)));
            Journal.Archive(a); LifeHistory.Archive(a);
            if (a.Version >= 2) { Regions.Archive(a); OrganicRained = a.Value(OrganicRained); }
            if (a.Version >= 3) Species.Archive(a); else if (a.Loading) Species.Begin(cells, Count, Tick);
            if (a.Version >= 5) { Viruses.Archive(a); a.Value(ref virusRandom.State); }
            if (a.Version >= 6) { Pairs = a.Value(Pairs); a.Value(ref pairsTold); }
            if (a.Version >= 7) Memory.Archive(a); else if (a.Loading) Memory.Begin(Tick);
            if (a.Version >= 8) Favourite.Archive(a);
            if (a.Version >= 9) Places.Archive(a);
            if (a.Version >= 10) { Spores = a.Value(Spores); a.Value(ref sporesTold); }
            if (a.Version >= 11) { Skeletons.Archive(a); Hidden = a.Value(Hidden); a.Value(ref skeletonsTold); }
        }
        static int[] Ordered<T>(Dictionary<int, T> map)
        {
            var keys = new int[map.Count]; map.Keys.CopyTo(keys, 0); Array.Sort(keys); return keys;
        }
        void Map<T>(SaveArchive a, Dictionary<int, T> map, Func<T, T> item)
        {
            int count = a.Length(map.Count, 1 << 20);
            if (!a.Loading) { foreach (int key in Ordered(map)) { a.Value(key); item(map[key]); } return; }
            map.Clear();
            for (int i = 0; i < count; i++) { int key = a.Value(0); map.Add(key, item(default)); }
        }
    }
}

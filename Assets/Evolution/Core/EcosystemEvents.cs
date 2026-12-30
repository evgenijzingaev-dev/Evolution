using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    public enum NaturalEvent { None, Cooling, Warming, NutrientShortage, ToxicPulse, CurrentShift, ResourcePulse, PlanktonBloom, Storm }
    public enum EvolutionRecordKind { Climate, ClimateEnded, StrategyAppeared, Adaptation, LineageGrowth, LineageExtinct, PopulationBoom, PopulationDecline, Predation, RegionOpened, SpeciesAppeared, SpeciesExtinct, VirusSpread, VirusGone, PairsFormed, PlaceAppeared, PlaceGone, SporesFormed, SkeletonLeft }
    public struct EvolutionRecord
    {
        public long Tick;
        public EvolutionRecordKind Kind;
        public int Subject, Value;
        // Where it happened. World-wide events have no place.
        public bool HasPlace;
        public float X, Z;
    }
    public sealed class EvolutionJournal
    {
        readonly EvolutionRecord[] entries = new EvolutionRecord[96];
        int cursor;
        public int Count { get; private set; }
        public EvolutionRecord GetRecent(int offset)
        {
            if (offset < 0 || offset >= Count) throw new ArgumentOutOfRangeException(nameof(offset));
            return entries[(cursor - 1 - offset + entries.Length) % entries.Length];
        }
        internal void Archive(SaveArchive a)
        {
            Count = a.Length(Count, entries.Length); cursor = a.Length(cursor, entries.Length - 1);
            for (int i = 0; i < Count; i++) Record(a, ref entries[i]);
            if (a.Version >= 7) {
                int count = a.Length(milestones.Count, 32);
                if (a.Loading) milestones.Clear();
                for (int i = 0; i < count; i++) { var r = a.Loading ? default : milestones[i]; Record(a, ref r); if (a.Loading) milestones.Add(r); }
            } else if (a.Loading) {
                // An older world remembers what its chronicle still holds.
                milestones.Clear();
                for (int i = Count - 1; i >= 0; i--) Remember(GetRecent(i));
            }
        }
        static void Record(SaveArchive a, ref EvolutionRecord r)
        {
            a.Value(ref r.Tick); r.Kind = (EvolutionRecordKind)a.Value((int)r.Kind); a.Value(ref r.Subject); a.Value(ref r.Value);
            a.Value(ref r.HasPlace); a.Value(ref r.X); a.Value(ref r.Z);
        }
        internal void Add(long tick, EvolutionRecordKind kind, int subject = 0, int value = 0) =>
            Add(new EvolutionRecord { Tick = tick, Kind = kind, Subject = subject, Value = value });
        internal void AddAt(float x, float z, long tick, EvolutionRecordKind kind, int subject = 0, int value = 0) =>
            Add(new EvolutionRecord { Tick = tick, Kind = kind, Subject = subject, Value = value, HasPlace = true, X = x, Z = z });
        // What a world is remembered by: every way of life, every region, and the first of other kinds. Never overwritten.
        readonly List<EvolutionRecord> milestones = new List<EvolutionRecord>();
        public IReadOnlyList<EvolutionRecord> Milestones => milestones;
        void Remember(in EvolutionRecord record)
        {
            switch (record.Kind) {
                case EvolutionRecordKind.StrategyAppeared: case EvolutionRecordKind.RegionOpened: break;
                case EvolutionRecordKind.SpeciesAppeared: case EvolutionRecordKind.VirusSpread: case EvolutionRecordKind.PairsFormed: case EvolutionRecordKind.SporesFormed: case EvolutionRecordKind.SkeletonLeft: case EvolutionRecordKind.Predation:
                    foreach (var known in milestones) if (known.Kind == record.Kind) return;
                    break;
                default: return;
            }
            if (milestones.Count < 32) milestones.Add(record);
        }
        void Add(in EvolutionRecord record)
        {
            Remember(record);
            entries[cursor] = record;
            cursor = (cursor + 1) % entries.Length; Count = Math.Min(Count + 1, entries.Length);
        }
    }
    public sealed partial class Simulation
    {
        public RegionProgress Regions { get; } = new RegionProgress();
        public SpeciesTree Species { get; } = new SpeciesTree();
        public LifeHistory LifeHistory { get; } = new LifeHistory();
        public WorldMemory Memory { get; } = new WorldMemory();
        public EvolutionJournal Journal { get; } = new EvolutionJournal();
        public NaturalEvent ActiveEvent { get; private set; }
        public float EventSecondsRemaining => Math.Max(0, (eventEndTick - Tick) * config.StepSeconds);
        public long PredationDeaths { get; private set; }
        public float SunlightEnergy { get; private set; }
        public int PredatorCount { get; private set; }
        public int LivingLineages => lineageCounts.Count;
        readonly Dictionary<int, int> lineageCounts = new Dictionary<int, int>();
        readonly Dictionary<int, int> censusCounts = new Dictionary<int, int>();
        readonly Dictionary<int, (float X, float Z)> lineagePlaces = new Dictionary<int, (float X, float Z)>(); // One member of each lineage.
        readonly Dictionary<int, int> adaptationMasks = new Dictionary<int, int>();
        const float CensusSeconds = 5;
        RandomSource climateRandom;
        long eventStartTick, eventEndTick, nextEventTick, nextCensusTick;
        int seenStrategies, lastPopulation;
        float EventEnvelope => ActiveEvent == NaturalEvent.None ? 0 : Math.Max(0, Math.Min(1,
            Math.Min((Tick - eventStartTick + 1) * config.StepSeconds / 4, (eventEndTick - Tick) * config.StepSeconds / 4)));
        // Strength of the sun now: 1 on average, so a day costs as much as it gives. The world begins in the morning.
        public const float DaySwing = .6f;
        public float Daylight { get { UpdateSun(); return daylight; } }
        // Share of the day that has passed since the last sunrise: noon is .25, midnight .75.
        public float DayTime => config.DayLength <= 0 ? .25f : (float)(Tick * (double)config.StepSeconds / config.DayLength % 1);
        public int Day => config.DayLength <= 0 ? 1 : 1 + (int)(Tick * (double)config.StepSeconds / config.DayLength);
        float daylight = 1;
        long daylightTick = -1;
        void UpdateSun()
        {
            if (daylightTick == Tick) return;
            daylight = config.DayLength <= 0 ? 1 : 1 + DaySwing * (float)Wave.Sin(DayTime); daylightTick = Tick;
        }
        // A storm only moves the water: cells drift apart, food spreads evenly and the light grows dim.
        public const float StormFlow = 5, StormShade = .3f;
        public float Storminess => ActiveEvent == NaturalEvent.Storm ? EventEnvelope : 0;
        internal float CurrentScale => ActiveEvent == NaturalEvent.CurrentShift ? 1 - 2.5f * EventEnvelope : 1 + StormFlow * Storminess;
        void InitializeEcology(uint seed)
        {
            climateRandom = new RandomSource(seed ^ 0xc2b2ae35u); virusRandom = new RandomSource(seed ^ 0x27d4eb2fu); Places.Random = new RandomSource(seed ^ 0x165667b1u);
            nextEventTick = Math.Max(1, (long)(45 / config.StepSeconds));
            Census();
        }
        void UpdateNaturalEvents()
        {
            if (ActiveEvent != NaturalEvent.None && Tick >= eventEndTick) {
                Journal.Add(Tick, EvolutionRecordKind.ClimateEnded, (int)ActiveEvent); ActiveEvent = NaturalEvent.None;
            }
            if (!config.NaturalEvents || Tick < nextEventTick) return;
            ActiveEvent = (NaturalEvent)(1 + (int)(climateRandom.Next() * (config.Storms ? 8 : 7)));
            eventStartTick = Tick;
            eventEndTick = Tick + Math.Max(1, (long)(climateRandom.Range(20, 32) / config.StepSeconds));
            nextEventTick = eventEndTick + Math.Max(1, (long)(climateRandom.Range(28, 50) / config.StepSeconds));
            Journal.Add(Tick, EvolutionRecordKind.Climate, (int)ActiveEvent);
        }
        // Keeps ApplyEcology's float order, so cached tiles give the same result.
        float EventFertility {
            get {
                if (!config.Ecosystem) return 1;
                float strength = EventEnvelope;
                switch (ActiveEvent) {
                    case NaturalEvent.NutrientShortage: return 1 - .6f * strength;
                    case NaturalEvent.ResourcePulse: return 1 + .8f * strength;
                    case NaturalEvent.PlanktonBloom: return 1 + .4f * strength;
                    default: return 1;
                }
            }
        }
        OceanSample ApplyEcology(OceanSample sample, float unshaded)
        {
            if (!config.Ecosystem) return sample;
            sample.Light *= unshaded * Daylight;
            sample.Temperature += 7 * sample.Vent;
            sample.Fertility += .7f * sample.Vent;
            if (ActiveEvent == NaturalEvent.None) return sample;
            float strength = EventEnvelope;
            switch (ActiveEvent) {
                case NaturalEvent.Cooling: sample.Temperature -= 7 * strength; break;
                case NaturalEvent.Warming: sample.Temperature += 7 * strength; break;
                case NaturalEvent.ToxicPulse: sample.Toxicity += .7f * strength; break;
                case NaturalEvent.Storm: sample.Light *= 1 - StormShade * strength; break;
                case NaturalEvent.PlanktonBloom: sample.Light *= 1 + .3f * strength; break;
            }
            sample.Fertility *= EventFertility;
            sample.CurrentX *= CurrentScale; sample.CurrentZ *= CurrentScale;
            return sample;
        }
        void Census()
        {
            censusCounts.Clear(); PredatorCount = 0;
            for (int i = 0; i < Count; i++) {
                Cell c = cells[i]; int id = c.LineageId;
                censusCounts[id] = censusCounts.TryGetValue(id, out int n) ? n + 1 : 1;
                lineagePlaces[id] = (c.X, c.Z);
                if (c.Genes.Predation > .55f) PredatorCount++;
                int strategy = (int)Ecology.Strategy(c);
                if ((seenStrategies & (1 << strategy)) == 0) {
                    seenStrategies |= 1 << strategy; Journal.AddAt(c.X, c.Z, Tick, EvolutionRecordKind.StrategyAppeared, strategy);
                }
            }
            // In order of lineage, so that a loaded world writes the same chronicle.
            foreach (int lineage in Ordered(lineageCounts)) {
                if (!censusCounts.TryGetValue(lineage, out int n)) {
                    var last = lineagePlaces[lineage];
                    Journal.AddAt(last.X, last.Z, Tick, EvolutionRecordKind.LineageExtinct, lineage);
                    adaptationMasks.Remove(lineage); lineagePlaces.Remove(lineage);
                } else if (n >= Math.Max(4, lineageCounts[lineage] * 2)) {
                    var member = lineagePlaces[lineage];
                    Journal.AddAt(member.X, member.Z, Tick, EvolutionRecordKind.LineageGrowth, lineage, n);
                }
            }
            if (lastPopulation > 0) {
                if (Count >= lastPopulation * 1.5f) Journal.Add(Tick, EvolutionRecordKind.PopulationBoom, 0, Count);
                if (Count < lastPopulation * .65f) Journal.Add(Tick, EvolutionRecordKind.PopulationDecline, 0, Count);
            }
            LifeHistory.Take(cells, Count);
            if (Tick == 0) Species.Begin(cells, Count, Tick); else Species.Survey(cells, Count, Tick, Journal);
            SurveyViruses(); SurveySpores();
            SurveyRegions(); Favourite.Survey(Species, cells, Count); Memory.Survey(this, cells, Count, config.StepSeconds);
            lastPopulation = Count; lineageCounts.Clear();
            foreach (var item in censusCounts) lineageCounts.Add(item.Key, item.Value);
            nextCensusTick = Tick + Math.Max(1, (long)(CensusSeconds / config.StepSeconds));
        }
        public float FogAt(float x, float z) => config.OceanZones && config.Ecosystem
            ? RegionMap.Fog(x, z, config.WorldSize, Regions[WorldRegion.Depths].Open, Regions[WorldRegion.OrganicFloor].Open) : 0;
        void SurveyRegions()
        {
            float seconds = Tick == 0 ? 0 : CensusSeconds;
            var opened = Regions.Survey(cells, Count, config.WorldSize, seconds, Tick);
            if (opened == WorldRegion.Shallows) return;
            for (int i = 0; i < Count; i++) if (cells[i].BirthRegion == opened && cells[i].RegionGenerations >= RegionProgress.SettledGenerations
                && RegionMap.At(cells[i].X, cells[i].Z, config.WorldSize) == opened) {
                Journal.AddAt(cells[i].X, cells[i].Z, Tick, EvolutionRecordKind.RegionOpened, cells[i].LineageId, (int)opened); break;
            }
        }
        void RecordAdaptation(in Cell parent, in Cell child)
        {
            // Report first threshold crossings in each surviving lineage, not every tiny mutation.
            int mask = 0;
            if (parent.Genes.Photosynthesis < .55f && child.Genes.Photosynthesis >= .55f) mask |= 1 << 11;
            if (parent.Genes.Predation < .55f && child.Genes.Predation >= .55f) mask |= 1 << 12;
            if (parent.Genes.Membrane < .7f && child.Genes.Membrane >= .7f) mask |= 1 << 13;
            if (parent.Genes.ThermalTolerance < .6f && child.Genes.ThermalTolerance >= .6f) mask |= 1 << 15;
            if (parent.Genes.ToxinResistance < .6f && child.Genes.ToxinResistance >= .6f) mask |= 1 << 16;
            adaptationMasks.TryGetValue(child.LineageId, out int previous); mask &= ~previous;
            if (mask == 0) return;
            adaptationMasks[child.LineageId] = previous | mask;
            Journal.AddAt(child.X, child.Z, Tick + 1, EvolutionRecordKind.Adaptation, child.LineageId, mask);
        }
    }
}

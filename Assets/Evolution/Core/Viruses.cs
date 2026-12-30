using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    // One strain. It fits cells that resemble its key and cannot enter very different ones.
    public struct Virus
    {
        public int Id, ParentId; // ParentId is zero for a strain that did not come from another one.
        public Genome Key;
        public int Sick, Peak, Infections, Victims;
        public long AppearedTick, GoneTick; // GoneTick is -1 while anybody is ill.
        public bool Noticed; // It has made enough cells ill for the chronicle.
        public bool Active => GoneTick < 0;
    }
    // Viruses need crowds of similar cells. Nobody is chosen: a common kind simply has more kin nearby.
    public sealed class Viruses
    {
        public const int Capacity = 32, MaxActive = 3, Crowd = 6, Outbreak = 12;
        public const float Reach = 2.5f, CourseSeconds = 30, Drain = .45f, // Energy per second and unit of size.
            Match = 1.6f, // Cells further from the key than this, by SpeciesTree.Distance, cannot be infected.
            Contagion = .6f, // Chance per second for a perfectly matching neighbour.
            MutationChance = .01f;
        readonly List<Virus> strains = new List<Virus>();
        int nextId = 1;
        public int Count => strains.Count;
        public int Total => nextId - 1;
        public int Active { get; private set; }
        public int Sick { get; private set; }
        public Virus this[int index] => strains[index];
        int IndexOf(int id) { for (int i = strains.Count - 1; i >= 0; i--) if (strains[i].Id == id) return i; return -1; }
        public bool TryFind(int id, out Virus found) { int i = IndexOf(id); found = i < 0 ? default : strains[i]; return i >= 0; }
        internal int Start(int parent, in Genome key, long tick)
        {
            // The oldest finished strain makes room.
            if (strains.Count == Capacity) strains.RemoveAt(strains.FindIndex(v => !v.Active));
            strains.Add(new Virus { Id = nextId, ParentId = parent, Key = key, AppearedTick = tick, GoneTick = -1 }); Active++;
            return nextId++;
        }
        public static float Susceptibility(in Cell c, in Genome key) =>
            Math.Max(0, 1 - SpeciesTree.Distance(c.Genes, key) / Match) * (1 - .5f * c.Genes.Membrane);
        public static bool CanCatch(in Cell c, int strain) => c.VirusId == 0 && !c.Spore && c.ImmuneTo != strain;
        internal void Infect(ref Cell c, int strain)
        {
            c.VirusId = strain; c.Infection = 0; int i = IndexOf(strain); var v = strains[i]; v.Infections++; strains[i] = v;
        }
        internal void Lost(int strain) { int i = IndexOf(strain); if (i >= 0) { var v = strains[i]; v.Victims++; strains[i] = v; } }
        internal void Survey(Cell[] cells, int count, long tick, EvolutionJournal journal)
        {
            Active = Sick = 0;
            for (int n = 0; n < strains.Count; n++) {
                var v = strains[n];
                if (!v.Active) continue;
                int someone = -1; v.Sick = 0;
                for (int i = 0; i < count; i++) if (cells[i].VirusId == v.Id) { v.Sick++; someone = i; }
                v.Peak = Math.Max(v.Peak, v.Sick); Sick += v.Sick;
                if (!v.Noticed && v.Sick >= Outbreak) { v.Noticed = true; journal.AddAt(cells[someone].X, cells[someone].Z, tick, EvolutionRecordKind.VirusSpread, v.Id, v.Sick); }
                if (v.Sick > 0) Active++;
                else { v.GoneTick = tick; if (v.Noticed) journal.Add(tick, EvolutionRecordKind.VirusGone, v.Id, v.Victims); }
                strains[n] = v;
            }
        }
        internal void Archive(SaveArchive a)
        {
            int count = a.Length(strains.Count, Capacity); a.Value(ref nextId); Active = a.Value(Active); Sick = a.Value(Sick);
            if (a.Loading) strains.Clear();
            for (int i = 0; i < count; i++) {
                var v = a.Loading ? default : strains[i];
                a.Value(ref v.Id); a.Value(ref v.ParentId); WorldSave.Genes(a, ref v.Key); a.Value(ref v.Sick); a.Value(ref v.Peak);
                a.Value(ref v.Infections); a.Value(ref v.Victims); a.Value(ref v.AppearedTick); a.Value(ref v.GoneTick); a.Value(ref v.Noticed);
                if (a.Loading) strains.Add(v);
            }
        }
    }
    public sealed partial class Simulation
    {
        public Viruses Viruses { get; } = new Viruses();
        RandomSource virusRandom;
        const int VirusTicks = 10; // Every cell passes it on twice a second, in turns.
        // Makes one cell ill with a new strain that fits it perfectly.
        internal int Sicken(int index, int parent = 0)
        {
            int strain = Viruses.Start(parent, cells[index].Genes, Tick); Viruses.Infect(ref cells[index], strain); return strain;
        }
        // Reads the index that hunting has just built: nobody moves in between.
        void SpreadViruses()
        {
            if (Viruses.Active == 0) return;
            float dt = config.StepSeconds;
            for (int i = 0; i < Count; i++) {
                ref Cell c = ref cells[i];
                if (c.VirusId == 0) continue;
                float drain = Viruses.Drain * c.Genes.Size * dt;
                c.Budget.Illness = drain; c.Energy -= drain; c.Infection += dt / Viruses.CourseSeconds;
                if (c.Energy > 0 && c.Infection >= 1) { c.ImmuneTo = c.VirusId; c.VirusId = 0; c.Infection = 0; continue; }
                if ((Tick + c.Id) % VirusTicks != 0 || c.Infection < .1f || !Viruses.TryFind(c.VirusId, out var strain)) continue;
                var query = ecologyIndex.Nearby(c, Viruses.Reach);
                while (query.Next(out int j, out float x, out float z)) {
                    if (!Viruses.CanCatch(cells[j], strain.Id)) continue;
                    float dx = Observation.PeriodicDelta(x - c.X, config.WorldSize), dz = Observation.PeriodicDelta(z - c.Z, config.WorldSize);
                    if (dx * dx + dz * dz > Viruses.Reach * Viruses.Reach) continue;
                    float luck = virusRandom.Next(), chance = Viruses.Contagion * VirusTicks * dt;
                    if (luck >= chance || luck >= chance * Viruses.Susceptibility(cells[j], strain.Key)) continue;
                    // Now and then the virus changes to fit its new host, and those who were immune are not any more.
                    if (Viruses.Active < Viruses.MaxActive && virusRandom.Next() < Viruses.MutationChance) Sicken(j, strain.Id);
                    else Viruses.Infect(ref cells[j], strain.Id);
                }
            }
        }
        void SurveyViruses()
        {
            Viruses.Survey(cells, Count, Tick, Journal);
            if (!config.Viruses || Tick == 0 || Count < 64 || Viruses.Active >= Viruses.MaxActive || virusRandom.Next() > .2f) return;
            // Of a few random cells the one with the most kin around it falls ill.
            int patient = -1, most = Viruses.Crowd - 1;
            for (int n = 0; n < 8; n++) {
                int i = Math.Min(Count - 1, (int)(virusRandom.Next() * Count)), kin = 0;
                for (int j = 0; j < Count; j++) {
                    float dx = Observation.PeriodicDelta(cells[j].X - cells[i].X, config.WorldSize), dz = Observation.PeriodicDelta(cells[j].Z - cells[i].Z, config.WorldSize);
                    if (dx * dx + dz * dz < 4 * Viruses.Reach * Viruses.Reach && SpeciesTree.Distance(cells[j].Genes, cells[i].Genes) < Viruses.Match) kin++;
                }
                if (kin > most && cells[i].VirusId == 0) { most = kin; patient = i; }
            }
            if (patient >= 0) Sicken(patient);
        }
    }
}

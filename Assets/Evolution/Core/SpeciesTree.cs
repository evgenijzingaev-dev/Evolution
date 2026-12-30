using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    // What a species is known for: the way of life of its first cells.
    public enum SpeciesKind { Drifter, Light, Remains, Hunter }
    public struct Species
    {
        public int Id, ParentId;
        // The cell that stands for the species. It never changes, so the species cannot drift away from its name.
        public Genome Type;
        public SpeciesKind Kind;
        // The trait that sets it apart from its parent most: twice the trait number, plus one when it became smaller. -1 for the first species.
        public int Mark;
        // Counts species of the same kind and mark, so that no two share a name.
        public int Ordinal;
        public int Population, Peak;
        public long AppearedTick, ExtinctTick; // ExtinctTick is -1 while anybody lives.
        public bool Alive => ExtinctTick < 0;
    }
    // Watches the living cells and notices when descendants have become clearly different.
    // It only observes: neither the cells nor the random numbers depend on it.
    public sealed class SpeciesTree
    {
        public const int Capacity = 256, FoundingCells = 12, Traits = 13;
        // Sum of the differences in all visible traits, each as a share of its possible range.
        public const float Difference = 1.9f;
        const int Attempts = 8;
        readonly List<Species> species = new List<Species>();
        readonly List<int> strangers = new List<int>();
        int nextId = 1;
        public int Count => species.Count;
        // Everybody who ever lived, forgotten ones included.
        public int Total => nextId - 1;
        public int Living { get; private set; }
        public Species this[int index] => species[index];
        public bool TryFind(int id, out Species found)
        {
            int i = IndexOf(id); found = i < 0 ? default : species[i]; return i >= 0;
        }
        // The species that has lived longest, whether or not it is still alive.
        public bool TryFindLongest(long now, out Species longest)
        {
            longest = default; long best = -1;
            foreach (var s in species) {
                long lived = (s.Alive ? now : s.ExtinctTick) - s.AppearedTick;
                if (lived > best) { best = lived; longest = s; }
            }
            return best >= 0;
        }
        int IndexOf(int id)
        {
            // Sorted by Id, because new species are added to the end.
            int low = 0, high = species.Count - 1;
            while (low <= high) {
                int middle = (low + high) / 2, here = species[middle].Id;
                if (here == id) return middle;
                if (here < id) low = middle + 1; else high = middle - 1;
            }
            return -1;
        }
        // Rows of a drawn tree: every species stands under its parent, the youngest child first, so that lines do not cross.
        // Without everybody only living species and their ancestors are listed. Gives positions in this tree and depths.
        public void Order(List<int> rows, List<int> depths, bool everybody)
        {
            rows.Clear(); depths.Clear();
            var shown = new bool[species.Count];
            // Parents always stand before their children.
            for (int i = species.Count - 1; i >= 0; i--) {
                shown[i] |= everybody || species[i].Alive;
                int parent = IndexOf(species[i].ParentId);
                if (shown[i] && parent >= 0) shown[parent] = true;
            }
            var waiting = new Stack<(int Index, int Depth)>();
            if (species.Count > 0 && shown[0]) waiting.Push((0, 0));
            while (waiting.Count > 0) {
                var next = waiting.Pop(); rows.Add(next.Index); depths.Add(next.Depth);
                for (int i = next.Index + 1; i < species.Count; i++)
                    if (shown[i] && species[i].ParentId == species[next.Index].Id) waiting.Push((i, next.Depth + 1));
            }
        }
        public static float Trait(in Genome g, int trait)
        {
            switch (trait) {
                case 0: return g.Speed / 2.9f;
                case 1: return g.Size / 1.6f;
                case 2: return g.Uptake / 2.8f;
                case 3: return g.PreferredTemperature / 50;
                case 4: return g.OrganicSpecialization;
                case 5: return g.Adhesion;
                case 6: return g.Photosynthesis;
                case 7: return g.Predation;
                case 8: return g.Membrane;
                case 9: return g.Sensitivity;
                case 10: return g.ThermalTolerance;
                case 11: return g.ToxinResistance;
                default: return g.EnergyEfficiency;
            }
        }
        public static float Distance(in Genome a, in Genome b)
        {
            float sum = 0;
            for (int t = 0; t < Traits; t++) sum += Math.Abs(Trait(a, t) - Trait(b, t));
            return sum;
        }
        static SpeciesKind KindOf(in Genome g)
        {
            if (g.Predation > .3f && g.Predation >= g.Photosynthesis && g.Predation >= g.OrganicSpecialization) return SpeciesKind.Hunter;
            if (g.Photosynthesis > .3f && g.Photosynthesis >= g.OrganicSpecialization) return SpeciesKind.Light;
            return g.OrganicSpecialization > .3f ? SpeciesKind.Remains : SpeciesKind.Drifter;
        }
        // All founders belong to one species; very different ones part at the first survey.
        internal void Begin(Cell[] cells, int count, long tick)
        {
            species.Clear(); nextId = 1; Living = 0;
            if (count == 0) return;
            Add(0, cells[0].Genes, -1, tick);
            for (int i = 0; i < count; i++) cells[i].SpeciesId = 1;
        }
        int Add(int parent, in Genome type, int mark, long tick)
        {
            var kind = KindOf(type); int ordinal = 1;
            foreach (var s in species) if (s.Kind == kind && s.Mark == mark) ordinal = Math.Max(ordinal, s.Ordinal + 1);
            species.Add(new Species { Id = nextId, ParentId = parent, Type = type, Kind = kind, Mark = mark, Ordinal = ordinal, AppearedTick = tick, ExtinctTick = -1 });
            Living++;
            return nextId++;
        }
        // Drops the least important extinct species. Its descendants pass to its own parent.
        bool Forget()
        {
            int least = -1;
            for (int i = 1; i < species.Count; i++)
                if (!species[i].Alive && (least < 0 || species[i].Peak < species[least].Peak)) least = i;
            if (least < 0) return false;
            var gone = species[least]; species.RemoveAt(least);
            for (int i = 0; i < species.Count; i++) if (species[i].ParentId == gone.Id) {
                var child = species[i]; child.ParentId = gone.ParentId; species[i] = child;
            }
            return true;
        }
        internal void Survey(Cell[] cells, int count, long tick, EvolutionJournal journal)
        {
            // Species that appear now are surveyed next time.
            int known = species.Count == 0 ? 0 : species[species.Count - 1].Id;
            for (int i = 0; i < count; i++) Settle(ref cells[i]);
            for (int id = 1; id <= known; id++) {
                int at = IndexOf(id);
                if (at < 0 || !species[at].Alive) continue;
                strangers.Clear();
                var type = species[at].Type;
                for (int i = 0; i < count; i++) if (cells[i].SpeciesId == id && Distance(cells[i].Genes, type) > Difference) strangers.Add(i);
                if (strangers.Count >= FoundingCells) Split(cells, id, type, tick, journal);
            }
            Census(cells, count, tick, journal);
        }
        // A cell that has left its species may already look like a close relative.
        void Settle(ref Cell cell)
        {
            int at = IndexOf(cell.SpeciesId);
            if (at < 0) return;
            var own = species[at]; float best = Distance(cell.Genes, own.Type);
            if (best <= Difference) return;
            for (int i = 0; i < species.Count; i++) {
                var other = species[i];
                if (!other.Alive || other.Id != own.ParentId && other.ParentId != own.Id && other.ParentId != own.ParentId) continue;
                float distance = Distance(cell.Genes, other.Type);
                if (distance <= Difference && distance < best) { best = distance; cell.SpeciesId = other.Id; }
            }
        }
        void Split(Cell[] cells, int parent, in Genome old, long tick, EvolutionJournal journal)
        {
            // Try several strangers and keep the one with the most cells like itself.
            int chosen = -1, most = 0;
            for (int n = 0; n < Attempts; n++) {
                int candidate = strangers[(int)((long)n * strangers.Count / Attempts)], alike = 0;
                foreach (int i in strangers) if (Distance(cells[i].Genes, cells[candidate].Genes) <= Difference) alike++;
                if (alike > most) { most = alike; chosen = candidate; }
            }
            if (most < FoundingCells || species.Count == Capacity && !Forget()) return;
            var type = cells[chosen].Genes; int mark = 0; float widest = 0;
            for (int t = 0; t < Traits; t++) {
                float change = Trait(type, t) - Trait(old, t);
                if (Math.Abs(change) > widest) { widest = Math.Abs(change); mark = t * 2 + (change < 0 ? 1 : 0); }
            }
            int id = Add(parent, type, mark, tick);
            foreach (int i in strangers) if (Distance(cells[i].Genes, type) <= Difference) cells[i].SpeciesId = id;
            journal.AddAt(cells[chosen].X, cells[chosen].Z, tick, EvolutionRecordKind.SpeciesAppeared, id, parent);
        }
        void Census(Cell[] cells, int count, long tick, EvolutionJournal journal)
        {
            for (int i = 0; i < species.Count; i++) if (species[i].Alive) { var s = species[i]; s.Population = 0; species[i] = s; }
            for (int i = 0; i < count; i++) {
                int at = IndexOf(cells[i].SpeciesId);
                if (at >= 0) { var s = species[at]; s.Population++; species[at] = s; }
            }
            Living = 0;
            for (int i = 0; i < species.Count; i++) {
                var s = species[i];
                if (!s.Alive) continue;
                s.Peak = Math.Max(s.Peak, s.Population);
                if (s.Population > 0) Living++;
                else { s.ExtinctTick = tick; journal.Add(tick, EvolutionRecordKind.SpeciesExtinct, s.Id, s.Peak); }
                species[i] = s;
            }
        }
        internal void Archive(SaveArchive a)
        {
            int count = a.Length(species.Count, Capacity); a.Value(ref nextId); Living = a.Value(Living);
            if (a.Loading) species.Clear();
            for (int i = 0; i < count; i++) {
                var s = a.Loading ? default : species[i];
                a.Value(ref s.Id); a.Value(ref s.ParentId); WorldSave.Genes(a, ref s.Type); s.Kind = (SpeciesKind)a.Value((int)s.Kind);
                a.Value(ref s.Mark); a.Value(ref s.Ordinal); a.Value(ref s.Population); a.Value(ref s.Peak);
                a.Value(ref s.AppearedTick); a.Value(ref s.ExtinctTick);
                if (a.Loading) species.Add(s);
            }
        }
    }
}

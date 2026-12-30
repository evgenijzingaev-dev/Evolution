using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    public enum ShotKind { NewSpecies, Region, Epidemic, Place, Sleep, Hunt, Birth, Colony, Illness, Pair, Elder, Giant }
    public struct Shot
    {
        public ShotKind Kind;
        public int CellId;
        public int Subject; // A species, a strain, a region or the number of cells in a colony: depends on the kind.
    }
    // Decides what is worth looking at. It only watches: the world never notices.
    public sealed class Director
    {
        long toldTick = -1; // Chronicle records up to this tick have been shown or are old news.
        ShotKind last = ShotKind.Giant;
        int lastCell;
        // Forgets the past: only events after this moment are news.
        public void Begin(Simulation world) { toldTick = world.Tick; last = ShotKind.Giant; lastCell = 0; }
        public const int Chapters = 12;
        // The turning points of a world in the order they happened. New ways of life give way first when there are too many.
        public static List<EvolutionRecord> Story(Simulation world)
        {
            var story = new List<EvolutionRecord>();
            foreach (var e in world.Journal.Milestones) if (e.HasPlace) story.Add(e);
            for (int i = story.Count - 1; i >= 0 && story.Count > Chapters; i--) if (story[i].Kind == EvolutionRecordKind.StrategyAppeared) story.RemoveAt(i);
            if (story.Count > Chapters) story.RemoveRange(Chapters, story.Count - Chapters);
            return story;
        }
        public bool TryNext(Simulation world, out Shot shot)
        {
            shot = default;
            if (world.Count == 0) return false;
            if (!News(world, ref shot)) {
                // Everyday scenes take turns, so that hunting, though common, does not fill the whole film.
                int scenes = (int)ShotKind.Giant - (int)ShotKind.Hunt + 1, first = last < ShotKind.Hunt ? 0 : (int)last - (int)ShotKind.Hunt + 1;
                bool found = false;
                for (int n = 0; n < scenes && !found; n++) found = Scene(world, ShotKind.Hunt + (first + n) % scenes, ref shot);
                if (!found) return false;
                last = shot.Kind;
            }
            lastCell = shot.CellId; return true;
        }
        bool News(Simulation world, ref Shot shot)
        {
            // The oldest untold record first, but nothing older than half a minute.
            long since = Math.Max(toldTick, world.Tick - (long)(30 / world.StepSeconds));
            for (int i = world.Journal.Count - 1; i >= 0; i--) {
                var e = world.Journal.GetRecent(i);
                if (e.Tick <= since) continue;
                int id = 0;
                switch (e.Kind) {
                    case EvolutionRecordKind.SpeciesAppeared: id = Nearest(world, e, c => c.SpeciesId == e.Subject); shot.Kind = ShotKind.NewSpecies; shot.Subject = e.Subject; break;
                    case EvolutionRecordKind.RegionOpened: id = Nearest(world, e, c => c.LineageId == e.Subject); shot.Kind = ShotKind.Region; shot.Subject = e.Value; break;
                    case EvolutionRecordKind.VirusSpread: id = Nearest(world, e, c => c.VirusId == e.Subject); shot.Kind = ShotKind.Epidemic; shot.Subject = e.Subject; break;
                    case EvolutionRecordKind.PlaceAppeared: id = Nearest(world, e, c => true); shot.Kind = ShotKind.Place; shot.Subject = e.Subject; break;
                    case EvolutionRecordKind.SporesFormed: id = Nearest(world, e, c => c.Spore); shot.Kind = ShotKind.Sleep; shot.Subject = e.Value; break;
                }
                if (id == 0) continue;
                toldTick = e.Tick; shot.CellId = id; return true;
            }
            toldTick = world.Tick; return false;
        }
        static int Nearest(Simulation world, EvolutionRecord place, Func<Cell, bool> fits)
        {
            int id = 0; float best = float.MaxValue;
            for (int i = 0; i < world.Count; i++) {
                var c = world.GetCell(i);
                if (!fits(c)) continue;
                float dx = Observation.PeriodicDelta(c.X - place.X, world.WorldSize), dz = Observation.PeriodicDelta(c.Z - place.Z, world.WorldSize);
                if (dx * dx + dz * dz < best) { best = dx * dx + dz * dz; id = c.Id; }
            }
            return id;
        }
        bool Scene(Simulation world, ShotKind kind, ref Shot shot)
        {
            float best = 0; shot.Kind = kind; shot.CellId = shot.Subject = 0;
            for (int i = 0; i < world.Count; i++) {
                var c = world.GetCell(i); float worth = 0;
                if (c.Id == lastCell) continue;
                switch (kind) {
                    case ShotKind.Hunt: worth = c.AttackTargetId != 0 ? 2 + c.Genes.Size : c.Activity == CellActivity.Hunting ? c.Genes.Size * c.Genes.Predation : 0; break;
                    case ShotKind.Birth: worth = c.Generation > 0 && c.Age < 3 && c.ColonyId == 0 ? 3.1f - c.Age : 0; break;
                    case ShotKind.Colony: worth = c.ColonyId != 0 && c.BondParentId == 0 ? 1 : 0; break;
                    case ShotKind.Illness: worth = c.VirusId != 0 ? 1.1f - Math.Abs(c.Infection - .4f) : 0; break;
                    case ShotKind.Pair: worth = Symbiosis.Hosts(c) ? c.Genes.Photosynthesis : 0; break;
                    case ShotKind.Elder: worth = c.Age; break;
                    case ShotKind.Giant: worth = c.Genes.Size; break;
                }
                if (worth <= 0) continue;
                if (kind == ShotKind.Colony) worth = Members(world, c);
                if (worth <= best) continue;
                best = worth; shot.CellId = c.Id;
                shot.Subject = kind == ShotKind.Colony ? (int)worth : kind == ShotKind.Illness ? c.VirusId : 0;
            }
            return shot.CellId != 0 && (kind != ShotKind.Colony || best >= 3);
        }
        static int Members(Simulation world, in Cell one)
        {
            int members = 0;
            for (int i = 0; i < world.Count; i++) if (Observation.SameOrganism(one, world.GetCell(i))) members++;
            return members;
        }
    }
}

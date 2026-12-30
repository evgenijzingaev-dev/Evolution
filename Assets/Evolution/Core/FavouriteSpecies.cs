using System;
namespace Evolution.Core
{
    public enum FavouriteNews { None, Extinct, NewSpecies, Settled, Epidemic, Trouble, Growth }
    // The species that the player cares about. It is only watched: nobody helps it.
    public sealed class FavouriteSpecies
    {
        public const int Settlers = 3, Few = 12;
        int id, known, usual, regions;
        bool ill;
        readonly int[] born = new int[RegionMap.Count];
        public int Id => id; // Zero while there is no favourite.
        // The latest news. Its number grows, so that a screen notices each one once.
        public int NewsCount { get; private set; }
        public FavouriteNews News { get; private set; }
        // Cells, the number of the new species, the region, or how many descendant species live on.
        public int Value { get; private set; }
        public bool HasPlace { get; private set; }
        public float X { get; private set; }
        public float Z { get; private set; }
        internal void Choose(int species, SpeciesTree tree, Cell[] cells, int count)
        {
            id = tree.TryFind(species, out var s) && s.Alive ? species : 0;
            known = tree.Total; usual = regions = 0; ill = false; News = FavouriteNews.None; HasPlace = false;
            if (id == 0) return;
            for (int i = 0; i < count; i++) if (cells[i].SpeciesId == id) { usual++; regions |= 1 << (int)cells[i].BirthRegion; }
        }
        void Tell(FavouriteNews news, int value, int place, Cell[] cells)
        {
            News = news; Value = value; NewsCount++; HasPlace = place >= 0;
            if (HasPlace) { X = cells[place].X; Z = cells[place].Z; }
        }
        // At most one piece of news at a time. The rest is still true at the next survey and waits for it.
        internal void Survey(SpeciesTree tree, Cell[] cells, int count)
        {
            if (id == 0 || News == FavouriteNews.Extinct) return;
            for (int i = 0; i < tree.Count; i++) {
                var s = tree[i];
                if (s.Id <= known || s.ParentId != id) continue;
                known = s.Id; int member = -1;
                for (int j = 0; j < count && member < 0; j++) if (cells[j].SpeciesId == s.Id) member = j;
                Tell(FavouriteNews.NewSpecies, s.Id, member, cells); return;
            }
            int living = 0, sick = 0, someone = -1, patient = -1, settler = -1, region = 0;
            Array.Clear(born, 0, born.Length);
            for (int i = 0; i < count; i++) {
                if (cells[i].SpeciesId != id) continue;
                living++; someone = i; int home = (int)cells[i].BirthRegion;
                if (cells[i].VirusId != 0) { sick++; patient = i; }
                if (++born[home] >= Settlers && (regions & 1 << home) == 0) { settler = i; region = home; }
            }
            if (living == 0) { Tell(FavouriteNews.Extinct, Descendants(tree), -1, cells); return; }
            if (settler >= 0) { regions |= 1 << region; Tell(FavouriteNews.Settled, region, settler, cells); return; }
            if (sick == 0) ill = false;
            else if (!ill && living >= Few && sick * 3 >= living) { ill = true; Tell(FavouriteNews.Epidemic, sick, patient, cells); return; }
            if (living * 2 <= usual && usual >= Few) { usual = living; Tell(FavouriteNews.Trouble, living, someone, cells); }
            else if (living >= Math.Max(Few * 2, usual * 2)) { usual = living; Tell(FavouriteNews.Growth, living, someone, cells); }
        }
        // Living species that came from it, however far removed. Parents always stand before their children.
        int Descendants(SpeciesTree tree)
        {
            var family = new System.Collections.Generic.HashSet<int> { id }; int living = 0;
            for (int i = 0; i < tree.Count; i++) if (family.Contains(tree[i].ParentId)) { family.Add(tree[i].Id); if (tree[i].Alive) living++; }
            return living;
        }
        internal void Archive(SaveArchive a)
        {
            a.Value(ref id); a.Value(ref known); a.Value(ref usual); a.Value(ref regions); a.Value(ref ill);
            NewsCount = a.Value(NewsCount); News = (FavouriteNews)a.Value((int)News); Value = a.Value(Value);
            HasPlace = a.Value(HasPlace ? 1 : 0) != 0; X = a.Value(X); Z = a.Value(Z);
        }
    }
    public sealed partial class Simulation
    {
        public FavouriteSpecies Favourite { get; } = new FavouriteSpecies();
        // Zero stops watching.
        public void ChooseFavourite(int species) => Favourite.Choose(species, Species, cells, Count);
    }
}

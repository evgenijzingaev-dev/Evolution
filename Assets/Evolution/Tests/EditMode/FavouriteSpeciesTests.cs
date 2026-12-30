using System.Collections.Generic;
using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class FavouriteSpeciesTests
    {
        static Simulation World()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            return new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42));
        }
        [Test] public void NewsOfAFavouriteIsTrueAndWatchingChangesNothing()
        {
            var world = World(); var twin = World(); world.ChooseFavourite(1); Assert.AreEqual(1, world.Favourite.Id);
            var told = new HashSet<FavouriteNews>(); int seen = 0;
            for (int i = 0; i < 12000; i++) {
                world.Step(); twin.Step();
                var f = world.Favourite;
                if (f.NewsCount == seen) continue;
                Assert.AreEqual(seen + 1, f.NewsCount); seen = f.NewsCount; told.Add(f.News);
                Assert.IsTrue(world.Species.TryFind(f.Id, out var own));
                if (f.News == FavouriteNews.NewSpecies) { Assert.IsTrue(world.Species.TryFind(f.Value, out var child)); Assert.AreEqual(f.Id, child.ParentId); }
                if (f.News == FavouriteNews.Extinct) Assert.IsFalse(own.Alive);
                if (f.News == FavouriteNews.Trouble || f.News == FavouriteNews.Growth) Assert.AreEqual(own.Population, f.Value);
            }
            Assert.IsTrue(told.Contains(FavouriteNews.NewSpecies)); Assert.Greater(told.Count, 1);
            world.ChooseFavourite(0); Assert.AreEqual(0, world.Favourite.Id);
            Assert.AreEqual(twin.Count, world.Count);
            for (int i = 0; i < world.Count; i++) { Assert.AreEqual(twin.GetCell(i).Id, world.GetCell(i).Id); Assert.AreEqual(twin.GetCell(i).X, world.GetCell(i).X); }
        }
        [Test] public void AFavouriteIsKeptInASave()
        {
            var world = World(); world.ChooseFavourite(1);
            for (int i = 0; i < 4000; i++) world.Step();
            var loaded = WorldSave.Read(WorldSave.Write(world, 42), out _);
            for (int i = 0; i < 2000; i++) { world.Step(); loaded.Step(); }
            Assert.AreEqual(1, loaded.Favourite.Id);
            CollectionAssert.AreEqual(WorldSave.Write(world, 42), WorldSave.Write(loaded, 42));
        }
        [Test] public void OnlyALivingSpeciesCanBeChosen()
        {
            var world = World(); world.ChooseFavourite(999); Assert.AreEqual(0, world.Favourite.Id);
        }
    }
}

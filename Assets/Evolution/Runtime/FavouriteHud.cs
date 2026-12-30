using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // The favourite species: a line that is always in sight and a message when something happens to it.
    public sealed partial class EvolutionRunner
    {
        const float NewsSeconds = 12;
        int newsSeen;
        float newsUntil;
        void RememberFavourite() { newsSeen = simulation.Favourite.NewsCount; newsUntil = 0; }
        void WatchFavourite()
        {
            if (simulation.Favourite.NewsCount == newsSeen) return;
            newsSeen = simulation.Favourite.NewsCount; newsUntil = Time.unscaledTime + NewsSeconds;
        }
        // The opening of a region is more important and takes the same place.
        bool ShowNews => !DirectControl && !ShowBanner && simulation.Favourite.Id != 0 && Time.unscaledTime < newsUntil;
        void DrawFavouriteNews()
        {
            if (!ShowNews) return;
            var f = simulation.Favourite;
            GUILayout.BeginArea(BannerPanel, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Format(TextKey.FavouriteTitle, SpeciesName(f.Id)), titleStyle);
            if (f.HasPlace && GUILayout.Button(GameText.Get(TextKey.RegionShow), GUILayout.Width(120))) { ObserveWorld(); rig.FocusOn(new Vector3(f.X, .54f, f.Z), false, 14); newsUntil = 0; }
            GUILayout.EndHorizontal();
            var news = NewsText(f); GUILayout.Label(GameText.Format(news.Key, news.About));
            GUILayout.EndArea();
        }
        (TextKey Key, object About) NewsText(FavouriteSpecies f)
        {
            switch (f.News) {
                case FavouriteNews.Extinct: return (f.Value == 0 ? TextKey.FavouriteGone : TextKey.FavouriteGoneFamily, f.Value);
                case FavouriteNews.NewSpecies: return (TextKey.FavouriteChild, SpeciesName(f.Value));
                case FavouriteNews.Settled: return (TextKey.FavouriteSettled, GameText.Get(RegionKeys[f.Value]));
                case FavouriteNews.Epidemic: return (TextKey.FavouriteIll, GameText.Count(f.Value, TextKey.CellForms));
                case FavouriteNews.Trouble: return (TextKey.FavouriteTrouble, GameText.Count(f.Value, TextKey.CellForms));
                default: return (TextKey.FavouriteGrowth, GameText.Count(f.Value, TextKey.CellForms));
            }
        }
        void DrawFavouriteLine()
        {
            var f = simulation.Favourite;
            if (f.Id == 0) return;
            if (simulation.Species.TryFind(f.Id, out var s) && s.Alive) {
                if (GUILayout.Button(GameText.Format(TextKey.FavouriteLine, SpeciesName(f.Id), GameText.Count(s.Population, TextKey.CellForms)), recordStyle)) ShowSpecies(f.Id);
            } else if (GUILayout.Button(GameText.Format(TextKey.FavouriteLineGone, SpeciesName(f.Id)), recordStyle)) simulation.ChooseFavourite(0);
        }
        void DrawFavouriteButton(Cell c)
        {
            if (!simulation.Species.TryFind(c.SpeciesId, out _)) return;
            bool chosen = simulation.Favourite.Id == c.SpeciesId;
            if (GUILayout.Button(GameText.Get(chosen ? TextKey.FavouriteStop : TextKey.FavouriteChoose))) { simulation.ChooseFavourite(chosen ? 0 : c.SpeciesId); RememberFavourite(); }
        }
    }
}

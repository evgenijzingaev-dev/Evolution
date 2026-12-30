using System.Collections.Generic;
using Evolution.Core;
using Evolution.Localization;
using Evolution.Presentation;
using UnityEngine;

namespace Evolution.Runtime
{
    // The tree of life: one row per species, time runs to the right, children hang under their parent.
    public sealed partial class EvolutionRunner
    {
        const float TreeRow = 26, TreeNames = 330;
        static readonly Livelihood[] SpeciesColors = { Livelihood.Minerals, Livelihood.Light, Livelihood.Remains, Livelihood.Prey };
        readonly List<int> treeOrder = new List<int>(), treeDepth = new List<int>();
        readonly Dictionary<int, int> treeRows = new Dictionary<int, int>();
        bool treeOpen, treeEverybody;
        Vector2 treeScroll;
        (SpeciesTree Source, int Total, int Living, bool Everybody) treeShown;
        Rect TreePanel => new Rect(24, 24, UiWidth - 48, UiHeight - 48);
        void DrawSpeciesTree()
        {
            var tree = simulation.Species; var state = (tree, tree.Total, tree.Living, treeEverybody);
            if (treeShown != state) {
                treeShown = state; tree.Order(treeOrder, treeDepth, treeEverybody); treeRows.Clear();
                for (int i = 0; i < treeOrder.Count; i++) treeRows[tree[treeOrder[i]].Id] = i;
            }
            GUILayout.BeginArea(TreePanel, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Get(TextKey.TreeTitle), titleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(GameText.Format(TextKey.SpeciesLiving, tree.Living, tree.Total), barStyle, GUILayout.ExpandWidth(false));
            if (GUILayout.Button(GameText.Get(treeEverybody ? TextKey.TreeOnlyLiving : TextKey.TreeEverybody), GUILayout.Width(250))) treeEverybody = !treeEverybody;
            if (GUILayout.Button(GameText.Get(TextKey.TreeClose), GUILayout.Width(110))) treeOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(GameText.Get(TextKey.TreeHint), hintStyle);
            treeScroll = GUILayout.BeginScrollView(treeScroll, false, true, GUIStyle.none, hudSkin.verticalScrollbar);
            var area = GUILayoutUtility.GetRect(0, Mathf.Max(1, treeOrder.Count) * TreeRow, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Layout) DrawTreeRows(tree, area);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        void DrawTreeRows(SpeciesTree tree, Rect area)
        {
            float left = area.x + TreeNames, width = Mathf.Max(1, area.width - TreeNames - 90); long now = System.Math.Max(1, simulation.Tick);
            float At(long tick) => left + width * tick / now;
            Color previous = GUI.color; int chosen = 0;
            for (int row = 0; row < treeOrder.Count; row++) {
                var s = tree[treeOrder[row]]; float y = area.y + row * TreeRow, middle = y + TreeRow * .5f;
                Color color = LifeColors[(int)SpeciesColors[(int)s.Kind]];
                if (!s.Alive) color = Color.Lerp(color, new Color(.2f, .28f, .32f), .6f);
                float from = At(s.AppearedTick), to = At(s.Alive ? now : s.ExtinctTick);
                GUI.color = new Color(.55f, .7f, .75f, .55f);
                if (treeRows.TryGetValue(s.ParentId, out int parent)) {
                    float above = area.y + (parent + .5f) * TreeRow;
                    GUI.DrawTexture(new Rect(from - 1, above, 2, middle - above), Texture2D.whiteTexture);
                }
                // The more cells a species had, the thicker its line.
                float thick = Mathf.Clamp(3 + Mathf.Sqrt(s.Peak) * .45f, 4, TreeRow - 8);
                GUI.color = color; GUI.DrawTexture(new Rect(from, middle - thick * .5f, Mathf.Max(3, to - from), thick), Texture2D.whiteTexture);
                GUI.color = previous;
                var name = new Rect(area.x + Mathf.Min(6, treeDepth[row]) * 10, y, TreeNames - 12 - Mathf.Min(6, treeDepth[row]) * 10, TreeRow - 2);
                GUI.color = new Color(1, 1, 1, s.Alive ? 1 : .45f); GUI.DrawTexture(new Rect(name.x, middle - 9, 34, 18), Badge(s.Id)); GUI.color = previous;
                name.xMin += 40;
                string title = GameText.SpeciesName((int)s.Kind, s.Mark, s.Ordinal);
                if (!s.Alive) GUI.Label(name, title, hintStyle);
                else {
                    if (GUI.Button(name, title, recordStyle)) chosen = s.Id;
                    GUI.Label(new Rect(left + width + 8, y, 82, TreeRow), GameText.Format(TextKey.TreePopulation, s.Population), hintStyle);
                }
            }
            GUI.color = previous;
            if (chosen != 0) ShowSpecies(chosen);
        }
        // A small body with the markings that this species wears in the water.
        readonly Dictionary<int, Texture2D> badges = new Dictionary<int, Texture2D>();
        Texture2D Badge(int species)
        {
            int pattern = SpeciesSkin.Pattern(species);
            if (badges.TryGetValue(pattern, out var badge) && badge) return badge;
            badge = new Texture2D(SpeciesSkin.BadgeWidth, SpeciesSkin.BadgeHeight, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            badge.LoadRawTextureData(SpeciesSkin.Badge(pattern)); badge.Apply(false, true);
            return badges[pattern] = badge;
        }
        void ShowSpecies(int id)
        {
            for (int i = 0; i < simulation.Count; i++) if (simulation.GetCell(i).SpeciesId == id) {
                treeOpen = false; ObserveWorld(); SelectCell(simulation.GetCell(i).Id); FocusSelected(false); return;
            }
        }
    }
}

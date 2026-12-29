using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // The map of three regions, the fog over the closed ones and the moment when one opens.
    public sealed partial class EvolutionRunner
    {
        const int MapWidth = 96, MapHeight = 48;
        const float BannerSeconds = 14;
        static readonly TextKey[] RegionKeys = { TextKey.RegionShallows, TextKey.RegionDepths, TextKey.RegionFloor };
        static readonly Color[] RegionColors = { new Color(.10f, .52f, .62f), new Color(.05f, .20f, .44f), new Color(.38f, .26f, .64f) };
        static readonly Color MapFog = new Color(.22f, .33f, .42f);
        Texture2D regionMap;
        readonly bool[] regionsSeen = new bool[RegionMap.Count];
        int regionMapState = -1;
        WorldRegion bannerRegion;
        Vector3 bannerPlace;
        float bannerUntil;
        void RememberRegions()
        {
            for (int i = 0; i < regionsSeen.Length; i++) regionsSeen[i] = simulation.Regions[(WorldRegion)i].Open;
            regionMapState = -1; bannerUntil = 0;
        }
        void WatchRegions()
        {
            for (int i = 0; i < regionsSeen.Length; i++) {
                if (regionsSeen[i] || !simulation.Regions[(WorldRegion)i].Open) continue;
                regionsSeen[i] = true; bannerRegion = (WorldRegion)i; bannerUntil = Time.unscaledTime + BannerSeconds;
                for (int j = 0; j < simulation.Journal.Count; j++) {
                    var record = simulation.Journal.GetRecent(j);
                    if (record.Kind != EvolutionRecordKind.RegionOpened || record.Value != i) continue;
                    bannerPlace = new Vector3(record.X, .54f, record.Z); break;
                }
            }
        }
        bool ShowBanner => !DirectControl && Time.unscaledTime < bannerUntil;
        void DrawRegionBanner()
        {
            if (!ShowBanner) return;
            GUILayout.BeginArea(BannerPanel, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Format(TextKey.RegionOpened, GameText.Get(RegionKeys[(int)bannerRegion])), titleStyle);
            if (GUILayout.Button(GameText.Get(TextKey.RegionShow), GUILayout.Width(120))) { rig.FocusOn(bannerPlace, false, 20); bannerUntil = 0; }
            GUILayout.EndHorizontal();
            GUILayout.Label(GameText.Get(TextKey.RegionOpenedHint), hintStyle);
            GUILayout.EndArea();
        }
        void DrawRegionMap()
        {
            RefreshRegionMap();
            float world = activeSettings.WorldSize;
            GUILayout.Label(GameText.Get(TextKey.RegionsTitle), hintStyle);
            Rect map = GUILayoutUtility.GetRect(0, 92, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(map, regionMap, ScaleMode.StretchToFill);
            Vector3 focus = rig.FocusPoint;
            GUI.DrawTexture(new Rect(map.x + Mathf.Repeat(focus.x / world, 1) * map.width - 2, map.yMax - Mathf.Repeat(focus.z / world, 1) * map.height - 2, 5, 5), Texture2D.whiteTexture);
            Vector2 mouse = Event.current.mousePosition;
            if (Event.current.type == EventType.MouseDown && map.Contains(mouse)) {
                float x = (mouse.x - map.x) / map.width * world, z = (map.yMax - mouse.y) / map.height * world;
                if (simulation.Regions[RegionMap.At(x, z, world)].Open) rig.FocusOn(new Vector3(x, .54f, z), false, 20);
                Event.current.Use();
            }
            bool closed = false;
            for (int i = 1; i < RegionMap.Count; i++) {
                var region = simulation.Regions[(WorldRegion)i];
                if (region.Open) continue;
                closed = true;
                GUILayout.Label(GameText.Format(TextKey.RegionClosed, GameText.Get(RegionKeys[i]), Mathf.Min(region.Settlers, RegionProgress.SettlersNeeded), RegionProgress.SettlersNeeded), hintStyle);
            }
            if (!closed) GUILayout.Label(GameText.Get(TextKey.RegionsOpen), hintStyle);
        }
        void RefreshRegionMap()
        {
            int state = (simulation.Regions[WorldRegion.Depths].Open ? 1 : 0) + (simulation.Regions[WorldRegion.OrganicFloor].Open ? 2 : 0);
            if (regionMap && state == regionMapState) return;
            if (!regionMap) regionMap = new Texture2D(MapWidth, MapHeight, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            regionMapState = state; float world = activeSettings.WorldSize;
            for (int y = 0; y < MapHeight; y++) for (int x = 0; x < MapWidth; x++) {
                float wx = (x + .5f) / MapWidth * world, wz = (y + .5f) / MapHeight * world;
                var color = RegionColors[(int)RegionMap.At(wx, wz, world)];
                regionMap.SetPixel(x, y, Color.Lerp(color, MapFog, simulation.FogAt(wx, wz)));
            }
            regionMap.Apply(false);
        }
    }
}

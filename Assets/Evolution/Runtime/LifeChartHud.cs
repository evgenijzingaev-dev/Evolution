using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // A stacked chart over the whole life of the world: its height is the number of cells, colours are ways of life.
    public sealed partial class EvolutionRunner
    {
        const int ChartRows = 72;
        static readonly Color32[] LifeColors = {
            new Color32(92, 110, 118, 255), new Color32(222, 214, 98, 255), new Color32(77, 199, 161, 255),
            new Color32(191, 138, 69, 255), new Color32(226, 92, 72, 255) };
        static readonly Color32 ChartBackground = new Color32(8, 24, 32, 220);
        static readonly Livelihood[] ChartOrder = { Livelihood.Minerals, Livelihood.Light, Livelihood.Remains, Livelihood.Prey, Livelihood.Unfed };
        Texture2D chart;
        Color32[] chartPixels;
        LifeHistory chartSource;
        int chartVersion;
        bool ShowLifeChart => activeSettings.Ecosystem && !DirectControl;
        void DrawLifeChart()
        {
            RefreshLifeChart();
            GUILayout.Label(GameText.Get(TextKey.ChartTitle), hintStyle);
            GUI.DrawTexture(GUILayoutUtility.GetRect(0, ChartRows, GUILayout.ExpandWidth(true)), chart, ScaleMode.StretchToFill);
            var history = simulation.LifeHistory;
            int fed = 0;
            for (int kind = 1; kind < LifeHistory.Kinds; kind++) fed += history.Now((Livelihood)kind);
            Color previous = GUI.contentColor;
            GUILayout.BeginHorizontal();
            ChartLegend(TextKey.ChartLight, Livelihood.Light, fed); ChartLegend(TextKey.ChartMinerals, Livelihood.Minerals, fed);
            GUILayout.EndHorizontal(); GUILayout.BeginHorizontal();
            ChartLegend(TextKey.ChartPrey, Livelihood.Prey, fed); ChartLegend(TextKey.ChartRemains, Livelihood.Remains, fed);
            GUILayout.EndHorizontal();
            GUI.contentColor = previous;
        }
        void ChartLegend(TextKey key, Livelihood kind, int fed)
        {
            GUI.contentColor = Color.Lerp(LifeColors[(int)kind], Color.white, .3f);
            GUILayout.Label(GameText.Format(key, simulation.LifeHistory.Now(kind) / (float)Mathf.Max(1, fed)), legendStyle, GUILayout.Width(120));
        }
        void RefreshLifeChart()
        {
            var history = simulation.LifeHistory;
            if (chart && chartSource == history && chartVersion == history.Version) return;
            if (!chart) {
                chart = new Texture2D(LifeHistory.Capacity, ChartRows, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                chartPixels = new Color32[LifeHistory.Capacity * ChartRows];
            }
            chartSource = history; chartVersion = history.Version;
            int peak = 1;
            for (int s = 0; s < history.Length; s++) {
                int total = 0;
                for (int kind = 0; kind < LifeHistory.Kinds; kind++) total += history.Get(s, (Livelihood)kind);
                peak = Mathf.Max(peak, total);
            }
            for (int x = 0; x < LifeHistory.Capacity; x++) {
                // A young world stretches over the whole width.
                int sample = x * history.Length / LifeHistory.Capacity, below = 0, row = 0;
                foreach (var kind in ChartOrder) {
                    below += history.Get(sample, kind);
                    int top = Mathf.Min(ChartRows, Mathf.RoundToInt(below * (float)ChartRows / peak));
                    for (; row < top; row++) chartPixels[row * LifeHistory.Capacity + x] = LifeColors[(int)kind];
                }
                for (; row < ChartRows; row++) chartPixels[row * LifeHistory.Capacity + x] = ChartBackground;
            }
            chart.SetPixels32(chartPixels); chart.Apply(false);
        }
    }
}

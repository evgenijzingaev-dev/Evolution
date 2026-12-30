using Evolution.Core;
using Evolution.Localization;
using UnityEngine;
using UnityEngine.Rendering;

namespace Evolution.Runtime
{
    // The observer's brushes: spring of food, patch of light, current. Every change stays visible as a ring on the water.
    public sealed partial class EvolutionRunner
    {
        const float RingHeight = .6f;
        const int RingDots = 64, ArrowDots = 16, MaxDotsPerDraw = 512;
        static readonly TextKey[] BrushKeys = { TextKey.BrushFood, TextKey.BrushLight, TextKey.BrushCurrent };
        static readonly Color[] BrushColors = { new Color(.3f, .95f, .55f, .9f), new Color(1, .92f, .45f, .9f), new Color(.35f, .75f, 1, .9f) };
        static readonly Color[] PlaceColors = { new Color(.8f, .95f, 1, .8f), new Color(1, .55f, .25f, .8f) };
        static readonly Color RemoveColor = new Color(1, .4f, .35f, .9f);
        InterventionKind? brush;
        bool removing, placingCurrent;
        Vector3 currentStart;
        Material ringMaterial;
        MaterialPropertyBlock ringProperties;
        readonly Matrix4x4[] ringMatrices = new Matrix4x4[MaxDotsPerDraw];
        readonly Vector4[] ringColors = new Vector4[MaxDotsPerDraw];
        int ringDots;
        bool BrushActive => brush.HasValue || removing;
        void PutBrushAway() { brush = null; removing = placingCurrent = false; }
        void DrawBrushes()
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < BrushKeys.Length; i++) {
                var kind = (InterventionKind)i; bool chosen = brush == kind;
                if (ChoiceButton(BrushKeys[i], chosen, BrushColors[i], 105)) { PutBrushAway(); if (!chosen) brush = kind; }
            }
            if (ChoiceButton(TextKey.BrushRemove, removing, RemoveColor, 105)) { bool on = !removing; PutBrushAway(); removing = on; }
            bool wasEnabled = GUI.enabled; GUI.enabled = wasEnabled && simulation.Interventions.Count > 0;
            if (GUILayout.Button(GameText.Get(TextKey.BrushClear), GUILayout.Width(125))) simulation.ClearInterventions();
            GUI.enabled = wasEnabled;
            GUILayout.Label(GameText.Get(removing ? TextKey.BrushRemoveHelp
                : brush.HasValue && simulation.Interventions.Count >= Interventions.Limit ? TextKey.BrushFull
                : brush == InterventionKind.Current ? TextKey.BrushCurrentHelp
                : brush.HasValue ? TextKey.BrushPlaceHelp : TextKey.ObserverIntro), barStyle);
            GUILayout.EndHorizontal();
        }
        bool PointOnWater(Vector2 screen, out Vector3 point)
        {
            Ray ray = view.ScreenPointToRay(screen); point = default;
            if (ray.direction.y > -.001f) return false;
            float distance = (RingHeight - ray.origin.y) / ray.direction.y;
            if (distance <= 0) return false;
            point = ray.origin + ray.direction * distance; return true;
        }
        void UseBrush(bool overUI)
        {
            if (!PointOnWater(Input.mousePosition, out var point)) return;
            if (Input.GetMouseButtonDown(0) && !overUI) {
                if (removing) simulation.RemoveIntervention(point.x, point.z);
                else if (brush == InterventionKind.Current) { placingCurrent = true; currentStart = point; }
                else if (brush.HasValue) simulation.Intervene(brush.Value, point.x, point.z);
            }
            if (placingCurrent && Input.GetMouseButtonUp(0)) {
                placingCurrent = false; var direction = DragDirection(point);
                simulation.Intervene(InterventionKind.Current, currentStart.x, currentStart.z, direction.x, direction.z);
            }
        }
        // A short click without a drag sends the current to the right of the screen.
        Vector3 DragDirection(Vector3 point)
        {
            var drag = point - currentStart; drag.y = 0;
            if (drag.magnitude < 1) { drag = view.transform.right; drag.y = 0; }
            return drag.normalized;
        }
        void DrawRings()
        {
            ringDots = 0;
            // Natural places grow and melt, and so do their rings.
            for (int i = 0; i < simulation.Places.Count; i++) {
                var place = simulation.Places[i]; float presence = simulation.Places.Presence(i, simulation.Tick, activeSettings.StepSeconds);
                AddRing(rig.NearestImage(new Vector3(place.X, RingHeight, place.Z)), PlaceColors[(int)place.Kind] * presence, NaturalPlaces.Radius / Interventions.Radius);
            }
            for (int i = 0; i < simulation.Interventions.Count; i++) {
                var item = simulation.Interventions[i];
                var center = rig.NearestImage(new Vector3(item.X, RingHeight, item.Z));
                AddRing(center, BrushColors[(int)item.Kind]);
                if (item.Kind == InterventionKind.Current) AddArrow(center, new Vector3(item.DirectionX, 0, item.DirectionZ));
            }
            if (HudVisible && BrushActive && !PointerOverUI(Input.mousePosition) && PointOnWater(Input.mousePosition, out var point)) {
                if (removing) AddRing(point, RemoveColor, .15f);
                else if (placingCurrent) { AddRing(currentStart, BrushColors[2] * .6f); AddArrow(currentStart, DragDirection(point)); }
                else AddRing(point, BrushColors[(int)brush.Value] * .6f);
            }
            FlushRing();
        }
        void AddRing(Vector3 center, Color color, float scale = 1)
        {
            for (int i = 0; i < RingDots; i++) {
                float angle = i * Mathf.PI * 2 / RingDots;
                AddDot(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Interventions.Radius * scale, color);
            }
        }
        void AddArrow(Vector3 center, Vector3 direction)
        {
            // Dots run along the flow, so its direction reads without an arrowhead.
            float run = Mathf.Repeat(Time.unscaledTime * .5f, 1);
            for (int i = 0; i < ArrowDots; i++) {
                float along = (i + run) / ArrowDots * 2 - 1;
                AddDot(center + direction * along * Interventions.Radius * .85f, BrushColors[2] * (1 - Mathf.Abs(along)));
            }
        }
        void AddDot(Vector3 position, Color color)
        {
            if (ringDots == MaxDotsPerDraw) FlushRing();
            float size = Mathf.Clamp(rig.Distance * .008f, .1f, 1);
            ringMatrices[ringDots] = Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * size);
            ringColors[ringDots++] = color;
        }
        void FlushRing()
        {
            if (ringDots == 0) return;
            if (!ringMaterial) { ringMaterial = MakeMaterial("OceanParticles"); ringProperties = new MaterialPropertyBlock(); }
            ringProperties.SetVectorArray("_InstanceColor", ringColors);
            Graphics.DrawMeshInstanced(mesh, 0, ringMaterial, ringMatrices, ringDots, ringProperties, ShadowCastingMode.Off, false, 0, view);
            ringDots = 0;
        }
    }
}

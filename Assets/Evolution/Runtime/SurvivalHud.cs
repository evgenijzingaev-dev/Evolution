using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    public sealed partial class EvolutionRunner
    {
        SurvivalReadout survival;
        long survivalTick = -1;
        int survivalId;
        bool showSelectionDetails, showHelp;
        enum LineageAction { None, Continue, Start, Overview, Restart }
        LineageAction lineageAction;
        static readonly TextKey[] SourceKeys = { TextKey.SourceNone, TextKey.SourceSubstrate, TextKey.SourceOrganic, TextKey.SourceLight, TextKey.SourcePrey, TextKey.SourceColony };
        static readonly TextKey[] DrainKeys = { TextKey.DrainNone, TextKey.DrainUpkeep, TextKey.DrainSwim, TextKey.DrainTurn, TextKey.DrainBoost,
            TextKey.DrainDefense, TextKey.DrainStress, TextKey.DrainRepair, TextKey.DrainGrowth, TextKey.DrainAttack, TextKey.DrainDivision, TextKey.DrainContact, TextKey.DrainPrey, TextKey.DrainColony };
        static readonly TextKey[] AdviceKeys = { TextKey.AdviceExplore, TextKey.AdviceEscape, TextKey.AdviceToxins, TextKey.AdviceBoost,
            TextKey.AdviceFood, TextKey.AdviceLight, TextKey.AdviceRecover, TextKey.AdviceDivide, TextKey.AdviceGrow };
        void DrawTactical(Cell c)
        {
            RefreshSurvival(c);
            float dt = simulation.StepSeconds;
            GUILayout.Label(GameText.Format(c.ColonyId==0?TextKey.StyleSoloIdentity:TextKey.StyleIdentity,GameText.Get(StrategyKeys[(int)Ecology.Strategy(c)]),
                GameText.Get(RoleKeys[(int)c.Role])),hintStyle);
            GUILayout.Label(GameText.Get(DietKey(c)),hintStyle);
            GUILayout.Label(GameText.Format(TextKey.EnergyReserve,c.Energy,Biology.Capacity(c.Genes)),titleStyle);
            DrawMeter(c.Energy/Biology.Capacity(c.Genes));
            GUILayout.Label(GameText.Format(TextKey.TacticalVitals,c.Integrity,c.Growth),hintStyle);
            GUILayout.Label(GameText.Format(TextKey.TacticalBalance,c.Budget.Net/dt));
            GUILayout.Label(GameText.Format(TextKey.SourceAndDrain,GameText.Get(SourceKeys[(int)survival.Source]),GameText.Get(DrainKeys[(int)survival.Drain])),hintStyle);
            DrawIncomeBar(c.Budget,dt);
            if (IsControlling) GUILayout.Label(GameText.Get(AdviceKeys[(int)survival.Advice]));
            DrawReproductionReadiness(c);
            if(!IsControlling || !WorldHints || showSelectionDetails) DrawSenseCompass(c);
            if (IsControlling) {
                DrawActionIcons(c);
                if (GUILayout.Button(GameText.Get(CautiousSwimming ? TextKey.CautiousOn : TextKey.CautiousOff))) CautiousSwimming=!CautiousSwimming;
            }
            if (GUILayout.Button(GameText.Get(showSelectionDetails ? TextKey.InspectorClose : TextKey.InspectorOpen))) showSelectionDetails = !showSelectionDetails;
        }
        void DrawIncomeBar(EnergyBudget budget, float dt)
        {
            Rect bar = GUILayoutUtility.GetRect(0,8,GUILayout.ExpandWidth(true));
            float total = budget.Intake + Mathf.Max(0,budget.Transport), cursor = bar.x;
            Color previous = GUI.color;
            GUI.color = new Color(.07f,.18f,.21f,.85f); GUI.DrawTexture(bar,Texture2D.whiteTexture);
            if (total > 0) {
                IncomeSegment(bar,budget.Substrate,total,new Color(.3f,.78f,.63f),ref cursor);
                IncomeSegment(bar,budget.Organic,total,new Color(.75f,.54f,.27f),ref cursor);
                IncomeSegment(bar,budget.Light,total,new Color(.8f,.85f,.46f),ref cursor);
                IncomeSegment(bar,budget.Prey,total,new Color(.85f,.4f,.27f),ref cursor);
                IncomeSegment(bar,Mathf.Max(0,budget.Transport),total,new Color(.38f,.65f,.83f),ref cursor);
            }
            GUI.color = previous;
            GUI.Label(bar,new GUIContent(string.Empty,GameText.Format(TextKey.TacticalIntake,
                budget.Substrate/dt,budget.Organic/dt,budget.Light/dt,budget.Prey/dt,Mathf.Max(0,budget.Transport)/dt)),hintStyle);
        }
        static void IncomeSegment(Rect bar, float amount, float total, Color color, ref float cursor)
        {
            float width = bar.width*amount/total; GUI.color = color;
            GUI.DrawTexture(new Rect(cursor,bar.y,width,bar.height),Texture2D.whiteTexture); cursor += width;
        }
        void DrawSenseCompass(Cell c)
        {
            GUILayout.Label(GameText.Format(TextKey.SenseRange,survival.Range),hintStyle);
            Rect rect = GUILayoutUtility.GetRect(0,76,GUILayout.ExpandWidth(true));
            Vector2 origin = new Vector2(rect.x+38,rect.center.y);
            Color previous = GUI.color;
            GUI.color = new Color(.1f,.28f,.3f,.7f);
            GUI.DrawTexture(new Rect(origin.x-31,origin.y-1,62,2),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(origin.x-1,origin.y-31,2,62),Texture2D.whiteTexture);
            GUI.color = new Color(.7f,.95f,.87f);
            GUI.DrawTexture(new Rect(origin.x-2,origin.y-2,4,4),Texture2D.whiteTexture);
            if (survival.BetterHabitat) SenseNeedle(origin,c,survival.FoodX,survival.FoodZ,new Color(.6f,.88f,.5f));
            bool prey = Observation.TryFind(simulation,survival.PreyId,out var p);
            bool threat = Observation.TryFind(simulation,survival.ThreatId,out var t);
            if (prey) SenseNeedle(origin,c,p.X,p.Z,new Color(.94f,.69f,.35f));
            if (threat) SenseNeedle(origin,c,t.X,t.Z,new Color(1,.38f,.3f));
            GUI.color = previous;
            GUI.Label(new Rect(rect.x+86,rect.y,rect.width-86,76),GameText.Format(TextKey.SenseLegend,
                survival.BetterHabitat ? GameText.Format(TextKey.SenseDistance,survival.FoodDistance) : GameText.Get(TextKey.SenseUnknown),
                threat ? GameText.Format(TextKey.SenseDistance,survival.ThreatDistance) : GameText.Get(TextKey.SenseUnknown),
                prey ? GameText.Format(TextKey.SenseDistance,survival.PreyDistance) : GameText.Get(TextKey.SenseUnknown)),hintStyle);
        }
        void SenseNeedle(Vector2 origin, Cell c, float x, float z, Color color)
        {
            var delta = new Vector3(Observation.PeriodicDelta(x-c.X,simulation.WorldSize),0,Observation.PeriodicDelta(z-c.Z,simulation.WorldSize));
            // Match the current camera's screen axes, including rotation during follow mode.
            float angle = Mathf.Atan2(Vector3.Dot(delta,view.transform.up),Vector3.Dot(delta,view.transform.right))*Mathf.Rad2Deg;
            var old = GUI.matrix; GUI.color = color; GUIUtility.RotateAroundPivot(-angle,origin);
            GUI.DrawTexture(new Rect(origin.x+8,origin.y-1,22,2),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(origin.x+25,origin.y-3,5,6),Texture2D.whiteTexture);
            GUI.matrix = old;
        }
        void DrawCurrentGoal()
        {
            if (!Journey.Active) { GUILayout.Label(GameText.Get(TextKey.GoalsIntro),hintStyle); return; }
            int limit = activeSettings.Ecosystem ? GoalKeys.Length : 7;
            if (Journey.LivingDescendants == 0) {
                GUILayout.BeginHorizontal();
                GUILayout.Label(GameText.Format(TextKey.LineageAttemptEnded, Journey.CompletedCount, limit), hintStyle);
                if (simulation.Count > 0) {
                    bool hasSelection = Observation.TryFind(simulation, selectedId, out _);
                    if (GUILayout.Button(GameText.Get(hasSelection ? TextKey.StartNewLineage : TextKey.FindNewLineage), GUILayout.Width(250)))
                        lineageAction = hasSelection ? LineageAction.Start : LineageAction.Overview;
                } else if (GUILayout.Button(GameText.Get(TextKey.Restart), GUILayout.Width(250))) lineageAction = LineageAction.Restart;
                GUILayout.EndHorizontal();
                return;
            }
            if (!IsControlling && Journey.TryGetHeir(simulation, out var heir)) {
                GUILayout.BeginHorizontal();
                GUILayout.Label(GameText.Format(TextKey.LineageHeirReady, heir.Id, heir.Energy / Biology.Capacity(heir.Genes)), hintStyle);
                if (GUILayout.Button(GameText.Get(TextKey.ContinueLineage), GUILayout.Width(250))) lineageAction = LineageAction.Continue;
                GUILayout.EndHorizontal();
                return;
            }
            // Early food/reserve goals prepare the player for paid reproduction and inheritance.
            int[] order = GoalOrder;
            foreach (int i in order) if (i < limit && !Journey.Completed((EvolutionGoal)i)) {
                GUILayout.Label(GameText.Format(TextKey.CurrentGoal,GameText.Get(GoalKeys[i]),Journey.Progress((EvolutionGoal)i)),hintStyle);
                DrawMeter(Journey.Progress((EvolutionGoal)i)); return;
            }
            GUILayout.Label(GameText.Get(TextKey.StageComplete),hintStyle);
        }
        void ApplyLineageAction()
        {
            var action = lineageAction;
            lineageAction = LineageAction.None;
            switch (action) {
                case LineageAction.Continue: ContinueLineage(); break;
                case LineageAction.Start: PlaySelected(); break;
                case LineageAction.Overview: rig.Overview(); break;
                case LineageAction.Restart:
                    showEnvironment = confirmRestart = true;
                    environmentScroll = new Vector2(0, 10000);
                    break;
            }
        }
        static readonly int[] GoalOrder = { 1,2,3,4,0,5,6,7,8,9,10,11 };
        void DrawSuccession()
        {
            GUILayout.Label(GameText.Get(TextKey.SuccessionTitle),titleStyle);
            int shown = 0;
            for (int i = 0; i < simulation.Count && shown < 4; i++) {
                var heir = simulation.GetCell(i);
                if (!Journey.Contains(heir.Id) || heir.Generation <= Journey.FounderGeneration) continue;
                shown++;
                if (GUILayout.Button(GameText.Format(TextKey.ChooseHeir,heir.Id,heir.Generation))) { SelectCell(heir.Id); PlaySelected(); break; }
            }
            var hint = shown > 0 ? TextKey.SuccessionHelp
                : Journey.LivingDescendants == 0 ? TextKey.LineageLost : TextKey.LineageFounderAlive;
            GUILayout.Label(GameText.Get(hint),hintStyle);
        }
    }
}

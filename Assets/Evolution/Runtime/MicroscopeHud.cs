using Evolution.Core;
using Evolution.Localization;
using UnityEngine;
namespace Evolution.Runtime
{
    public sealed partial class EvolutionRunner
    {
        GUISkin hudSkin;
        Texture2D panelTexture, buttonTexture, hoverTexture, chosenTexture;
        GUIStyle panelStyle, headerStyle, titleStyle, barTitleStyle, hintStyle, barStyle, chosenStyle, markerStyle, recordStyle, legendStyle;
        Vector2 selectionScroll, environmentScroll;
        bool showEnvironment, showGenes, confirmRestart, showGoals, showJournal;
        bool inspectionToggleRequested;
        // Small windows shrink the panels less than the picture, so the text stays readable.
        float UiScale {
            get {
                float fit = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                return fit < 1 ? Mathf.Max(.65f, .35f + .65f * fit) : Mathf.Min(fit, 2);
            }
        }
        float UiWidth => Screen.width / UiScale;
        float UiHeight => Screen.height / UiScale;
        Rect TopPanel => new Rect(16, 12, UiWidth - 32, 52);
        // The side panels are as tall as their contents, and scroll only when the screen is too short.
        float leftHeight = 390, rightHeight = 180;
        bool leftScrolls, rightScrolls;
        float SideSpace => BottomPanel.y - TopPanel.yMax - 20;
        Rect LeftPanel => new Rect(16, TopPanel.yMax + 10, 300, Mathf.Min(leftHeight, SideSpace));
        Rect RightPanel => new Rect(UiWidth - 356, TopPanel.yMax + 10, 340, Mathf.Min(rightHeight, SideSpace));
        Rect BottomPanel {
            get {
                float height = (DirectControl ? 76 : 52) + (showHelp ? 50 : 0);
                return new Rect(16, UiHeight - height - 12, UiWidth - 32, height);
            }
        }
        bool PointerOverUI(Vector3 pointer)
        {
            Vector2 point = new Vector2(pointer.x / UiScale, (Screen.height - pointer.y) / UiScale);
            if (IsInspecting) return HudVisible && TopPanel.Contains(point);
            return HudVisible && (TopPanel.Contains(point) || LeftPanel.Contains(point) || RightPanel.Contains(point) || BottomPanel.Contains(point) || OverMessages(point));
        }
        void PrepareHud()
        {
            if (hudSkin) return;
            hudSkin = Instantiate(GUI.skin);
            hudSkin.label.fontSize = 16; hudSkin.label.wordWrap = true;
            hudSkin.label.normal.textColor = new Color(.81f, .91f, .93f);
            hudSkin.label.margin = new RectOffset(2, 2, 3, 3);
            hudSkin.button.fontSize = 16; hudSkin.button.wordWrap = true;
            hudSkin.button.fixedHeight = 0;
            hudSkin.button.padding = new RectOffset(8, 8, 7, 7);
            hudSkin.button.margin = new RectOffset(2, 2, 3, 3);
            hudSkin.box.fontSize=15; hudSkin.box.alignment=TextAnchor.MiddleCenter;
            hudSkin.horizontalSlider.margin = new RectOffset(4, 4, 12, 12);
            panelTexture = Rounded(new Color(.016f, .050f, .068f, .90f), 8);
            buttonTexture = Rounded(new Color(.085f, .175f, .205f, 1), 6);
            hoverTexture = Rounded(new Color(.13f, .27f, .30f, 1), 6);
            chosenTexture = Rounded(Color.white, 6);
            Paint(hudSkin.button, buttonTexture, hoverTexture, new Color(.86f, .97f, .95f));
            // The chosen speed or brush is a light button with dark text, tinted by GUI.backgroundColor.
            chosenStyle = new GUIStyle(hudSkin.button) { fontStyle = FontStyle.Bold };
            Paint(chosenStyle, chosenTexture, chosenTexture, new Color(.02f, .09f, .11f));
            panelStyle = new GUIStyle(hudSkin.box) { padding = new RectOffset(16, 16, 12, 12), border = new RectOffset(9, 9, 9, 9) };
            panelStyle.normal.background = panelTexture;
            headerStyle = new GUIStyle(panelStyle) { padding = new RectOffset(16, 10, 7, 7) };
            titleStyle = new GUIStyle(hudSkin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color(.55f, 1, .84f);
            barTitleStyle = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleLeft, wordWrap = false, fixedHeight = 34 };
            hintStyle = new GUIStyle(hudSkin.label) { fontSize = 15,margin=new RectOffset(2,2,2,2) };
            hintStyle.normal.textColor = new Color(.66f, .82f, .87f);
            barStyle = new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleLeft, fixedHeight = 34, padding = new RectOffset(12, 12, 0, 0) };
            legendStyle = new GUIStyle(hudSkin.label) { margin = new RectOffset(2, 2, 1, 1) };
            legendStyle.normal.textColor = Color.white;
            recordStyle = new GUIStyle(hudSkin.button) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 5, 5) };
            markerStyle=new GUIStyle(hintStyle) { alignment=TextAnchor.MiddleCenter,wordWrap=false,fontSize=14 };
            markerStyle.normal.textColor=new Color(.9f,.97f,.93f);
        }
        static void Paint(GUIStyle style, Texture2D normal, Texture2D hover, Color text)
        {
            style.border = new RectOffset(7, 7, 7, 7);
            foreach (var state in new[] { style.normal, style.focused, style.onNormal, style.onFocused }) { state.background = normal; state.textColor = text; }
            foreach (var state in new[] { style.hover, style.active, style.onHover, style.onActive }) { state.background = hover; state.textColor = text; }
        }
        static Texture2D Rounded(Color color, float radius)
        {
            const int size = 24;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
                float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
                texture.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy))));
            }
            texture.Apply(); return texture;
        }
        bool ChoiceButton(TextKey key, bool chosen, Color tint, float width, params object[] values)
        {
            Color previous = GUI.backgroundColor;
            if (chosen) GUI.backgroundColor = tint;
            bool pressed = GUILayout.Button(GameText.Format(key, values), chosen ? chosenStyle : hudSkin.button, GUILayout.Width(width));
            GUI.backgroundColor = previous; return pressed;
        }
        void BeginPanelScroll(ref Vector2 scroll, Rect panel, bool scrolls)
        {
            // IMGUI otherwise sizes scroll content from the longest control and clips wrapped labels.
            scroll.x = 0;
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, hudSkin.verticalScrollbar);
            // The strip of the scrollbar is kept free only while there is one.
            float scrollbarWidth = scrolls ? hudSkin.verticalScrollbar.fixedWidth + hudSkin.verticalScrollbar.margin.horizontal : 0;
            float contentWidth = Mathf.Max(1, panel.width - panelStyle.padding.horizontal - scrollbarWidth - 4);
            GUILayout.BeginVertical(GUILayout.Width(contentWidth));
        }
        void EndPanelScroll(ref float panelHeight, ref bool scrolls)
        {
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) {
                panelHeight = Mathf.Ceil(GUILayoutUtility.GetLastRect().height) + panelStyle.padding.vertical + 6;
                // A wider column is shorter: the reserve keeps the scrollbar from blinking on and off.
                scrolls = panelHeight > SideSpace - (scrolls ? 60 : 0);
            }
            GUILayout.EndScrollView();
        }
        void OnGUI()
        {
            if (simulation == null || !HudVisible) return;
            PrepareHud(); var oldMatrix = GUI.matrix; var oldSkin = GUI.skin;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * UiScale); GUI.skin = hudSkin;
            if (menuOpen) {
                DrawMenu();
                GUI.matrix = oldMatrix; GUI.skin = oldSkin;
                return;
            }
            if (IsInspecting) {
                DrawInspection();
                GUI.matrix = oldMatrix; GUI.skin = oldSkin;
                return;
            }
            if (treeOpen) {
                DrawSpeciesTree();
                GUI.matrix = oldMatrix; GUI.skin = oldSkin;
                return;
            }
            if (memoryOpen) {
                DrawMemory();
                GUI.matrix = oldMatrix; GUI.skin = oldSkin;
                return;
            }
            if (cinemaOn) {
                DrawCinema();
                GUI.matrix = oldMatrix; GUI.skin = oldSkin;
                return;
            }
            DrawWorldGuides();
            DrawRegionBanner(); DrawFavouriteNews();
            DrawHint();
            GUILayout.BeginArea(TopPanel, headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Get(TextKey.Title), barTitleStyle);
            if (DirectControl) GUILayout.Label(GameText.Get(IsControlling ? TextKey.ControlledMode : TextKey.Observe), barStyle);
            GUILayout.FlexibleSpace();
            if (activeSettings.DayLength > 0) GUILayout.Label(GameText.Format(TextKey.DayLine, simulation.Day, GameText.DayPhase(simulation.DayTime)), barStyle, GUILayout.Width(170));
            var timeLabel = !paused && Time.unscaledTime < limitedUntil ? TextKey.TimeShortLimited : TextKey.TimeShort;
            GUILayout.Label(GameText.Format(timeLabel, simulation.Tick * activeSettings.StepSeconds), barStyle, GUILayout.Width(260));
            if (GUILayout.Button(GameText.Get(paused ? TextKey.Resume : TextKey.Pause), GUILayout.Width(125))) paused = !paused;
            foreach (float value in Speeds)
                if (ChoiceButton(TextKey.TimeScale, speed == value, new Color(.45f, .95f, .78f), 52, value)) SetSpeed(value);
            if (GUILayout.Button(GameText.Get(TextKey.Overview), GUILayout.Width(140))) { ObserveWorld(); rig.Overview(); }
            if (savesOn && GUILayout.Button(GameText.Get(TextKey.MenuOpen), GUILayout.Width(90))) OpenMenu();
            GUILayout.EndHorizontal(); GUILayout.EndArea();
            GUILayout.BeginArea(LeftPanel, panelStyle);
            BeginPanelScroll(ref environmentScroll, LeftPanel, leftScrolls);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Count(simulation.Count, TextKey.CellForms), barTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(GameText.Count(simulation.ColonyCount, TextKey.ColonyForms), barStyle, GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            if (ShowLifeChart) { DrawFavouriteLine(); DrawLifeChart(); DrawRegionMap(); }
            if (!savesOn && OceanGraphicsQuality.Available && GUILayout.Button(GameText.Get(OceanGraphicsQuality.PerformanceMode
                ? TextKey.GraphicsPerformance : TextKey.GraphicsQuality))) OceanGraphicsQuality.Toggle();
            if (GUILayout.Button(GameText.Get(showEnvironment ? TextKey.CloseEnvironment : TextKey.Environment))) showEnvironment = !showEnvironment;
            if (showEnvironment) {
                GUILayout.Label(GameText.Format(TextKey.Population, simulation.Count, activeSettings.Capacity, simulation.Births, simulation.Deaths));
                GUILayout.Label(GameText.Format(TextKey.Colonies, simulation.ColonyCount, simulation.ColonialCells, simulation.LargestColony));
                if (simulation.ActiveEvent == NaturalEvent.None) GUILayout.Label(GameText.Get(TextKey.ClimateQuiet), hintStyle);
                else GUILayout.Label(GameText.Format(TextKey.ClimateStatus, GameText.Get(EventKeys[(int)simulation.ActiveEvent]), simulation.EventSecondsRemaining));
                if (GUILayout.Button(GameText.Get(colorMode == 4 ? TextKey.NaturalColors : colorMode == 0 ? TextKey.TemperatureColors : colorMode == 1 ? TextKey.DietColors : colorMode == 2 ? TextKey.RoleColors : TextKey.StrategyColors))) colorMode = (colorMode + 1) % 5;
                GUILayout.Label(GameText.Get(colorMode == 4 ? TextKey.NaturalLegend : colorMode == 3 ? TextKey.StrategyLegend : colorMode == 2 ? TextKey.LegendCompact : colorMode == 1 ? TextKey.DietLegend : TextKey.TemperatureLegend), hintStyle);
                DrawEnvironment();
                GUILayout.Label(GameText.Format(TextKey.EcosystemSummary, simulation.LivingLineages, simulation.PredatorCount, simulation.PredationDeaths));
                if (DirectControl) DrawOceanMap();
                if (GUILayout.Button(GameText.Get(DetailedOrganisms ? TextKey.DetailOn : TextKey.DetailOff))) DetailedOrganisms = !DetailedOrganisms;
                if (GUILayout.Button(GameText.Get(WorldHints ? TextKey.WorldHintsOn : TextKey.WorldHintsOff))) WorldHints=!WorldHints;
                // With the main menu these live in its settings.
                if (!savesOn) {
                    GUILayout.Label(GameText.Get(TextKey.SoundSetting)); SoundVolume = GUILayout.HorizontalSlider(SoundVolume, 0, 1);
                    GUILayout.Label(GameText.Get(TextKey.MusicSetting)); MusicVolume = GUILayout.HorizontalSlider(MusicVolume, 0, 1);
                }
                if (DirectControl && GUILayout.Button(GameText.Get(tutorialVisible ? TextKey.HideTutorial : TextKey.Tutorial))) tutorialVisible = !tutorialVisible;
            }
            if (DirectControl) {
                if (GUILayout.Button(GameText.Get(showGoals ? TextKey.HideGoals : TextKey.ShowGoals))) showGoals = !showGoals;
                if (showGoals) DrawJourney();
            }
            if (ShowLifeChart) {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(GameText.Get(TextKey.TreeOpen))) { treeOpen = true; PutBrushAway(); }
                if (GUILayout.Button(GameText.Get(TextKey.MemoryOpen))) { memoryOpen = true; PutBrushAway(); }
                GUILayout.EndHorizontal();
            }
            if (ShowLifeChart && simulation.Count > 0 && GUILayout.Button(GameText.Get(TextKey.CinemaStart))) StartCinema();
            if (GUILayout.Button(GameText.Get(showJournal ? TextKey.HideJournal : TextKey.ShowJournal))) showJournal = !showJournal;
            if (showJournal) DrawJournal();
            if (simulation.Count == 0) GUILayout.Label(GameText.Get(TextKey.Extinction));
            if (saveError != null) GUILayout.Label(GameText.Format(TextKey.SaveFailed, saveError), hintStyle);
            EndPanelScroll(ref leftHeight, ref leftScrolls); GUILayout.EndArea();
            GUILayout.BeginArea(RightPanel, panelStyle);
            bool found = Observation.TryFind(simulation, selectedId, out var selected);
            BeginPanelScroll(ref selectionScroll, RightPanel, rightScrolls);
            if (found && ShowCard) DrawCard(selected);
            else if (found) DrawSelection(selected);
            else if (DirectControl && Journey.Active) DrawSuccession();
            else {
                GUILayout.Label(GameText.Get(TextKey.NothingSelected), titleStyle);
                GUILayout.Label(GameText.Get(TextKey.PickHelp));
            }
            EndPanelScroll(ref rightHeight, ref rightScrolls);
            GUILayout.EndArea();
            GUILayout.BeginArea(BottomPanel, headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            if (DirectControl) DrawCurrentGoal();
            else DrawBrushes();
            GUILayout.EndVertical();
            if (GUILayout.Button(GameText.Get(showHelp ? TextKey.HelpClose : TextKey.HelpOpen),GUILayout.Width(170))) showHelp = !showHelp;
            GUILayout.EndHorizontal();
            if (showHelp) GUILayout.Label(GameText.Get(IsControlling ? TextKey.GameHelp : TextKey.ObserverHelp), hintStyle);
            GUILayout.EndArea();
            string tooltipText = GUI.tooltip;
            if (!string.IsNullOrEmpty(tooltipText)) {
                var tooltip = new Rect(Mathf.Clamp(Event.current.mousePosition.x-160,20,UiWidth-340),
                    Mathf.Clamp(Event.current.mousePosition.y-150,20,UiHeight-160),320,140);
                GUI.Box(tooltip,GUIContent.none,panelStyle);
                GUI.Label(new Rect(tooltip.x+12,tooltip.y+10,tooltip.width-24,tooltip.height-20),tooltipText,hintStyle);
            }
            GUI.matrix = oldMatrix; GUI.skin = oldSkin;
        }
        void DrawInspection()
        {
            GUILayout.BeginArea(TopPanel, headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Format(TextKey.InspectionTitle, selectedId), barTitleStyle);
            GUILayout.Label(GameText.Get(TextKey.InspectionControls), barStyle);
            bool close = GUILayout.Button(GameText.Get(TextKey.ReturnTo2D), GUILayout.Width(250));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            if (close) inspectionToggleRequested = true;
        }
        static readonly TextKey[] GoalKeys = { TextKey.GoalSurvive, TextKey.GoalFeed, TextKey.GoalReserve, TextKey.GoalReproduce, TextKey.GoalInherit, TextKey.GoalAdapt, TextKey.GoalColony, TextKey.GoalPredators, TextKey.GoalLineage, TextKey.GoalNiche, TextKey.GoalScarcity, TextKey.GoalProtected };
        void DrawMeter(float progress)
        {
            Rect rect = GUILayoutUtility.GetRect(0, 6, GUILayout.ExpandWidth(true));
            Color previous = GUI.color; GUI.color = new Color(.07f,.18f,.21f,.85f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture); rect.width *= Mathf.Clamp01(progress);
            GUI.color = Color.Lerp(new Color(.85f,.45f,.2f),new Color(.3f,.9f,.75f),Mathf.Clamp01(progress));
            GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous;
        }
        void DrawJourney()
        {
            if (!Journey.Active) { GUILayout.Label(GameText.Get(TextKey.GoalsIntro), hintStyle); return; }
            int goalCount = activeSettings.Ecosystem ? GoalKeys.Length : 7;
            GUILayout.Label(GameText.Format(TextKey.LineageTitle, Journey.RootId, Journey.CompletedCount, Journey.AchievementCount, goalCount), titleStyle);
            for (int i = 0; i < goalCount; i++) {
                var goal = (EvolutionGoal)i;
                GUILayout.Label(GameText.Format(TextKey.GoalProgress, GameText.Get(GoalKeys[i]), Journey.Progress(goal)), hintStyle);
                DrawMeter(Journey.Progress(goal));
            }
            GUILayout.Label(GameText.Get(TextKey.GoalRules), hintStyle);
            if (activeSettings.Ecosystem) GUILayout.Label(GameText.Get(TextKey.EcosystemGoalRules), hintStyle);
            if (IsControlling && !Journey.Completed(EvolutionGoal.Adapt)) {
                if (GUILayout.Button(GameText.Get(TextKey.ThermalChallenge))) {
                    pendingTemperature = simulation.Temperature <= 44 ? simulation.Temperature + 6 : simulation.Temperature - 6;
                    environmentPending = true;
                }
            }
            if (Journey.CompletedCount >= goalCount) GUILayout.Label(GameText.Get(TextKey.StageComplete));
            if (!IsControlling) {
                int shown = 0;
                for (int i = 0; i < simulation.Count && shown < 3; i++) {
                    var c = simulation.GetCell(i);
                    if (!Journey.Contains(c.Id) || c.Generation <= Journey.FounderGeneration) continue;
                    shown++;
                    if (GUILayout.Button(GameText.Format(TextKey.ChooseHeir, c.Id, c.Generation))) { SelectCell(c.Id); PlaySelected(); break; }
                }
                if (Journey.LivingDescendants == 0) GUILayout.Label(GameText.Get(TextKey.LineageLost), hintStyle);
            }
        }
        void DrawEnvironment()
        {
            GUILayout.Label(GameText.Format(TextKey.Temperature, pendingTemperature));
            float temperature = GUILayout.HorizontalSlider(pendingTemperature, 0, 50);
            GUILayout.Label(GameText.Format(TextKey.Regeneration, pendingFood));
            float food = GUILayout.HorizontalSlider(pendingFood, 0, .5f);
            if (temperature != pendingTemperature || food != pendingFood) { pendingTemperature = temperature; pendingFood = food; environmentPending = true; }
            if (environmentPending) GUILayout.Label(GameText.Get(TextKey.PendingEnvironment), hintStyle);
            GUILayout.Label(GameText.Get(TextKey.FoodLegend), hintStyle);
            if (!confirmRestart) {
                if (GUILayout.Button(GameText.Get(TextKey.Restart))) confirmRestart = true;
            } else {
                GUILayout.Label(GameText.Get(TextKey.RestartWarning));
                if (GUILayout.Button(GameText.Get(TextKey.RestartConfirm))) { ResetWorld(); confirmRestart = false; }
                if (GUILayout.Button(GameText.Get(TextKey.RestartCancel))) confirmRestart = false;
            }
        }
        static readonly TextKey[] RoleKeys = { TextKey.GeneralistRole, TextKey.FeedingRole, TextKey.MovementRole, TextKey.DefenseRole, TextKey.ReproductionRole };
        static readonly TextKey[] MutationKeys = { TextKey.MutationSpeed, TextKey.MutationSize, TextKey.MutationUptake, TextKey.MutationTemperature, TextKey.MutationDiet, TextKey.MutationAdhesion, TextKey.MutationColonySize, TextKey.MutationBranching, TextKey.MutationDifferentiation, TextKey.MutationTransport, TextKey.MutationPattern, TextKey.MutationPhoto, TextKey.MutationPredation, TextKey.MutationMembrane, TextKey.MutationSense, TextKey.MutationThermalTolerance, TextKey.MutationToxinResistance, TextKey.MutationEfficiency };
        static readonly TextKey[] EventKeys = { TextKey.EventNone, TextKey.EventCooling, TextKey.EventWarming, TextKey.EventShortage, TextKey.EventToxins, TextKey.EventCurrents, TextKey.EventResources, TextKey.EventBloom, TextKey.EventStorm };
        static readonly TextKey[] StrategyKeys = { TextKey.StrategyGeneralist, TextKey.StrategyPhoto, TextKey.StrategyOrganic, TextKey.StrategyPredator, TextKey.StrategyArmor, TextKey.StrategySwift, TextKey.StrategyFrugal, TextKey.StrategyColony };
        static readonly TextKey[] ZoneKeys = { TextKey.ZoneLight, TextKey.ZoneDeep, TextKey.ZoneFood, TextKey.ZoneVent, TextKey.ZoneDanger };
        static readonly TextKey[] ActivityKeys = { TextKey.ActivityWander, TextKey.ActivityFeed, TextKey.ActivityHunt, TextKey.ActivityFlee };
        void DrawJournal()
        {
            GUILayout.Label(GameText.Format(TextKey.SpeciesLiving, simulation.Species.Living, simulation.Species.Total), hintStyle);
            if (simulation.Viruses.Sick > 0) GUILayout.Label(GameText.Format(TextKey.VirusesNow, GameText.Count(simulation.Viruses.Sick, TextKey.CellForms)), hintStyle);
            if (simulation.Hidden > 0) GUILayout.Label(GameText.Format(TextKey.HiddenNow, GameText.Count(simulation.Hidden, TextKey.CellForms)), hintStyle);
            if (simulation.Spores > 0) GUILayout.Label(GameText.Format(TextKey.SporesNow, GameText.Count(simulation.Spores, TextKey.CellForms)), hintStyle);
            if (simulation.Pairs > 0) GUILayout.Label(GameText.Format(TextKey.PairsNow, GameText.Count(simulation.Pairs * 2, TextKey.CellForms)), hintStyle);
            GUILayout.Label(GameText.Get(simulation.Journal.Count == 0 ? TextKey.JournalEmpty : TextKey.JournalPlaceHint), hintStyle);
            uint seed = unchecked((uint)Seed);
            for (int i = 0; i < Mathf.Min(12, simulation.Journal.Count); i++) {
                var e = simulation.Journal.GetRecent(i);
                if (e.Kind != EvolutionRecordKind.Adaptation) { DrawRecord(e, RecordText(e)); continue; }
                for (int bit = 0; bit < MutationKeys.Length; bit++) if ((e.Value & (1 << bit)) != 0)
                    DrawRecord(e, GameText.Format(TextKey.JournalAdaptation, GameText.LineageName(e.Subject, seed), GameText.Get(MutationKeys[bit])));
            }
        }
        // Everything but adaptations, which take a line for each trait.
        string RecordText(in EvolutionRecord e)
        {
            uint seed = unchecked((uint)Seed);
            switch (e.Kind) {
                case EvolutionRecordKind.Climate: return GameText.Format(TextKey.JournalClimate, GameText.Get(EventKeys[e.Subject]));
                case EvolutionRecordKind.ClimateEnded: return GameText.Format(TextKey.JournalClimateEnded, GameText.Get(EventKeys[e.Subject]));
                case EvolutionRecordKind.StrategyAppeared: return GameText.Format(TextKey.JournalStrategy, GameText.Get(StrategyKeys[e.Subject]));
                case EvolutionRecordKind.LineageGrowth: return GameText.Format(TextKey.JournalGrowth, GameText.LineageName(e.Subject, seed), GameText.Count(e.Value, TextKey.CellGenitiveForms));
                case EvolutionRecordKind.LineageExtinct: return GameText.Format(TextKey.JournalExtinct, GameText.LineageName(e.Subject, seed));
                case EvolutionRecordKind.PopulationBoom: return GameText.Format(TextKey.JournalBoom, GameText.Count(e.Value, TextKey.CellForms));
                case EvolutionRecordKind.PopulationDecline: return GameText.Format(TextKey.JournalDecline, GameText.Count(e.Value, TextKey.CellForms));
                case EvolutionRecordKind.RegionOpened: return GameText.Format(TextKey.JournalRegion, GameText.Get(RegionKeys[e.Value]), GameText.LineageName(e.Subject, seed));
                case EvolutionRecordKind.SpeciesAppeared: return GameText.Format(TextKey.JournalSpecies, SpeciesName(e.Subject), SpeciesName(e.Value));
                case EvolutionRecordKind.SpeciesExtinct: return GameText.Format(TextKey.JournalSpeciesExtinct, SpeciesName(e.Subject), GameText.Count(e.Value, TextKey.CellForms));
                case EvolutionRecordKind.VirusSpread: return GameText.Format(TextKey.JournalVirusSpread, GameText.VirusName(e.Subject));
                case EvolutionRecordKind.VirusGone: return GameText.Format(TextKey.JournalVirusGone, GameText.VirusName(e.Subject), GameText.Count(e.Value, TextKey.CellForms));
                case EvolutionRecordKind.PairsFormed: return GameText.Format(TextKey.JournalPairs, SpeciesName(e.Subject), SpeciesName(e.Value));
                case EvolutionRecordKind.SkeletonLeft: return GameText.Format(TextKey.JournalSkeleton, SpeciesName(e.Subject));
                case EvolutionRecordKind.SporesFormed: return GameText.Format(TextKey.JournalSpores, SpeciesName(e.Subject));
                case EvolutionRecordKind.PlaceAppeared: return GameText.Get(e.Subject == (int)PlaceKind.Ice ? TextKey.JournalIce : TextKey.JournalSpring);
                case EvolutionRecordKind.PlaceGone: return GameText.Get(e.Subject == (int)PlaceKind.Ice ? TextKey.JournalIceGone : TextKey.JournalSpringGone);
                case EvolutionRecordKind.Predation: return GameText.Format(TextKey.JournalPredation, GameText.LineageName(e.Subject, seed), GameText.LineageName(e.Value, seed));
                default: return string.Empty;
            }
        }
        string SpeciesName(int id) => simulation.Species.TryFind(id, out var s) ? GameText.SpeciesName((int)s.Kind, s.Mark, s.Ordinal) : GameText.Get(TextKey.SpeciesUnknown);
        void DrawRecord(EvolutionRecord e, string text)
        {
            int seconds = (int)(e.Tick * activeSettings.StepSeconds);
            string time = $"{seconds / 60}:{seconds % 60:00}";
            if (!e.HasPlace) GUILayout.Label(GameText.Format(TextKey.JournalLine, time, text), hintStyle);
            else if (GUILayout.Button(GameText.Format(TextKey.JournalLine, time, text), recordStyle)) {
                memoryOpen = false; ObserveWorld();
                rig.FocusOn(new Vector3(e.X, .54f, e.Z), false, 14);
            }
        }
        static readonly TextKey[] LifeKeys = { TextKey.LifeUnfed, TextKey.LifeLight, TextKey.LifeMinerals, TextKey.LifeRemains, TextKey.LifePrey };
        static readonly TextKey[] ProblemKeys = { TextKey.ProblemNone, TextKey.ProblemPredator, TextKey.ProblemToxins, TextKey.ProblemTemperature,
            TextKey.ProblemDarkness, TextKey.ProblemHunger, TextKey.ProblemGrowing, TextKey.ProblemIllness };
        bool ShowCard => !DirectControl && !showSelectionDetails;
        void DrawCard(Cell c)
        {
            DrawCardTop(c);
            GUILayout.Space(8);
            DrawCardButtons(); DrawFavouriteButton(c);
            if (GUILayout.Button(GameText.Get(TextKey.CardMore))) showSelectionDetails = true;
        }
        void DrawCardTop(Cell c)
        {
            if (simulation.Species.TryFind(c.SpeciesId, out var species)) {
                GUILayout.BeginHorizontal();
                GUI.DrawTexture(GUILayoutUtility.GetRect(45, 24, GUILayout.Width(45), GUILayout.Height(24)), Badge(species.Id));
                GUILayout.Space(8);
                GUILayout.Label(GameText.SpeciesName((int)species.Kind, species.Mark, species.Ordinal), titleStyle);
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label(GameText.LineageName(c.LineageId, unchecked((uint)Seed)), titleStyle);
            GUILayout.Label(GameText.Format(TextKey.CardIdentity, c.Id, c.Generation), hintStyle);
            GUILayout.Label(GameText.Format(TextKey.LifeLine, GameText.Get(LifeKeys[(int)LifeReadout.Source(c)]),
                GameText.Get(ProblemKeys[(int)LifeReadout.Problem(c, simulation.EnvironmentAt(c.X, c.Z))])));
            GUILayout.Label(GameText.Format(TextKey.EnergyReserve, c.Energy, Biology.Capacity(c.Genes)), hintStyle);
            DrawMeter(c.Energy / Biology.Capacity(c.Genes));
            if (c.VirusId != 0) GUILayout.Label(GameText.Format(TextKey.CardIll, GameText.VirusName(c.VirusId), (1 - c.Infection) * Viruses.CourseSeconds), hintStyle);
        }
        void DrawCardButtons()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(GameText.Get(rig.Following ? TextKey.StopFollow : TextKey.Follow))) { if (rig.Following) rig.StopFollowing(); else FocusSelected(true); }
            if (GUILayout.Button(GameText.Get(TextKey.InspectIn3D))) inspectionToggleRequested = true;
            GUILayout.EndHorizontal();
        }
        // The card with more facts below it. Every fact appears once, and nothing here gives orders to a player.
        void DrawObserverDetails(Cell c)
        {
            DrawCardTop(c);
            DrawCardButtons();
            if (GUILayout.Button(GameText.Get(TextKey.InspectorClose))) showSelectionDetails = false;
            int members = 0;
            for (int i = 0; i < simulation.Count; i++) if (Observation.SameOrganism(c, simulation.GetCell(i))) members++;
            if (members > 1) GUILayout.Label(GameText.Format(TextKey.ObserverGroup, GameText.Count(members, TextKey.CellForms)));
            else GUILayout.Label(GameText.Get(TextKey.ObserverSolitary));
            var diet = c.Diet; float dt = activeSettings.StepSeconds;
            if (diet.Total > 0) GUILayout.Label(GameText.Format(TextKey.DietRecent, diet.Light / diet.Total, diet.Substrate / diet.Total,
                diet.Organic / diet.Total, diet.Prey / diet.Total), hintStyle);
            GUILayout.Label(GameText.Format(TextKey.EnergyNow, c.Budget.Intake / dt, c.Budget.Spent / dt), hintStyle);
            GUILayout.Label(GameText.Format(TextKey.Integrity, c.Integrity)); DrawMeter(c.Integrity);
            if (c.Frailty > 0) GUILayout.Label(GameText.Format(TextKey.CardOld, c.Frailty), hintStyle);
            if (c.Hidden) GUILayout.Label(GameText.Get(TextKey.CardHidden), hintStyle);
            if (c.Spore) GUILayout.Label(GameText.Get(TextKey.CardSpore), hintStyle);
            if (c.PartnerId != 0) GUILayout.Label(GameText.Format(Symbiosis.Hosts(c) ? TextKey.CardHost : TextKey.CardGuest, c.PartnerId), hintStyle);
            if (c.ImmuneTo != 0) GUILayout.Label(GameText.Format(TextKey.CardImmune, GameText.VirusName(c.ImmuneTo)), hintStyle);
            if (Biology.CanDivide(c)) GUILayout.Label(GameText.Get(TextKey.ObserverReady));
            else if (c.Generation > 0 && c.Growth < 1) GUILayout.Label(GameText.Format(TextKey.ReproductionGrowth, c.Growth));
            else if (c.Age < Multicellularity.MaturityAge(c)) GUILayout.Label(GameText.Format(TextKey.ReproductionYoung, Multicellularity.MaturityAge(c) - c.Age));
            else GUILayout.Label(GameText.Format(TextKey.ReproductionEnergy, Mathf.Clamp01(c.Energy / (Biology.Capacity(c.Genes) * Multicellularity.DivisionThreshold(c)))));
            var local = simulation.EnvironmentAt(c.X, c.Z);
            GUILayout.Label(GameText.Format(TextKey.LocalEcology, GameText.Get(RegionKeys[(int)RegionMap.At(c.X, c.Z, activeSettings.WorldSize)]), local.Light, local.Toxicity), hintStyle);
            simulation.LocalFood(c, out float substrate, out float organic);
            GUILayout.Label(GameText.Format(TextKey.FoodNearby, substrate, organic), hintStyle);
            DrawCellHistory(c);
            if (GUILayout.Button(GameText.Get(showGenes ? TextKey.HideGenes : TextKey.Genes))) showGenes = !showGenes;
            if (showGenes) DrawGenes(c);
        }
        void DrawSelection(Cell c)
        {
            if (!DirectControl) { DrawObserverDetails(c); return; }
            int count = 0, feeding = 0, moving = 0, defense = 0, reproduction = 0, generalists = 0;
            float energy = 0, capacity = 0;
            for (int i = 0; i < simulation.Count; i++) {
                var member = simulation.GetCell(i); if (!Observation.SameOrganism(c, member)) continue;
                count++; energy += member.Energy; capacity += Biology.Capacity(member.Genes);
                if (member.Specialization < .25f) { generalists++; continue; }
                switch (member.Role) {
                    case CellRole.Feeding: feeding++; break;
                    case CellRole.Movement: moving++; break;
                    case CellRole.Defense: defense++; break;
                    case CellRole.Reproduction: reproduction++; break;
                    default: generalists++; break;
                }
            }
            GUILayout.Label(GameText.Format(TextKey.OrganismTitle, c.ColonyId == 0 ? c.Id : c.ColonyId, count), titleStyle);
            GUILayout.Label(GameText.Get(c.Stage == BodyStage.Solitary ? TextKey.SolitaryStage : c.Stage == BodyStage.Colony ? TextKey.ColonyStage : c.Stage == BodyStage.Differentiated ? TextKey.TissueStage : TextKey.OrganStage));
            if (c.Stage == BodyStage.Multicellular)
                GUILayout.Label(GameText.Format(TextKey.BodyRegulation, c.HungerSignal), hintStyle);
            if (GUILayout.Button(GameText.Get(TextKey.InspectIn3D))) inspectionToggleRequested = true;
            if (!IsControlling || showSelectionDetails) {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(GameText.Get(TextKey.Focus))) FocusSelected(false);
                if (GUILayout.Button(GameText.Get(rig.Following ? TextKey.StopFollow : TextKey.Follow))) { if (rig.Following) rig.StopFollowing(); else FocusSelected(true); }
                GUILayout.EndHorizontal();
            }
            if (IsControlling) {
                if (tutorialVisible) {
                    var lesson = c.ColonyId != 0 ? TextKey.TutorialColony
                        : !tutorialSwam ? TextKey.TutorialSwim
                        : simulation.GetDivisionBlock(DivisionConnection.Retain) == DivisionBlock.None
                            ? TextKey.TutorialDivide : TextKey.TutorialFeed;
                    GUILayout.Label(GameText.Get(lesson), hintStyle);
                    if (GUILayout.Button(GameText.Get(TextKey.HideTutorial))) tutorialVisible = false;
                }
                DrawDivisionOptions(c);
            } else if (DirectControl && GUILayout.Button(GameText.Get(TextKey.PlayOrganism))) PlaySelected();
            if (DirectControl && Journey.LivingOffspringOf(c.Id) != 0) {
                if (GUILayout.Button(GameText.Get(TextKey.PlayChild))) PlayOffspring();
            }
            DrawTactical(c);
            if (!showSelectionDetails) return;
            DrawCellGameplay(c);
            if (GUILayout.Button(GameText.Get(showGenes ? TextKey.HideGenes : TextKey.Genes))) showGenes = !showGenes;
            if (!showGenes) return;
            GUILayout.Label(GameText.Format(TextKey.ColonyEnergy, energy, capacity));
            GUILayout.Label(GameText.Format(TextKey.RolesSummary, feeding, moving, defense, reproduction));
            GUILayout.Label(GameText.Format(TextKey.Generalists, generalists));
            GUILayout.Space(10);
            GUILayout.Label(GameText.Format(TextKey.CellIdentity, c.Id, c.ParentId), hintStyle);
            GUILayout.Label(GameText.Format(TextKey.AgeGeneration, c.Age, c.Generation));
            GUILayout.Label(GameText.Format(TextKey.RoleDetail, GameText.Get(RoleKeys[(int)c.Role]), c.Specialization));
            GUILayout.Label(GameText.Format(TextKey.EnergyReserve, c.Energy, Biology.Capacity(c.Genes)));
            DrawMeter(c.Energy / Biology.Capacity(c.Genes));
            var local = simulation.EnvironmentAt(c.X,c.Z);
            GUILayout.Label(GameText.Format(TextKey.LocalEnvironment, local.Temperature, new Vector2(local.CurrentX,local.CurrentZ).magnitude));
            GUILayout.Label(GameText.Format(TextKey.LocalEcology, GameText.Get(ZoneKeys[(int)local.Zone]), local.Light, local.Toxicity));
            GUILayout.Label(GameText.Format(TextKey.Phenotype, GameText.Get(StrategyKeys[(int)Ecology.Strategy(c)]), GameText.LineageName(c.LineageId, unchecked((uint)Seed))));
            GUILayout.Label(GameText.Format(TextKey.Activity, GameText.Get(ActivityKeys[(int)c.Activity])));
            GUILayout.Label(GameText.Format(TextKey.Integrity, c.Integrity));
            GUILayout.Label(GameText.Format(TextKey.Vitality, Mathf.Clamp01(c.Energy / Biology.Capacity(c.Genes))));
            GUILayout.Label(GameText.Get(TextKey.VitalityHelp), hintStyle);
            if (simulation.Count >= activeSettings.Capacity) GUILayout.Label(GameText.Get(TextKey.PopulationFull));
            else if (Biology.CanDivide(c)) GUILayout.Label(GameText.Get(TextKey.ReproductionReady));
            else if (c.Generation > 0 && c.Growth < 1) GUILayout.Label(GameText.Format(TextKey.ReproductionGrowth, c.Growth));
            else if (c.Age < Multicellularity.MaturityAge(c)) GUILayout.Label(GameText.Format(TextKey.ReproductionYoung, Multicellularity.MaturityAge(c) - c.Age));
            else GUILayout.Label(GameText.Format(TextKey.ReproductionEnergy, Mathf.Clamp01(c.Energy / (Biology.Capacity(c.Genes) * Multicellularity.DivisionThreshold(c)))));
            DrawGenes(c);
        }
        void DrawGenes(Cell c)
        {
            {
                var g = c.Genes;
                GUILayout.Label(GameText.Format(TextKey.GeneMotion, g.Speed, g.Size));
                GUILayout.Label(GameText.Format(TextKey.GeneFeeding, g.Uptake, g.OrganicSpecialization));
                GUILayout.Label(GameText.Format(TextKey.GeneTemperature, g.PreferredTemperature));
                GUILayout.Label(GameText.Format(TextKey.GenePhotoPredation, g.Photosynthesis, g.Predation));
                GUILayout.Label(GameText.Format(TextKey.GeneArmorSense, g.Membrane, g.Sensitivity));
                GUILayout.Label(GameText.Format(TextKey.GeneResistance, g.ThermalTolerance, g.ToxinResistance));
                GUILayout.Label(GameText.Format(TextKey.GeneEfficiency, g.EnergyEfficiency));
                GUILayout.Label(GameText.Format(TextKey.GeneAdhesion, g.Adhesion, g.Transport));
                GUILayout.Label(GameText.Format(TextKey.GeneStructure, Multicellularity.SizeLimit(g, activeSettings.MaxColonyCells), g.Branching));
                GUILayout.Label(GameText.Format(TextKey.GeneRoles, g.Differentiation, g.RolePattern));
                if (c.Generation == 0) GUILayout.Label(GameText.Get(TextKey.FounderGenome), hintStyle);
                else if (c.BirthMutationMask == 0) GUILayout.Label(GameText.Format(TextKey.MutationSummary, GameText.Get(TextKey.NoMutations)), hintStyle);
            }
        }

        void DrawDivisionOptions(Cell cell)
        {
            var separate = simulation.GetDivisionBlock(DivisionConnection.Separate);
            var retain = simulation.GetDivisionBlock(DivisionConnection.Retain);
            bool wasEnabled = GUI.enabled;

            GUI.enabled = wasEnabled && IsControlling && !paused && retain == DivisionBlock.None;
            if (GUILayout.Button(GameText.Format(TextKey.DivisionRetain, 2 * Multicellularity.BondCost)))
                simulation.RequestDivision(DivisionConnection.Retain);
            GUI.enabled = wasEnabled && IsControlling && !paused && separate == DivisionBlock.None;
            if (GUILayout.Button(GameText.Get(TextKey.DivisionSeparate)))
                simulation.RequestDivision(DivisionConnection.Separate);
            GUI.enabled = wasEnabled;

            if (paused)
                GUILayout.Label(GameText.Get(TextKey.DivisionPaused), hintStyle);
            else if (separate == DivisionBlock.Immature)
                GUILayout.Label(GameText.Format(TextKey.ReproductionYoung, Multicellularity.MaturityAge(cell) - cell.Age), hintStyle);
            else if (separate == DivisionBlock.Growing)
                GUILayout.Label(GameText.Format(TextKey.ReproductionGrowth, cell.Growth), hintStyle);
            else if (separate == DivisionBlock.Energy) {
                float target = Biology.Capacity(cell.Genes) * Multicellularity.DivisionThreshold(cell);
                GUILayout.Label(GameText.Format(TextKey.ReproductionEnergy, Mathf.Clamp01(cell.Energy / target)), hintStyle);
            } else if (separate != DivisionBlock.None)
                GUILayout.Label(GameText.Get(DivisionBlockKey(separate)), hintStyle);
            else if (simulation.LastDivisionBlock != DivisionBlock.None)
                GUILayout.Label(GameText.Format(TextKey.DivisionCancelled, GameText.Get(DivisionBlockKey(simulation.LastDivisionBlock))), hintStyle);
            else if (separate == DivisionBlock.None && retain != DivisionBlock.None)
                GUILayout.Label(GameText.Format(TextKey.DivisionRetainBlocked, GameText.Get(DivisionBlockKey(retain))), hintStyle);
            else if (simulation.LastDivisionParentId == cell.Id && Journey.LivingOffspringOf(cell.Id) == simulation.LastOffspringId)
                GUILayout.Label(GameText.Get(simulation.LastDivisionConnection == DivisionConnection.Retain
                    ? TextKey.DivisionLinkedResult : TextKey.DivisionSeparateResult), hintStyle);
            else if (retain == DivisionBlock.None)
                GUILayout.Label(GameText.Get(TextKey.DivisionChoiceHelp), hintStyle);
            if (GUILayout.Button(GameText.Get(TextKey.ObserveCompact))) ObserveWorld();
        }

        static TextKey DivisionBlockKey(DivisionBlock block)
        {
            TextKey key;
            switch (block) {
                case DivisionBlock.NoControl: key = TextKey.ActionNoControl; break;
                case DivisionBlock.PopulationFull: key = TextKey.ActionFull; break;
                case DivisionBlock.Somatic: key = TextKey.SomaticDivision; break;
                case DivisionBlock.Immature: key = TextKey.ActionImmature; break;
                case DivisionBlock.Growing: key = TextKey.DivisionNeedsGrowth; break;
                case DivisionBlock.Energy: key = TextKey.ActionEnergy; break;
                case DivisionBlock.Adhesion: key = TextKey.DivisionNeedsAdhesion; break;
                case DivisionBlock.ColonyFull: key = TextKey.DivisionColonyFull; break;
                case DivisionBlock.NoSocket: key = TextKey.DivisionNoSocket; break;
                case DivisionBlock.Incompatible: key = TextKey.DivisionIncompatible; break;
                default: key = TextKey.ActionReady; break;
            }
            return key;
        }
    }
}

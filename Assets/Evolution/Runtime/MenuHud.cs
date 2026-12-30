using Evolution.Core;
using Evolution.Localization;
using UnityEngine;

namespace Evolution.Runtime
{
    // Main menu, settings and the hints of the first minutes. The world stands still while the menu is open.
    public sealed partial class EvolutionRunner
    {
        const string MusicPreference = "Evolution.Music", SoundPreference = "Evolution.Sound", VoicePreference = "Evolution.Voices", HintPreference = "Evolution.Hint";
        static readonly TextKey[] HintKeys = { TextKey.HintLook, TextKey.HintSelect, TextKey.HintSpeed, TextKey.HintBrush, TextKey.HintRegions };
        bool menuOpen, menuSettings, menuConfirm;
        // False only before the first choice in the menu: the world behind it is a picture, not the player's world.
        bool worldStarted = true;
        int hint = HintKeys.Length;
        float hintDistance;
        bool ShowHint => hint < HintKeys.Length && !DirectControl;
        Rect HintPanel => new Rect(UiWidth * .5f - 300, BottomPanel.y - 118, 600, 106);
        Rect BannerPanel => new Rect(UiWidth * .5f - 260, TopPanel.yMax + 14, 520, 132);
        bool OverMessages(Vector2 point) => treeOpen || memoryOpen || cinemaOn || ShowHint && HintPanel.Contains(point) || (ShowBanner || ShowNews) && BannerPanel.Contains(point);
        void StartMenu()
        {
            if (!savesOn) return;
            MusicVolume = PlayerPrefs.GetFloat(MusicPreference, MusicVolume);
            SoundVolume = PlayerPrefs.GetFloat(SoundPreference, SoundVolume);
            NeighbourVoices = PlayerPrefs.GetInt(VoicePreference, 1) != 0;
            hint = PlayerPrefs.GetInt(HintPreference, 0); hintDistance = rig.Distance;
            worldStarted = false; OpenMenu();
        }
        void OpenMenu() { menuOpen = true; treeOpen = memoryOpen = false; menuSettings = menuConfirm = false; PutBrushAway(); }
        void CloseMenu()
        {
            menuOpen = false; worldStarted = true; hintDistance = rig.Distance;
            clock.ChangePace();
        }
        float menuHeight = 330;
        void DrawMenu()
        {
            GUILayout.BeginArea(new Rect(UiWidth * .5f - 230, (UiHeight - menuHeight) * .5f, 460, menuHeight), panelStyle);
            GUILayout.BeginVertical();
            GUILayout.Label(GameText.Get(TextKey.Title), titleStyle);
            GUILayout.Space(8);
            if (menuSettings) DrawSettings(); else DrawMenuButtons();
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) menuHeight = Mathf.Ceil(GUILayoutUtility.GetLastRect().height) + panelStyle.padding.vertical + 4;
            GUILayout.EndArea();
        }
        void DrawMenuButtons()
        {
            bool resume = false, fresh = false;
            if (worldStarted || offeredWorld != null) {
                var world = worldStarted ? simulation : offeredWorld;
                GUILayout.Label(GameText.Format(TextKey.SavedWorld, (int)(world.Tick * world.StepSeconds / 60), GameText.Count(world.Count, TextKey.CellForms)), hintStyle);
                resume = GUILayout.Button(GameText.Get(TextKey.ContinueWorld), GUILayout.Height(48));
            } else GUILayout.Label(GameText.Get(TextKey.MenuIntro), hintStyle);
            bool replaces = worldStarted || offeredWorld != null;
            if (GUILayout.Button(GameText.Get(menuConfirm ? TextKey.NewWorldConfirm : TextKey.NewWorld), GUILayout.Height(48))) {
                if (replaces && !menuConfirm) menuConfirm = true; else fresh = true;
            }
            if (menuConfirm) GUILayout.Label(GameText.Get(TextKey.NewWorldWarning), hintStyle);
            if (GUILayout.Button(GameText.Get(TextKey.MenuSettings), GUILayout.Height(40))) menuSettings = true;
            if (GUILayout.Button(GameText.Get(TextKey.MenuQuit), GUILayout.Height(40))) Application.Quit();
            if (resume) { if (!worldStarted) ContinueWorld(); CloseMenu(); }
            else if (fresh) { BeginNewWorld(); CloseMenu(); }
        }
        void DrawSettings()
        {
            GUILayout.Label(GameText.Get(TextKey.MusicSetting));
            MusicVolume = GUILayout.HorizontalSlider(MusicVolume, 0, 1);
            GUILayout.Label(GameText.Get(TextKey.SoundSetting));
            SoundVolume = GUILayout.HorizontalSlider(SoundVolume, 0, 1);
            if (GUILayout.Button(GameText.Get(NeighbourVoices ? TextKey.NeighboursHeard : TextKey.NeighboursSilent))) {
                NeighbourVoices = !NeighbourVoices; PlayerPrefs.SetInt(VoicePreference, NeighbourVoices ? 1 : 0);
            }
            GUILayout.Space(8);
            if (OceanGraphicsQuality.Available && GUILayout.Button(GameText.Get(OceanGraphicsQuality.PerformanceMode
                ? TextKey.GraphicsPerformance : TextKey.GraphicsQuality))) OceanGraphicsQuality.Toggle();
            if (GUILayout.Button(GameText.Get(Screen.fullScreen ? TextKey.WindowMode : TextKey.FullScreenMode))) {
                if (Screen.fullScreen) Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
                else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            }
            if (GUILayout.Button(GameText.Get(TextKey.HintsAgain))) SetHint(0);
            GUILayout.Space(8);
            if (!GUILayout.Button(GameText.Get(TextKey.MenuBack), GUILayout.Height(40))) return;
            menuSettings = false;
            PlayerPrefs.SetFloat(MusicPreference, MusicVolume); PlayerPrefs.SetFloat(SoundPreference, SoundVolume); PlayerPrefs.Save();
        }
        void SetHint(int value) { hint = value; hintDistance = rig.Distance; PlayerPrefs.SetInt(HintPreference, value); }
        // A hint leaves by itself as soon as the player has done what it suggests.
        void WatchHints()
        {
            if (!ShowHint) return;
            bool done = hint == 0 ? Mathf.Abs(rig.Distance / Mathf.Max(.01f, hintDistance) - 1) > .15f
                : hint == 1 ? selectedId != 0 : hint == 2 ? speed > 1 : hint == 3 && simulation.Interventions.Count > 0;
            if (done) SetHint(hint + 1);
        }
        void DrawHint()
        {
            if (!ShowHint) return;
            GUILayout.BeginArea(HintPanel, panelStyle);
            GUILayout.Label(GameText.Get(HintKeys[hint]));
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            bool skip = GUILayout.Button(GameText.Get(TextKey.HintSkip), GUILayout.Width(190));
            GUILayout.FlexibleSpace();
            bool next = GUILayout.Button(GameText.Get(hint == HintKeys.Length - 1 ? TextKey.HintDone : TextKey.HintNext), GUILayout.Width(130));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            if (skip) SetHint(HintKeys.Length); else if (next) SetHint(hint + 1);
        }
    }
}

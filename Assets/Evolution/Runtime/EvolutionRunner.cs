using Evolution.Core;
using Evolution.Presentation;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;
using UnityEngine.Rendering;
namespace Evolution.Runtime
{
    public sealed partial class EvolutionRunner : MonoBehaviour
    {
        // The sandbox starts as an observer of one small species.
        internal bool StartFromSpecies { get; set; }
        // Optional experiment: one directly controlled cell with lineage goals.
        internal bool DirectControl { get; set; }
        public int Seed = 42;
        public bool LivingOcean = true;
        public bool DynamicEcosystem = true;
        public float OceanSpan = 120;
        public bool DetailedOrganisms = true;
        public bool HudVisible = true;
        public bool WorldHints = true;
        public bool CautiousSwimming { get; set; }
        bool tutorialVisible, tutorialSwam;
        public float MusicVolume = .25f;
        public float SoundVolume = .3f;
        public bool NeighbourVoices = true;
        public SimulationConfig Settings = new SimulationConfig();
        Simulation simulation;
        OrganismRenderer organismRenderer;
        SimulationConfig activeSettings;
        Mesh mesh, habitat;
        Material cellsMaterial, membraneMaterial;
        OceanRenderer ocean;
        OceanLook oceanLook;
        OceanAudio sound;
        Camera view;
        MicroscopeCamera rig;
        GameObject ownedCamera;
        AudioListener ownedListener;
        MicroscopeFrameClock clock;
        double visualTime;
        float limitedUntil;
        bool paused;
        int colorMode = 4, selectedId;
        float speed = 1, pendingTemperature, pendingFood;
        static readonly float[] Speeds = { 1f, 2f, 5f, 10f };
        bool environmentPending;
        public Simulation World => simulation;
        public int SelectedId => selectedId;
        public EvolutionJourney Journey { get; private set; }
        public bool IsControlling => simulation != null && simulation.ControlledId != 0;

        public bool PlaySelected()
        {
            if (!simulation.TryControl(selectedId)) return false;
            Journey.Begin(simulation, selectedId); FocusSelected(true); SetSpeed(1); return true;
        }
        public void ObserveWorld() { simulation.ReleaseControl(); rig.StopFollowing(); CautiousSwimming=false; }
        public bool PlayOffspring()
        {
            if (IsInspecting || Journey == null) return false;
            int child = Journey.LivingOffspringOf(selectedId);
            return child != 0 && SelectCell(child) && PlaySelected();
        }
        public bool ContinueLineage()
        {
            if (IsInspecting || simulation == null || IsControlling) return false;
            return Journey.TryGetHeir(simulation, out var heir) && SelectCell(heir.Id) && PlaySelected();
        }
        public MicroscopeCamera CameraRig => rig;
        public bool IsPaused { get => paused; set => paused = value; }
        void SetSpeed(float value)
        {
            if (value == speed) return;
            speed = value;
            clock.ChangePace();
            limitedUntil = 0;
        }
        public bool IsInspecting => rig && rig.Inspecting;
        public bool InspectSelected()
        {
            if (IsInspecting || simulation == null || !rig ||
                !Observation.TryFind(simulation, selectedId, out var cell)) return false;

            Vector3 center = organismRenderer.InspectionPoint(cell);
            return rig.BeginInspection(center, Mathf.Max(3, cell.Genes.Size * 2.4f));
        }
        public bool CloseInspection()
        {
            return IsInspecting && rig.EndInspection();
        }
        void Start()
        {
            mesh = MicroMeshes.Cell(); habitat = MicroMeshes.Habitat();
            cellsMaterial = MakeMaterial("InstancedCells"); membraneMaterial = MakeMaterial("CellMembrane");
            view = Camera.main;
            if (!view) { ownedCamera = new GameObject("Microscope Camera", typeof(Camera)); view = ownedCamera.GetComponent<Camera>(); view.tag = "MainCamera"; }
            if (!FindAnyObjectByType<AudioListener>()) ownedListener = view.gameObject.AddComponent<AudioListener>();
            view.backgroundColor = new Color(.02f, .22f, .42f); view.clearFlags = CameraClearFlags.SolidColor;
            oceanLook = new OceanLook(transform, view); oceanLook.Apply(cellsMaterial); oceanLook.Apply(membraneMaterial);
            sound = new OceanAudio(transform);
            rig = gameObject.AddComponent<MicroscopeCamera>();
            ResetWorld();
            StartSaves();
            StartMenu();
            StartMorphologyCapture();
            StartSoak();
            StartInterfaceTour();
        }
        static Material MakeMaterial(string resource) => new Material(Resources.Load<Shader>(resource)) { enableInstancing = true };
        public void ResetWorld()
        {
            if (IsInspecting) CloseInspection();
            activeSettings = Settings.Copy(); activeSettings.OceanZones = LivingOcean;
            if (LivingOcean && OceanSpan > activeSettings.WorldSize) {
                float ratio = OceanSpan / activeSettings.WorldSize;
                activeSettings.WorldSize = OceanSpan;
                activeSettings.GridSize = Mathf.Clamp(Mathf.RoundToInt(activeSettings.GridSize * ratio), 2, 128);
                if (activeSettings.InitialPopulation > 1) activeSettings.InitialPopulation = Mathf.Clamp(Mathf.RoundToInt(activeSettings.InitialPopulation * ratio * ratio),
                    activeSettings.InitialPopulation, Mathf.Max(activeSettings.InitialPopulation, activeSettings.Capacity / 2));
            }
            activeSettings.Ecosystem = DynamicEcosystem; activeSettings.NaturalEvents = DynamicEcosystem;
            if (StartFromSpecies && !DirectControl) activeSettings = activeSettings.WithScarceFood();
            uint seed = unchecked((uint)Seed);
            if (DirectControl) {
                activeSettings.InitialPopulation = 1;
                var random = new RandomSource(seed);
                var genes = Genome.Founder(ref random);
                if (DynamicEcosystem) genes = Genome.EcologicalFounder(genes, random.State);
                // Supply the capacity for a lineage to develop. Roles and bonds arise during play.
                genes.Adhesion = Mathf.Max(.65f, genes.Adhesion);
                genes.ColonySize = Mathf.Max(.6f, genes.ColonySize);
                genes.Branching = Mathf.Max(.6f, genes.Branching);
                genes.Differentiation = Mathf.Max(.75f, genes.Differentiation);
                genes.Transport = Mathf.Max(.5f, genes.Transport);
                float center = activeSettings.WorldSize * .5f;
                var founder = new Cell { Genes = genes, X = center, Z = center, Energy = Biology.Capacity(genes) * .6f };
                simulation = new Simulation(activeSettings, seed, new[] { founder });
            } else if (StartFromSpecies) {
                simulation = new Simulation(activeSettings, seed, StarterPopulation.Create(activeSettings, seed));
            } else simulation = new Simulation(activeSettings, seed);
            ShowWorld();
        }
        // Everything that belongs to the view of a world, for a new one and for a loaded one.
        void ShowWorld()
        {
            Journey = new EvolutionJourney();
            tutorialVisible = DirectControl; tutorialSwam = false;
            clock = default; PutBrushAway();
            visualTime = limitedUntil = 0;
            organismRenderer?.Dispose();
            organismRenderer = new OrganismRenderer(mesh, cellsMaterial, membraneMaterial, activeSettings.Capacity);
            ocean?.Dispose(); ocean = new OceanRenderer(activeSettings.WorldSize, activeSettings.GridSize, habitat, mesh, activeSettings.NutrientCapacity, activeSettings.StepSeconds);
            selectedId = 0; rig.Initialize(view, activeSettings.WorldSize);
            if (StartFromSpecies && !DirectControl && simulation.Count > 0) {
                var first = simulation.GetCell(0);
                rig.FrameImmediately(new Vector3(first.X, .54f, first.Z), 24);
            }
            if (DirectControl) {
                SelectCell(simulation.GetCell(0).Id);
                PlaySelected();
            }
            survivalTick = -1; survivalId = 0;
            RememberRegions(); RememberFavourite();
            CautiousSwimming=false;
            pendingTemperature = simulation.Temperature; pendingFood = simulation.NutrientRegeneration; environmentPending = false;
        }
        public bool SelectCell(int id)
        {
            if (!Observation.TryFind(simulation, id, out _)) return false;
            if (IsControlling && selectedId != id) ObserveWorld();
            if (selectedId != id) selectionScroll = Vector2.zero;
            selectedId = id; if (!IsControlling) rig.StopFollowing(); return true;
        }
        public void ClearSelection() { ObserveWorld(); selectedId = 0; rig.StopFollowing(); }
        public void FocusSelected(bool follow)
        {
            if (Observation.TryFind(simulation, selectedId, out var c)) { OrganismFrame(c, out var center, out float radius); rig.FocusOn(center, follow, Mathf.Max(3, radius * 3.2f)); }
        }
        void OrganismFrame(Cell anchor, out Vector3 center, out float radius)
        {
            Vector3 origin = organismRenderer.Position(anchor), sum = Vector3.zero; int count = 0;
            float world = activeSettings.WorldSize;
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i); if (!Observation.SameOrganism(anchor, c)) continue;
                Vector3 d = organismRenderer.Position(c) - origin;
                d.x = Observation.PeriodicDelta(d.x, world); d.z = Observation.PeriodicDelta(d.z, world);
                sum += d; count++;
            }
            Vector3 mean = sum / Mathf.Max(1, count); radius = .5f;
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i); if (!Observation.SameOrganism(anchor, c)) continue;
                Vector3 d = organismRenderer.Position(c) - origin;
                d.x = Observation.PeriodicDelta(d.x, world); d.z = Observation.PeriodicDelta(d.z, world);
                radius = Mathf.Max(radius, (d - mean).magnitude + c.Genes.Size * .55f);
            }
            center = origin + mean; center.x = Mathf.Repeat(center.x, world); center.z = Mathf.Repeat(center.z, world);
        }
        public int Pick(Vector2 screenPoint)
        {
            Ray ray = view.ScreenPointToRay(screenPoint); float nearest = float.PositiveInfinity; int id = 0;
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i); Vector3 point = organismRenderer.Position(c);
                Vector3 center = rig.NearestImage(point);
                float hit = organismRenderer.HitSurface(c,ray,center);
                if (hit < nearest) { nearest = hit; id = c.Id; }
            }
            return id;
        }
        void Update()
        {
            if (simulation == null) return;
            Autosave();
            if (menuOpen) {
                if (worldStarted && Input.GetKeyDown(KeyCode.Escape)) CloseMenu();
                RenderFrame(); return;
            }
            if (cinemaOn && Input.anyKeyDown) { StopCinema(); RenderFrame(); return; }
            if (!cinemaOn) WatchHints();
            if (inspectionToggleRequested) {
                inspectionToggleRequested = false;
                if (IsInspecting ? CloseInspection() : InspectSelected()) {
                    RenderFrame();
                    return;
                }
            }
            bool overUI = PointerOverUI(Input.mousePosition);
            if (Input.GetKeyDown(KeyCode.H)) HudVisible = !HudVisible;
            if (IsInspecting) {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseInspection();
                else rig.Tick(overUI);
                RenderFrame();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab) && simulation.Count > 0) {
                int next = 0;
                for (int i = 0; i < simulation.Count; i++) if (simulation.GetCell(i).Id == selectedId) { next = (i + 1) % simulation.Count; break; }
                SelectCell(simulation.GetCell(next).Id); FocusSelected(false);
            }
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.F)) FocusSelected(IsControlling);
            if (Input.GetKeyDown(KeyCode.G)) FocusSelected(true);
            if (Input.GetKeyDown(KeyCode.Escape)) { if (treeOpen || memoryOpen) treeOpen = memoryOpen = false; else if (BrushActive) PutBrushAway(); else if (IsControlling) ObserveWorld(); else if (selectedId != 0) ClearSelection(); else if (savesOn) OpenMenu(); }
            if (IsControlling && Input.GetKeyDown(KeyCode.Home)) { ObserveWorld(); rig.Overview(); }
            if (BrushActive) UseBrush(overUI);
            else if (!overUI && Input.GetMouseButtonDown(0)) { int id = Pick(Input.mousePosition); if (id == 0) ClearSelection(); else SelectCell(id); }
            ApplyLineageAction();
            if (IsControlling) {
                float x = 0, z = 0;
                if (!overUI && Application.isFocused && !paused) {
                    if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x++;
                    if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x--;
                    if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z++;
                    if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z--;
                }
                if (x != 0 || z != 0) tutorialSwam = true;
                bool cautious=(CautiousSwimming || Input.GetKey(KeyCode.LeftControl)) && !Input.GetKey(KeyCode.LeftShift);
                float throttle=cautious ? .38f : 1;
                Vector3 direction = rig.ControlDirection(new Vector2(x,z)*throttle); simulation.SetControlInput(direction.x,direction.z);
                bool input = !overUI && Application.isFocused && !paused;
                simulation.SetControlActions(input && Input.GetKey(KeyCode.E), input && Input.GetKey(KeyCode.LeftShift), input && Input.GetKey(KeyCode.Q));
                if (input && Input.GetKeyDown(KeyCode.R)) simulation.RequestDivision(DivisionConnection.Separate);
            }
            if (DirectControl && Application.isFocused && Input.GetKeyDown(KeyCode.T)) {
                if (IsControlling) PlayOffspring();
                else ContinueLineage();
            }
            clock.BeginFrame(Time.unscaledDeltaTime, activeSettings.StepSeconds, speed, paused);
            long began = Stopwatch.GetTimestamp();
            while (clock.TryTakeTick((Stopwatch.GetTimestamp() - began) * (1000d / Stopwatch.Frequency))) {
                if (environmentPending) { simulation.SetEnvironment(pendingTemperature, pendingFood); environmentPending = false; }
                organismRenderer.Capture(simulation);
                int controlled = simulation.ControlledId; simulation.Step(); organismRenderer.ObserveTick(simulation);
                Journey.RecordStep(simulation, controlled);
            }
            WatchRegions(); WatchFavourite();
            if (clock.Limited) limitedUntil = Time.unscaledTime + .75f;
            if (selectedId != 0 && !Observation.TryFind(simulation, selectedId, out _)) ClearSelection();
            if (rig.Following && Observation.TryFind(simulation, selectedId, out var selected)) { OrganismFrame(selected, out var center, out _); rig.FollowPoint(center); }
            PlayCinema();
            rig.Tick(overUI, IsControlling);
            RenderFrame();
        }
        void RenderFrame()
        {
            if (IsInspecting) {
                // The microscope is only a camera mode over the live simulation.
                // Reuse the exact same renderer, genome-to-shape mapping and pigment palette.
                organismRenderer.Draw(simulation, colorMode, activeSettings.WorldSize, selectedId, visualTime,
                    clock.Blend, rig.Distance, rig.RenderedFocus, true);
                ocean.Draw(simulation, view, (float)visualTime, rig.RenderedFocus);
                if (LivingOcean) ocean.DrawVents(simulation, rig.RenderedFocus, (float)visualTime);
                ocean.DrawPuffs(organismRenderer.Sounds, rig.RenderedFocus, visualTime);
                sound.Tick(simulation, selectedId, SoundVolume, MusicVolume, true, view, rig, organismRenderer.Sounds, NeighbourVoices);
                return;
            }
            float interpolation = clock.Blend;
            visualTime = System.Math.Max(0, (simulation.Tick - 1 + interpolation) * activeSettings.StepSeconds);
            organismRenderer.Draw(simulation, colorMode, activeSettings.WorldSize, selectedId, visualTime,
                interpolation, rig.Distance, rig.RenderedFocus, DetailedOrganisms);
            DrawRings();
            ocean.Draw(simulation, view, (float)visualTime, rig.RenderedFocus);
            if (LivingOcean) ocean.DrawVents(simulation, rig.RenderedFocus, (float)visualTime);
            ocean.DrawPuffs(organismRenderer.Sounds, rig.RenderedFocus, visualTime);
            sound.Tick(simulation, selectedId, SoundVolume, MusicVolume, paused, view, rig, organismRenderer.Sounds, NeighbourVoices);
        }
        void OnDestroy()
        {
            Application.logMessageReceived -= CountSoakErrors;
            organismRenderer?.Dispose(); Destroy(mesh); Destroy(habitat); Destroy(cellsMaterial); Destroy(membraneMaterial); ocean?.Dispose(); oceanLook?.Dispose(); sound?.Dispose();
            if (ownedListener) Destroy(ownedListener);
            Destroy(panelTexture); Destroy(buttonTexture); Destroy(hoverTexture); Destroy(chosenTexture); Destroy(chart); Destroy(regionMap); foreach (var badge in badges.Values) Destroy(badge); Destroy(ringMaterial); Destroy(hudSkin); if (ownedCamera) Destroy(ownedCamera);
        }
    }
}

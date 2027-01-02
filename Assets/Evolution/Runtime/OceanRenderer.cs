using System.Collections.Generic;
using Evolution.Core;
using Evolution.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Evolution.Runtime
{
    // Continuous, bilinearly sampled resources. No geometry or pattern at simulation tile edges.
    internal sealed class OceanRenderer
    {
        readonly Mesh plane, mote, lightSheet;
        readonly Material water, particles, shafts, volumeLight, skeletons;
        readonly Texture2D resources, ecology, veil;
        readonly Color[] pixels, ecologyPixels;
        readonly Matrix4x4[] matrices = new Matrix4x4[512];
        readonly Vector4[] colors = new Vector4[512];
        readonly Vector4[] lightColors = new Vector4[24];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        readonly float world;
        readonly Vector3[] motes = new Vector3[512];
        readonly Plankton plankton;
        readonly List<Puff> puffs = new List<Puff>();
        const int MaxPuffs = 64;
        float lastTime;
        Vector2 drift; // How far the current at the camera has carried the small things that hang in the water.
        const float FlowRange = 2.4f; // Currents are kept in the textures as a share of this, from -.5 to .5.
        long uploadedTick = -1;
        Simulation shown;
        Vector2 veilClosed;
        // The capture tool turns the fog off to photograph cells anywhere in the world.
        bool showVeil = true;
        public bool ShowVeil { set { showVeil = value; shown = null; } }
        readonly (Vector3 Point, Vector2 Veil)[] vents = new (Vector3, Vector2)[64];
        int ventCount;
        readonly int grid;
        readonly float nutrientCapacity, step;
        public OceanRenderer(float world, int grid, Mesh plane, Mesh mote, float nutrientCapacity, float step)
        {
            this.world = world; this.grid = grid; this.nutrientCapacity = nutrientCapacity; this.step = step; this.plane = plane; this.mote = mote;
            water = Create("MicroHabitat"); particles = Create("OceanParticles");
            shafts = Create("OceanLightShafts");
            lightSheet=MicroMeshes.LightSheet(); volumeLight=Create("OceanLightVolume"); skeletons = Create("OceanSkeletons");
            resources = new Texture2D(grid, grid, TextureFormat.RGBA32, false, true) {
                name = "Living ocean resources", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat
            };
            ecology = new Texture2D(grid, grid, TextureFormat.RGBA32, false, true) {
                name = "Ocean ecological zones", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat
            };
            plankton = new Plankton(world);
            veil = VeilShapes(world);
            pixels = new Color[grid * grid]; ecologyPixels = new Color[pixels.Length];
            for (int i = 0; i < motes.Length; i++) motes[i] = new Vector3(Mathf.Repeat(i * 7.137f, world), -8 + Mathf.Repeat(i * .719f, 14), Mathf.Repeat(i * 11.319f, world));
            for (int z = 0; z < 16; z++) for (int x = 0; x < 16 && ventCount < vents.Length; x++) {
                var point = new Vector3((x + .5f)*world/16,-1.8f,(z + .5f)*world/16);
                if (OceanEnvironment.Sample(point.x,point.z,world,0,22,true).Zone == OceanZone.Hydrothermal)
                    vents[ventCount++] = (point, VeilWeights(point.x, point.z, world));
            }
        }
        static Vector2 VeilWeights(float x, float z, float world) =>
            new Vector2(RegionMap.Fog(x, z, world, false, true), RegionMap.Fog(x, z, world, true, false));
        static Texture2D VeilShapes(float world)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true) {
                name = "Closed region shapes", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat
            };
            var shapes = new Color[size * size];
            for (int i = 0; i < shapes.Length; i++) {
                float x = (i % size + .5f) * world / size, z = (i / size + .5f) * world / size;
                var mask = VeilWeights(x, z, world);
                shapes[i] = new Color(mask.x, mask.y, 0, 1);
            }
            texture.SetPixels(shapes); texture.Apply(false, true);
            return texture;
        }
        // Worlds without ocean zones never open a region and have no fog in the middle of the organic floor.
        bool HasRegions(Simulation simulation) => simulation.FogAt(world * .75f, world * .75f) > 0
            || simulation.Regions[WorldRegion.OrganicFloor].Open;
        void DrawVeil(Simulation simulation, float time)
        {
            var target = !showVeil || !HasRegions(simulation) ? Vector2.zero : new Vector2(
                simulation.Regions[WorldRegion.Depths].Open ? 0 : 1, simulation.Regions[WorldRegion.OrganicFloor].Open ? 0 : 1);
            // An opened region clears over several seconds. A loaded or new world shows its state at once.
            veilClosed = shown != simulation ? target : Vector2.MoveTowards(veilClosed, target, Time.unscaledDeltaTime / 6);
            shown = simulation;
            float sun = Mathf.Sin(2 * Mathf.PI * simulation.DayTime), low = 1 - Mathf.Abs(sun);
            Shader.SetGlobalVector("_Day", new Vector4(VisualMotion.Night(simulation.DayTime), .8f * low * low * low, 0, 0));
            Shader.SetGlobalTexture("_Ecology", ecology); Shader.SetGlobalTexture("_Resources", resources);
            Shader.SetGlobalTexture("_Veil", veil); Shader.SetGlobalVector("_VeilClosed", veilClosed);
            Shader.SetGlobalFloat("_VeilWorld", world); Shader.SetGlobalFloat("_WorldSize", world); Shader.SetGlobalFloat("_OceanTime", time);
            Shader.SetGlobalVector("_PlaceFirst", Place(simulation, 0)); Shader.SetGlobalVector("_PlaceSecond", Place(simulation, 1));
        }
        // Ice fields and hot springs are drawn by the water itself, so cells show them through their bodies too.
        Vector4 Place(Simulation simulation, int i)
        {
            if (i >= simulation.Places.Count) return Vector4.zero;
            var place = simulation.Places[i];
            return new Vector4(place.X, place.Z, simulation.Places.Presence(i, simulation.Tick, step),
                place.Kind == PlaceKind.HotSpring ? -NaturalPlaces.Radius : NaturalPlaces.Radius);
        }
        static Material Create(string shader) => new Material(Resources.Load<Shader>(shader)) { enableInstancing = true };
        public void Draw(Simulation simulation, Camera camera, float time, Vector3 focus)
        {
            // The map of light keeps the shape of the sea; the time of day is laid over it smoothly in the shaders.
            float day = simulation.Daylight;
            if (uploadedTick < 0 || simulation.Tick >= uploadedTick + 4) {
                float capacity = nutrientCapacity;
                bool regions = HasRegions(simulation);
                for (int i = 0; i < pixels.Length; i++) {
                    var sample = simulation.EnvironmentAt((i % grid + .5f) * world / grid,
                        (i / grid + .5f) * world / grid);
                    pixels[i] = new Color(simulation.GetNutrient(i) / capacity,
                        1 - Mathf.Exp(-simulation.GetOrganicEnergy(i) / 8), Mathf.Clamp01(sample.Temperature / 50), Mathf.Clamp01(sample.CurrentZ / FlowRange + .5f));
                    ecologyPixels[i] = new Color(Mathf.Clamp01(sample.Light / day), Mathf.Clamp01(sample.Toxicity),
                        regions ? RegionMap.Floor((i % grid + .5f) * world / grid, (i / grid + .5f) * world / grid, world) : 0, Mathf.Clamp01(sample.CurrentX / FlowRange + .5f));
                }
                ecology.SetPixels(ecologyPixels); ecology.Apply(false);
                resources.SetPixels(pixels); resources.Apply(false); uploadedTick = simulation.Tick;
            }
            DrawVeil(simulation, time);
            Graphics.DrawMesh(plane, Matrix4x4.TRS(new Vector3(focus.x, -12, focus.z), Quaternion.identity,
                new Vector3(world * 9, 1, world * 9)), water, 0, camera, 0, null, ShadowCastingMode.Off, false);
            // Faint scattering above and below life gives parallax without outlining a map border.
            for (int layer = 0; layer < 3; layer++) {
                properties.Clear(); properties.SetFloat("_Layer", layer);
                Graphics.DrawMesh(plane, Matrix4x4.TRS(new Vector3(focus.x, -5 + layer * 4, focus.z),
                    Quaternion.identity, new Vector3(world * 7, 1, world * 7)), shafts, 0, camera, 0, properties, ShadowCastingMode.Off, false);
            }
            for(int i=0;i<24;i++) {
                float x=Mathf.Repeat(i*19.319f+world*.12f,world),z=Mathf.Repeat(i*31.713f+world*.08f,world);
                float light=simulation.EnvironmentAt(x,z).Light;
                var point=new Vector3(focus.x+Observation.PeriodicDelta(x-focus.x,world),2,
                    focus.z+Observation.PeriodicDelta(z-focus.z,world));
                matrices[i]=Matrix4x4.TRS(point,Quaternion.Euler(0,camera.transform.eulerAngles.y,-17),new Vector3(2+i%3,20+i%5,1));
                lightColors[i]=new Color(.42f,.78f,.95f,Mathf.Clamp01(light)*.07f);
            }
            properties.Clear(); properties.SetVectorArray("_InstanceColor",lightColors);
            Graphics.DrawMeshInstanced(lightSheet,0,volumeLight,matrices,24,properties,ShadowCastingMode.Off,false,0,camera);
            var stream = simulation.EnvironmentAt(Mathf.Repeat(focus.x, world), Mathf.Repeat(focus.z, world));
            drift += new Vector2(stream.CurrentX, stream.CurrentZ) * Mathf.Clamp(time - lastTime, 0, 1);
            DrawSkeletons(simulation, camera, focus);
            DrawPlankton(simulation, camera, time, focus);
            // A deterministic visual field: never consumes the simulation's random source.
            for (int i = 0; i < matrices.Length; i++) {
                var point = motes[i]; var flow = simulation.EnvironmentAt(point.x, point.z);
                point.x = Mathf.Repeat(point.x + flow.CurrentX * (time - lastTime), world);
                point.z = Mathf.Repeat(point.z + flow.CurrentZ * (time - lastTime), world);
                motes[i] = point;
                int tile = Mathf.Min(grid-1,(int)(point.z/world*grid))*grid+Mathf.Min(grid-1,(int)(point.x/world*grid));
                float food = i % 7 == 0 ? 1 - Mathf.Exp(-simulation.GetOrganicEnergy(tile)/4) : Mathf.Clamp01(simulation.GetNutrient(tile)/nutrientCapacity);
                float size = (.025f + i % 5 * .018f) * Mathf.Sqrt(food);
                if (i % 3 == 0) point.y = .4f + Mathf.Sin(i) * .1f;
                point.x = focus.x + Observation.PeriodicDelta(point.x-focus.x,world);
                point.z = focus.z + Observation.PeriodicDelta(point.z-focus.z,world);
                matrices[i] = Matrix4x4.TRS(point + Vector3.up * (Mathf.Sin(time * .3f + i) * .08f), Quaternion.identity, new Vector3(size, size * .6f, size));
                colors[i] = i % 7 == 0 ? new Color(.9f, .62f, .3f, .36f) : new Color(.50f, .92f, 1, .38f);
            }
            lastTime = time;
            properties.Clear(); properties.SetVectorArray("_InstanceColor", colors);
            Graphics.DrawMeshInstanced(mote, 0, particles, matrices, matrices.Length, properties, ShadowCastingMode.Off, false, 0, camera);
            // Inert marine snow is distinct from green/amber resource particles. No biological energy.
            for (int i = 0; i < 192; i++) {
                float depth = -9 + Mathf.Repeat(i * 1.713f - time * .035f, 17);
                float x = Mathf.Repeat(i * 9.731f + time * .017f + drift.x, world);
                float z = Mathf.Repeat(i * 13.173f + time * .011f + drift.y, world);
                var point = new Vector3(focus.x + Observation.PeriodicDelta(x-focus.x,world), depth,
                    focus.z + Observation.PeriodicDelta(z-focus.z,world));
                float size = .018f + i % 5 * .009f;
                matrices[i] = Matrix4x4.TRS(point,Quaternion.Euler(i*37+time*2,i*53,i*19),
                    new Vector3(size * (i % 9 == 0 ? 4 : 1),size*.35f,size));
                colors[i] = new Color(.62f,.84f,1,.16f + (i%3)*.04f);
            }
            properties.Clear(); properties.SetVectorArray("_InstanceColor", colors);
            Graphics.DrawMeshInstanced(mote,0,particles,matrices,192,properties,ShadowCastingMode.Off,false,0,camera);
        }
        // Shells of dead colonies stand just under the living cells and grow thin and pale as they crumble.
        void DrawSkeletons(Simulation simulation, Camera camera, Vector3 focus)
        {
            int count = simulation.Skeletons.Count;
            if (count == 0) return;
            for (int i = 0; i < count; i++) {
                var shell = simulation.Skeletons[i];
                float width = Mathf.Clamp(1.1f + .4f * shell.Size, 1.2f, 1.8f) * 2;
                matrices[i] = Matrix4x4.TRS(new Vector3(focus.x + Observation.PeriodicDelta(shell.X - focus.x, world), -.9f, focus.z + Observation.PeriodicDelta(shell.Z - focus.z, world)),
                    Quaternion.Euler(0, -shell.Heading * Mathf.Rad2Deg, 0), new Vector3(width, width * .5f, width));
                colors[i] = new Vector4(simulation.Skeletons.Left(i, simulation.Tick, step), Mathf.Repeat(shell.From * .037f + shell.X, 1), 0, 0);
            }
            properties.Clear(); properties.SetVectorArray("_InstanceColor", colors);
            Graphics.DrawMeshInstanced(mote, 0, skeletons, matrices, count, properties, ShadowCastingMode.Off, false, 0, camera);
        }
        // Close to the cells the water is full of tiny grains that every swimmer stirs. From afar they fade out.
        void DrawPlankton(Simulation simulation, Camera camera, float time, Vector3 focus)
        {
            float shown = 1 - Mathf.SmoothStep(0, 1, (Vector3.Distance(camera.transform.position, focus) - 9) / 6);
            if (shown <= 0) return;
            float seconds = Mathf.Clamp(time - lastTime, 0, .1f), reach = plankton.Reach;
            plankton.Follow(focus.x, focus.z, seconds, drift.x, drift.y);
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i);
                if (Mathf.Abs(Observation.PeriodicDelta(c.X - focus.x, world)) > reach || Mathf.Abs(Observation.PeriodicDelta(c.Z - focus.z, world)) > reach) continue;
                plankton.Stir(c.X, c.Z, c.VelocityX, c.VelocityZ, c.Genes.Size * (.35f + .25f * c.Growth), seconds);
            }
            for (int i = 0; i < Plankton.Count; i++) {
                float x = plankton.X(i), z = plankton.Z(i), away = Mathf.Max(Mathf.Abs(x - focus.x), Mathf.Abs(z - focus.z)) / reach;
                float size = .018f + .030f * Plankton.Chance(i, 3) * Plankton.Chance(i, 4), y = .05f + .55f * Plankton.Chance(i, 5) + .05f * Mathf.Sin(time * .6f + i);
                matrices[i] = Matrix4x4.TRS(new Vector3(x + .06f * Mathf.Sin(time * .37f + i * 1.7f), y, z + .06f * Mathf.Cos(time * .31f + i * 2.3f)), Quaternion.identity, Vector3.one * size);
                colors[i] = new Color(.70f, .95f, 1, shown * Mathf.Clamp01((1 - away) * 4) * (.22f + .25f * Plankton.Chance(i, 6)));
            }
            properties.Clear(); properties.SetVectorArray("_InstanceColor", colors);
            Graphics.DrawMeshInstanced(mote, 0, particles, matrices, Plankton.Count, properties, ShadowCastingMode.Off, false, 0, camera);
        }
        // Births, bites and deaths leave a short trace, so that events are seen where they happen.
        public void DrawPuffs(List<WorldSound> events, Vector3 focus, double time)
        {
            foreach (var e in events) if (puffs.Count < MaxPuffs) puffs.Add(new Puff { Kind = e.Kind, X = e.X, Z = e.Z, Size = e.Size, Seed = e.CellId, Began = time });
            int used = 0;
            for (int n = puffs.Count - 1; n >= 0; n--) {
                var puff = puffs[n]; float age = puff.Age(time);
                if (age < 0 || age >= 1) { puffs[n] = puffs[puffs.Count - 1]; puffs.RemoveAt(puffs.Count - 1); continue; }
                Color color = puff.Kind == PuffKind.Birth ? new Color(.72f, 1, .86f) : puff.Kind == PuffKind.Bite ? new Color(1, .52f, .26f) : new Color(.86f, .80f, .70f);
                puff.Glow(age, out float width, out float strength); Spot(puff.X, puff.Z, .3f, width);
                for (int i = 0; i < Puff.Crumbs; i++) {
                    puff.Crumb(i, age, out float x, out float z, out width, out strength);
                    if (strength > 0) Spot(x, z, .62f, width);
                }
                void Spot(float x, float z, float y, float size)
                {
                    matrices[used] = Matrix4x4.TRS(new Vector3(focus.x + Observation.PeriodicDelta(x - focus.x, world), y, focus.z + Observation.PeriodicDelta(z - focus.z, world)),
                        Quaternion.identity, new Vector3(size, size * .5f, size));
                    color.a = strength; colors[used++] = color;
                }
            }
            if (used == 0) return;
            properties.Clear(); properties.SetVectorArray("_InstanceColor", colors); properties.SetFloat("_Glow", 1);
            Graphics.DrawMeshInstanced(mote, 0, particles, matrices, used, properties, ShadowCastingMode.Off, false);
        }
        public void DrawVents(Simulation simulation, Vector3 focus, float time)
        {
            // A vent is a warm light on the bed with rising shimmer: a wide halo around a bright heart.
            int used = 0;
            for (int i = 0; i < ventCount; i++) {
                // Additive light is drawn after the fog. Fade all six particles with their source.
                float visible = 1 - Vector2.Dot(vents[i].Veil, veilClosed);
                if (visible <= 0) continue;
                Vector3 p = vents[i].Point;
                p.x = focus.x + Observation.PeriodicDelta(p.x-focus.x,world);
                p.z = focus.z + Observation.PeriodicDelta(p.z-focus.z,world);
                float size = (.85f + i % 3 * .15f) * (1 + .06f * Mathf.Sin(time * .9f + i * 2.1f));
                matrices[used] = Matrix4x4.TRS(p,Quaternion.identity,new Vector3(3.4f,1.4f,3.4f) * size);
                colors[used++] = new Color(.90f,.46f,.50f,.30f * visible);
                matrices[used] = Matrix4x4.TRS(p,Quaternion.identity,new Vector3(1.5f,.8f,1.5f) * size);
                colors[used++] = new Color(1,.80f,.55f,.42f * visible);
                for (int j = 0; j < 4; j++) {
                    float phase = Mathf.Repeat(time * .16f + j * .25f + i,1);
                    matrices[used] = Matrix4x4.TRS(p + new Vector3(Mathf.Sin(i+j)*.2f,phase*2,Mathf.Cos(i+j)*.2f),
                        Quaternion.Euler(0,i*33,15),new Vector3(.3f+phase*.6f,.5f+phase,.3f+phase*.6f));
                    colors[used++] = new Color(.95f,.72f,.62f,(1-phase)*.22f * visible);
                }
            }
            if (used == 0) return;
            properties.Clear(); properties.SetVectorArray("_InstanceColor",colors); properties.SetFloat("_Glow",1);
            Graphics.DrawMeshInstanced(mote,0,particles,matrices,used,properties,ShadowCastingMode.Off,false);
        }
        public void Dispose()
        {
            Object.Destroy(water); Object.Destroy(particles); Object.Destroy(shafts); Object.Destroy(resources); Object.Destroy(ecology);
            Object.Destroy(veil); Shader.SetGlobalFloat("_VeilWorld", 0); Shader.SetGlobalVector("_Day", Vector4.zero);
            Shader.SetGlobalVector("_PlaceFirst", Vector4.zero); Shader.SetGlobalVector("_PlaceSecond", Vector4.zero);
            Object.Destroy(volumeLight); Object.Destroy(lightSheet); Object.Destroy(skeletons);
        }
    }
}

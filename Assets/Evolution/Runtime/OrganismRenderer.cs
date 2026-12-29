using System.Collections.Generic;
using Evolution.Core;
using Evolution.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
namespace Evolution.Runtime
{
    // Persistent state per real ID, shared meshes/materials, fixed instancing buffers.
    internal sealed class OrganismRenderer
    {
        readonly Mesh detailMesh;
        readonly Material body, membrane;
        readonly CellMesh[,] surfaces = new CellMesh[CellMorphology.VariantCount, 2];
        readonly List<CellDraw>[,] draws = new List<CellDraw>[CellMorphology.VariantCount, 2];
        // One past the last MorphologyFamily. CellMembrane.shader draws it without organelles.
        const float BridgeFamily = 8;
        readonly Mesh bridgeMesh = MicroMeshes.Bridge();
        readonly List<CellDraw> bridges = new List<CellDraw>();
        Mesh currentMesh;
        Material current;
        const int BatchSize = 128;
        readonly Matrix4x4[] matrices = new Matrix4x4[BatchSize];
        readonly Vector4[] colors = new Vector4[BatchSize], pulses = new Vector4[BatchSize];
        readonly Vector4[] anatomies = new Vector4[BatchSize], interiors = new Vector4[BatchSize], cavities = new Vector4[BatchSize],
            shapes = new Vector4[BatchSize];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        readonly Dictionary<int, Cell> previousTick, byId;
        readonly Dictionary<int, CellAnimation> animations;
        readonly Dictionary<int, Vector3> positions;
        readonly Dictionary<int, float> headings, colonySpacing;
        readonly List<int> expired;
        readonly HashSet<int> detailedIds = new HashSet<int>();
        Vector3[] pickSurface = new Vector3[0];
        int used;
        float world, visualTime, visibleRadius;
        double lastTime;
        Vector3 cameraFocus;

        sealed class CellMesh
        {
            public Mesh Mesh;
            public MorphologyDescriptor Descriptor;
            public MorphologyMesh Geometry;
        }

        struct CellDraw
        {
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public Color Color;
            public Vector4 Pulse, Anatomy, Interior, Cavity, Shape;
        }

        // The last look of a cell that has just died. The simulation no longer knows it.
        struct Remains
        {
            public Cell Cell;
            public double DiedAt;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Size;
            public Vector4 Pulse, Shape;
            public int HunterId;
        }
        const int MaxRemains = 256;
        readonly List<Remains> remains = new List<Remains>();
        readonly Dictionary<int, int> hunters = new Dictionary<int, int>();

        public OrganismRenderer(Mesh detailMesh, Material body, Material membrane, int capacity)
        {
            this.detailMesh = detailMesh;
            this.body = body;
            this.membrane = membrane;
            previousTick = new Dictionary<int, Cell>(capacity); byId = new Dictionary<int, Cell>(capacity);
            animations = new Dictionary<int, CellAnimation>(capacity); positions = new Dictionary<int, Vector3>(capacity);
            headings = new Dictionary<int, float>(capacity); colonySpacing = new Dictionary<int, float>(capacity);
            expired = new List<int>(capacity);
            for (int i = 0; i < CellMorphology.VariantCount; i++) {
                draws[i, 0] = new List<CellDraw>();
                draws[i, 1] = new List<CellDraw>();
            }
        }

        CellMesh SurfaceMesh(int variant, int lod)
        {
            var surface = surfaces[variant, lod];
            if (surface != null) return surface;
            var descriptor = CellMorphology.DescribeVariant(variant);
            var shape = CellMorphology.Build(descriptor, lod == 1);
            var vertices = new Vector3[shape.Vertices.Length];
            for (int i = 0; i < vertices.Length; i++) vertices[i] = Point(shape.Vertices[i]);
            var mesh = new Mesh { name = descriptor.Family + (lod == 1 ? " close" : " overview") };
            mesh.vertices = vertices;
            mesh.triangles = shape.Triangles;
            mesh.RecalculateNormals();
            AddHairs(mesh, HairMesh.Build(descriptor, shape, lod == 1));
            var bounds = mesh.bounds;
            bounds.Expand(bounds.size * .24f);
            mesh.bounds = bounds;
            surface = new CellMesh { Mesh = mesh, Geometry = shape, Descriptor = descriptor };
            surfaces[variant, lod] = surface;
            return surface;
        }

        // Channels: normal holds the offset of the hair wall, tangent the direction of its stroke
        // and uv the position along the hair, its phase and its thickness. Thickness 0 marks the body.
        static void AddHairs(Mesh mesh, HairMesh hairs)
        {
            int body = mesh.vertexCount, count = hairs.Vertices.Length;
            if (count == 0) return;
            var vertices = new List<Vector3>(mesh.vertices); var normals = new List<Vector3>(mesh.normals);
            var triangles = new List<int>(mesh.triangles);
            var bends = new List<Vector4>(new Vector4[body]); var hair = new List<Vector4>(new Vector4[body]);
            var reaches = new List<Vector3>(new Vector3[body]);
            foreach (var v in hairs.Vertices) {
                vertices.Add(Point(v.Point)); normals.Add(Point(v.Side));
                bends.Add(new Vector4(v.Bend.X, v.Bend.Y, v.Bend.Z, 1));
                hair.Add(new Vector4(v.T, v.Phase, v.Thickness, v.Rank)); reaches.Add(Point(v.Reach));
            }
            foreach (int index in hairs.Triangles) triangles.Add(body + index);
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTangents(bends); mesh.SetUVs(0, hair); mesh.SetUVs(1, reaches);
            mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(bridgeMesh);
            else Object.DestroyImmediate(bridgeMesh);
            foreach (var surface in surfaces)
                if (surface != null) {
                    if (Application.isPlaying) Object.Destroy(surface.Mesh);
                    else Object.DestroyImmediate(surface.Mesh);
                }
        }

        static Vector3 Point(MorphologyPoint p) => new Vector3(p.X, p.Y, p.Z);
        static Vector3 Scale(MorphologyDescriptor exact, MorphologyDescriptor mesh, float size)
            => new Vector3(exact.Length / mesh.Length, exact.Height / mesh.Height, exact.Width / mesh.Width) * size;
        // A soft body stretches as it swims off or prepares to divide, and is squeezed by a blow. Its volume stays about the same.
        static Vector3 Scale(MorphologyDescriptor exact, MorphologyDescriptor mesh, float size, CellAnimation animation, double time)
        {
            var scale = Scale(exact, mesh, size);
            if (animation == null) return scale;
            float stretch = 1 + .05f * animation.Drive + .03f * animation.Acceleration + .04f * animation.Readiness
                - .10f * animation.Damage(time) - .04f * animation.Defense;
            return new Vector3(scale.x * stretch, scale.y, scale.z / stretch);
        }

        static MembraneDeformation Deformation(Vector4 pulse, Vector4 shape)
            => new MembraneDeformation(pulse.x, pulse.y, pulse.z, shape.x, shape.y, shape.z);

        // Inherited taper and arc in the units of the shared mesh, plus the lean of a soft body into its turn.
        static Vector4 Shape(MorphologyDescriptor exact, MorphologyDescriptor mesh, Genome genes, CellAnimation animation)
        {
            float lean = animation == null ? 0 : .09f * animation.Turn * (1 - .6f * genes.Membrane);
            var curve = CellMorphology.Curvature(exact, mesh, lean);
            return new Vector4(curve.Taper, curve.Arc, curve.Shift, HairLength(exact.Family, genes));
        }
        static float HairLength(MorphologyFamily family, Genome genes) => family == MorphologyFamily.Ciliate
            ? Mathf.Lerp(.55f, 1.7f, Mathf.InverseLerp(.4f, 1, genes.Sensitivity)) : Mathf.Lerp(.4f, 1.8f, genes.Adhesion);
        // Ciliates earn a denser coat by a stronger uptake, rods by stickiness.
        static float HairDensity(MorphologyFamily family, Genome genes) => family == MorphologyFamily.Ciliate
            ? Mathf.Lerp(.45f, 1, Mathf.InverseLerp(1.04f, 1.7f, genes.Uptake)) : Mathf.Lerp(.25f, 1, genes.Adhesion);
        static Vector4 Interior(MorphologyDescriptor surface, Genome genes)
        {
            Vector4 interior = Point(surface.InteriorRadii) * .78f;
            interior.w = HairDensity(surface.Family, genes);
            return interior;
        }

        static Vector4 Pulse(MorphologyDescriptor descriptor, CellAnimation animation, double time)
        {
            float phase = animation == null ? 0 : (float)(animation.Phase % (40 * System.Math.PI));
            bool amoeba = descriptor.Family == MorphologyFamily.Amoeba;
            float active = animation == null ? 0 : animation.Activity;
            float amplitude = amoeba ? .32f + descriptor.Protrusion * .55f + active * .06f : 0;
            float pinch = animation == null ? 0 : MembranePose.From(animation, time, phase).Pinch * .16f;
            return new Vector4(phase, amplitude, pinch, (float)descriptor.Family);
        }

        internal int LastBodyCount { get; private set; }
        internal int AnimatedCount => animations.Count;
        internal bool TryAnimation(int id, out CellAnimation animation) => animations.TryGetValue(id,out animation);
        public static Vector3 Center(Cell c) => new Vector3(c.X, .54f, c.Z);
        public Vector3 Position(Cell c) => positions.TryGetValue(c.Id, out var p) ? p : Center(c);
        Quaternion Rotation(Cell c) => Quaternion.Euler(0, -(headings.TryGetValue(c.Id, out float h) ? h : c.Heading) * Mathf.Rad2Deg, 0);

        internal Vector3 InspectionPoint(Cell cell)
        {
            Vector3 position = Position(cell);
            var morphology = CellMorphology.Describe(cell.Genes);
            var surface = CellMorphology.DescribeVariant(CellMorphology.Variant(morphology));

            animations.TryGetValue(cell.Id, out var animation);
            float size = BodySize(cell, morphology, animation == null ? cell.Growth : animation.Growth);
            var deformation = Deformation(Pulse(morphology, animation, lastTime), Shape(morphology, surface, cell.Genes, animation));
            var offset = Vector3.Scale(Point(deformation.Apply(surface.InteriorCenter)), Scale(morphology, surface, size, animation, lastTime));
            return position + Rotation(cell) * offset;
        }

        public float HitSurface(Cell c,Ray ray,Vector3 center)
        {
            Vector3 offset=ray.origin-center;
            if(float.IsPositiveInfinity(Observation.RaySphere(offset.x,offset.y,offset.z,ray.direction.x,ray.direction.y,ray.direction.z,c.Genes.Size*1.8f)))
                return float.PositiveInfinity;
            animations.TryGetValue(c.Id, out var animation);
            var morphology = CellMorphology.Describe(c.Genes);
            var surface = SurfaceMesh(CellMorphology.Variant(morphology), detailedIds.Contains(c.Id) ? 1 : 0);
            float size = BodySize(c, morphology, animation == null ? c.Growth : animation.Growth);
            var scale = Scale(morphology, surface.Descriptor, size, animation, lastTime);
            var pulse = Pulse(morphology, animation, lastTime);
            Quaternion inverse = Quaternion.Inverse(Rotation(c));
            Vector3 origin = inverse * offset, direction = inverse * ray.direction;
            origin = new Vector3(origin.x / scale.x, origin.y / scale.y, origin.z / scale.z);
            direction = new Vector3(direction.x / scale.x, direction.y / scale.y, direction.z / scale.z);
            float conversion = direction.magnitude; direction /= conversion;
            var deformation = Deformation(pulse, Shape(morphology, surface.Descriptor, c.Genes, animation));
            var vertices = surface.Geometry.Vertices;
            if (pickSurface.Length < vertices.Length) pickSurface = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                pickSurface[i] = Point(deformation.Apply(vertices[i]));
            int[] pickTriangles = surface.Geometry.Triangles;
            float nearest=float.PositiveInfinity;
            for(int i=0;i<pickTriangles.Length;i+=3) {
                var v0=pickSurface[pickTriangles[i]]; var edge1=pickSurface[pickTriangles[i+1]]-v0;
                var edge2=pickSurface[pickTriangles[i+2]]-v0;
                Vector3 h=Vector3.Cross(direction,edge2); float determinant=Vector3.Dot(edge1,h);
                if(Mathf.Abs(determinant)<.0000001f) continue;
                float inv=1/determinant; Vector3 s=origin-v0; float u=Vector3.Dot(s,h)*inv;
                if(u<0||u>1) continue;
                Vector3 q=Vector3.Cross(s,edge1); float v=Vector3.Dot(direction,q)*inv;
                if(v<0||u+v>1) continue;
                float distance=Vector3.Dot(edge2,q)*inv/conversion;
                if(distance>=0 && distance<nearest) nearest=distance;
            }
            return nearest;
        }
        CellAnimation Ensure(Cell c, Simulation simulation, float previousSpeed)
        {
            var target = AnimationTargets.From(c, simulation.EnvironmentAt(c.X, c.Z), previousSpeed, simulation.StepSeconds);
            if (!animations.TryGetValue(c.Id, out var a)) { a = new CellAnimation(c.Id, target); animations.Add(c.Id, a); }
            a.Target = target; return a;
        }
        public void Capture(Simulation simulation)
        {
            previousTick.Clear();
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i); previousTick.Add(c.Id, c);
                if (!animations.ContainsKey(c.Id)) Ensure(c, simulation, c.SwimSpeed);
            }
        }
        // Called after EVERY simulation tick, including ticks hidden by fast-forward or a slow frame.
        public void ObserveTick(Simulation simulation)
        {
            double time = simulation.Tick * (double)simulation.StepSeconds;
            byId.Clear(); for (int i = 0; i < simulation.Count; i++) { var c = simulation.GetCell(i); byId.Add(c.Id, c); }
            hunters.Clear();
            foreach (var c in byId.Values) if (c.AttackTargetId > 0 && !byId.ContainsKey(c.AttackTargetId)) hunters[c.AttackTargetId] = c.Id;
            foreach (var pair in byId) {
                var c = pair.Value; bool existed = previousTick.TryGetValue(c.Id, out var previous);
                var a = Ensure(c, simulation, existed ? previous.SwimSpeed : c.SwimSpeed);
                float angle = 0;
                int contact = c.AttackTargetId > 0 ? c.AttackTargetId : c.DamageSourceId > 0 ? c.DamageSourceId : c.BondParentId;
                if (contact > 0 && (byId.TryGetValue(contact, out var other) || previousTick.TryGetValue(contact, out other))) {
                    float dx = Observation.PeriodicDelta(other.X - c.X, simulation.WorldSize), dz = Observation.PeriodicDelta(other.Z - c.Z, simulation.WorldSize);
                    angle = CellMotion.AngleDelta(Mathf.Atan2(dz, dx) - c.Heading);
                }
                a.Observe(c, time, angle);
                if (!existed && c.ParentId > 0) {
                    a.Divide(time);
                    if (animations.TryGetValue(c.ParentId, out var parent)) parent.Divide(time);
                }
            }
            expired.Clear(); foreach (int id in animations.Keys) if (!byId.ContainsKey(id)) expired.Add(id);
            foreach (int id in expired) { LeaveRemains(id, time); animations.Remove(id); positions.Remove(id); headings.Remove(id); }
        }
        void LeaveRemains(int id, double time)
        {
            // Only cells that were on the screen leave a trace, so fast-forward costs nothing.
            if (remains.Count >= MaxRemains || !previousTick.TryGetValue(id, out var cell) || !positions.TryGetValue(id, out var position) || !Visible(cell)) return;
            var shape = CellMorphology.Describe(cell.Genes); var animation = animations[id];
            hunters.TryGetValue(id, out int hunter);
            remains.Add(new Remains { Cell = cell, DiedAt = time, Position = position, Rotation = Rotation(cell),
                Size = BodySize(cell, shape, animation.Growth), Pulse = Pulse(shape, animation, lastTime),
                Shape = Shape(shape, CellMorphology.DescribeVariant(CellMorphology.Variant(shape)), cell.Genes, animation), HunterId = hunter });
        }
        // Remains join the batches of the living, so they add no draw calls of their own.
        int DrawRemains(int mode, double time)
        {
            int drawn = 0;
            for (int i = remains.Count - 1; i >= 0; i--) {
                var r = remains[i]; double age = System.Math.Max(0, time - r.DiedAt);
                bool swallowed = r.HunterId > 0 && byId.ContainsKey(r.HunterId);
                float left = VisualMotion.RemainsScale(age, swallowed);
                if (left <= 0) { remains[i] = remains[remains.Count - 1]; remains.RemoveAt(remains.Count - 1); continue; }
                if (!Visible(r.Cell)) continue;
                var shape = CellMorphology.Describe(r.Cell.Genes);
                int variant = CellMorphology.Variant(shape);
                var surface = SurfaceMesh(variant, 0).Descriptor;
                Vector3 position = r.Position;
                if (swallowed) position += Periodic(Position(byId[r.HunterId]) - position) * (1 - left);
                else position.y -= .25f * (1 - left);
                float fade = swallowed ? 0 : Mathf.Clamp01((float)age * 1.6f);
                var genes = r.Cell.Genes;
                Color color = Color.Lerp(Tint(r.Cell, mode), new Color(.40f, .36f, .30f), .85f * fade); color.a = 1;
                draws[variant, 0].Add(new CellDraw {
                    Position = position, Rotation = r.Rotation, Scale = Scale(shape, surface, r.Size * left), Color = color, Pulse = r.Pulse, Shape = r.Shape,
                    Anatomy = new Vector4(genes.Photosynthesis * (1 - fade), genes.Predation, genes.Membrane, genes.Uptake),
                    Interior = Interior(surface, genes),
                    Cavity = new Vector4(surface.InteriorCenter.X, surface.InteriorCenter.Y, surface.InteriorCenter.Z, 0)
                });
                drawn++;
            }
            return drawn;
        }
        public static Color RoleColor(CellRole role)
        {
            switch (role) {
                case CellRole.Feeding: return new Color(.24f, .98f, .62f);
                case CellRole.Movement: return new Color(.18f, .72f, 1f);
                case CellRole.Defense: return new Color(1f, .68f, .24f);
                case CellRole.Reproduction: return new Color(1f, .32f, .68f);
                default: return new Color(.38f, .82f, .94f);
            }
        }
        static Color StrategyColor(Cell c)
        {
            var g = c.Genes;
            Color color = Color.Lerp(OrganicPalette.CoolPigment, OrganicPalette.GreenPigment, g.Photosynthesis);
            color = Color.Lerp(color, OrganicPalette.WarmPigment, g.Predation * .72f);
            return Color.Lerp(color, OrganicPalette.Membrane, g.Membrane * .32f);
        }
        static Color NaturalColor(Cell c)
        {
            var g = c.Genes;
            Color color = Color.Lerp(OrganicPalette.CoolPigment, OrganicPalette.GreenPigment, g.Photosynthesis);
            // Coral marks real hunters only. The more a cell hunts, the less its lineage shows.
            float hunter = Mathf.Clamp01((g.Predation - .55f) / .45f);
            color = Color.Lerp(color, OrganicPalette.WarmPigment, hunter * .9f);
            color = Color.Lerp(color, OrganicPalette.Lineages[Mathf.Abs(c.LineageId) % OrganicPalette.Lineages.Length], .75f * (1 - hunter));
            return OrganicPalette.Clean(Color.Lerp(color, RoleColor(c.Role), c.Specialization * .18f));
        }
        Color Tint(Cell c, int mode) => mode == 4 ? NaturalColor(c) : mode == 3 ? Color.Lerp(StrategyColor(c), RoleColor(c.Role), c.Specialization * .55f) : mode == 1 ? Color.Lerp(new Color(.18f, .9f, .55f), new Color(1, .52f, .24f), c.Genes.OrganicSpecialization)
            : mode == 2 ? Color.Lerp(RoleColor(CellRole.Generalist), RoleColor(c.Role), c.Specialization)
            : Color.Lerp(new Color(.2f, .5f, 1), new Color(1, .3f, .22f), c.Genes.PreferredTemperature / 50);
        bool Visible(Cell c) => new Vector2(Observation.PeriodicDelta(c.X-cameraFocus.x,world), Observation.PeriodicDelta(c.Z-cameraFocus.z,world)).sqrMagnitude < visibleRadius * visibleRadius;
        public void Draw(Simulation simulation, int mode, float worldSize, int selectedId, double time, float interpolation, float cameraDistance, Vector3 focus, bool detailed)
        {
            LastBodyCount = 0;
            cameraFocus = focus;
            visibleRadius = cameraDistance * 2.5f + 5;
            bool closeView = detailed && cameraDistance < 26;
            world = worldSize; visualTime = (float)time;
            double dt = System.Math.Max(0, time - lastTime); lastTime = time;
            byId.Clear();
            for (int i = 0; i < simulation.Count; i++) { var c = simulation.GetCell(i); byId.Add(c.Id, c); }
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i);
                if (!animations.TryGetValue(c.Id, out var a)) a = Ensure(c, simulation, c.SwimSpeed);
                a.Advance(dt);
            }
            for (int i = 0; i < simulation.Count; i++) {
                var c = simulation.GetCell(i); var a = animations[c.Id];
                if (c.ColonyId > 0 && c.ColonyId != c.Id && animations.TryGetValue(c.ColonyId, out var root))
                    a.Synchronize(root.Phase,c.TissueSlot,dt);
                Vector3 point = Center(c); float heading = c.Heading;
                if (previousTick.TryGetValue(c.Id, out var previous)) {
                    Vector3 origin = Center(previous), delta = point - origin;
                    delta.x = Observation.PeriodicDelta(delta.x, world); delta.z = Observation.PeriodicDelta(delta.z, world);
                    point = origin + delta * interpolation;
                    heading = previous.Heading + CellMotion.AngleDelta(c.Heading - previous.Heading) * interpolation;
                }
                // Only the real newborn gets a bounded birth offset. No phantom daughters or forces.
                float birth = BirthScale(c);
                if (birth < 1 && c.BondParentId == 0 && byId.TryGetValue(c.ParentId, out var parent)) {
                    CellBody.ContactPoint(c, parent, world, out float contactX, out float contactZ);
                    point += new Vector3(contactX, 0, contactZ) * (1 - birth);
                }
                if (c.BondParentId > 0) {
                    // Bounded tissue compliance (<= 1.5% of body size), entirely in presentation.
                    float sway = .015f * c.Genes.Size * a.Turn * Mathf.Sin((float)a.Phase - c.TissueSlot*.3f);
                    point += Quaternion.Euler(0,-heading*Mathf.Rad2Deg,0) * new Vector3(0,0,sway);
                }
                else {
                    // A hunter lunges at its prey and springs back.
                    float lunge = .16f * c.Genes.Size * a.Attack(time), aim = heading + a.AttackAngle;
                    point += new Vector3(Mathf.Cos(aim), 0, Mathf.Sin(aim)) * lunge;
                }
                if (headings.TryGetValue(c.Id,out float oldHeading))
                    heading = VisualMotion.Heading(oldHeading,heading,dt);
                // Small shared vertical drift gives tissue depth without changing XZ biology or bond topology.
                int bodyId=c.ColonyId>0?c.ColonyId:c.Id;
                point.y += VisualMotion.Depth(bodyId,c.TissueSlot,time);
                headings[c.Id] = heading; positions[c.Id] = point;
            }
            colonySpacing.Clear();
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                if (cell.BondParentId <= 0 || !byId.TryGetValue(cell.BondParentId, out var parent)) continue;
                float distance = Periodic(Position(cell) - Position(parent)).magnitude;
                RecordSpacing(cell.Id, distance);
                RecordSpacing(parent.Id, distance);
            }
            byId.TryGetValue(selectedId, out var selected);
            current = body; currentMesh = detailMesh;
            detailedIds.Clear();
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                if (!Visible(cell)) continue;
                var animation = animations[cell.Id];
                var position = Position(cell);
                var rotation = Rotation(cell);
                var genes = cell.Genes;
                var shape = CellMorphology.Describe(genes);
                // A meal rounds the body out for a moment. A hunter takes bigger bites.
                float size = BodySize(cell, shape, animation.Growth)
                    * (1 + (genes.Predation > .55f ? .07f : .025f) * animation.Feeding(time));
                bool attached = cell.BondParentId > 0 && byId.TryGetValue(cell.BondParentId, out _);
                // From afar a full coat of hairs covers the cell, while the overview mesh keeps only its fringe.
                bool fine = cameraDistance < 10 || HairMesh.Layout(shape.Family, true).Rows == 0;
                bool detail = closeView && fine && (cell.Id == selectedId ||
                    (detailedIds.Count < 64 && Periodic(position - cameraFocus).sqrMagnitude < 120));
                if (detail) detailedIds.Add(cell.Id);
                int lod = detail ? 1 : 0;
                int variant = CellMorphology.Variant(shape);
                var mesh = SurfaceMesh(variant, lod);
                var surface = mesh.Descriptor;
                var scale = Scale(shape, surface, size, animation, time);
                var pulse = Pulse(shape, animation, time);
                var deformation = Shape(shape, surface, genes, animation);
                Color color = Tint(cell, mode);
                color = Color.Lerp(color, new Color(.65f, .25f, .8f), animation.Stress * .2f);
                color = Color.Lerp(color, new Color(1, .85f, .4f), animation.Defense * .34f);
                color = Color.Lerp(color, new Color(.4f, 1, .8f), animation.Repair * .2f);
                color = Color.Lerp(color, new Color(1, .18f, .1f), animation.Damage(time) * .4f);
                color *= .86f + .14f * animation.Activity;
                color.a = 1;

                draws[variant, lod].Add(new CellDraw {
                    Position = position, Rotation = rotation, Scale = scale, Color = color, Pulse = pulse, Shape = deformation,
                    Anatomy = new Vector4(genes.Photosynthesis, genes.Predation, genes.Membrane, genes.Uptake),
                    Interior = Interior(surface, genes),
                    Cavity = new Vector4(surface.InteriorCenter.X, surface.InteriorCenter.Y, surface.InteriorCenter.Z, detail ? 1 : 0)
                });

                int flagellumSegments = CellMorphology.FlagellumSegments(shape.Family, detail);
                if (flagellumSegments > 0)
                    DrawFlagella(genes, mesh.Geometry, pulse, deformation, animation, position, rotation, scale, size, color, flagellumSegments);
                if (attached) {
                    var bondParent = byId[cell.BondParentId];
                    var seat = Seat(mesh.Geometry, shape, pulse, deformation, rotation, scale, Periodic(Position(bondParent) - position));
                    DrawBond(cell, bondParent, position, seat, size, size * shape.Height, closeView, Color.Lerp(color, Tint(bondParent, mode), .5f));
                }
                if (selected.Id > 0 && Observation.SameOrganism(selected, cell))
                    DrawSelection(mesh.Geometry, pulse, deformation, position, rotation, scale, size);
            }
            Flush();
            int dead = DrawRemains(mode, time);
            current = membrane;
            for (int variant = 0; variant < CellMorphology.VariantCount; variant++)
                for (int lod = 0; lod < 2; lod++) {
                    var batch = draws[variant, lod];
                    if (batch.Count == 0) continue;
                    currentMesh = SurfaceMesh(variant, lod).Mesh;
                    foreach (var cell in batch)
                        Add(cell.Position, cell.Rotation, cell.Scale, cell.Color, cell.Pulse, cell.Anatomy, cell.Interior, cell.Cavity, cell.Shape);
                    Flush();
                    batch.Clear();
                }
            LastBodyCount -= dead;
            currentMesh = bridgeMesh;
            foreach (var bridge in bridges)
                Add(bridge.Position, bridge.Rotation, bridge.Scale, bridge.Color, bridge.Pulse, bridge.Anatomy, bridge.Interior);
            Flush();
            bridges.Clear();
        }

        void RecordSpacing(int id, float distance)
        {
            if (!colonySpacing.TryGetValue(id, out float old) || distance < old) colonySpacing[id] = distance;
        }

        // DivisionAt is also set on the dividing parent, so the cell's own age tells the newborn apart.
        float BirthScale(Cell cell) => cell.ParentId > 0 && cell.Age <= CellAnimation.BirthSeconds + .1f
            && animations.TryGetValue(cell.Id, out var animation) ? CellAnimation.BirthScale(lastTime - animation.DivisionAt) : 1;

        float BodySize(Cell cell, MorphologyDescriptor shape, float growth)
        {
            float size = cell.Genes.Size * Mathf.Lerp(.55f, 1, growth) * BirthScale(cell);
            if (!colonySpacing.TryGetValue(cell.Id, out float spacing)) return size;
            // Keep individual membranes visible inside a colony whose biology uses smaller contact spacing.
            float diameter = Mathf.Max(shape.Length, shape.Width) * 1.12f;
            return Mathf.Min(size, Mathf.Max(.12f * size, spacing * .92f / diameter));
        }

        static Vector3 Socket(MorphologyMesh surface, Vector4 pulse, Vector4 shape, float angle, Vector3 scale)
        {
            float polar = Mathf.Acos(Mathf.Cos(angle));
            float azimuth = Mathf.Sin(angle) >= 0 ? Mathf.PI * .5f : Mathf.PI * 1.5f;
            return Vector3.Scale(Point(surface.SampleSurface(polar, azimuth, Deformation(pulse, shape))), scale);
        }

        void DrawSelection(MorphologyMesh surface, Vector4 pulse, Vector4 shape, Vector3 position, Quaternion rotation, Vector3 scale, float size)
        {
            for (int j = 0; j < 12; j++) {
                float angle = j * Mathf.PI / 6;
                Vector3 socket = Socket(surface, pulse, shape, angle, scale);
                Vector3 mark = socket + new Vector3(Mathf.Cos(angle), .08f, Mathf.Sin(angle)) * (.08f * size);
                Add(position + rotation * mark, Quaternion.identity, Vector3.one * (.045f * size), new Color(.55f, 1, 1));
            }
        }

        void DrawFlagella(Genome genes, MorphologyMesh surface, Vector4 pulse, Vector4 shape, CellAnimation animation,
            Vector3 center, Quaternion rotation, Vector3 scale, float size, Color color, int segments)
        {
            int count = genes.Speed >= 1.85f ? 2 : 1;
            float length = .73f + .35f * Mathf.InverseLerp(1.2f, 2.8f, genes.Speed);
            float amplitude = .04f + .09f * animation.Drive;
            for (int motor = 0; motor < count; motor++) {
                float tip = count == 1 ? 0 : (motor == 0 ? -.16f : .16f);
                // Seat the root just inside the anterior pole of the selected mesh.
                Vector3 root = Socket(surface, pulse, shape, tip, scale);
                Vector3 last = center + rotation * (root - Vector3.right * (.025f * size));
                for (int j = 1; j <= segments; j++) {
                    float t = j / (float)segments;
                    float wave = Mathf.Sin(t * 10 - pulse.x + motor * 1.3f) * amplitude * t;
                    Vector3 next = center + rotation * (root + new Vector3(t * length, .06f * t, wave + tip * t) * size);
                    Segment(last, next, .031f * size * (1 - .55f * t), color);
                    last = next;
                }
            }
        }

        // A point inside the wall of a drawn body, on the side that faces the neighbour.
        static Vector3 Seat(MorphologyMesh surface, MorphologyDescriptor shape, Vector4 pulse, Vector4 deformation, Quaternion rotation, Vector3 scale, Vector3 toward)
        {
            Vector3 local = Quaternion.Inverse(rotation) * toward;
            float angle = Mathf.Atan2(local.z / shape.Width, local.x / shape.Length);
            return rotation * Socket(surface, pulse, deformation, angle, scale) * .82f;
        }

        void DrawBond(Cell cell, Cell parent, Vector3 position, Vector3 seat, float size, float height, bool closeView, Color color)
        {
            Vector3 delta = Periodic(Position(parent) - position);
            float smaller = Mathf.Min(size, parent.Genes.Size);
            float cohesion = Mathf.Min(cell.Genes.Adhesion, parent.Genes.Adhesion);
            float sheath = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, .92f, cohesion))
                * Mathf.Min(cell.Genes.Membrane, parent.Genes.Membrane);
            // The neck follows the drawn bodies, because cells inside a colony are drawn smaller.
            var parentShape = CellMorphology.Describe(parent.Genes);
            var parentAnimation = animations[parent.Id];
            float parentSize = BodySize(parent, parentShape, parentAnimation.Growth);
            var parentMesh = SurfaceMesh(CellMorphology.Variant(parentShape), 0);
            Vector3 end = delta + Seat(parentMesh.Geometry, parentShape, Pulse(parentShape, parentAnimation, lastTime),
                Shape(parentShape, parentMesh.Descriptor, parent.Genes, parentAnimation), Rotation(parent),
                Scale(parentShape, parentMesh.Descriptor, parentSize, parentAnimation, lastTime), -delta);
            float thickness = Mathf.Lerp(.95f, 1.2f, sheath) * Mathf.Min(height, parentSize * parentShape.Height);
            Vector3 neck = end - seat;
            // Bodies pressed deep into each other need no neck.
            if (Vector3.Dot(neck, delta) > .00000001f) {
                Vector3 side = Vector3.Cross(neck, Vector3.up);
                bridges.Add(new CellDraw {
                    Position = position + (seat + end) * .5f, Rotation = Quaternion.LookRotation(side, Vector3.Cross(side, neck)),
                    Scale = new Vector3(neck.magnitude, thickness * .55f, thickness * .85f), Color = color,
                    Pulse = new Vector4(0, 0, 0, BridgeFamily),
                    Anatomy = new Vector4(0, 0, Mathf.Min(cell.Genes.Membrane, parent.Genes.Membrane), 0),
                    Interior = Vector4.one
                });
            }
            if (!closeView || Mathf.Abs(cell.TransportLastStep) <= .00001f) return;
            float flow = Mathf.Repeat(visualTime * .8f + cell.Id * .31f, 1);
            if (cell.TransportLastStep > 0) flow = 1 - flow;
            Add(position + delta * flow + Vector3.up * (.24f * thickness), Quaternion.identity,
                Vector3.one * (.065f * smaller), new Color(.75f, 1, .7f));
        }

        Vector3 Periodic(Vector3 delta)
        {
            delta.x = Observation.PeriodicDelta(delta.x,world); delta.z = Observation.PeriodicDelta(delta.z,world); return delta;
        }
        void Segment(Vector3 a, Vector3 b, float thickness, Color color)
        {
            Vector3 d = b-a;
            if (d.sqrMagnitude > .00000001f) Add((a+b)*.5f,Quaternion.FromToRotation(Vector3.right,d),new Vector3(d.magnitude+thickness,thickness,thickness),color);
        }
        void Add(Vector3 position, Quaternion rotation, Vector3 scale, Color color, Vector4 pulse = default,
            Vector4 anatomy = default, Vector4 interior = default, Vector4 cavity = default, Vector4 shape = default)
        {
            position = cameraFocus + Periodic(position - cameraFocus);
            matrices[used] = Matrix4x4.TRS(position, rotation, scale);
            colors[used] = color; pulses[used] = pulse; anatomies[used] = anatomy; interiors[used] = interior; cavities[used] = cavity; shapes[used] = shape;
            if (++used == matrices.Length) Flush();
        }

        void Flush()
        {
            if (used == 0) return;
            properties.SetVectorArray("_InstanceColor", colors);
            if (current == membrane) {
                if (currentMesh != bridgeMesh) LastBodyCount += used;
                properties.SetVectorArray("_Pulse", pulses);
                properties.SetVectorArray("_Anatomy", anatomies);
                properties.SetVectorArray("_Interior", interiors);
                properties.SetVectorArray("_Cavity", cavities);
                properties.SetVectorArray("_Shape", shapes);
            }
            Graphics.DrawMeshInstanced(currentMesh, 0, current, matrices, used, properties, ShadowCastingMode.Off, false);
            used = 0;
        }
    }
}

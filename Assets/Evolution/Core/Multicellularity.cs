using System;
using System.Collections.Generic;
namespace Evolution.Core
{
    public enum BodyStage { Solitary, Colony, Differentiated, Multicellular }
    public enum CellRole { Generalist, Feeding, Movement, Defense, Reproduction }

    public static class Multicellularity
    {
        // Two interacting tissues form a functional unit across a real cell bond.
        public static int Organ(in Cell a, in Cell b)
        {
            if (a.Specialization < TissueMaturity || b.Specialization < TissueMaturity) return 0;
            int pair = (1 << (int)a.Role) | (1 << (int)b.Role);
            if (pair == ((1 << (int)CellRole.Feeding) | (1 << (int)CellRole.Movement))) return 1;
            if (pair == ((1 << (int)CellRole.Defense) | (1 << (int)CellRole.Reproduction))) return 2;
            return 0;
        }

        public const float TissueMaturity = .5f;
        public const float BondCost = .15f;
        public static int SizeLimit(in Genome g, int maximum) => Math.Min(maximum, 2 + (int)(g.ColonySize * 10));
        public static bool Compatible(in Genome a, in Genome b) => a.Adhesion >= .35f && b.Adhesion >= .35f
            && Math.Abs(a.PreferredTemperature - b.PreferredTemperature) <= 8
            && Math.Abs(a.Size - b.Size) <= .6f && Math.Abs(a.OrganicSpecialization - b.OrganicSpecialization) <= .4f;
        public static CellRole Role(in Genome g, int slot) => (CellRole)(1 + (slot + Math.Min(3, (int)(g.RolePattern * 4))) % 4);
        public static float Feeding(in Cell c) => (1 + c.Specialization * (c.Role == CellRole.Feeding ? 1.2f + .5f * c.HungerSignal : -.35f)) * (1 - c.Frailty);
        public static float Motor(in Cell c) => (1 + c.Specialization * (c.Role == CellRole.Movement ? 1.6f : -.4f)) * (1 - c.Frailty);
        public static float DivisionThreshold(in Cell c) => .85f + c.Specialization * (c.Role == CellRole.Reproduction ? -.12f + .22f * c.HungerSignal : .1f);
        public static float MaturityAge(in Cell c) => 5 * (1 + c.Specialization * (c.Role == CellRole.Reproduction ? -.35f : 2));
        public static float Cost(in Cell c, float temperature, float protection = 0)
        {
            float basal = Biology.Cost(c.Genes, temperature);
            // Armor buffers thermal stress, never aging or basal maintenance. Tissues cost energy even in mild conditions.
            return basal - .025f * Math.Abs(temperature - c.Genes.PreferredTemperature) * (1 - .65f * c.Genes.ThermalTolerance) * Math.Min(.55f, protection)
                + (c.ColonyId == 0 ? 0 : .055f + .035f * c.Genes.Adhesion + .08f * c.Specialization);
        }
        // Conservative local diffusion: bounded by donor reserves, receiver room, gradient and transport rate.
        // Transport dissipates 5%; a zero transport genome cannot share energy.
        public static float Transfer(ref Cell a, ref Cell b, float dt)
        {
            float ca = Biology.Capacity(a.Genes), cb = Biology.Capacity(b.Genes);
            float gradient = a.Energy / ca - b.Energy / cb;
            if (gradient < 0) return TransferOneWay(ref b, ref a, -gradient, dt);
            return TransferOneWay(ref a, ref b, gradient, dt);
        }
        static float TransferOneWay(ref Cell donor, ref Cell receiver, float gradient, float dt)
        {
            float rate = Math.Min(donor.Genes.Transport, receiver.Genes.Transport);
            float equilibrium = gradient / (1 / Biology.Capacity(donor.Genes) + .95f / Biology.Capacity(receiver.Genes));
            float sent = Math.Max(0, Math.Min(equilibrium, Math.Min(Math.Max(0, donor.Energy),
                Math.Min(Math.Max(0, Biology.Capacity(receiver.Genes) - receiver.Energy) / .95f, rate * 4 * dt))));
            donor.Energy -= sent; receiver.Energy += sent * .95f;
            return sent * .95f;
        }
        internal static bool ValidFounder(in Cell c, SimulationConfig config)
        {
            var g = c.Genes;
            return In(g.Size, .4f, 2) && In(g.Speed, .1f, 3) && In(g.Uptake, .2f, 3)
                && In(g.PreferredTemperature, 0, 50) && In(g.OrganicSpecialization, 0, 1)
                && In(g.Adhesion, 0, 1) && In(g.ColonySize, 0, 1) && In(g.Branching, 0, 1)
                && In(g.Differentiation, 0, 1) && In(g.Transport, 0, 1) && In(g.RolePattern, 0, 1)
                && In(g.Photosynthesis, 0, 1) && In(g.Predation, 0, 1) && In(g.Membrane, 0, 1)
                && In(g.Sensitivity, 0, 1) && In(g.ThermalTolerance, 0, 1) && In(g.ToxinResistance, 0, 1)
                && In(g.EnergyEfficiency, 0, 1)
                && In(c.Energy, .00001f, Biology.Capacity(g)) && In(c.Age, 0, config.MaxAge)
                && In(c.X, 0, config.WorldSize - .00001f) && In(c.Z, 0, config.WorldSize - .00001f)
                && !float.IsNaN(c.Heading) && !float.IsInfinity(c.Heading);
        }
        static bool In(float x, float min, float max) => x >= min && x <= max;
    }

    // A bounded adhesion forest. Older IDs are parents: compaction cannot invalidate edges or create cycles.
    // Buffers and dictionary are reused; topology and random draws are independent of rendering.
    internal sealed partial class ColonySystem
    {
        readonly Dictionary<int, int> indices;
        readonly int[] parent, root, size, children, heads, next, limits;
        readonly int[] roles, organs;
        readonly float[] reserves, capacities;
        readonly bool[] positiveBranchOccupied;
        readonly float[] motors, defense;
        readonly int contactGrid;
        readonly TileGrid grid;
        public int ColonyCount { get; private set; }
        public int ColonialCells { get; private set; }
        public int LargestColony { get; private set; }
        public ColonySystem(int capacity, float worldSize)
        {
            contactGrid = Math.Max(2, (int)Math.Min(512, worldSize / 1.4f));
            grid = new TileGrid(capacity, contactGrid, worldSize);
            indices = new Dictionary<int, int>(capacity);
            roles = new int[capacity]; organs = new int[capacity];
            reserves = new float[capacity]; capacities = new float[capacity];
            limits = new int[capacity]; parent = new int[capacity]; root = new int[capacity]; size = new int[capacity]; children = new int[capacity];
            positiveBranchOccupied = new bool[capacity];
            shapes = new KnownShape[capacity]; bodies = new CellBody[capacity]; bodyX = new float[capacity]; bodyZ = new float[capacity]; sockets = new int[capacity]; movedPass = new int[capacity];
            shiftX = new float[capacity]; shiftZ = new float[capacity]; mass = new float[capacity]; spacing = new float[capacity]; centerX = new float[capacity]; centerZ = new float[capacity];
            motors = new float[capacity]; defense = new float[capacity]; heads = new int[contactGrid * contactGrid]; next = new int[capacity];
        }
        public void Prepare(Cell[] cells, int count, SimulationConfig cfg)
        {
            Array.Clear(roles, 0, count); Array.Clear(organs, 0, count);
            Array.Clear(reserves, 0, count); Array.Clear(capacities, 0, count);
            indices.Clear(); Array.Clear(size, 0, count); Array.Clear(children, 0, count);
            Array.Clear(positiveBranchOccupied, 0, count);
            Array.Clear(motors, 0, count); Array.Clear(defense, 0, count);
            for (int i = 0; i < count; i++) {
                indices.Add(cells[i].Id, i);
                int p;
                parent[i] = cells[i].BondParentId > 0 && cells[i].BondParentId < cells[i].Id
                    && indices.TryGetValue(cells[i].BondParentId, out p) && Multicellularity.Compatible(cells[i].Genes, cells[p].Genes) ? p : -1;
                if (parent[i] < 0) { cells[i].BondParentId = 0; cells[i].BondAngle = 0; }
                root[i] = parent[i] < 0 ? i : root[parent[i]];
                if (parent[i] >= 0) {
                    children[parent[i]]++;
                    if (cells[i].BondAngle > 0) positiveBranchOccupied[parent[i]] = true;
                }
                int r = root[i];
                if (cells[i].Specialization >= Multicellularity.TissueMaturity) roles[r] |= 1 << (int)cells[i].Role;
                if (parent[i] >= 0 && cells[i].TissueCommitted && cells[parent[i]].TissueCommitted) organs[r] |= Multicellularity.Organ(cells[i], cells[parent[i]]);
                reserves[r] += cells[i].Energy; capacities[r] += Biology.Capacity(cells[i].Genes);
                int limit = Multicellularity.SizeLimit(cells[i].Genes, cfg.MaxColonyCells);
                limits[r] = size[r] == 0 ? limit : Math.Min(limits[r], limit);
                size[r]++; motors[r] += cells[i].Spore ? 0 : Ecology.Mobility(cells[i].Genes) * Multicellularity.Motor(cells[i]);
                if (cells[i].Role == CellRole.Defense) defense[r] += cells[i].Specialization;
            }
            ColonyCount = ColonialCells = 0; LargestColony = 0;
            MeasureBodies(cells, count);
            for (int i = 0; i < count; i++) {
                int r = root[i];
                cells[i].Stage = size[r] == 1 ? BodyStage.Solitary : organs[r] == 3 ? BodyStage.Multicellular
                    : (roles[r] & (roles[r] - 1)) != 0 ? BodyStage.Differentiated : BodyStage.Colony;
                if ((cells[i].Stage == BodyStage.Differentiated || cells[i].Stage == BodyStage.Multicellular)
                    && cells[i].Specialization >= Multicellularity.TissueMaturity) {
                    cells[i].TissueCommitted = true;
                    if (cells[i].Stage == BodyStage.Multicellular && cells[i].Role != CellRole.Reproduction)
                        cells[i].Somatic = true;
                }
                cells[i].ColonyId = size[root[i]] > 1 ? cells[root[i]].Id : 0;
                if (root[i] == i && size[i] > 1) { ColonyCount++; ColonialCells += size[i]; LargestColony = Math.Max(LargestColony, size[i]); }
            }
        }
        public bool TryGetIndex(int id, out int index) => indices.TryGetValue(id, out index);
        static int Sockets(in Cell c) => c.Genes.Branching > .45f ? 2 : 1;
        bool HasSocket(in Cell c, int i) => children[i] < Sockets(c);
        static float BondLength(in Genome a, in Genome b) => .29f * (a.Size + b.Size);
        public DivisionBlock AttachmentBlock(in Cell anchor, in Cell bud, int anchorIndex, SimulationConfig cfg)
        {
            int r = root[anchorIndex];
            if (anchor.Genes.Adhesion < .35f) return DivisionBlock.Adhesion;
            if (size[r] >= limits[r] || size[r] >= Multicellularity.SizeLimit(bud.Genes, cfg.MaxColonyCells))
                return DivisionBlock.ColonyFull;
            if (!HasSocket(anchor, anchorIndex)) return DivisionBlock.NoSocket;
            if (!Multicellularity.Compatible(anchor.Genes, bud.Genes)) return DivisionBlock.Incompatible;
            return anchor.Energy <= Multicellularity.BondCost || bud.Energy <= Multicellularity.BondCost
                ? DivisionBlock.Energy : DivisionBlock.None;
        }
        public DivisionBlock Attach(ref Cell anchor, ref Cell bud, int i, SimulationConfig cfg)
        {
            var block = AttachmentBlock(anchor, bud, i, cfg);
            if (block != DivisionBlock.None) return block;
            int r = root[i];
            anchor.Energy -= Multicellularity.BondCost; bud.Energy -= Multicellularity.BondCost;
            anchor.Budget.Contact += Multicellularity.BondCost; bud.Budget.Contact += Multicellularity.BondCost;
            bud.BondParentId = anchor.Id;
            bud.BondAngle = 0;
            if (anchor.Genes.Branching > .45f) {
                // Preserve both existing angles and the initial negative-first order. A surviving
                // positive branch still occupies that direction after its sibling has vanished.
                bool positive = children[i] != 0 && !positiveBranchOccupied[i];
                bud.BondAngle = (positive ? 1 : -1) * (.5f + anchor.Genes.Branching * .6f);
                if (positive) positiveBranchOccupied[i] = true;
            }
            bud.TissueSlot = anchor.TissueSlot + (bud.BondAngle > 0 ? 2 : 1);
            children[i]++; size[r]++; limits[r] = Math.Min(limits[r], Multicellularity.SizeLimit(bud.Genes, cfg.MaxColonyCells));
            return DivisionBlock.None;
        }
        public void Retain(ref Cell anchor, ref Cell bud, int i, SimulationConfig cfg, ref RandomSource rng)
        {
            if (rng.Next() < Math.Min(anchor.Genes.Adhesion, bud.Genes.Adhesion)) Attach(ref anchor, ref bud, i, cfg);
        }
        // Nearby solitary cells may adhere; existing organisms do not merge into unbounded aggregates.
        public void Contact(Cell[] cells, int count, SimulationConfig cfg, ref RandomSource rng)
        {
            for (int i = 0; i < count; i++) { bodyX[i] = cells[i].X; bodyZ[i] = cells[i].Z; }
            grid.Build(bodyX, bodyZ, count);
            for (int i = 0; i < count; i++) {
                if (size[root[i]] != 1 || cells[i].Spore || cells[i].Genes.Adhesion < .35f || cells[i].Age + cfg.StepSeconds >= cfg.MaxAge) continue;
                float x = bodyX[i], z = bodyZ[i], reach = TouchReach(cells[i].Genes);
                bool attached = false; int examined = 0;
                var near = grid.Around(x, z, reach);
                while (!attached && examined < 64 && near.NextTile(out int slot, out int end)) {
                    for (; slot < end && examined < 64; slot++) {
                        float a = Delta(x - grid.X[slot], cfg.WorldSize), b = Delta(z - grid.Z[slot], cfg.WorldSize);
                        if (a * a + b * b > reach * reach) continue;
                        int j = grid.Items[slot];
                        examined++;
                        if (cells[j].Id >= cells[i].Id || cells[j].Spore || !HasSocket(cells[j], j) || cells[j].Age + cfg.StepSeconds >= cfg.MaxAge) continue;
                        if (!Multicellularity.Compatible(cells[i].Genes, cells[j].Genes) || !Touching(cells, i, j, cfg.WorldSize)) continue;
                        if (rng.Next() < Math.Min(cells[i].Genes.Adhesion, cells[j].Genes.Adhesion) * cfg.StepSeconds * 2
                            && Attach(ref cells[j], ref cells[i], j, cfg) == DivisionBlock.None) {
                            root[i] = root[j]; attached = true; break;
                        }
                    }
                }
            }
        }
        public float Protection(int i) => .8f * defense[root[i]] / Math.Max(1, size[root[i]]);
        public void Develop(ref Cell c, int index, float dt)
        {
            int r = root[index];
            if (c.Stage == BodyStage.Multicellular) {
                // A slow endocrine response coordinates feeding and reproduction across the body.
                float deficit = Math.Max(0, Math.Min(1, 1 - reserves[r] / (.6f * capacities[r])));
                c.HungerSignal += (deficit - c.HungerSignal) * Math.Min(1, dt * .5f);
            } else c.HungerSignal = 0;
            if (c.ColonyId != 0) {
                if (!c.TissueCommitted) c.Role = c.Genes.Differentiation > 0 ? Multicellularity.Role(c.Genes, c.TissueSlot) : CellRole.Generalist;
                c.Specialization = Math.Min(c.Genes.Differentiation, c.Specialization + dt * .08f * c.Genes.Differentiation);
            } else if (!c.TissueCommitted) {
                c.Specialization = Math.Max(0, c.Specialization - dt * .2f);
                if (c.Specialization == 0) c.Role = CellRole.Generalist;
            }
        }
        public void Move(Cell[] cells, int count, SimulationConfig cfg, ref RandomSource rng, in OceanPhase phase, int controlledId = 0, float inputX = 0, float inputZ = 0, bool directed = false, float currentScale = 1, Interventions interventions = null)
        {
            int controlledRoot = indices.TryGetValue(controlledId, out int controlledIndex) ? root[controlledIndex] : -1;
            for (int i = 0; i < count; i++) if (parent[i] < 0) {
                float autonomousTurn = rng.Range(-1, 1) * cfg.StepSeconds * 2 / (1 + .15f * (size[i] - 1));
                if (i != controlledRoot && !directed) cells[i].TargetHeading += autonomousTurn;
            }
            var moment = phase;
            Workers.Run(count, (part, from, to) => Swim(cells, from, to, cfg, moment, controlledRoot, inputX, inputZ, currentScale, interventions));
            Layout(cells, count, cfg.WorldSize);
            Separate(cells, count, cfg);
        }
        void Swim(Cell[] cells, int from, int to, SimulationConfig cfg, in OceanPhase phase, int controlledRoot, float inputX, float inputZ, float currentScale, Interventions interventions)
        {
            for (int i = from; i < to; i++) if (parent[i] < 0) {
                float speed = motors[i] / size[i] / (1 + .09f * (size[i] - 1));
                if (cells[i].Stage == BodyStage.Multicellular) speed *= .5f + .5f * Math.Min(1, Math.Max(0, reserves[i] / capacities[i]));
                if (i == controlledRoot) {
                    float throttle = (float)Math.Sqrt(inputX * inputX + inputZ * inputZ);
                    if (throttle > 0) cells[i].TargetHeading = (float)Math.Atan2(inputZ, inputX);
                    speed *= Math.Min(1, throttle);
                }
                if (cells[i].Energy < Biology.Capacity(cells[i].Genes) * .2f && i != controlledRoot) speed *= .5f;
                if (cells[i].Boosting) speed *= 1.8f;
                if (cells[i].Defending) speed *= .35f;
                var flow = cfg.OceanZones ? OceanEnvironment.Sample(cells[i].X, cells[i].Z, cfg.WorldSize, phase, cfg.Temperature, true) : default;
                flow.CurrentX *= currentScale; flow.CurrentZ *= currentScale;
                if (interventions != null && interventions.Count > 0) interventions.AddCurrent(ref flow, cells[i].X, cells[i].Z, cfg.WorldSize);
                CellMotion.Integrate(ref cells[i], speed, flow.CurrentX, flow.CurrentZ, cfg.StepSeconds, size[i]);
                cells[i].X = Wrap(cells[i].X, cfg.WorldSize); cells[i].Z = Wrap(cells[i].Z, cfg.WorldSize);
            }
        }
        public void Layout(Cell[] cells, int count, float worldSize)
        {
            for (int i = 0; i < count; i++) if (parent[i] >= 0) {
                ref readonly Cell p = ref cells[parent[i]];
                float h = p.Heading + cells[i].BondAngle, distance = BondLength(p.Genes, cells[i].Genes);
                cells[i].Heading = h; cells[i].TargetHeading = h;
                cells[i].VelocityX = p.VelocityX; cells[i].VelocityZ = p.VelocityZ;
                cells[i].SwimSpeed = p.SwimSpeed; cells[i].AngularVelocity = p.AngularVelocity;
                cells[i].X = Wrap(p.X + (float)Math.Cos(h) * distance, worldSize);
                cells[i].Z = Wrap(p.Z + (float)Math.Sin(h) * distance, worldSize);
            }
        }
        public float Exchange(Cell[] cells, int count, float dt, float maxAge)
        {
            float received = 0;
            // One bounded pass over real edges. Senescent cells cannot siphon energy before dying.
            for (int i = 0; i < count; i++) if (parent[i] >= 0 && cells[i].Age < maxAge && cells[parent[i]].Age < maxAge && !cells[i].Consumed && !cells[parent[i]].Consumed)
            {
                float direction = cells[parent[i]].Energy / Biology.Capacity(cells[parent[i]].Genes)
                    >= cells[i].Energy / Biology.Capacity(cells[i].Genes) ? 1 : -1;
                float a = cells[parent[i]].Energy, b = cells[i].Energy;
                float transfer = Multicellularity.Transfer(ref cells[parent[i]], ref cells[i], dt);
                cells[parent[i]].Budget.Transport += cells[parent[i]].Energy - a;
                cells[i].Budget.Transport += cells[i].Energy - b;
                cells[i].TransportLastStep = direction * transfer; received += transfer;
            }
            return received;
        }
        int Bucket(float position, float width) => Math.Min(contactGrid - 1, (int)(position / width));
        static float Delta(float d, float world) => d - (float)Math.Floor(d / world + .5f) * world;
        static float Wrap(float x, float world)
        {
            float wrapped = x - (float)Math.Floor(x / world) * world;
            // A tiny negative input can round to exactly world when adding the period.
            return wrapped >= world ? 0 : Math.Max(0, wrapped);
        }
    }
}

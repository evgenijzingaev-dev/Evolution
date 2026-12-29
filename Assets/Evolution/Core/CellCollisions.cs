using System;
namespace Evolution.Core
{
    // Physical outline of a cell in the XZ plane: a capsule along its heading, or across it for broad cells.
    // Follows the drawn membrane; cilia, flagella and animation are not solid.
    public readonly struct CellBody
    {
        public readonly float OffsetX, OffsetZ;     // Capsule centre relative to the cell position (a crescent bulges sideways).
        public readonly float AxisX, AxisZ, Radius; // Axis is the half-segment inside the capsule.
        public readonly float Extent;               // Everything lies within this distance of the cell position.
        CellBody(float ox, float oz, float x, float z, float radius, float extent)
        { OffsetX = ox; OffsetZ = oz; AxisX = x; AxisZ = z; Radius = radius; Extent = extent; }

        // spacing: distance to the nearest bonded neighbour; the drawn members of a colony shrink to fit it.
        public static CellBody Of(in Cell c, float spacing = float.PositiveInfinity)
        {
            Proportions(c.Genes, out float length, out float width, out float side, out float bond);
            return Of(c, spacing, length, width, side, bond);
        }
        // Proportions follow from the genes alone, so callers may keep them for the life of a cell.
        internal static CellBody Of(in Cell c, float spacing, float length, float width, float side, float bond)
        {
            float scale = c.Genes.Size * (.55f + .45f * Math.Max(0, Math.Min(1, c.Growth)));
            if (!float.IsPositiveInfinity(spacing)) {
                // Same rule as OrganismRenderer.BodySize.
                scale = Math.Min(scale, Math.Max(.12f * scale, spacing * .92f / (1.12f * bond)));
            }
            length *= scale; width *= scale; side *= scale;
            float cos = (float)Math.Cos(c.Heading), sin = (float)Math.Sin(c.Heading), segment = Math.Abs(length - width);
            float extent = Math.Max(length, width) + side;
            return length >= width ? new CellBody(-sin * side, cos * side, cos * segment, sin * segment, width, extent)
                : new CellBody(-sin * side, cos * side, -sin * segment, cos * segment, length, extent);
        }
        // Half-length, half-width and sideways shift of the membrane at unit size.
        // The factors cover contours that reach beyond the nominal width: lobes, bends and coils.
        internal static void Proportions(in Genome g, out float length, out float width, out float side, out float bond)
        {
            var shape = CellShape.Of(g);
            float stretch = 1, breadth = 1, shift = 0, arc = .28f; bond = Math.Max(shape.Length, shape.Width);
            switch (shape.Family) {
                case MorphologyFamily.Amoeba: stretch = 1.33f; breadth = 1.2f; break;
                case MorphologyFamily.Ciliate: breadth = 1.07f; break;
                case MorphologyFamily.Rod: breadth = 1.02f; arc = .5f; break;
                case MorphologyFamily.CurvedRod: breadth = 1.15f; shift = .5f; break;
                case MorphologyFamily.Spiral: breadth = 1.5f; arc = .4f; break;
                case MorphologyFamily.Diatom: breadth = 1.05f; break;
            }
            // The arc is centred on the cell, so half of its depth lies on either side. Slender bodies leave the capsule soonest.
            length = .5f * shape.Length * stretch; width = .5f * shape.Width * breadth + arc * Math.Abs(shape.Bend); side = .5f * shape.Width * shift;
        }
        // Extent of a solitary cell at full growth.
        public static float AdultExtent(in Genome g)
        {
            Proportions(g, out float length, out float width, out float side, out _);
            return (Math.Max(length, width) + side) * g.Size;
        }
        // Free distance between two outlines; negative when they overlap. The normal points from b to a.
        public static float Gap(in CellBody a, in CellBody b, float dx, float dz, out float nx, out float nz)
        {
            dx += a.OffsetX - b.OffsetX; dz += a.OffsetZ - b.OffsetZ;
            // Closest points of the segments d + s*a and t*b, with s and t in [-1, 1].
            float aa = a.AxisX * a.AxisX + a.AxisZ * a.AxisZ, bb = b.AxisX * b.AxisX + b.AxisZ * b.AxisZ;
            float ab = a.AxisX * b.AxisX + a.AxisZ * b.AxisZ, ad = a.AxisX * dx + a.AxisZ * dz, bd = b.AxisX * dx + b.AxisZ * dz;
            float denominator = aa * bb - ab * ab;
            float s = denominator > 1e-7f ? Clamp((ab * bd - ad * bb) / denominator) : 0;
            float t = bb > 1e-7f ? Clamp((ab * s + bd) / bb) : 0;
            s = aa > 1e-7f ? Clamp((ab * t - ad) / aa) : 0;
            nx = dx + s * a.AxisX - t * b.AxisX; nz = dz + s * a.AxisZ - t * b.AxisZ;
            float distance = (float)Math.Sqrt(nx * nx + nz * nz), gap = distance - a.Radius - b.Radius;
            if (distance < 1e-4f) {
                // Crossed axes have no closest direction: part along the line between the centres.
                nx = dx; nz = dz; distance = (float)Math.Sqrt(nx * nx + nz * nz);
                if (distance < 1e-4f) { nx = nz = 0; return gap; }
            }
            nx /= distance; nz /= distance;
            return gap;
        }
        // Point of cell a that faces cell b most closely, relative to the position of a.
        public static void ContactPoint(in Cell a, in Cell b, float world, out float x, out float z)
        {
            var body = Of(a);
            Gap(body, Of(b), Observation.PeriodicDelta(a.X - b.X, world), Observation.PeriodicDelta(a.Z - b.Z, world), out float nx, out float nz);
            float end = nx * body.AxisX + nz * body.AxisZ > 0 ? -1 : 1;
            x = body.OffsetX + end * body.AxisX - nx * body.Radius; z = body.OffsetZ + end * body.AxisZ - nz * body.Radius;
        }
        // Bodies are solid, so adhesion reaches a little beyond the membrane.
        public static float TouchGap(in Genome a, in Genome b) => .05f * (a.Size + b.Size);
        // A bite needs real contact. A longer reach makes hunting noticeably easier: .05 nearly doubled predation.
        public static float BiteGap(in Genome a, in Genome b) => .002f * (a.Size + b.Size);
        static float Clamp(float x) => Math.Max(-1, Math.Min(1, x));
    }

    internal sealed partial class ColonySystem
    {
        const int SeparationPasses = 8, PlacementRounds = 8;
        const float SearchMargin = .2f, BirthClearance = .02f, Slop = .0005f;
        struct KnownShape { public int Id; public float Length, Width, Side, Bond, AdultExtent; }
        readonly KnownShape[] shapes; // Genes never change during a life; the ID detects cells that moved in the array.
        readonly CellBody[] bodies;
        readonly float[] bodyX, bodyZ, shiftX, shiftZ, mass, spacing, centerX, centerZ;
        readonly int[] sockets, movedPass; // movedPass: one past the last pass that shifted an organism.
        readonly int[][] found = NewPairLists();
        readonly int[] foundCount = new int[Workers.Parts];
        Action<int, int, int> findPairs;
        float pairMargin, pairWorld;
        static int[][] NewPairLists()
        {
            var lists = new int[Workers.Parts][];
            for (int i = 0; i < lists.Length; i++) lists[i] = new int[256];
            return lists;
        }
        int occupied, settled; // Bodies recorded this tick, including newborns, and those present before births.
        // Longest body in the world: keeps neighbour searches as short as the actual population allows.
        public float LargestExtent { get; private set; }
        bool occupancyReady;

        void MeasureBodies(Cell[] cells, int count)
        {
            LargestExtent = 0;
            for (int i = 0; i < count; i++) {
                ref var known = ref shapes[i];
                if (known.Id != cells[i].Id) {
                    known.Id = cells[i].Id;
                    CellBody.Proportions(cells[i].Genes, out known.Length, out known.Width, out known.Side, out known.Bond);
                    known.AdultExtent = (Math.Max(known.Length, known.Width) + known.Side) * cells[i].Genes.Size;
                }
                LargestExtent = Math.Max(LargestExtent, known.AdultExtent);
                spacing[i] = float.PositiveInfinity;
                if (parent[i] < 0) continue;
                float distance = BondLength(cells[i].Genes, cells[parent[i]].Genes); // Parents always come first.
                spacing[i] = distance; spacing[parent[i]] = Math.Min(spacing[parent[i]], distance);
            }
        }
        public CellBody Body(Cell[] cells, int i)
        {
            ref readonly var s = ref shapes[i];
            return s.Id == cells[i].Id ? CellBody.Of(cells[i], spacing[i], s.Length, s.Width, s.Side, s.Bond) : CellBody.Of(cells[i], spacing[i]);
        }
        public float Gap(Cell[] cells, int i, int j, float world) => CellBody.Gap(Body(cells, i), Body(cells, j),
            Delta(cells[i].X - cells[j].X, world), Delta(cells[i].Z - cells[j].Z, world), out _, out _);
        public bool Touching(Cell[] cells, int i, int j, float world) =>
            Gap(cells, i, j, world) <= CellBody.TouchGap(cells[i].Genes, cells[j].Genes);
        public bool Biting(Cell[] cells, int i, int j, float world) =>
            Gap(cells, i, j, world) <= CellBody.BiteGap(cells[i].Genes, cells[j].Genes);
        // Adult bodies are the largest a cell can get, so this rejects distant pairs without building outlines.
        public bool MayBite(Cell[] cells, int i, int j, float distanceSquared)
        {
            float reach = shapes[i].AdultExtent + shapes[j].AdultExtent + CellBody.BiteGap(cells[i].Genes, cells[j].Genes) + .001f;
            return distanceSquared <= reach * reach;
        }
        // Centres further apart than this cannot touch. No body in the world is longer than the largest one,
        // and .2 covers the touch distance of the two biggest possible cells.
        public float TouchReach(in Genome g) => CellBody.AdultExtent(g) + LargestExtent + .2f;

        // Solid contacts between different organisms. An organism moves as a whole, so bonds keep their layout.
        // Only the approach speed is removed: cells slide along each other and never bounce.
        public void Separate(Cell[] cells, int count, SimulationConfig cfg)
        {
            // Movement never outruns this limit; an older deep overlap dissolves over several ticks instead of jumping.
            float fastest = 0;
            for (int i = 0; i < count; i++)
                fastest = Math.Max(fastest, cells[i].VelocityX * cells[i].VelocityX + cells[i].VelocityZ * cells[i].VelocityZ);
            Resolve(cells, count, cfg.WorldSize, .05f + (float)Math.Sqrt(fastest) * cfg.StepSeconds);
        }
        // Newly placed cells must not wait: repeat with fresh neighbours until everybody has room.
        public void MakeRoom(Cell[] cells, int count, SimulationConfig cfg)
        {
            for (int round = 0; round < PlacementRounds && Resolve(cells, count, cfg.WorldSize, SearchMargin); round++) { }
        }
        // Returns whether any overlap had to be corrected.
        bool Resolve(Cell[] cells, int count, float world, float limit)
        {
            float margin = Math.Max(SearchMargin, 2 * limit);
            Array.Clear(mass, 0, count); Array.Clear(shiftX, 0, count); Array.Clear(shiftZ, 0, count);
            Array.Clear(centerX, 0, count); Array.Clear(centerZ, 0, count);
            for (int i = 0; i < count; i++) {
                bodies[i] = Body(cells, i); sockets[i] = Sockets(cells[i]); bodyX[i] = cells[i].X; bodyZ[i] = cells[i].Z;
                int r = root[i]; float weight = cells[i].Genes.Size; mass[r] += weight;
                // Centre of the organism relative to its root cell; roots always come first.
                centerX[r] += weight * Delta(bodyX[i] - bodyX[r], world); centerZ[r] += weight * Delta(bodyZ[i] - bodyZ[r], world);
            }
            occupied = settled = count; grid.Build(bodyX, bodyZ, count);
            // Each part lists the pairs of its own cells; joined in order they equal one single list.
            pairMargin = margin; pairWorld = world; Workers.Run(count, findPairs ??= FindPairs);
            int pairCount = foundCount[0], parts = Workers.Shares(count) ? Workers.Parts : 1;
            for (int p = 1; p < parts; p++) {
                while (pairCount + foundCount[p] > found[0].Length) Array.Resize(ref found[0], found[0].Length * 2);
                Array.Copy(found[p], 0, found[0], pairCount, foundCount[p]); pairCount += foundCount[p];
            }
            int[] pairs = found[0];
            bool corrected = false;
            Array.Clear(movedPass, 0, count);
            for (int pass = 0; pass < SeparationPasses; pass++) {
                bool moved = false;
                for (int n = 0; n < pairCount; n += 2) {
                    int i = pairs[n], j = pairs[n + 1], a = root[i], b = root[j];
                    // Nothing moved since this pair was last found apart.
                    if (pass > 0 && movedPass[a] < pass && movedPass[b] < pass) continue;
                    float dx = Delta(bodyX[i] + shiftX[a] - bodyX[j] - shiftX[b], world);
                    float dz = Delta(bodyZ[i] + shiftZ[a] - bodyZ[j] - shiftZ[b], world);
                    float apart = bodies[i].Extent + bodies[j].Extent + .001f;
                    if (dx * dx + dz * dz > apart * apart) continue;
                    float gap = CellBody.Gap(bodies[i], bodies[j], dx, dz, out float nx, out float nz);
                    if (gap >= 0) continue;
                    movedPass[a] = movedPass[b] = pass + 1;
                    if (pass >= SeparationPasses / 2 && size[a] + size[b] > 2) {
                        // Branched colonies can interlock so that single contacts cancel out: part the organisms as wholes.
                        float cx = Delta(bodyX[a] + shiftX[a] - bodyX[b] - shiftX[b], world) + centerX[a] / mass[a] - centerX[b] / mass[b];
                        float cz = Delta(bodyZ[a] + shiftZ[a] - bodyZ[b] - shiftZ[b], world) + centerZ[a] / mass[a] - centerZ[b] / mass[b];
                        float length = (float)Math.Sqrt(cx * cx + cz * cz);
                        if (length > 1e-4f) { nx = cx / length; nz = cz / length; }
                    }
                    if (nx == 0 && nz == 0) { nx = (float)Math.Cos(cells[i].Id); nz = (float)Math.Sin(cells[i].Id); }
                    float share = mass[b] / (mass[a] + mass[b]);
                    Shift(a, -gap * share * nx, -gap * share * nz, limit);
                    Shift(b, gap * (1 - share) * nx, gap * (1 - share) * nz, limit);
                    float approach = (cells[a].VelocityX - cells[b].VelocityX) * nx + (cells[a].VelocityZ - cells[b].VelocityZ) * nz;
                    if (approach < 0) {
                        cells[a].VelocityX -= approach * share * nx; cells[a].VelocityZ -= approach * share * nz;
                        cells[b].VelocityX += approach * (1 - share) * nx; cells[b].VelocityZ += approach * (1 - share) * nz;
                    }
                    moved |= gap < -Slop;
                }
                if (!moved) break;
                corrected = true;
            }
            for (int i = 0; i < count; i++) {
                int r = root[i];
                cells[i].VelocityX = cells[r].VelocityX; cells[i].VelocityZ = cells[r].VelocityZ;
                if (shiftX[r] == 0 && shiftZ[r] == 0) continue;
                cells[i].X = bodyX[i] = Wrap(bodyX[i] + shiftX[r], world);
                cells[i].Z = bodyZ[i] = Wrap(bodyZ[i] + shiftZ[r], world);
            }
            occupancyReady = false;
            return corrected;
        }
        void FindPairs(int part, int from, int to)
        {
            float largest = LargestExtent, margin = pairMargin, world = pairWorld;
            int[] pairs = found[part]; int pairCount = 0;
            for (int i = from; i < to; i++) {
                float x = bodyX[i], z = bodyZ[i], extent = bodies[i].Extent + margin, widest = extent + largest;
                float limitSquared = widest * widest;
                var near = grid.Around(x, z, widest);
                while (near.NextTile(out int slot, out int end)) for (; slot < end; slot++) {
                    int j = grid.Items[slot];
                    if (j >= i) break; // Every tile lists its cells in ascending order.
                    float dx = Delta(x - grid.X[slot], world), dz = Delta(z - grid.Z[slot], world), d2 = dx * dx + dz * dz;
                    if (d2 > limitSquared || root[i] == root[j]) continue;
                    float reach = extent + bodies[j].Extent;
                    if (d2 > reach * reach) continue;
                    if (pairCount + 2 > pairs.Length) { Array.Resize(ref pairs, pairs.Length * 2); found[part] = pairs; }
                    pairs[pairCount++] = i; pairs[pairCount++] = j;
                }
            }
            foundCount[part] = pairCount;
        }
        void Shift(int organism, float x, float z, float limit)
        {
            x += shiftX[organism]; z += shiftZ[organism];
            float length = (float)Math.Sqrt(x * x + z * z), scale = length > limit ? limit / length : 1;
            shiftX[organism] = x * scale; shiftZ[organism] = z * scale;
        }

        // Finds open water beside the parent for a detached newborn, preferring the way it faces.
        // Uses bodies recorded by Separate this tick, so deaths and compaction during births do not matter.
        // An adhesive newborn that its own parent cannot hold looks first for a colony member with a free socket.
        public bool TryPlaceNewborn(in Cell parentCell, int parentIndex, ref Cell child, float extraGap, float world)
        {
            bool joining = extraGap == 0 && child.Genes.Adhesion >= .35f && size[root[parentIndex]] > 1
                && size[root[parentIndex]] < limits[root[parentIndex]];
            return joining && TryPlaceNewborn(parentCell, parentIndex, ref child, extraGap, world, true)
                || TryPlaceNewborn(parentCell, parentIndex, ref child, extraGap, world, false);
        }
        bool TryPlaceNewborn(in Cell parentCell, int parentIndex, ref Cell child, float extraGap, float world, bool besideSocket)
        {
            if (!occupancyReady) { IndexBodies(world); occupancyReady = true; }
            var own = bodies[parentIndex]; var body = CellBody.Of(child);
            for (int n = 0; n < 16; n++) {
                double angle = child.Heading + (n % 2 == 0 ? n / 2 : -(n + 1) / 2) * Math.PI / 8;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), distance = own.Radius + body.Radius;
                for (int step = 0; step < 16; step++) {
                    float missing = BirthClearance + extraGap - CellBody.Gap(body, own, cos * distance, sin * distance, out _, out _);
                    if (missing <= 0) break;
                    distance += missing + .001f;
                }
                // Members of the parent's colony may stand further out, so look for the edge of the colony too.
                for (int step = 0; step < (besideSocket ? 12 : 1); step++, distance += .08f) {
                    float x = Wrap(parentCell.X + cos * distance, world), z = Wrap(parentCell.Z + sin * distance, world);
                    if (!IsFree(body, x, z, world, besideSocket ? root[parentIndex] : -1, CellBody.TouchGap(child.Genes, child.Genes))) continue;
                    child.X = x; child.Z = z;
                    LargestExtent = Math.Max(LargestExtent, body.Extent);
                    bodies[occupied] = body; bodyX[occupied] = x; bodyZ[occupied] = z;
                    IndexBody(occupied++, world);
                    return true;
                }
            }
            return false;
        }
        // With an organism given, the place must also touch one of its cells that can still accept a bond.
        bool IsFree(in CellBody body, float x, float z, float world, int organism, float touch)
        {
            bool socket = organism < 0;
            var near = new Neighbourhood(this, x, z, body.Extent + LargestExtent + .2f, world);
            while (near.Next(out int j)) {
                float gap = CellBody.Gap(body, bodies[j], Delta(x - bodyX[j], world), Delta(z - bodyZ[j], world), out _, out _);
                if (gap < 0) return false;
                socket |= j < settled && root[j] == organism && children[j] < sockets[j] && gap <= touch;
            }
            return socket;
        }
        void IndexBodies(float world)
        {
            for (int i = 0; i < heads.Length; i++) heads[i] = -1;
            for (int i = occupied - 1; i >= 0; i--) IndexBody(i, world);
        }
        void IndexBody(int i, float world)
        {
            float width = world / contactGrid;
            int tile = Bucket(bodyZ[i], width) * contactGrid + Bucket(bodyX[i], width);
            next[i] = heads[tile]; heads[tile] = i;
        }
        struct Neighbourhood
        {
            readonly ColonySystem owner;
            readonly int x, z, radius, span;
            int tile, candidate;
            public Neighbourhood(ColonySystem owner, float px, float pz, float distance, float world)
            {
                this.owner = owner; float width = world / owner.contactGrid;
                x = owner.Bucket(px, width); z = owner.Bucket(pz, width);
                radius = (int)Math.Ceiling(distance / width); span = Math.Min(owner.contactGrid, radius * 2 + 1);
                tile = 0; candidate = -1;
            }
            public bool Next(out int result)
            {
                int grid = owner.contactGrid;
                while (candidate < 0 && tile < span * span) {
                    int tx = ((x - radius + tile % span) % grid + grid) % grid, tz = ((z - radius + tile / span) % grid + grid) % grid;
                    candidate = owner.heads[tz * grid + tx]; tile++;
                }
                result = candidate;
                if (candidate < 0) return false;
                candidate = owner.next[candidate]; return true;
            }
        }
    }
}

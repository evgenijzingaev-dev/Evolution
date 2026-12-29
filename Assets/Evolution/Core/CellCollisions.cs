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
        public static CellBody Of(Cell c, float spacing = float.PositiveInfinity)
        {
            Proportions(c.Genes, out float length, out float width, out float side);
            float scale = c.Genes.Size * (.55f + .45f * Math.Max(0, Math.Min(1, c.Growth)));
            if (!float.IsPositiveInfinity(spacing)) {
                // Same rule as OrganismRenderer.BodySize.
                var shape = CellShape.Of(c.Genes);
                scale = Math.Min(scale, Math.Max(.12f * scale, spacing * .92f / (1.12f * Math.Max(shape.Length, shape.Width))));
            }
            length *= scale; width *= scale; side *= scale;
            float cos = (float)Math.Cos(c.Heading), sin = (float)Math.Sin(c.Heading), segment = Math.Abs(length - width);
            float extent = Math.Max(length, width) + side;
            return length >= width ? new CellBody(-sin * side, cos * side, cos * segment, sin * segment, width, extent)
                : new CellBody(-sin * side, cos * side, -sin * segment, cos * segment, length, extent);
        }
        // Half-length, half-width and sideways shift of the membrane at unit size.
        // The factors cover contours that reach beyond the nominal width: lobes, bends and coils.
        static void Proportions(Genome g, out float length, out float width, out float side)
        {
            var shape = CellShape.Of(g);
            float breadth = 1, shift = 0;
            switch (shape.Family) {
                case MorphologyFamily.Amoeba: breadth = 1.22f; break;
                case MorphologyFamily.Ciliate: breadth = 1.13f; break;
                case MorphologyFamily.CurvedRod: breadth = 1.15f; shift = .66f; break;
                case MorphologyFamily.Spiral: breadth = 1.45f; break;
                case MorphologyFamily.Diatom: breadth = 1.05f; break;
            }
            length = .5f * shape.Length; width = .5f * shape.Width * breadth; side = .5f * shape.Width * shift;
        }
        // Extent of a solitary cell at full growth.
        public static float AdultExtent(Genome g)
        {
            Proportions(g, out float length, out float width, out float side);
            return (Math.Max(length, width) + side) * g.Size;
        }
        // Free distance between two outlines; negative when they overlap. The normal points from b to a.
        internal static float Gap(CellBody a, CellBody b, float dx, float dz, out float nx, out float nz)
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
        // Bodies are solid, so adhesion reaches a little beyond the membrane.
        public static float TouchGap(Genome a, Genome b) => .05f * (a.Size + b.Size);
        // A bite needs real contact. A longer reach makes hunting noticeably easier: .05 nearly doubled predation.
        public static float BiteGap(Genome a, Genome b) => .002f * (a.Size + b.Size);
        static float Clamp(float x) => Math.Max(-1, Math.Min(1, x));
    }

    internal sealed partial class ColonySystem
    {
        const int SeparationPasses = 8, PlacementRounds = 8;
        const float SearchMargin = .2f, BirthClearance = .02f, Slop = .0005f;
        readonly CellBody[] bodies;
        readonly float[] bodyX, bodyZ, shiftX, shiftZ, mass, spacing, centerX, centerZ;
        readonly int[] sockets;
        int[] pairs = new int[256];
        int occupied, settled; // Bodies recorded this tick, including newborns, and those present before births.
        // Longest body in the world: keeps neighbour searches as short as the actual population allows.
        public float LargestExtent { get; private set; }
        bool occupancyReady;

        void MeasureBodies(Cell[] cells, int count)
        {
            LargestExtent = 0;
            for (int i = 0; i < count; i++) {
                LargestExtent = Math.Max(LargestExtent, CellBody.AdultExtent(cells[i].Genes));
                spacing[i] = float.PositiveInfinity;
                if (parent[i] < 0) continue;
                float distance = BondLength(cells[i].Genes, cells[parent[i]].Genes); // Parents always come first.
                spacing[i] = distance; spacing[parent[i]] = Math.Min(spacing[parent[i]], distance);
            }
        }
        public CellBody Body(Cell[] cells, int i) => CellBody.Of(cells[i], spacing[i]);
        public float Gap(Cell[] cells, int i, int j, float world) => CellBody.Gap(Body(cells, i), Body(cells, j),
            Delta(cells[i].X - cells[j].X, world), Delta(cells[i].Z - cells[j].Z, world), out _, out _);
        public bool Touching(Cell[] cells, int i, int j, float world) =>
            Gap(cells, i, j, world) <= CellBody.TouchGap(cells[i].Genes, cells[j].Genes);
        public bool Biting(Cell[] cells, int i, int j, float world) =>
            Gap(cells, i, j, world) <= CellBody.BiteGap(cells[i].Genes, cells[j].Genes);
        // Centres further apart than this cannot touch. No body in the world is longer than the largest one,
        // and .2 covers the touch distance of the two biggest possible cells.
        public float TouchReach(Genome g) => CellBody.AdultExtent(g) + LargestExtent + .2f;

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
            float largest = LargestExtent, margin = Math.Max(SearchMargin, 2 * limit);
            Array.Clear(mass, 0, count); Array.Clear(shiftX, 0, count); Array.Clear(shiftZ, 0, count);
            Array.Clear(centerX, 0, count); Array.Clear(centerZ, 0, count);
            for (int i = 0; i < count; i++) {
                bodies[i] = Body(cells, i); sockets[i] = Sockets(cells[i]); bodyX[i] = cells[i].X; bodyZ[i] = cells[i].Z;
                int r = root[i]; float weight = cells[i].Genes.Size; mass[r] += weight;
                // Centre of the organism relative to its root cell; roots always come first.
                centerX[r] += weight * Delta(bodyX[i] - bodyX[r], world); centerZ[r] += weight * Delta(bodyZ[i] - bodyZ[r], world);
            }
            occupied = settled = count; IndexBodies(world);
            int pairCount = 0;
            for (int i = 1; i < count; i++) {
                var near = new Neighbourhood(this, bodyX[i], bodyZ[i], bodies[i].Extent + largest + margin, world);
                while (near.Next(out int j)) {
                    if (j >= i || root[i] == root[j]) continue;
                    float dx = Delta(bodyX[i] - bodyX[j], world), dz = Delta(bodyZ[i] - bodyZ[j], world);
                    float reach = bodies[i].Extent + bodies[j].Extent + margin;
                    if (dx * dx + dz * dz > reach * reach) continue;
                    if (pairCount + 2 > pairs.Length) Array.Resize(ref pairs, pairs.Length * 2);
                    pairs[pairCount++] = i; pairs[pairCount++] = j;
                }
            }
            bool corrected = false;
            for (int pass = 0; pass < SeparationPasses; pass++) {
                bool moved = false;
                for (int n = 0; n < pairCount; n += 2) {
                    int i = pairs[n], j = pairs[n + 1], a = root[i], b = root[j];
                    float dx = Delta(bodyX[i] + shiftX[a] - bodyX[j] - shiftX[b], world);
                    float dz = Delta(bodyZ[i] + shiftZ[a] - bodyZ[j] - shiftZ[b], world);
                    float gap = CellBody.Gap(bodies[i], bodies[j], dx, dz, out float nx, out float nz);
                    if (gap >= 0) continue;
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
        void Shift(int organism, float x, float z, float limit)
        {
            x += shiftX[organism]; z += shiftZ[organism];
            float length = (float)Math.Sqrt(x * x + z * z), scale = length > limit ? limit / length : 1;
            shiftX[organism] = x * scale; shiftZ[organism] = z * scale;
        }

        // Finds open water beside the parent for a detached newborn, preferring the way it faces.
        // Uses bodies recorded by Separate this tick, so deaths and compaction during births do not matter.
        // An adhesive newborn that its own parent cannot hold looks first for a colony member with a free socket.
        public bool TryPlaceNewborn(Cell parentCell, int parentIndex, ref Cell child, float extraGap, float world)
        {
            bool joining = extraGap == 0 && child.Genes.Adhesion >= .35f && size[root[parentIndex]] > 1
                && size[root[parentIndex]] < limits[root[parentIndex]];
            return joining && TryPlaceNewborn(parentCell, parentIndex, ref child, extraGap, world, true)
                || TryPlaceNewborn(parentCell, parentIndex, ref child, extraGap, world, false);
        }
        bool TryPlaceNewborn(Cell parentCell, int parentIndex, ref Cell child, float extraGap, float world, bool besideSocket)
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
        bool IsFree(CellBody body, float x, float z, float world, int organism, float touch)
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

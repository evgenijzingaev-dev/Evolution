using System;
using Evolution.Core;

namespace Evolution.Presentation
{
    public sealed class MorphologyMesh
    {
        const float Pi = (float)Math.PI;
        const float Tau = 2 * Pi;
        readonly int rows, columns;
        public readonly MorphologyPoint[] Vertices;
        public readonly int[] Triangles;

        internal MorphologyMesh(MorphologyPoint[] vertices, int[] triangles, int rows, int columns)
        {
            Vertices = vertices;
            Triangles = triangles;
            this.rows = rows;
            this.columns = columns;
        }

        // Deform the cached triangle vertices before interpolating, in the same order as the GPU.
        public MorphologyPoint SampleSurface(float polar, float azimuth, MembraneDeformation deformation = default)
        {
            if (polar <= 0) return deformation.Apply(Vertices[0]);
            if (polar >= Pi) return deformation.Apply(Vertices[Vertices.Length - 1]);

            float row = polar / Pi * rows;
            float wrapped = azimuth / Tau;
            float column = (wrapped - (float)Math.Floor(wrapped)) * columns;
            int rowIndex = Math.Min((int)row, rows - 1), columnIndex = Math.Min((int)column, columns - 1);
            int nextColumn = (columnIndex + 1) % columns;
            float u = row - rowIndex, v = column - columnIndex;

            if (rowIndex == 0)
                return Blend(deformation.Apply(Vertices[0]), 1 - u,
                    deformation.Apply(Vertices[1 + columnIndex]), u * (1 - v),
                    deformation.Apply(Vertices[1 + nextColumn]), u * v);

            int ring = 1 + (rowIndex - 1) * columns;
            var a = deformation.Apply(Vertices[ring + columnIndex]);
            if (rowIndex == rows - 1)
                return Blend(a, (1 - u) * (1 - v),
                    deformation.Apply(Vertices[ring + nextColumn]), (1 - u) * v,
                    deformation.Apply(Vertices[Vertices.Length - 1]), u);

            var c = deformation.Apply(Vertices[ring + columns + nextColumn]);
            return u >= v
                ? Blend(a, 1 - u, deformation.Apply(Vertices[ring + columns + columnIndex]), u - v, c, v)
                : Blend(a, 1 - v, c, u, deformation.Apply(Vertices[ring + nextColumn]), v - u);
        }

        static MorphologyPoint Blend(MorphologyPoint a, float wa, MorphologyPoint b, float wb, MorphologyPoint c, float wc)
            => new MorphologyPoint(a.X * wa + b.X * wb + c.X * wc, a.Y * wa + b.Y * wb + c.Y * wc, a.Z * wa + b.Z * wb + c.Z * wc);
    }

    // Matches PulsePoint in CellMembrane.shader.
    public readonly struct MembraneDeformation
    {
        readonly float phase, amplitude, pinch, taper, arc, shift, drive, turn, angle, rollAxis;
        readonly bool rolls;

        // Taper and arc are given per unit of the resting mesh: width grows by taper * x, the axis moves by shift - arc * x * x.
        public MembraneDeformation(float phase, float amplitude, float pinch, float taper = 0, float arc = 0, float shift = 0,
            float drive = 0, float turn = 0, float angle = 0, float rollAxis = 0, bool rolls = false)
        {
            this.phase = phase; this.amplitude = amplitude; this.pinch = pinch;
            this.taper = taper; this.arc = arc; this.shift = shift;
            this.drive = drive; this.turn = turn; this.angle = angle; this.rollAxis = rollAxis; this.rolls = rolls;
        }

        public MorphologyPoint Apply(MorphologyPoint point)
        {
            if (rolls) {
                // A corkscrew turns about its own axis, so its windings travel along the body.
                float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle), y = point.Y - rollAxis;
                point = new MorphologyPoint(point.X, rollAxis + y * cos - point.Z * sin, y * sin + point.Z * cos);
            }
            if (amplitude > 0) point = Crawl(point);
            float waist = pinch > 0 ? 1 - pinch * (float)Math.Exp(-point.X * point.X * 64) : 1;
            float x = point.X, wide = waist * (1 + taper * x);
            return new MorphologyPoint(x, point.Y * wide, point.Z * wide + shift - arc * x * x);
        }

        // An amoeba stretches along its way. Pseudopods are born at the front, one side after the other. Each holds on
        // while the body flows past, so it slides to the rear and is drawn in there. The tail follows with a delay.
        MorphologyPoint Crawl(MorphologyPoint p)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            float u = p.X * cos + p.Z * sin, v = p.Z * cos - p.X * sin;
            float across = (float)Math.Sqrt(u * u + v * v), su = across > .001f ? u / across : 1, sv = across > .001f ? v / across : 0;
            float equator = across * across / Math.Max(.000001f, across * across + p.Y * p.Y);
            float effort = .5f + .5f * drive, back = Smooth(.3f - u / .8f), y = p.Y;
            v *= (1 - .18f * effort) * (1 - .30f * effort * back) * (1 + .05f * (float)Math.Sin(phase * .3f - u * 7));
            u *= 1 + .30f * effort;
            for (int i = 0; i < 4; i++) {
                // The phase wraps after twenty turns, which is two whole rounds here.
                float t = phase * .1f / (2 * (float)Math.PI) + i * .25f; t -= (float)Math.Floor(t);
                float flank = i % 2 == 0 ? 1 : -1, way = flank * (.12f + 2.1f * t);
                float cw = (float)Math.Cos(way), sw = (float)Math.Sin(way);
                float grown = (float)Math.Sin(Math.PI * Math.Sqrt(t)), tip = Math.Max(0, (su * cw + sv * sw - .74f) / .26f);
                float finger = tip * tip * (2 - tip) * equator; // A round tip on a broad foot.
                float length = amplitude * (.5f + drive) * grown * (1 + .6f * turn * flank);
                u += cw * length * finger; v += sw * length * finger; y *= 1 - .25f * finger * grown;
            }
            float late = rollAxis * back, cl = (float)Math.Cos(late), sl = (float)Math.Sin(late);
            float bentU = u * cl - v * sl, bentV = u * sl + v * cl;
            return new MorphologyPoint(bentU * cos - bentV * sin, y, bentU * sin + bentV * cos);
        }

        static float Smooth(float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }
    }

    public static partial class CellMorphology
    {
        const float Pi = (float)Math.PI;
        const float Tau = 2 * Pi;

        static int PolarSegments(MorphologyFamily family, bool detailed)
            => (family == MorphologyFamily.Spiral ? 36 : family == MorphologyFamily.Amoeba ? 20 : 14) * (detailed ? 2 : 1);

        static int AzimuthSegments(MorphologyFamily family, bool detailed)
            => (family == MorphologyFamily.Spiral ? 14 : family == MorphologyFamily.Amoeba ? 28 : 20) * (detailed ? 2 : 1);

        // Polar runs from +X to -X. Increasing azimuth rotates +Y toward +Z.
        public static MorphologyPoint SampleSurface(MorphologyDescriptor descriptor, float polar, float azimuth)
        {
            float t = polar <= 0 ? 1 : polar >= Pi ? -1 : (float)Math.Cos(polar);
            if (descriptor.Family == MorphologyFamily.Spiral) return SpiralSurface(descriptor, polar, azimuth);
            float radius = (float)Math.Sqrt(Math.Max(0, 1 - t * t));
            float vertical = (float)Math.Cos(azimuth);
            float horizontal = (float)Math.Sin(azimuth);
            float x = t, offsetY = 0, offsetZ = 0, height = 1, width = 1;

            switch (descriptor.Family) {
                case MorphologyFamily.Amoeba:
                    // An uneven cell body with several broad, tapered pseudopods.
                    // The protrusions are part of the closed skin, not detached decorative meshes.
                    // Whole angular harmonics keep the membrane continuous where the last sector meets the first.
                    float asymmetry = 1 + .075f * (float)Math.Sin(2 * azimuth + .5f + 1.1f * t)
                        + .052f * (float)Math.Cos(3 * azimuth - 1.2f * t);
                    float pseudopods = PseudopodExtension(descriptor, polar, azimuth);
                    float stretch = asymmetry + pseudopods;
                    // The polar caps are single shared vertices. Fade axial deformation to
                    // zero there, while retaining the full radial extension of each pseudopod.
                    x *= 1 + (stretch - 1) * radius;
                    radius *= stretch;
                    break;
                case MorphologyFamily.Ciliate:
                    width = 1.07f - .29f * t;
                    height = 1 - .16f * t;
                    offsetZ = .31f * (1 - t * t) * (t + .13f);
                    break;
                case MorphologyFamily.Flagellate:
                    width = 1 + .38f * t;
                    height = 1 + .29f * t;
                    radius *= .94f + .06f * t * t;
                    break;
                case MorphologyFamily.Rod:
                    // Match the axial depth of each rounded pole to the radius of the wall.
                    float capDepth = (descriptor.Height + descriptor.Width) * .25f;
                    float distanceFromPole = (1 - Math.Abs(t)) * descriptor.Length * .5f;
                    float cap = Math.Max(0, 1 - distanceFromPole / capDepth);
                    radius = (float)Math.Sqrt(1 - cap * cap);
                    break;
                case MorphologyFamily.CurvedRod:
                    // Keep the inside edge of the crescent open and taper its forward arm.
                    radius = .76f * CapsuleRadius(t, 5) * (1 - .22f * t);
                    offsetZ = CurvedRodArc * descriptor.Bend * (1 - t * t) * (1 + .18f * t);
                    offsetY = .08f * descriptor.Detail * t * (1 - t * t);
                    height = 1 - .10f * t;
                    width = 1 - .12f * t;
                    break;
                case MorphologyFamily.Diatom:
                    // Broad valves and a low girdle define the lanceolate shell at either resolution.
                    // Fine striae and pores are resolved in the material.
                    radius = CapsuleRadius(t, 4);
                    float middle = 1 - t * t;
                    float side = horizontal * horizontal;
                    float shoulders = 4 * side * vertical * vertical;
                    float valveBevel = (.13f + .24f * descriptor.Protrusion) * shoulders;
                    float girdle = .22f * descriptor.Protrusion * side * side * side;
                    radius *= 1 + middle * (valveBevel + girdle);
                    width = .78f + .22f * middle;
                    height = .72f + .28f * middle;
                    break;
            }

            return new MorphologyPoint(x * descriptor.Length * .5f,
                (offsetY + radius * vertical * height) * descriptor.Height * .5f,
                (offsetZ + radius * horizontal * width) * descriptor.Width * .5f);
        }

        internal static float SpiralLift(MorphologyDescriptor descriptor) => .90f * descriptor.Bend * descriptor.Height * .5f;

        // Rings stand across the corkscrew centerline. Rings across the X axis would
        // flatten the steep parts of each turn into a ribbon.
        static MorphologyPoint SpiralSurface(MorphologyDescriptor descriptor, float polar, float azimuth)
        {
            const double Twist = 9.8;
            // Share of the polar range that rounds off each tip. The rest is spaced evenly along
            // the length so the middle turns receive the same resolution as the outer ones.
            const double Cap = 1 / 9d;
            double lift = SpiralLift(descriptor);
            double sway = 1.02 * descriptor.Bend * descriptor.Width * .5;
            // Keep the membrane thinner than the excursion of the centerline so
            // the three corkscrew turns remain visible in the full silhouette.
            const double Thickness = .55, TipThickness = .42;
            double tipSin = Math.Sin(Twist), tipCos = Math.Cos(Twist);
            double tipSpeed = Math.Sqrt(descriptor.Length * descriptor.Length * .25
                + lift * lift * Twist * Twist * tipSin * tipSin + sway * sway * Twist * Twist * tipCos * tipCos);
            double capDepth = TipThickness * (descriptor.Height + descriptor.Width) * .25 / tipSpeed;

            double along = Math.Max(0, Math.Min(1, polar / Pi));
            double fromTip = Math.Min(along, 1 - along);
            double axial, radius = 1;
            if (fromTip < Cap) {
                double angle = fromTip / Cap * Math.PI * .5;
                radius = Math.Sin(angle);
                axial = 1 - capDepth * (1 - Math.Cos(angle));
            } else {
                axial = (1 - capDepth) * (1 - (fromTip - Cap) / (.5 - Cap));
            }
            radius *= Thickness + (TipThickness - Thickness) * axial * axial * axial * axial;
            double t = along <= .5 ? axial : -axial;
            double vertical = Math.Cos(azimuth), horizontal = Math.Sin(azimuth);
            double sin = Math.Sin(Twist * t), cos = Math.Cos(Twist * t);
            double tx = descriptor.Length * .5, ty = -lift * Twist * sin, tz = sway * Twist * cos;
            double length = Math.Sqrt(tx * tx + ty * ty + tz * tz);
            tx /= length; ty /= length; tz /= length;
            // Up is +Y made perpendicular to the tangent; side completes the frame toward +Z.
            double flat = Math.Sqrt(tx * tx + tz * tz);
            double upX = -tx * ty / flat, upY = flat, upZ = -tz * ty / flat;
            double sideX = -tz / flat, sideZ = tx / flat;
            double up = radius * vertical * descriptor.Height * .5, side = radius * horizontal * descriptor.Width * .5;
            return new MorphologyPoint(
                (float)(t * descriptor.Length * .5 + upX * up + sideX * side),
                (float)(lift * (cos - 1) + upY * up),
                (float)(sway * sin + upZ * up + sideZ * side));
        }

        static float CapsuleRadius(float axial, int exponent) => (float)Math.Sqrt(1 - Math.Pow(Math.Abs(axial), exponent));

        static float PseudopodExtension(MorphologyDescriptor descriptor, float polar, float azimuth)
        {
            float phase = (descriptor.Detail - .5f) * .28f;
            // The resting body is only uneven. MembraneDeformation adds the pseudopods that grow and retract.
            float strength = .02f + descriptor.Protrusion * .04f;
            // Pseudopods spread sideways, where the world camera sees them, on broad bases
            // that end in blunt tips instead of spikes.
            return
                Lobe(polar, azimuth, .70f + phase, 1.30f, .46f, .40f, strength * 1.02f) +
                Lobe(polar, azimuth, 1.88f - phase * .4f, 1.80f, .40f, .46f, strength * .74f) +
                Lobe(polar, azimuth, 1.38f + phase * .6f, 4.50f, .48f, .54f, strength * .96f) +
                Lobe(polar, azimuth, 2.52f, 4.95f - phase, .40f, .36f, strength * .92f);
        }

        static float Lobe(float polar, float azimuth, float centerPolar, float centerAzimuth,
            float sigmaPolar, float sigmaAzimuth, float amplitude)
        {
            float around = azimuth - centerAzimuth;
            while (around > Pi) around -= Tau;
            while (around < -Pi) around += Tau;
            around *= (float)Math.Sin(centerPolar);
            float along = polar - centerPolar;
            float distance = along * along / (sigmaPolar * sigmaPolar)
                + around * around / (sigmaAzimuth * sigmaAzimuth);
            return amplitude * (float)Math.Exp(-1.6 * Math.Pow(distance, 1.4));
        }

        public static MorphologyMesh Build(MorphologyDescriptor descriptor, bool detailed)
        {
            int rows = PolarSegments(descriptor.Family, detailed), columns = AzimuthSegments(descriptor.Family, detailed);
            var vertices = new MorphologyPoint[2 + (rows - 1) * columns];
            var triangles = new int[6 * (rows - 1) * columns];
            int end = vertices.Length - 1;
            vertices[0] = SampleSurface(descriptor, 0, 0);
            vertices[end] = SampleSurface(descriptor, Pi, 0);
            for (int row = 1; row < rows; row++) {
                for (int column = 0; column < columns; column++) {
                    int index = 1 + (row - 1) * columns + column;
                    vertices[index] = SampleSurface(descriptor, row * Pi / rows, column * Tau / columns);
                }
            }

            int written = 0;
            for (int column = 0; column < columns; column++) {
                int next = (column + 1) % columns;
                WriteTriangle(triangles, ref written, 0, 1 + column, 1 + next);
                for (int row = 1; row < rows - 1; row++) {
                    int ring = 1 + (row - 1) * columns;
                    int a = ring + column, b = a + columns, d = ring + next, c = d + columns;
                    WriteTriangle(triangles, ref written, a, b, c);
                    WriteTriangle(triangles, ref written, a, c, d);
                }
                int lastRing = end - columns;
                WriteTriangle(triangles, ref written, lastRing + column, end, lastRing + next);
            }
            return new MorphologyMesh(vertices, triangles, rows, columns);
        }

        static void WriteTriangle(int[] triangles, ref int index, int a, int b, int c)
        {
            triangles[index++] = a;
            triangles[index++] = b;
            triangles[index++] = c;
        }
    }
}

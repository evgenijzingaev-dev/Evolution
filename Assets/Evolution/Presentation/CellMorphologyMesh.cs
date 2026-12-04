using System;

namespace Evolution.Presentation
{
    public sealed class MorphologyMesh
    {
        public readonly MorphologyPoint[] Vertices;
        public readonly int[] Triangles;

        internal MorphologyMesh(MorphologyPoint[] vertices, int[] triangles)
        {
            Vertices = vertices;
            Triangles = triangles;
        }
    }

    public static partial class CellMorphology
    {
        const float Pi = (float)Math.PI;
        const float Tau = 2 * Pi;

        static int PolarSegments(bool detailed) => detailed ? 20 : 10;
        static int AzimuthSegments(bool detailed) => detailed ? 32 : 16;

        // Polar runs from +X to -X. Increasing azimuth rotates +Y toward +Z.
        public static MorphologyPoint SampleSurface(MorphologyDescriptor descriptor, float polar, float azimuth)
        {
            float t = polar <= 0 ? 1 : polar >= Pi ? -1 : (float)Math.Cos(polar);
            float radius = (float)Math.Sqrt(Math.Max(0, 1 - t * t));
            float vertical = (float)Math.Cos(azimuth);
            float horizontal = (float)Math.Sin(azimuth);
            float x = t, offsetY = 0, offsetZ = 0, height = 1, width = 1;

            switch (descriptor.Family) {
                case MorphologyFamily.Amoeba:
                    float z = radius * horizontal;
                    float plane = t * t + z * z;
                    double angle = Math.Atan2(z, t);
                    float lobes = (float)(.63 * Math.Cos(5 * angle + .45) + .27 * Math.Cos(3 * angle - .9));
                    float stretch = 1 + descriptor.Protrusion * plane * plane * lobes;
                    x *= stretch;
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
                    radius = CapsuleRadius(t, 6);
                    break;
                case MorphologyFamily.CurvedRod:
                    radius = CapsuleRadius(t, 5);
                    offsetZ = descriptor.Bend * (1.55f * t * t - .28f);
                    break;
                case MorphologyFamily.Spiral:
                    radius = CapsuleRadius(t, 5);
                    double twist = 4.65 * t;
                    offsetY = (float)(.42 * descriptor.Bend * (Math.Cos(twist) - 1));
                    offsetZ = (float)(1.18 * descriptor.Bend * Math.Sin(twist));
                    break;
                case MorphologyFamily.Diatom:
                    float girdle = 1 + (float)(.16 * descriptor.Protrusion * Math.Cos(12 * polar));
                    float ridges = 1 + (float)(.22 * descriptor.Protrusion * Math.Cos(6 * azimuth));
                    radius *= girdle * ridges;
                    width = .77f + .23f * (1 - t * t);
                    height = .93f + .07f * t * t;
                    break;
            }

            return new MorphologyPoint(x * descriptor.Length * .5f,
                (offsetY + radius * vertical * height) * descriptor.Height * .5f,
                (offsetZ + radius * horizontal * width) * descriptor.Width * .5f);
        }

        static float CapsuleRadius(float axial, int exponent) => (float)Math.Sqrt(1 - Math.Pow(Math.Abs(axial), exponent));

        // Interpolate on the exact selected LOD triangles when attaching a render detail to its skin.
        public static MorphologyPoint SampleSurface(MorphologyDescriptor descriptor, float polar, float azimuth, bool detailed)
        {
            if (polar <= 0 || polar >= Pi) return SampleSurface(descriptor, polar, 0);
            int rows = PolarSegments(detailed), columns = AzimuthSegments(detailed);
            float row = polar / Pi * rows;
            float wrapped = azimuth / Tau;
            float column = (wrapped - (float)Math.Floor(wrapped)) * columns;
            int rowIndex = Math.Min((int)row, rows - 1), columnIndex = (int)column;
            float u = row - rowIndex, v = column - columnIndex;
            float p0 = rowIndex * Pi / rows, p1 = (rowIndex + 1) * Pi / rows;
            float a0 = columnIndex * Tau / columns, a1 = ((columnIndex + 1) % columns) * Tau / columns;
            var a = SampleSurface(descriptor, p0, a0);
            var b = SampleSurface(descriptor, p1, a0);
            var c = SampleSurface(descriptor, p1, a1);
            var d = SampleSurface(descriptor, p0, a1);
            if (rowIndex == 0) return Lerp(a, Lerp(b, c, v), u);
            if (rowIndex == rows - 1) return Lerp(Lerp(a, d, v), b, u);
            return u >= v ? Blend(a, 1 - u, b, u - v, c, v) : Blend(a, 1 - v, c, u, d, v - u);
        }

        static MorphologyPoint Lerp(MorphologyPoint a, MorphologyPoint b, float weight)
            => new MorphologyPoint(a.X + (b.X - a.X) * weight, a.Y + (b.Y - a.Y) * weight, a.Z + (b.Z - a.Z) * weight);

        static MorphologyPoint Blend(MorphologyPoint a, float wa, MorphologyPoint b, float wb, MorphologyPoint c, float wc)
            => new MorphologyPoint(a.X * wa + b.X * wb + c.X * wc, a.Y * wa + b.Y * wb + c.Y * wc, a.Z * wa + b.Z * wb + c.Z * wc);

        public static MorphologyMesh Build(MorphologyDescriptor descriptor, bool detailed)
        {
            int rows = PolarSegments(detailed), columns = AzimuthSegments(detailed);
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
            return new MorphologyMesh(vertices, triangles);
        }

        static void WriteTriangle(int[] triangles, ref int index, int a, int b, int c)
        {
            triangles[index++] = a;
            triangles[index++] = b;
            triangles[index++] = c;
        }
    }
}

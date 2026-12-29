using System;
using System.Collections.Generic;
using Evolution.Core;

namespace Evolution.Presentation
{
    // Cilia and pili belong to the body mesh, so a full fringe costs no extra objects to draw.
    // CellMembrane.shader makes them beat and keeps them visible at a distance.
    public sealed class HairMesh
    {
        public readonly struct Vertex
        {
            // Point lies on the resting hair. The shader moves it along Side by its thickness and along Bend as it beats.
            // Reach leads from the root to Point: genes stretch it. Rank thins the coat out: a cell shows ranks below its density.
            // A tail has the rank Tail and waves as a whole.
            public readonly MorphologyPoint Point, Side, Bend, Reach;
            // T runs from 0 at the root to 1 at the tip.
            public readonly float T, Phase, Thickness, Rank;
            public Vertex(MorphologyPoint point, MorphologyPoint side, MorphologyPoint bend, MorphologyPoint reach, float t, float phase, float thickness, float rank)
            { Point = point; Side = side; Bend = bend; Reach = reach; T = t; Phase = phase; Thickness = thickness; Rank = rank; }
        }

        public const float Tail = 2;
        const int Sides = 3;
        public readonly Vertex[] Vertices;
        public readonly int[] Triangles;

        HairMesh(Vertex[] vertices, int[] triangles) { Vertices = vertices; Triangles = triangles; }

        public static (int Rows, int Around, int Segments) Layout(MorphologyFamily family, bool detailed)
        {
            if (family == MorphologyFamily.Ciliate) return detailed ? (14, 20, 3) : (24, 2, 1);
            // Pili are thinner than a pixel in the overview.
            if (family == MorphologyFamily.Rod && detailed) return (7, 7, 2);
            return (0, 0, 0);
        }

        public static HairMesh Build(MorphologyDescriptor descriptor, MorphologyMesh surface, bool detailed)
        {
            var (rows, around, segments) = Layout(descriptor.Family, detailed);
            bool cilia = descriptor.Family == MorphologyFamily.Ciliate;
            float length = cilia ? .105f : .12f, thickness = cilia ? .0065f : .0042f;
            var vertices = new List<Vertex>();
            var triangles = new List<int>();
            float margin = cilia ? .16f : .34f;
            for (int row = 0; row < rows; row++) {
                float polar = margin + ((float)Math.PI - 2 * margin) * row / (rows - 1);
                // Rings shrink toward the tips, so they carry fewer hairs there instead of a dense brush.
                int ring = detailed ? Math.Max(5, (int)Math.Round(around * Math.Pow(Math.Sin(polar), .8))) : around;
                for (int j = 0; j < ring; j++) {
                    // Alternate rows interleave. The overview keeps only the outline fringe on both flanks.
                    float shift = detailed ? (float)Math.PI / ring * (row % 2) : row % 2 == 0 ? .16f : -.16f;
                    float azimuth = (float)Math.PI * 2 / ring * j + shift + (float)Math.PI * .5f;
                    // Pili are irregular, while cilia stand in even rows.
                    float uneven = cilia ? 0 : .22f * (float)Math.Sin(row * 7.3f + j * 4.1f);
                    var root = surface.SampleSurface(polar + uneven, azimuth);
                    var axial = Unit(Minus(CellMorphology.SampleSurface(descriptor, polar + uneven - .01f, azimuth),
                        CellMorphology.SampleSurface(descriptor, polar + uneven + .01f, azimuth)));
                    var across = Unit(Minus(CellMorphology.SampleSurface(descriptor, polar + uneven, azimuth + .01f),
                        CellMorphology.SampleSurface(descriptor, polar + uneven, azimuth - .01f)));
                    var normal = Unit(Cross(across, axial));
                    var side = Unit(Cross(normal, axial));
                    // Neighbouring rows beat one after another, which reads as a wave along the body.
                    float phase = polar * (cilia ? 7 : 5) + (cilia ? .3f * azimuth : azimuth * 2.3f);
                    float reach = length * (cilia ? 1 : .8f + .3f * (float)Math.Cos(row * 3.7f + j * 2.9f));
                    double scattered = (row * 31 + j) * .6180339887;
                    float rank = (float)(scattered - Math.Floor(scattered));
                    int start = vertices.Count;
                    for (int k = 0; k <= segments; k++) {
                        float t = k / (float)segments;
                        // The root sits slightly inside the wall, so no gap opens as the membrane moves.
                        var point = Plus(root, normal, reach * t - .006f);
                        for (int s = 0; s < Sides; s++) {
                            double angle = s * 2 * Math.PI / Sides;
                            var outward = Plus(Plus(default, axial, (float)Math.Cos(angle)), side, (float)Math.Sin(angle));
                            vertices.Add(new Vertex(point, outward, axial, Plus(default, normal, reach * t),
                                t, phase, thickness * (1 - .6f * t), rank));
                        }
                        if (k == segments) continue;
                        for (int s = 0; s < Sides; s++) {
                            int a = start + k * Sides + s, b = start + k * Sides + (s + 1) % Sides;
                            triangles.Add(a); triangles.Add(b); triangles.Add(a + Sides);
                            triangles.Add(b); triangles.Add(b + Sides); triangles.Add(a + Sides);
                        }
                    }
                }
            }
            if (CellMorphology.HasTail(descriptor.Family)) AddTail(descriptor, surface, detailed, vertices, triangles);
            return new HairMesh(vertices.ToArray(), triangles.ToArray());
        }

        // The flagellum pushes from the rear pole. It rests straight, and the shader sends waves along it.
        static void AddTail(MorphologyDescriptor descriptor, MorphologyMesh surface, bool detailed, List<Vertex> vertices, List<int> triangles)
        {
            bool main = descriptor.Family == MorphologyFamily.Flagellate;
            int segments = detailed ? 20 : 10, start = vertices.Count;
            float length = main ? 1.15f : .85f, thickness = main ? .017f : .011f;
            var pole = surface.SampleSurface((float)Math.PI, 0);
            var root = new MorphologyPoint(pole.X + .03f, pole.Y, pole.Z);
            var side = new MorphologyPoint(0, 0, 1);
            for (int k = 0; k <= segments; k++) {
                float t = k / (float)segments;
                var reach = new MorphologyPoint(-length * t, 0, 0);
                for (int s = 0; s < Sides; s++) {
                    double angle = s * 2 * Math.PI / Sides;
                    vertices.Add(new Vertex(Plus(root, reach, 1), new MorphologyPoint(0, (float)Math.Cos(angle), -(float)Math.Sin(angle)),
                        side, reach, t, 0, thickness * (1 - .65f * t), Tail));
                }
                if (k == segments) continue;
                for (int s = 0; s < Sides; s++) {
                    int a = start + k * Sides + s, b = start + k * Sides + (s + 1) % Sides;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + Sides);
                    triangles.Add(b); triangles.Add(b + Sides); triangles.Add(a + Sides);
                }
            }
        }

        static MorphologyPoint Plus(MorphologyPoint a, MorphologyPoint b, float w)
            => new MorphologyPoint(a.X + b.X * w, a.Y + b.Y * w, a.Z + b.Z * w);
        static MorphologyPoint Minus(MorphologyPoint a, MorphologyPoint b) => Plus(a, b, -1);
        static MorphologyPoint Cross(MorphologyPoint a, MorphologyPoint b)
            => new MorphologyPoint(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        static MorphologyPoint Unit(MorphologyPoint a)
        {
            float length = (float)Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z);
            return new MorphologyPoint(a.X / length, a.Y / length, a.Z / length);
        }
    }
}

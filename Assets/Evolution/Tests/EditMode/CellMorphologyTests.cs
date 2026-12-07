using System;
using System.Collections.Generic;
using Evolution.Core;
using Evolution.Presentation;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class CellMorphologyTests
    {
        [Test]
        public void FlagellateRetainsItsFrontAppendageOnTheOverviewMesh()
        {
            int overview = CellMorphology.FlagellumSegments(MorphologyFamily.Flagellate, false);
            int microscope = CellMorphology.FlagellumSegments(MorphologyFamily.Flagellate, true);
            Assert.That(overview, Is.GreaterThan(0).And.LessThan(microscope));
            Assert.AreEqual(0, microscope % overview, "Overview samples should be a subset of the detailed curve.");
            var body = CellMorphology.Describe(new Genome { Speed = 1.5f, Sensitivity = .6f });
            var frontOverview = CellMorphology.SampleSurface(body, 0, 0, false);
            var frontMicroscope = CellMorphology.SampleSurface(body, 0, 0, true);
            Assert.Greater(frontOverview.X, 0);
            Assert.AreEqual(frontMicroscope, frontOverview);
            Assert.AreEqual(0, CellMorphology.FlagellumSegments(MorphologyFamily.Ciliate, false));
        }

        [TestCase(0f, 12)]
        [TestCase(.5f, 14)]
        [TestCase(1f, 16)]
        public void CiliateRetainsAPeripheralFringeAtOverviewDetail(float sensitivity, int overviewCilia)
        {
            var overview = CellMorphology.CiliumLayout(sensitivity, false);
            var close = CellMorphology.CiliumLayout(sensitivity, true);
            Assert.AreEqual(overviewCilia, overview.Bands * overview.Around);
            Assert.AreEqual(close.Bands, overview.Bands * 2);
            Assert.AreEqual(close.Around, overview.Around * 2);
            Assert.AreEqual(1, overview.Segments);
            Assert.AreEqual(2, close.Segments);
        }

        [Test]
        public void SeededPopulationExpressesEveryFamilyAndKeepsContinuousInheritedProportions()
        {
            var simulation = new Simulation(new SimulationConfig { Ecosystem = true, InitialPopulation = 320 }, 42);
            var counts = new int[8];
            for (int i = 0; i < simulation.Count; i++) {
                var cell = simulation.GetCell(i);
                var descriptor = CellMorphology.Describe(cell.Genes);
                counts[(int)descriptor.Family]++;
                int variant = CellMorphology.Variant(descriptor);
                Assert.AreEqual(descriptor.Family, CellMorphology.DescribeVariant(variant).Family);
                Assert.AreEqual(variant, CellMorphology.Variant(CellMorphology.Describe(cell.Genes)));
            }
            foreach (int count in counts) Assert.Greater(count, 0, "A seeded population should include all visible forms.");

            var genes = new Genome { Speed = 1.07f, Uptake = .77f, Membrane = .3f };
            var first = CellMorphology.Describe(genes);
            genes.Speed += .03f; genes.Uptake += .02f; genes.Membrane += .02f;
            var second = CellMorphology.Describe(genes);
            Assert.AreEqual(first.Family, second.Family);
            Assert.AreEqual(CellMorphology.Variant(first), CellMorphology.Variant(second));
            Assert.Greater(second.Length, first.Length);
            Assert.Greater(second.Height, first.Height);
            Assert.Greater(second.Width, first.Width);
            Assert.Greater(second.Protrusion, first.Protrusion);
        }

        [Test]
        public void AmoebaHasSeveralUnevenPseudopodsRatherThanRegularRadialLobes()
        {
            var descriptor = CellMorphology.DescribeVariant(0);
            var anchors = PseudopodAngles(0);
            foreach (var (polar, azimuth) in anchors) {
                float tip = Length(CellMorphology.SampleSurface(descriptor, polar, azimuth));
                float shoulder = Length(CellMorphology.SampleSurface(descriptor, polar, azimuth + .55f));
                Assert.Greater(tip, shoulder * 1.08f, "Each pseudopod must project beyond its shoulder.");
            }
            var (firstPolar, firstAzimuth) = anchors[0];
            float first = Length(CellMorphology.SampleSurface(descriptor, firstPolar, firstAzimuth));
            float opposite = Length(CellMorphology.SampleSurface(descriptor, firstPolar, firstAzimuth + (float)Math.PI));
            Assert.Greater(Math.Abs(first - opposite), .025f, "The amoeba body must remain asymmetric.");
        }

        [Test]
        public void OverviewRetainsEachAmoebaPseudopod()
        {
            for (int variant = 0; variant < 3; variant++) {
                var amoeba = CellMorphology.DescribeVariant(variant);
                foreach (var (polar, azimuth) in PseudopodAngles(variant)) {
                    float overview = Length(CellMorphology.SampleSurface(amoeba, polar, azimuth, false))
                        - Length(CellMorphology.SampleSurface(amoeba, polar, azimuth + .55f, false));
                    float microscope = Length(CellMorphology.SampleSurface(amoeba, polar, azimuth, true))
                        - Length(CellMorphology.SampleSurface(amoeba, polar, azimuth + .55f, true));
                    Assert.Greater(microscope, 0);
                    Assert.GreaterOrEqual(overview, microscope * .64f,
                        $"Amoeba variant {variant} loses a pseudopod at azimuth {azimuth} in the overview mesh.");
                }
            }
        }

        static (float Polar, float Azimuth)[] PseudopodAngles(int variant)
        {
            float phase = ((variant + .5f) / 3f - .5f) * .28f;
            return new[] {
                (1.02f + phase, .35f),
                (1.72f - phase * .4f, 2.10f),
                (1.31f + phase * .6f, 4.20f),
                (2.23f, 5.35f - phase)
            };
        }

        [Test]
        public void AmoebaCapsAreSingleVerticesAndDiatomFrustuleIsBilateral()
        {
            for (int variant = 0; variant < 3; variant++) {
                var amoeba = CellMorphology.DescribeVariant(variant);
                var pole = CellMorphology.SampleSurface(amoeba, 0, 0);
                foreach (float azimuth in new[] { .2f, 1.1f, 2.7f, 4.9f, 6.1f }) {
                    var point = CellMorphology.SampleSurface(amoeba, 0, azimuth);
                    Assert.AreEqual(pole.X, point.X, 1e-5f, "Amoeba north pole must be a single vertex.");
                    Assert.AreEqual(pole.Y, point.Y, 1e-5f, "Amoeba north pole must be a single vertex.");
                    Assert.AreEqual(pole.Z, point.Z, 1e-5f, "Amoeba north pole must be a single vertex.");
                }
            }

            for (int variant = (int)MorphologyFamily.Diatom * 3;
                variant < ((int)MorphologyFamily.Diatom + 1) * 3; variant++) {
                var diatom = CellMorphology.DescribeVariant(variant);
                foreach (float polar in new[] { .25f, .8f, 1.4f, 2.2f, 2.85f }) {
                    foreach (float azimuth in new[] { .15f, .7f, 1.6f, 2.8f }) {
                        var point = CellMorphology.SampleSurface(diatom, polar, azimuth);
                        var mirror = CellMorphology.SampleSurface(diatom, polar, -azimuth);
                        Assert.AreEqual(point.X, mirror.X, 1e-5f, "Diatom longitudinal profile must be symmetric.");
                        Assert.AreEqual(point.Y, mirror.Y, 1e-5f, "Diatom valves must be bilaterally symmetric.");
                        Assert.AreEqual(point.Z, -mirror.Z, 1e-5f, "Diatom side walls must mirror across the raphe.");
                    }
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DiatomValvesHaveAContinuousTaperAtBothMeshDetails(bool detailed)
        {
            int first = (int)MorphologyFamily.Diatom * 3;
            float halfPi = (float)Math.PI * .5f;
            for (int variant = first; variant < first + 3; variant++) {
                var diatom = CellMorphology.DescribeVariant(variant);
                foreach (float azimuth in new[] { 0, halfPi * .5f, halfPi }) {
                    float previous = 0;
                    for (int i = 1; i <= 56; i++) {
                        float polar = i * halfPi / 56;
                        var point = CellMorphology.SampleSurface(diatom, polar, azimuth, detailed);
                        float crossSection = point.Y * point.Y + point.Z * point.Z;
                        Assert.GreaterOrEqual(crossSection, previous - 1e-6f,
                            $"Diatom variant {variant} narrows again between the tip and the middle.");
                        previous = crossSection;
                    }
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RodHasAUniformFlankAndTwoShortRoundedPoles(bool detailed)
        {
            int first = (int)MorphologyFamily.Rod * 3;
            float pi = (float)Math.PI;
            for (int variant = first; variant < first + 3; variant++) {
                var rod = CellMorphology.DescribeVariant(variant);
                float middle = CellMorphology.SampleSurface(rod, pi * .5f, pi * .5f, detailed).Z;
                float flank = CellMorphology.SampleSurface(rod, (float)Math.Acos(.58), pi * .5f, detailed).Z;
                float shoulder = CellMorphology.SampleSurface(rod, (float)Math.Acos(.8), pi * .5f, detailed).Z;
                float nearTip = CellMorphology.SampleSurface(rod, (float)Math.Acos(.98), pi * .5f, detailed).Z;
                float oppositeShoulder = CellMorphology.SampleSurface(rod, (float)Math.Acos(-.8), pi * .5f, detailed).Z;
                Assert.AreEqual(middle, flank, 1e-5f);
                Assert.Greater(shoulder, middle * .91f);
                Assert.Less(nearTip, middle * .6f);
                Assert.AreEqual(shoulder, oppositeShoulder, 1e-5f);
            }
        }

        [Test]
        public void CurvedRodFormsAnArcAndSpiralHasAtLeastThreeTurns()
        {
            var curved = CellMorphology.DescribeVariant((int)MorphologyFamily.CurvedRod * 3);
            float curvedCenter = CenterlineZ(curved, (float)Math.PI * .5f);
            float curvedEnds = (CenterlineZ(curved, .2f) + CenterlineZ(curved, (float)Math.PI - .2f)) * .5f;
            Assert.Greater(curvedCenter, curvedEnds + .04f, "Curved bacteria need a continuous bowed centerline.");

            var spiral = CellMorphology.DescribeVariant((int)MorphologyFamily.Spiral * 3);
            const float tipMargin = .025f;
            float previous = CenterlineZ(spiral, tipMargin);
            int crossings = 0;
            for (int i = 1; i <= 400; i++) {
                float polar = tipMargin + ((float)Math.PI - 2 * tipMargin) * i / 400f;
                float current = CenterlineZ(spiral, polar);
                if (previous * current < 0) crossings++;
                previous = current;
            }
            Assert.GreaterOrEqual(crossings, 6, "The spiral bacterium must show several complete turns.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CurvedRodSilhouetteHasAnOpenCrescentAndATaperedArm(bool detailed)
        {
            int first = (int)MorphologyFamily.CurvedRod * 3;
            float pi = (float)Math.PI;
            for (int variant = first; variant < first + 3; variant++) {
                var curved = CellMorphology.DescribeVariant(variant);
                float innerMiddle = CellMorphology.SampleSurface(curved, pi * .5f, pi * 1.5f, detailed).Z;
                float firstTip = CellMorphology.SampleSurface(curved, 0, 0, detailed).Z;
                float secondTip = CellMorphology.SampleSurface(curved, pi, 0, detailed).Z;
                Assert.Greater(innerMiddle, Math.Max(firstTip, secondTip) + curved.Width * .04f,
                    $"Curved rod variant {variant} fills the opening of its own arc.");
                var mesh = CellMorphology.Build(curved, detailed);
                Assert.IsFalse(IsInterior(mesh, default), "The simulation origin is in the crescent's opening.");
                Assert.IsTrue(IsInterior(mesh, curved.InteriorCenter), "The microscope anchor lies inside the crescent.");

                float front = (float)Math.Acos(.58);
                float back = pi - front;
                float frontWidth = CellMorphology.SampleSurface(curved, front, pi * .5f, detailed).Z
                    - CellMorphology.SampleSurface(curved, front, pi * 1.5f, detailed).Z;
                float backWidth = CellMorphology.SampleSurface(curved, back, pi * .5f, detailed).Z
                    - CellMorphology.SampleSurface(curved, back, pi * 1.5f, detailed).Z;
                Assert.Less(frontWidth, backWidth * .84f);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SpiralMembraneShowsSixAlternatingLobesBeyondItsLongitudinalAxis(bool detailed)
        {
            int first = (int)MorphologyFamily.Spiral * 3;
            float pi = (float)Math.PI;
            for (int variant = first; variant < first + 3; variant++) {
                var spiral = CellMorphology.DescribeVariant(variant);
                int lobes = 0, lastSide = 0;
                float clearance = spiral.Width * .025f;
                for (int i = 0; i <= 240; i++) {
                    float polar = i * pi / 240;
                    var positive = CellMorphology.SampleSurface(spiral, polar, pi * .5f, detailed);
                    var negative = CellMorphology.SampleSurface(spiral, polar, pi * 1.5f, detailed);
                    int side = negative.Z > clearance ? 1 : positive.Z < -clearance ? -1 : 0;
                    if (side == 0 || side == lastSide) continue;
                    lastSide = side;
                    lobes++;
                }
                Assert.GreaterOrEqual(lobes, 6, $"The edge of spiral variant {variant} hides a turn.");
            }
        }

        static float CenterlineZ(MorphologyDescriptor descriptor, float polar)
        {
            var positive = CellMorphology.SampleSurface(descriptor, polar, (float)Math.PI * .5f);
            var negative = CellMorphology.SampleSurface(descriptor, polar, (float)Math.PI * 1.5f);
            return (positive.Z + negative.Z) * .5f;
        }

        static float Length(MorphologyPoint point) => (float)Math.Sqrt(Dot(point, point));

        [TestCase(false)]
        [TestCase(true)]
        public void EveryMeshIsClosedOutwardAndFinite(bool detailed)
        {
            for (int variant = 0; variant < CellMorphology.VariantCount; variant++) {
                var descriptor = CellMorphology.DescribeVariant(variant);
                Assert.AreEqual(variant, CellMorphology.Variant(descriptor));
                var mesh = CellMorphology.Build(descriptor, detailed);
                string form = descriptor.Family.ToString();
                var edges = new Dictionary<(int, int), (int, int)>();
                double signedVolume = 0;
                foreach (var vertex in mesh.Vertices) {
                    Assert.IsTrue(Finite(vertex.X) && Finite(vertex.Y) && Finite(vertex.Z), form);
                }
                for (int i = 0; i < mesh.Triangles.Length; i += 3) {
                    int ia = mesh.Triangles[i], ib = mesh.Triangles[i + 1], ic = mesh.Triangles[i + 2];
                    var a = mesh.Vertices[ia]; var b = mesh.Vertices[ib]; var c = mesh.Vertices[ic];
                    var normal = Cross(Difference(b, a), Difference(c, a));
                    Assert.Greater(Dot(normal, normal), 1e-10f, form);
                    signedVolume += Dot(a, Cross(b, c)) / 6d;
                    CountEdge(edges, ia, ib); CountEdge(edges, ib, ic); CountEdge(edges, ic, ia);
                }
                foreach (var edge in edges.Values) {
                    Assert.AreEqual(2, edge.Item1, form);
                    Assert.AreEqual(0, edge.Item2, form);
                }
                Assert.AreEqual(2, mesh.Vertices.Length - edges.Count + mesh.Triangles.Length / 3, form);
                Assert.Greater(signedVolume, .03, form);
            }
        }

        [Test]
        public void LowDetailUsesASubsetOfHighDetailVerticesAndBothHaveExactAttachmentPoints()
        {
            for (int variant = 0; variant < CellMorphology.VariantCount; variant++) {
                var descriptor = CellMorphology.DescribeVariant(variant);
                var near = CellMorphology.Build(descriptor, true);
                var far = CellMorphology.Build(descriptor, false);
                Assert.Less(far.Triangles.Length, near.Triangles.Length);
                foreach (var vertex in far.Vertices) {
                    Assert.IsTrue(Array.Exists(near.Vertices, other => {
                        var delta = Difference(other, vertex);
                        return Dot(delta, delta) < 1e-10f;
                    }), descriptor.Family.ToString());
                }
                foreach (var parameter in new[] { (.13f, -.34f), (.81f, 6.21f), (1.97f, 1.42f), (3.09f, 4.65f) }) {
                    var highPoint = CellMorphology.SampleSurface(descriptor, parameter.Item1, parameter.Item2, true);
                    var lowPoint = CellMorphology.SampleSurface(descriptor, parameter.Item1, parameter.Item2, false);
                    Assert.IsTrue(ContainsSurfacePoint(near, highPoint), descriptor.Family.ToString());
                    Assert.IsTrue(ContainsSurfacePoint(far, lowPoint), descriptor.Family.ToString());
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AttachmentsRemainOnTheDeformedTriangles(bool detailed)
        {
            int previousOrderMisses = 0;
            foreach (var family in new[] { MorphologyFamily.Amoeba, MorphologyFamily.Ciliate, MorphologyFamily.Flagellate, MorphologyFamily.Rod }) {
                var descriptor = CellMorphology.DescribeVariant((int)family * 3);
                var deformation = new MembraneDeformation(.7f, family == MorphologyFamily.Amoeba ? .09f : 0, .16f);
                var mesh = CellMorphology.Build(descriptor, detailed);
                for (int i = 0; i < mesh.Vertices.Length; i++)
                    mesh.Vertices[i] = deformation.Apply(mesh.Vertices[i]);
                foreach (var (polar, azimuth) in new[] { (0f, .3f), (.16f, 1.57f), (1.34f, -.22f), (1.62f, 4.19f), (3.09f, 5.13f) }) {
                    var attachment = CellMorphology.SampleSurface(descriptor, polar, azimuth, detailed, deformation);
                    Assert.IsTrue(ContainsSurfacePoint(mesh, attachment), family.ToString());
                    var previous = deformation.Apply(CellMorphology.SampleSurface(descriptor, polar, azimuth, detailed));
                    if (!ContainsSurfacePoint(mesh, previous)) previousOrderMisses++;
                }
            }
            Assert.Greater(previousOrderMisses, 0, "The sampled poses must reproduce attachment drift with the previous order.");
        }

        [Test]
        public void InteriorEllipsoidsFitInsideEvenTheLowDetailMeshes()
        {
            for (int variant = 0; variant < CellMorphology.VariantCount; variant++) {
                var descriptor = CellMorphology.DescribeVariant(variant);
                var center = descriptor.InteriorCenter;
                var radii = descriptor.InteriorRadii;
                var mesh = CellMorphology.Build(descriptor, false);
                for (int latitude = 0; latitude <= 8; latitude++) {
                    float x = (float)Math.Cos(latitude * Math.PI / 8);
                    float r = (float)Math.Sqrt(1 - x * x);
                    for (int azimuth = 0; azimuth < 12; azimuth++) {
                        double angle = azimuth * 2 * Math.PI / 12;
                        var point = new MorphologyPoint(center.X + x * radii.X,
                            center.Y + r * radii.Y * (float)Math.Cos(angle),
                            center.Z + r * radii.Z * (float)Math.Sin(angle));
                        Assert.IsTrue(IsInterior(mesh, point), descriptor.Family.ToString());
                    }
                }
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static void CountEdge(Dictionary<(int, int), (int, int)> edges, int a, int b)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            edges.TryGetValue(key, out var current);
            edges[key] = (current.Item1 + 1, current.Item2 + (a < b ? 1 : -1));
        }

        static MorphologyPoint Difference(MorphologyPoint a, MorphologyPoint b)
            => new MorphologyPoint(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        static MorphologyPoint Cross(MorphologyPoint a, MorphologyPoint b)
            => new MorphologyPoint(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        static float Dot(MorphologyPoint a, MorphologyPoint b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        static bool ContainsSurfacePoint(MorphologyMesh mesh, MorphologyPoint point)
        {
            for (int i = 0; i < mesh.Triangles.Length; i += 3) {
                var a = mesh.Vertices[mesh.Triangles[i]];
                var ab = Difference(mesh.Vertices[mesh.Triangles[i + 1]], a);
                var ac = Difference(mesh.Vertices[mesh.Triangles[i + 2]], a);
                var ap = Difference(point, a);
                var n = Cross(ab, ac);
                float height = Dot(n, ap);
                float normalSquared = Dot(n, n);
                if (height * height > normalSquared * 1e-10f) continue;
                float u = Dot(Cross(ap, ac), n) / normalSquared;
                float v = Dot(Cross(ab, ap), n) / normalSquared;
                if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f) return true;
            }
            return false;
        }

        static bool IsInterior(MorphologyMesh mesh, MorphologyPoint point)
        {
            // Oblique ray avoids the cap vertices and meridians of the mesh.
            var direction = new MorphologyPoint(1, .1234f, .4567f);
            int crossings = 0;
            for (int i = 0; i < mesh.Triangles.Length; i += 3) {
                var a = mesh.Vertices[mesh.Triangles[i]];
                var ab = Difference(mesh.Vertices[mesh.Triangles[i + 1]], a);
                var ac = Difference(mesh.Vertices[mesh.Triangles[i + 2]], a);
                var h = Cross(direction, ac);
                float determinant = Dot(ab, h);
                if (Math.Abs(determinant) < 1e-8f) continue;
                var ap = Difference(point, a);
                float u = Dot(ap, h) / determinant;
                if (u < 0 || u > 1) continue;
                var q = Cross(ap, ab);
                float v = Dot(direction, q) / determinant;
                if (v < 0 || u + v > 1) continue;
                if (Dot(ac, q) / determinant > 1e-6f) crossings++;
            }
            return (crossings & 1) != 0;
        }
    }
}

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
        public void SwimmersPushWithATailFromTheRearPoleAtEveryZoom()
        {
            foreach (MorphologyFamily family in Enum.GetValues(typeof(MorphologyFamily)))
                foreach (bool detailed in new[] { false, true }) {
                    var descriptor = CellMorphology.DescribeVariant((int)family * 3);
                    var surface = CellMorphology.Build(descriptor, detailed);
                    int tail = 0;
                    foreach (var vertex in HairMesh.Build(descriptor, surface, detailed).Vertices) {
                        if (vertex.Rank != HairMesh.Tail) continue;
                        tail++;
                        if (vertex.T == 0) Assert.IsTrue(IsInterior(surface, vertex.Point), "The tail must grow out of the wall.");
                        else if (vertex.T > .2f) Assert.Less(vertex.Point.X, surface.SampleSurface((float)Math.PI, 0).X, "The tail trails behind.");
                    }
                    Assert.AreEqual(CellMorphology.HasTail(family), tail > 0, family.ToString());
                }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CiliateCarriesAFringeAlongBothFlanksRootedInItsWall(bool detailed)
        {
            for (int variant = 0; variant < 3; variant++) {
                var descriptor = CellMorphology.DescribeVariant((int)MorphologyFamily.Ciliate * 3 + variant);
                var surface = CellMorphology.Build(descriptor, detailed);
                var hairs = HairMesh.Build(descriptor, surface, detailed);
                Assert.Less(surface.Vertices.Length + hairs.Vertices.Length, 65000, "Unity meshes here use 16-bit indices.");
                int left = 0, right = 0;
                foreach (var vertex in hairs.Vertices) {
                    Assert.Greater(vertex.Thickness, 0);
                    if (vertex.T == 0) Assert.IsTrue(IsInterior(surface, vertex.Point), "A root must not float beside the wall.");
                    if (vertex.T < 1) continue;
                    Assert.IsFalse(IsInterior(surface, vertex.Point), "A tip must stand outside the wall.");
                    if (vertex.Point.Z > descriptor.Width * .3f) right++;
                    if (vertex.Point.Z < -descriptor.Width * .3f) left++;
                }
                for (int i = 0; i < hairs.Triangles.Length; i += 3) {
                    // Compare with the wall offset, since back faces are not drawn.
                    MorphologyPoint Wall(int corner) {
                        var v = hairs.Vertices[hairs.Triangles[i + corner]];
                        return new MorphologyPoint(v.Point.X + v.Side.X * v.Thickness, v.Point.Y + v.Side.Y * v.Thickness,
                            v.Point.Z + v.Side.Z * v.Thickness);
                    }
                    var a = Wall(0);
                    var face = Cross(Difference(Wall(1), a), Difference(Wall(2), a));
                    var first = hairs.Vertices[hairs.Triangles[i]].Side; var third = hairs.Vertices[hairs.Triangles[i + 2]].Side;
                    Assert.Greater(Dot(face, new MorphologyPoint(first.X + third.X, first.Y + third.Y, first.Z + third.Z)), 0,
                        "Hair walls must face outward.");
                }
                Assert.Greater(left / 3, 6); Assert.Greater(right / 3, 6);
            }
        }

        [Test]
        public void OnlyCiliatesAndCloseRodsHaveACoatOfHairs()
        {
            foreach (MorphologyFamily family in Enum.GetValues(typeof(MorphologyFamily)))
                foreach (bool detailed in new[] { false, true }) {
                    bool expected = family == MorphologyFamily.Ciliate || family == MorphologyFamily.Rod && detailed;
                    Assert.AreEqual(expected, HairMesh.Layout(family, detailed).Rows > 0, family.ToString());
                    for (int variant = 0; variant < 3; variant++) {
                        var descriptor = CellMorphology.DescribeVariant((int)family * 3 + variant);
                        foreach (var vertex in HairMesh.Build(descriptor, CellMorphology.Build(descriptor, detailed), detailed).Vertices)
                            foreach (var p in new[] { vertex.Point, vertex.Side, vertex.Bend })
                                Assert.IsTrue(Finite(p.X) && Finite(p.Y) && Finite(p.Z), family.ToString());
                    }
                }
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
        public void AmoebaPutsOutAndDrawsBackUnevenPseudopods()
        {
            var descriptor = CellMorphology.DescribeVariant(0);
            const int Directions = 24, Moments = 80;
            var shortest = new float[Directions]; var longest = new float[Directions];
            for (int i = 0; i < Directions; i++) shortest[i] = float.MaxValue;
            for (int moment = 0; moment < Moments; moment++) {
                var deformation = new MembraneDeformation(moment * 40 * (float)Math.PI / Moments, .3f, 0,
                    drive: 1, angle: moment * .7f);
                float least = float.MaxValue, most = 0;
                for (int i = 0; i < Directions; i++) {
                    float angle = i * 2 * (float)Math.PI / Directions;
                    float polar = (float)Math.Acos(Math.Cos(angle)), azimuth = (float)Math.PI * (Math.Sin(angle) >= 0 ? .5f : 1.5f);
                    var rest = CellMorphology.SampleSurface(descriptor, polar, azimuth);
                    float reach = Length(deformation.Apply(rest)) / Length(rest);
                    shortest[i] = Math.Min(shortest[i], reach); longest[i] = Math.Max(longest[i], reach);
                    least = Math.Min(least, reach); most = Math.Max(most, reach);
                }
                Assert.Greater(most, least * 1.05f, "An amoeba is never evenly round.");
            }
            for (int i = 0; i < Directions; i++)
                Assert.Greater(longest[i], shortest[i] * 1.08f, "A pseudopod must grow and be drawn back on every side.");
        }

        [Test]
        public void OverviewRetainsEachAmoebaPseudopod()
        {
            for (int variant = 0; variant < 3; variant++) {
                var amoeba = CellMorphology.DescribeVariant(variant);
                var overviewMesh = CellMorphology.Build(amoeba, false);
                var microscopeMesh = CellMorphology.Build(amoeba, true);
                foreach (var (polar, azimuth) in PseudopodAngles(variant)) {
                    float overview = Length(overviewMesh.SampleSurface(polar, azimuth))
                        - Length(overviewMesh.SampleSurface(polar, azimuth + .55f));
                    float microscope = Length(microscopeMesh.SampleSurface(polar, azimuth))
                        - Length(microscopeMesh.SampleSurface(polar, azimuth + .55f));
                    Assert.Greater(microscope, 0);
                    Assert.GreaterOrEqual(overview, microscope * .64f,
                        $"Amoeba variant {variant} loses a pseudopod at azimuth {azimuth} in the overview mesh.");
                }
            }
        }

        [Test]
        public void SpiralBodyStaysRoundAcrossItsSteepTurns()
        {
            for (int variant = 0; variant < 3; variant++) {
                var spiral = CellMorphology.DescribeVariant((int)MorphologyFamily.Spiral * 3 + variant);
                for (float polar = .6f; polar < 2.5f; polar += .1f) {
                    var before = SectionCenter(spiral, polar - .01f);
                    var after = SectionCenter(spiral, polar + .01f);
                    float dx = after.X - before.X, dy = after.Y - before.Y, dz = after.Z - before.Z;
                    float along = Length(new MorphologyPoint(dx, dy, dz));
                    var center = SectionCenter(spiral, polar);
                    for (int side = 0; side < 8; side++) {
                        var p = CellMorphology.SampleSurface(spiral, polar, side * (float)Math.PI / 4);
                        float x = p.X - center.X, y = p.Y - center.Y, z = p.Z - center.Z;
                        float lean = Math.Abs(x * dx + y * dy + z * dz) / (along * Length(new MorphologyPoint(x, y, z)));
                        Assert.Less(lean, .05f, "A section that leans along the turn flattens the body into a ribbon.");
                    }
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SpiralEndsInRoundedTipsRatherThanCutCones(bool detailed)
        {
            for (int variant = 0; variant < 3; variant++) {
                var mesh = CellMorphology.Build(CellMorphology.DescribeVariant((int)MorphologyFamily.Spiral * 3 + variant), detailed);
                foreach (bool back in new[] { false, true }) {
                    // The cap covers a ninth of the polar range at each end.
                    float At(float share) => (float)Math.PI * (back ? 1 - share / 9 : share / 9);
                    float Radius(float share) => Length(Difference(
                        mesh.SampleSurface(At(share), 0), mesh.SampleSurface(At(share), (float)Math.PI))) / 2;
                    float full = Radius(1);
                    Assert.Greater(Radius(.5f), full * .6f, "Halfway round a dome the section is already wide.");
                    Assert.Less(Radius(.25f), full * .5f, "The tip closes gradually instead of ending in a flat cut.");
                    var pole = mesh.SampleSurface(At(0), 0);
                    float reach = Length(Difference(mesh.SampleSurface(At(1), 0), pole));
                    Assert.Less(reach, full * 1.8f, "A cap longer than a dome turns the tip into a spike.");
                }
            }
        }

        static MorphologyPoint SectionCenter(MorphologyDescriptor descriptor, float polar)
        {
            var a = CellMorphology.SampleSurface(descriptor, polar, 0);
            var b = CellMorphology.SampleSurface(descriptor, polar, (float)Math.PI);
            return new MorphologyPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
        }

        static (float Polar, float Azimuth)[] PseudopodAngles(int variant)
        {
            float phase = ((variant + .5f) / 3f - .5f) * .28f;
            return new[] {
                (.70f + phase, 1.30f),
                (1.88f - phase * .4f, 1.80f),
                (1.38f + phase * .6f, 4.50f),
                (2.52f, 4.95f - phase)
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
                var mesh = CellMorphology.Build(diatom, detailed);
                foreach (float azimuth in new[] { 0, halfPi * .5f, halfPi }) {
                    float previous = 0;
                    for (int i = 1; i <= 56; i++) {
                        float polar = i * halfPi / 56;
                        var point = mesh.SampleSurface(polar, azimuth);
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
                var mesh = CellMorphology.Build(rod, detailed);
                float middle = mesh.SampleSurface(pi * .5f, pi * .5f).Z;
                float flank = mesh.SampleSurface((float)Math.Acos(.58), pi * .5f).Z;
                float shoulder = mesh.SampleSurface((float)Math.Acos(.8), pi * .5f).Z;
                float nearTip = mesh.SampleSurface((float)Math.Acos(.98), pi * .5f).Z;
                float oppositeShoulder = mesh.SampleSurface((float)Math.Acos(-.8), pi * .5f).Z;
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
                var mesh = CellMorphology.Build(curved, detailed);
                float innerMiddle = mesh.SampleSurface(pi * .5f, pi * 1.5f).Z;
                float firstTip = mesh.SampleSurface(0, 0).Z;
                float secondTip = mesh.SampleSurface(pi, 0).Z;
                Assert.Greater(innerMiddle, Math.Max(firstTip, secondTip) + curved.Width * .04f,
                    $"Curved rod variant {variant} fills the opening of its own arc.");
                Assert.IsFalse(IsInterior(mesh, default), "The simulation origin is in the crescent's opening.");
                Assert.IsTrue(IsInterior(mesh, curved.InteriorCenter), "The microscope anchor lies inside the crescent.");

                float front = (float)Math.Acos(.58);
                float back = pi - front;
                float frontWidth = mesh.SampleSurface(front, pi * .5f).Z
                    - mesh.SampleSurface(front, pi * 1.5f).Z;
                float backWidth = mesh.SampleSurface(back, pi * .5f).Z
                    - mesh.SampleSurface(back, pi * 1.5f).Z;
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
                var mesh = CellMorphology.Build(spiral, detailed);
                int lobes = 0, lastSide = 0;
                float clearance = spiral.Width * .025f;
                for (int i = 0; i <= 240; i++) {
                    float polar = i * pi / 240;
                    var positive = mesh.SampleSurface(polar, pi * .5f);
                    var negative = mesh.SampleSurface(polar, pi * 1.5f);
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
                    var highPoint = near.SampleSurface(parameter.Item1, parameter.Item2);
                    var lowPoint = far.SampleSurface(parameter.Item1, parameter.Item2);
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
                var rest = CellMorphology.Build(descriptor, detailed);
                var mesh = CellMorphology.Build(descriptor, detailed);
                for (int i = 0; i < mesh.Vertices.Length; i++)
                    mesh.Vertices[i] = deformation.Apply(mesh.Vertices[i]);
                foreach (var (polar, azimuth) in new[] { (0f, .3f), (.16f, 1.57f), (1.34f, -.22f), (1.62f, 4.19f), (3.09f, 5.13f) }) {
                    var attachment = rest.SampleSurface(polar, azimuth, deformation);
                    Assert.IsTrue(ContainsSurfacePoint(mesh, attachment), family.ToString());
                    var previous = deformation.Apply(rest.SampleSurface(polar, azimuth));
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

using System;
using System.Collections.Generic;
using Evolution.Core;
using Evolution.Presentation;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class CellCollisionTests
    {
        const float Tolerance = .02f;
        static Genome Genes(float size = 1, float speed = 1) => new Genome { Size = size, Speed = speed, Uptake = 1, PreferredTemperature = 22 };
        static Cell At(float x, float z, float heading, Genome genes, float energy = 12) =>
            new Cell { Genes = genes, X = x, Z = z, Heading = heading, Energy = energy };
        static SimulationConfig Config(float world = 20) => new SimulationConfig { InitialPopulation = 0, Capacity = 128, WorldSize = world,
            GridSize = 10, InitialNutrients = 0, NutrientRegeneration = 0, MaxAge = 1000, MutationProbability = 0 };
        static float Deepest(Simulation world)
        {
            float gap = float.PositiveInfinity;
            for (int i = 0; i < world.Count; i++) for (int j = 0; j < i; j++) {
                Cell a = world.GetCell(i), b = world.GetCell(j);
                if (a.ColonyId == 0 || a.ColonyId != b.ColonyId) gap = Math.Min(gap, world.BodyGap(i, j));
            }
            return gap;
        }

        [TestCase(1f, 1f)] [TestCase(2f, .4f)] [TestCase(.6f, 1.4f)]
        public void HeadOnCellsNeverPassThroughEachOther(float left, float right)
        {
            var world = new Simulation(Config(), 7, new[] { At(8, 10, 0, Genes(left), 9), At(12, 10, (float)Math.PI, Genes(right), 9) });
            // The left cell is steered straight at the right one the whole time.
            Assert.IsTrue(world.TryControl(1)); world.SetControlInput(1, 0);
            bool touched = false;
            for (int t = 0; t < 200; t++) {
                world.Step();
                float gap = Deepest(world);
                Assert.GreaterOrEqual(gap, -Tolerance, $"Bodies overlap at tick {t}");
                touched |= gap < .05f;
            }
            Assert.IsTrue(touched, "The cells never met, so the test proves nothing.");
        }

        [Test] public void ACellPressedAtAnAngleSlidesPastInsteadOfSticking()
        {
            var still = Genes(1.5f, .1f);
            var world = new Simulation(Config(), 7, new[] { At(8, 10.35f, 0, Genes()), At(10, 10, 0, still) });
            Assert.IsTrue(world.TryControl(1)); world.SetControlInput(1, 0);
            for (int t = 0; t < 240; t++) { world.Step(); Assert.GreaterOrEqual(Deepest(world), -Tolerance); }
            Assert.Greater(world.GetCell(0).X - world.GetCell(1).X, 1, "The cell stuck behind the obstacle.");
        }

        [Test] public void CrowdOfDifferentSizesPartsAndDoesNotTremble()
        {
            var founders = new Cell[36];
            for (int i = 0; i < founders.Length; i++)
                founders[i] = At(8 + i % 6 * .4f, 8 + i / 6 * .4f, i * 1.7f, Genes(.5f + i % 5 * .3f, .1f), 11);
            var world = new Simulation(Config(), 7, founders);
            Assert.Less(Deepest(world), -.2f, "The crowd must start overlapped.");
            for (int t = 0; t < 200; t++) world.Step();
            for (int t = 0; t < 100; t++) {
                var before = new Cell[world.Count];
                for (int i = 0; i < before.Length; i++) before[i] = world.GetCell(i);
                world.Step();
                Assert.GreaterOrEqual(Deepest(world), -Tolerance);
                for (int i = 0; i < before.Length; i++) {
                    float dx = world.GetCell(i).X - before[i].X, dz = world.GetCell(i).Z - before[i].Z;
                    Assert.Less(Math.Sqrt(dx * dx + dz * dz), .03, "A slow cell jumped.");
                }
            }
        }

        [Test] public void SpawnedPopulationStartsAndStaysApart()
        {
            var cfg = new SimulationConfig { InitialPopulation = 300, Capacity = 1024, Ecosystem = true, OceanZones = true };
            var world = new Simulation(cfg, 42);
            Assert.GreaterOrEqual(Deepest(world), -Tolerance);
            // A bond forming or breaking may leave a short overlap that dissolves softly; none may persist.
            var lasting = new Dictionary<long, int>();
            for (int t = 0; t < 600; t++) {
                world.Step();
                var now = new Dictionary<long, int>();
                for (int i = 0; i < world.Count; i++) for (int j = 0; j < i; j++) {
                    Cell a = world.GetCell(i), b = world.GetCell(j);
                    if (a.ColonyId != 0 && a.ColonyId == b.ColonyId || world.BodyGap(i, j) >= -Tolerance) continue;
                    long pair = ((long)a.Id << 32) | (uint)b.Id;
                    lasting.TryGetValue(pair, out int ticks); now[pair] = ticks + 1;
                    Assert.Less(ticks, 20, $"Cells {a.Id} and {b.Id} stay inside each other at tick {t}");
                }
                lasting = now;
            }
        }

        [TestCase(DivisionConnection.Natural)] [TestCase(DivisionConnection.Separate)]
        public void DetachedNewbornAppearsBesideItsParent(DivisionConnection choice)
        {
            var parent = At(10, 10, 0, Genes(), 24); parent.Age = 6;
            var world = new Simulation(Config(), 7, new[] { parent });
            Assert.IsTrue(world.TryControl(1)); Assert.IsTrue(world.RequestDivision(choice));
            world.Step();
            Assert.AreEqual(2, world.Count);
            Assert.GreaterOrEqual(Deepest(world), 0);
            Assert.Less(Deepest(world), .5f);
        }

        [Test] public void DivisionWaitsWithoutLosingEnergyWhenThereIsNoRoom()
        {
            // A tiny periodic world completely filled by the parent and one large neighbour.
            var parent = At(.5f, .5f, 0, Genes(1, .1f), 24); parent.Age = 6;
            var cfg = Config(1.7f); cfg.GridSize = 2;
            var world = new Simulation(cfg, 7, new[] { parent, At(1.35f, 1.35f, 0, Genes(2, .1f), 20) });
            Assert.IsTrue(world.TryControl(1)); Assert.IsTrue(world.RequestDivision(DivisionConnection.Separate));
            world.Step();
            Assert.AreEqual(DivisionBlock.PopulationFull, world.LastDivisionBlock);
            Assert.AreEqual(2, world.Count); Assert.AreEqual(0, world.Births);
            Assert.Greater(world.GetCell(0).Energy, 23.8f);
        }

        [Test] public void SolidOutlineFollowsTheDrawnMembraneOfEveryShape()
        {
            var random = new RandomSource(42); var seen = new HashSet<MorphologyFamily>();
            for (int n = 0; n < 400; n++) {
                var genes = Genome.EcologicalFounder(Genome.Founder(ref random), random.State); genes.Size = 1;
                var shape = CellMorphology.Describe(genes); seen.Add(shape.Family);
                var body = CellBody.Of(new Cell { Genes = genes, Growth = 1 });
                float minX = 0, maxX = 0, minZ = 0, maxZ = 0, axis = body.AxisX * body.AxisX + body.AxisZ * body.AxisZ;
                var curve = CellMorphology.Curvature(shape, shape);
                // Pseudopods come and go, so the outline of an amoeba is checked with them half grown.
                float pseudopods = shape.Family == MorphologyFamily.Amoeba ? .32f + shape.Protrusion * .55f : 0;
                var deformation = new MembraneDeformation(0, pseudopods, 0, curve.Taper, curve.Arc, curve.Shift);
                foreach (var rest in CellMorphology.Build(shape, false).Vertices) {
                    var v = deformation.Apply(rest);
                    float x = v.X - body.OffsetX, z = v.Z - body.OffsetZ;
                    float t = axis > 0 ? Math.Max(-1, Math.Min(1, (x * body.AxisX + z * body.AxisZ) / axis)) : 0;
                    x -= t * body.AxisX; z -= t * body.AxisZ;
                    Assert.Less(Math.Sqrt(x * x + z * z) - body.Radius, .12, $"{shape.Family}: membrane sticks out of the solid outline");
                    minX = Math.Min(minX, v.X); maxX = Math.Max(maxX, v.X); minZ = Math.Min(minZ, v.Z); maxZ = Math.Max(maxZ, v.Z);
                }
                Assert.That(2 * (Math.Abs(body.AxisX) + body.Radius), Is.EqualTo(maxX - minX).Within(.15), $"{shape.Family}: length");
                Assert.That(2 * (Math.Abs(body.AxisZ) + body.Radius), Is.EqualTo(maxZ - minZ).Within(.15), $"{shape.Family}: width");
            }
            Assert.AreEqual(8, seen.Count);
        }

        [Test] public void NewbornContactPointLiesOnItsOutlineNextToTheParent()
        {
            for (int n = 0; n < 24; n++) {
                var parent = At(10, 10, 0, Genes(), 24); parent.Age = 6;
                var world = new Simulation(Config(), (uint)(n + 1), new[] { parent });
                Assert.IsTrue(world.TryControl(1)); Assert.IsTrue(world.RequestDivision(DivisionConnection.Natural));
                world.Step();
                Cell mother = world.GetCell(0), child = world.GetCell(1);
                CellBody.ContactPoint(child, mother, world.WorldSize, out float x, out float z);
                // A tiny probe at the contact point must be next to the mother, not at the far end of the newborn.
                var probe = At(child.X + x, child.Z + z, 0, Genes(.4f)); probe.Genes.Size = .001f; probe.Growth = 1;
                Assert.That(CellBody.Gap(CellBody.Of(probe), CellBody.Of(mother), probe.X - mother.X, probe.Z - mother.Z, out _, out _),
                    Is.InRange(-.01f, .08f), $"Seed {n + 1}");
            }
        }

        [Test] public void PredatorStillFeedsOnPreyItTouches()
        {
            var hunter = Genes(1.4f, 1.2f); hunter.Predation = 1; hunter.Sensitivity = 1;
            var cfg = Config(); cfg.Ecosystem = true;
            var world = new Simulation(cfg, 7, new[] { At(8, 10, 0, hunter, 15), At(10, 10, 0, Genes(.7f, .1f), 8) });
            for (int t = 0; t < 600 && world.PredationDeaths == 0; t++) { world.Step(); Assert.GreaterOrEqual(Deepest(world), -Tolerance); }
            Assert.AreEqual(1, world.PredationDeaths);
        }

        [Test] public void ColonyKeepsItsBondsWhenAStrangerPushesIt()
        {
            var sticky = Genes(1, .1f); sticky.Adhesion = 1;
            var world = new Simulation(Config(), 7, new[] { At(10, 10, 0, sticky), At(10.6f, 10, 0, sticky), At(7, 10, 0, Genes(1, 1.5f)) });
            for (int t = 0; t < 100 && world.ColonyCount == 0; t++) world.Step();
            Assert.AreEqual(1, world.ColonyCount);
            float start = world.GetCell(0).X;
            Assert.IsTrue(world.TryControl(3)); world.SetControlInput(1, 0);
            for (int t = 0; t < 120; t++) {
                world.Step();
                Assert.GreaterOrEqual(Deepest(world), -Tolerance);
                Cell a = world.GetCell(0), b = world.GetCell(1);
                Assert.That(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)), Is.EqualTo(.58).Within(.001));
            }
            Assert.AreEqual(1, world.ColonyCount);
        }
    }
}

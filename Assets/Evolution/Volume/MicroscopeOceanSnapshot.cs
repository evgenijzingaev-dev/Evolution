using System;
using System.Collections.Generic;
using Evolution.Core;

namespace Evolution.Volume
{
    // Presents the paused 2D world to the existing 3D ocean renderer.
    public sealed class MicroscopeOceanSnapshot : IVolumeRenderWorld
    {
        readonly Simulation world;
        readonly VolumeAgent[] cells;
        readonly Dictionary<int, int> indices;
        readonly List<FoodCloud> food = new List<FoodCloud>();

        public MicroscopeOceanSnapshot(Simulation world, V3 focus, double time)
        {
            this.world = world;
            ActiveCenter = focus;
            Time = time;
            cells = new VolumeAgent[world.Count];
            indices = new Dictionary<int, int>(world.Count);
            for (int i = 0; i < world.Count; i++) {
                var cell = world.GetCell(i);
                var point = Project(cell.X, cell.Z);
                var direction = new V3((float)Math.Cos(cell.Heading), 0, (float)Math.Sin(cell.Heading));
                cells[i] = new VolumeAgent {
                    Biology = cell, Identity = "microscope/" + cell.Id, Alive = true,
                    Position = point, Previous = point, Direction = direction, PreviousDirection = direction,
                    Velocity = new V3(cell.VelocityX, 0, cell.VelocityZ), FedAt = double.NegativeInfinity
                };
                indices.Add(cell.Id, i);
            }

            int grid = world.Config.GridSize;
            float tile = world.WorldSize / grid;
            for (int i = 0; i < grid * grid; i++) {
                var point = Project((i % grid + .5f) * tile, (i / grid + .5f) * tile);
                // A close-up samples local tiles around the selected cell.
                if ((point - focus).Sqr > 22 * 22) continue;
                float substrate = world.GetNutrient(i), organic = world.GetOrganicEnergy(i);
                if (substrate <= 0 && organic <= 0) continue;
                food.Add(new FoodCloud { Position = point, Radius = tile * .45f, Pattern = i, Substrate = substrate, Organic = organic });
            }
        }

        V3 Project(float x, float z) => new V3(
            ActiveCenter.X + Observation.PeriodicDelta(x - ActiveCenter.X, world.WorldSize), ActiveCenter.Y,
            ActiveCenter.Z + Observation.PeriodicDelta(z - ActiveCenter.Z, world.WorldSize));

        public int Count => cells.Length;
        int IVolumeRenderWorld.Controlled => -1;
        public VolumeAgent Get(int index) => cells[index];
        public int IndexOf(int id) => indices.TryGetValue(id, out int index) ? index : -1;
        public int BondParent(int index) => IndexOf(cells[index].Biology.BondParentId);
        public int FoodCount => food.Count;
        public FoodCloud GetFood(int index) => food[index];
        public double Time { get; }
        public V3 ActiveCenter { get; }
        public float PeriodicSpan => world.WorldSize;
        public OceanSample Sample(V3 position) => world.EnvironmentAt(position.X, position.Z);
        public float Temperature(V3 position) => Sample(position).Temperature;
        public V3 Current(V3 position)
        {
            var sample = Sample(position);
            return new V3(sample.CurrentX, 0, sample.CurrentZ);
        }
        public float FoodPotential(int index, Cell organism)
        {
            var resource = food[index];
            var sample = Sample(resource.Position);
            organism.Energy = 0;
            organism.Budget = default;
            Ecology.Photosynthesize(ref organism, ref resource.Substrate, sample, 1);
            Biology.Feed(ref organism, ref resource.Substrate, ref resource.Organic, sample.Temperature, 1);
            return organism.Energy;
        }
        // The 2D simulation has no 3D vents, depth niches, or VolumeWorld life journal.
        LifeJournal IVolumeRenderWorld.Life => null;
        bool IVolumeRenderWorld.Niches => false;
        IReadOnlyList<V3> IVolumeRenderWorld.Obstacles => Array.Empty<V3>();
        V3 IVolumeRenderWorld.FlowOffset => default;
        NicheSample IVolumeRenderWorld.EnvironmentAt(V3 position) => default;
    }
}

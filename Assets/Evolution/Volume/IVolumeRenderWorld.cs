using System.Collections.Generic;
using Evolution.Core;

namespace Evolution.Volume
{
    // Data read by the ocean renderer, shared by the live 3D ocean and the 2D inspection.
    public interface IVolumeRenderWorld
    {
        int Count { get; }
        int Controlled { get; }
        VolumeAgent Get(int index);
        int BondParent(int index);
        int FoodCount { get; }
        FoodCloud GetFood(int index);
        float FoodPotential(int index, Cell organism);
        double Time { get; }
        LifeJournal Life { get; }
        bool Niches { get; }
        IReadOnlyList<V3> Obstacles { get; }
        V3 FlowOffset { get; }
        V3 ActiveCenter { get; }
        float PeriodicSpan { get; }
        V3 Current(V3 position);
        float Temperature(V3 position);
        OceanSample Sample(V3 position);
        NicheSample EnvironmentAt(V3 position);
    }
}

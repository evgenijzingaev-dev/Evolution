using System;

namespace Evolution.Core
{
    public enum DivisionConnection { Natural, Separate, Retain }
    public enum DivisionBlock { None, NoControl, PopulationFull, Immature, Growing, Energy, Adhesion, ColonyFull, NoSocket, Incompatible, Somatic }

    public sealed partial class Simulation
    {
        public int ControlledId { get; private set; }
        public int LastOffspringId { get; private set; }
        public int LastDivisionParentId { get; private set; }
        public long LastDivisionTick { get; private set; }
        public DivisionConnection LastDivisionConnection { get; private set; }
        public DivisionBlock LastDivisionBlock { get; private set; }
        float controlX, controlZ;
        DivisionConnection? divisionRequest;
        public bool TryControl(int id)
        {
            if (!Observation.TryFind(this, id, out _)) return false;
            ReleaseControl(); ControlledId = id; LastOffspringId = LastDivisionParentId = 0;
            LastDivisionConnection = DivisionConnection.Natural;
            return true;
        }
        public void ReleaseControl()
        {
            ClearControl();
            LastDivisionBlock = DivisionBlock.None;
        }
        void ClearControl() { ControlledId = 0; controlX = controlZ = 0; divisionRequest = null; attackHeld = boostHeld = defenseHeld = false; }
        public void SetControlInput(float x, float z)
        {
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z))
                throw new ArgumentException("Invalid movement command");
            double length = Math.Sqrt((double)x * x + (double)z * z);
            double divisor = Math.Max(1, length);
            controlX = (float)(x / divisor); controlZ = (float)(z / divisor);
        }
        public DivisionBlock GetDivisionBlock(DivisionConnection choice)
        {
            if (choice < DivisionConnection.Natural || choice > DivisionConnection.Retain)
                throw new ArgumentOutOfRangeException(nameof(choice));
            if (!colonies.TryGetIndex(ControlledId, out int index)) return DivisionBlock.NoControl;

            var parent = cells[index];
            var block = BirthBlock(parent, Count);
            if (block != DivisionBlock.None || choice != DivisionConnection.Retain) return block;

            // Estimate the bud from its parent's genes. The real mutation is checked again on commit.
            var bud = new Cell { Genes = parent.Genes };
            if (!Biology.TryDivide(ref parent, ref bud)) return DivisionBlock.Energy;
            return colonies.AttachmentBlock(parent, bud, index, config);
        }

        public bool RequestDivision() => RequestDivision(DivisionConnection.Natural);

        public bool RequestDivision(DivisionConnection choice)
        {
            LastDivisionBlock = GetDivisionBlock(choice);
            divisionRequest = LastDivisionBlock == DivisionBlock.None ? choice : (DivisionConnection?)null;
            return divisionRequest.HasValue;
        }

        DivisionBlock BirthBlock(in Cell parent, int population)
        {
            if (!Biology.ReproductiveCell(parent)) return DivisionBlock.Somatic;
            if (population >= cells.Length) return DivisionBlock.PopulationFull;
            if (parent.Generation > 0 && parent.Growth < 1) return DivisionBlock.Growing;
            if (parent.Age < Multicellularity.MaturityAge(parent)) return DivisionBlock.Immature;
            return Biology.CanDivide(parent) ? DivisionBlock.None : DivisionBlock.Energy;
        }
    }
}

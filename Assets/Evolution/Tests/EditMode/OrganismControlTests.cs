using System;
using Evolution.Core;
using NUnit.Framework;

namespace Evolution.Tests
{
    public sealed class OrganismControlTests
    {
        static Genome Genes(float adhesion = 0) => new Genome { Size = 1, Speed = 1, Uptake = 1, PreferredTemperature = 22, Adhesion = adhesion, ColonySize = 1 };
        static Cell Founder(float energy = 14, float age = 0, float x = 4, float adhesion = 0) => new Cell { Genes = Genes(adhesion), Energy = energy, Age = age, X = x, Z = 4 };
        static SimulationConfig Config() => new SimulationConfig { InitialPopulation = 0, InitialNutrients = 0, NutrientRegeneration = 0, MutationProbability = 0, Capacity = 16, WorldSize = 10 };
        [Test] public void EnterAndExitDoNotChangeCellsOrRandomnessAndAutonomyResumes()
        {
            var a = new Simulation(Config(),42,new[] { Founder() }); var b = new Simulation(Config(),42,new[] { Founder() });
            var before = a.GetCell(0); uint random = a.RandomState;
            Assert.IsTrue(a.TryControl(before.Id)); a.SetControlInput(1,0); a.ReleaseControl();
            Assert.AreEqual(before,a.GetCell(0)); Assert.AreEqual(random,a.RandomState); Assert.AreEqual(0,a.Tick);
            a.Step(); b.Step(); Assert.AreEqual(a.GetCell(0),b.GetCell(0)); Assert.AreEqual(a.RandomState,b.RandomState);
        }
        [Test] public void InputIsBoundedAndInactiveWorldKeepsMoving()
        {
            var a = new Simulation(Config(),42,new[] { Founder(x:9.99f), Founder(x:2) });
            a.TryControl(1); a.SetControlInput(100,0); var other = a.GetCell(1); a.Step();
            Assert.That(Observation.PeriodicDelta(a.GetCell(0).X - 9.99f,10),Is.InRange(.001f,.049f));
            Assert.That(a.GetCell(0).Z,Is.EqualTo(4)); Assert.AreNotEqual(other.X,a.GetCell(1).X);
            a.SetControlInput(0,0); var stationary = a.GetCell(0); a.Step();
            Assert.Greater(Observation.PeriodicDelta(a.GetCell(0).X - stationary.X,10),0);
            Assert.Less(a.GetCell(0).VelocityX,stationary.VelocityX); Assert.AreEqual(stationary.Z,a.GetCell(0).Z);
            Assert.Less(a.GetCell(0).Energy,stationary.Energy);
            Assert.Throws<ArgumentException>(() => a.SetControlInput(float.NaN,0));
        }
        [Test] public void ControlledCellsPayNormalCostsAndCanStarve()
        {
            var cfg = Config(); var a = new Simulation(cfg,42,new[] { Founder(.01f) });
            a.TryControl(1); a.Step(); Assert.AreEqual(0,a.Count); Assert.AreEqual(0,a.ControlledId); Assert.AreEqual(1,a.Deaths);
            var b = new Simulation(cfg,42,new[] { Founder() }); var c = new Simulation(cfg,42,new[] { Founder() });
            b.TryControl(1); b.SetControlInput(0,0); b.Step(); c.Step(); Assert.Greater(b.GetCell(0).Energy,c.GetCell(0).Energy);
        }
        [Test] public void ManualDivisionUsesNormalProvisioningAndChildCanBeControlled()
        {
            var a = new Simulation(Config(),42,new[] { Founder(24,5) }); a.TryControl(1); a.Step();
            Assert.AreEqual(0,a.Births); Assert.IsTrue(a.RequestDivision()); float before = a.GetCell(0).Energy;
            a.Step(); Assert.AreEqual(1,a.Births); Assert.AreEqual(1,a.LastDivisionParentId);
            Assert.IsTrue(Observation.TryFind(a,a.LastOffspringId,out var child)); Assert.AreEqual(1,child.ParentId);
            Assert.AreEqual(Genes(),child.Genes); Assert.Less(a.GetCell(0).Energy + child.Energy,before);
            Assert.IsTrue(a.TryControl(child.Id)); Assert.AreEqual(child.Id,a.ControlledId);
            Assert.IsFalse(a.RequestDivision());
        }
        [Test] public void InvalidControlAndFullPopulationCannotCreateBirths()
        {
            var cfg = Config(); cfg.Capacity = 1;
            var a = new Simulation(cfg,42,new[] { Founder(24,5) }); a.TryControl(1);
            Assert.IsFalse(a.TryControl(999)); Assert.AreEqual(1,a.ControlledId);
            Assert.IsFalse(a.RequestDivision()); a.Step(); Assert.AreEqual(0,a.Births);
        }
        [Test] public void SeparateAndRetainBothPayForTheChildButOnlyRetainFundsABondAndSharesEnergy()
        {
            var founder = Founder(24,5,adhesion:1);
            founder.Genes.Transport = 1;
            var separate = new Simulation(Config(),42,new[] { founder });
            var retain = new Simulation(Config(),42,new[] { founder });
            Assert.IsTrue(separate.TryControl(1)); Assert.IsTrue(retain.TryControl(1));
            Assert.AreEqual(DivisionBlock.None, separate.GetDivisionBlock(DivisionConnection.Separate));
            Assert.AreEqual(DivisionBlock.None, retain.GetDivisionBlock(DivisionConnection.Retain));
            Assert.IsTrue(separate.RequestDivision(DivisionConnection.Separate));
            Assert.IsTrue(retain.RequestDivision(DivisionConnection.Retain));
            separate.Step(); retain.Step();

            var freeParent = separate.GetCell(0); var freeChild = separate.GetCell(1);
            var bondedParent = retain.GetCell(0); var bondedChild = retain.GetCell(1);
            Assert.AreEqual(1, separate.Births); Assert.AreEqual(1, retain.Births);
            Assert.AreEqual(1, freeChild.ParentId); Assert.AreEqual(1, bondedChild.ParentId);
            Assert.AreEqual(DivisionConnection.Separate, separate.LastDivisionConnection);
            Assert.AreEqual(DivisionConnection.Retain, retain.LastDivisionConnection);
            Assert.AreEqual(0, freeChild.BondParentId); Assert.AreEqual(1, bondedChild.BondParentId);
            Assert.AreEqual(0, separate.ColonyCount); Assert.AreEqual(1, retain.ColonyCount);
            Assert.Greater(freeParent.Budget.Division, 0);
            Assert.AreEqual(freeParent.Budget.Division, bondedParent.Budget.Division);
            Assert.AreEqual(0, freeParent.Budget.Contact); Assert.AreEqual(0, freeChild.Budget.Contact);
            Assert.AreEqual(Multicellularity.BondCost, bondedParent.Budget.Contact);
            Assert.AreEqual(Multicellularity.BondCost, bondedChild.Budget.Contact);
            Assert.That(freeParent.Energy - bondedParent.Energy, Is.EqualTo(Multicellularity.BondCost).Within(1e-5));
            Assert.That(freeChild.Energy - bondedChild.Energy, Is.EqualTo(Multicellularity.BondCost).Within(1e-5));

            float deltaX = Observation.PeriodicDelta(freeChild.X - freeParent.X, separate.WorldSize);
            float deltaZ = Observation.PeriodicDelta(freeChild.Z - freeParent.Z, separate.WorldSize);
            Assert.IsTrue(separate.TryControl(freeChild.Id));
            separate.SetControlInput(deltaX * 2, deltaZ * 2);
            separate.Step(); retain.Step();
            Assert.AreEqual(0, separate.GetCell(1).BondParentId);
            Assert.AreEqual(0, separate.EnergyTransferred);
            Assert.Greater(retain.EnergyTransferred, 0);
            Assert.Greater(retain.GetCell(1).Budget.Transport, 0);
        }
        [Test] public void IneligiblePreservationDoesNotTurnIntoAnUnconnectedBirth()
        {
            var world = new Simulation(Config(),42,new[] { Founder(24,5) });
            Assert.IsTrue(world.TryControl(1));
            Assert.AreEqual(DivisionBlock.Adhesion, world.GetDivisionBlock(DivisionConnection.Retain));
            Assert.IsFalse(world.RequestDivision(DivisionConnection.Retain));
            world.Step();
            Assert.AreEqual(0, world.Births);
            Assert.AreEqual(DivisionBlock.Adhesion, world.LastDivisionBlock);
            Assert.IsTrue(world.RequestDivision(DivisionConnection.Separate));
            world.Step();
            Assert.AreEqual(1, world.Births);
            Assert.AreEqual(DivisionBlock.None, world.LastDivisionBlock);
        }
        [Test] public void QueuedPreservationFailsWithoutPayingWhenUpkeepDropsEnergyBelowThreshold()
        {
            var founder = Founder(24 * .85f,5,adhesion:1);
            var world = new Simulation(Config(),42,new[] { founder });
            var noAttempt = new Simulation(Config(),42,new[] { founder });
            Assert.IsTrue(world.TryControl(1)); Assert.IsTrue(noAttempt.TryControl(1));
            Assert.IsTrue(world.RequestDivision(DivisionConnection.Retain));
            world.Step(); noAttempt.Step();

            Assert.AreEqual(DivisionBlock.Energy, world.LastDivisionBlock);
            Assert.AreEqual(0, world.LastOffspringId);
            Assert.AreEqual(0, world.Births);
            Assert.AreEqual(noAttempt.GetCell(0), world.GetCell(0));
            Assert.AreEqual(noAttempt.RandomState, world.RandomState);
        }
        [Test] public void IncompatibleMutationCancelsTheWholeRequestedBirth()
        {
            var config = Config(); config.MutationProbability = config.MutationStrength = 1;
            var founder = Founder(24,5,adhesion:1);
            var world = new Simulation(config,42,new[] { founder });
            var noAttempt = new Simulation(config,42,new[] { founder });
            Assert.IsTrue(world.TryControl(1)); Assert.IsTrue(noAttempt.TryControl(1));
            Assert.IsTrue(world.RequestDivision(DivisionConnection.Retain));
            world.Step(); noAttempt.Step();

            Assert.AreEqual(DivisionBlock.Incompatible, world.LastDivisionBlock);
            Assert.AreEqual(0, world.Births);
            Assert.AreEqual(1, world.History.Count);
            Assert.AreEqual(noAttempt.GetCell(0), world.GetCell(0));
            Assert.AreEqual(noAttempt.RandomState, world.RandomState);
        }
        [Test] public void SelectingColonyMemberSteersItsRootAndPreservesTheBond()
        {
            var a = new Simulation(Config(),42,new[] { Founder(24,5,adhesion:1) });
            a.Step(); Assert.AreEqual(1,a.ColonyCount); var child = a.GetCell(1); a.TryControl(child.Id); a.SetControlInput(0,1);
            var root = a.GetCell(0); for (int i = 0; i < 10; i++) a.Step(); Assert.Greater(a.GetCell(0).X,root.X); Assert.Less(a.GetCell(0).Heading,1.5708f);
            Assert.Greater(a.GetCell(0).Z,root.Z); Assert.AreEqual(root.Id,a.GetCell(1).BondParentId);
        }
        [Test] public void ReleaseClearsQueuedDivisionAndControlDoesNotPreventAgingDeath()
        {
            var a = new Simulation(Config(),42,new[] { Founder(24,5) }); a.TryControl(1); a.RequestDivision(); a.ReleaseControl();
            a.TryControl(1); a.Step(); Assert.AreEqual(0,a.Births);
            var cfg = Config(); cfg.MaxAge = 1;
            a = new Simulation(cfg,42,new[] { Founder(age:.99f) }); a.TryControl(1); a.Step();
            Assert.AreEqual(0,a.Count); Assert.AreEqual(0,a.ControlledId);
        }
    }
}

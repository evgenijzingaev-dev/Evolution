using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Evolution.Core;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class WorldSaveTests
    {
        string folder;
        string Path1 => Path.Combine(folder, "world.save");
        [SetUp] public void MakeFolder() { folder = Path.Combine(Path.GetTempPath(), "evolution-save-" + Guid.NewGuid().ToString("N")); }
        [TearDown] public void RemoveFolder() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        static Simulation Lived(uint seed, int steps, bool everyBodyForm = false)
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 60, GridSize = 48, Capacity = 1024 };
            var world = everyBodyForm ? new Simulation(cfg, seed)
                : new Simulation(cfg = cfg.WithScarceFood(), seed, StarterPopulation.Create(cfg, seed));
            world.Intervene(InterventionKind.Food, 10, 10); world.Intervene(InterventionKind.Current, 30, 40, 1, 1);
            for (int i = 0; i < steps; i++) world.Step();
            return world;
        }
        // An odd tick falls between the shade, steering and census rounds, where hidden state would show.
        [TestCase(42u, 3001, false)] [TestCase(7u, 2003, true)] [TestCase(3u, 0, false)]
        public void LoadedWorldContinuesExactlyLikeTheOriginal(uint seed, int steps, bool everyBodyForm)
        {
            var original = Lived(seed, steps, everyBodyForm);
            var loaded = WorldSave.Read(WorldSave.Write(original, seed), out uint savedSeed);
            Assert.AreEqual(seed, savedSeed); Assert.AreEqual(original.ColonyCount, loaded.ColonyCount);
            for (int i = 0; i < 1000; i++) { original.Step(); loaded.Step(); }
            Assert.Greater(original.Count, 0); Assert.AreEqual(original.Count, loaded.Count);
            for (int i = 0; i < original.Count; i++) Assert.AreEqual(original.GetCell(i), loaded.GetCell(i));
            CollectionAssert.AreEqual(WorldSave.Write(original, seed), WorldSave.Write(loaded, seed));
        }
        [Test] public void AWorldSavedAtNightInAnEpidemicGoesOnTheSame()
        {
            var cfg = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, WorldSize = 120, GridSize = 96 }.WithScarceFood();
            var original = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42));
            while (original.Tick < 12000 && (original.Viruses.Sick < Viruses.Outbreak || original.Daylight > .7f)) original.Step();
            Assert.Less(original.Daylight, .7f); Assert.GreaterOrEqual(original.Viruses.Sick, Viruses.Outbreak);
            var loaded = WorldSave.Read(WorldSave.Write(original, 42), out _);
            Assert.AreEqual(original.Daylight, loaded.Daylight); Assert.AreEqual(original.Viruses.Sick, loaded.Viruses.Sick);
            for (int i = 0; i < 1500; i++) { original.Step(); loaded.Step(); }
            CollectionAssert.AreEqual(WorldSave.Write(original, 42), WorldSave.Write(loaded, 42));
        }
        [TestCase(42u, false)] [TestCase(7u, true)]
        public void TheWorldDoesNotDependOnTheNumberOfCores(uint seed, bool everyBodyForm)
        {
            int usual = Workers.ShareFrom;
            try {
                Workers.ShareFrom = int.MaxValue; var alone = WorldSave.Write(Lived(seed, 2500, everyBodyForm), seed);
                Workers.ShareFrom = 1; var shared = WorldSave.Write(Lived(seed, 2500, everyBodyForm), seed);
                CollectionAssert.AreEqual(alone, shared);
            } finally { Workers.ShareFrom = usual; }
        }
        [Test] public void EveryFieldOfACellAndOfTheConfigIsSaved()
        {
            int next = 1; object cell = new Cell(); Fill(ref cell, ref next);
            var bytes = new MemoryStream(); var body = (Cell)cell;
            WorldSave.Body(new SaveArchive(new BinaryWriter(bytes), WorldSave.FormatVersion), ref body); bytes.Position = 0;
            var read = new Cell(); WorldSave.Body(new SaveArchive(new BinaryReader(bytes), WorldSave.FormatVersion), ref read);
            Same(cell, read);
            var config = new SimulationConfig { OceanZones = true, Ecosystem = true, NaturalEvents = true, Capacity = 9, InitialPopulation = 3, GridSize = 5,
                MaxColonyCells = 7, WorldSize = 11, StepSeconds = .1f, InitialNutrients = 1.5f, NutrientRegeneration = .3f, NutrientCapacity = 6, Temperature = 21,
                MutationProbability = .4f, MutationStrength = .2f, MaxAge = 90, InitialOrganicEnergy = 2, OrganicDecayRate = .01f, OrganicRain = .05f, DayLength = 50, Viruses = true, Symbiosis = true, Places = true, Dormancy = true, Skeletons = true, Storms = true, Ageing = true };
            var usual = new SimulationConfig();
            foreach (var field in typeof(SimulationConfig).GetFields()) Assert.AreNotEqual(field.GetValue(usual), field.GetValue(config), field.Name + " must differ here to be tested.");
            Same(config, WorldSave.Read(WorldSave.Write(new Simulation(config, 1), 1), out _).Config);
        }
        static void Fill(ref object value, ref int next)
        {
            foreach (var field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) {
                object part = field.GetValue(value); var type = field.FieldType;
                if (type == typeof(float)) part = next++ + .5f;
                else if (type == typeof(int)) part = next++;
                else if (type == typeof(bool)) part = true;
                else if (type.IsEnum) part = Enum.ToObject(type, 1);
                else Fill(ref part, ref next);
                field.SetValue(value, part);
            }
        }
        static void Same(object expected, object actual)
        {
            foreach (var field in expected.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) {
                object a = field.GetValue(expected), b = field.GetValue(actual);
                if (field.FieldType.IsPrimitive || field.FieldType.IsEnum) Assert.AreEqual(a, b, "Not saved: " + field.Name);
                else Same(a, b);
            }
        }
        [Test] public void AWorldInTheFirstFormatStillOpensAndGetsTheOrganicFloor()
        {
            var world = Lived(7, 500); var old = WorldSave.Read(WorldSave.Write(world, 7, 1), out _);
            Assert.AreEqual(world.Count, old.Count); Assert.Greater(old.Config.OrganicRain, 0);
            for (int i = 0; i < 200; i++) old.Step();
            Assert.Greater(old.OrganicRained, 0); Assert.IsFalse(old.Regions[WorldRegion.Depths].Open);
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(11)] [TestCase(12)]
        public void WorldsOfEveryOlderFormatLiveOn(int version)
        {
            var world = Lived(7, 1500); var old = WorldSave.Read(WorldSave.Write(world, 7, version), out _);
            Assert.AreEqual(world.Count, old.Count); Assert.AreEqual(version < 4 ? 0 : 240, old.Config.DayLength, "An old world keeps its endless day."); Assert.AreEqual(version >= 5, old.Config.Viruses); Assert.AreEqual(version >= 6, old.Config.Symbiosis);
            Assert.AreEqual(version >= 9, old.Config.Places); Assert.AreEqual(version >= 10, old.Config.Dormancy); Assert.AreEqual(version >= 11, old.Config.Skeletons); Assert.AreEqual(version >= 12, old.Config.Storms); Assert.IsFalse(old.Config.Ageing); Assert.AreEqual(version >= 7 ? 0 : world.Tick, old.Memory.Since, "An old world is remembered from now on."); Assert.AreEqual(world.Journal.Milestones.Count, old.Journal.Milestones.Count);
            for (int i = 0; i < 300; i++) old.Step();
            Assert.Greater(old.Count, 0); Assert.GreaterOrEqual(old.Species.Living, 1);
            int known = 0; for (int i = 0; i < old.Count; i++) if (old.Species.TryFind(old.GetCell(i).SpeciesId, out _)) known++;
            Assert.AreEqual(old.Count, known, "Every cell belongs to a species.");
        }
        [Test] public void DamagedDataIsRefusedWithoutAWorld()
        {
            var good = WorldSave.Write(Lived(1, 50), 1);
            var random = new System.Random(5);
            for (int i = 0; i < 200; i++) {
                var bad = (byte[])good.Clone(); bad[random.Next(bad.Length)] ^= (byte)(1 << random.Next(8));
                Assert.Throws<InvalidDataException>(() => WorldSave.Read(bad, out _));
            }
            var half = new byte[good.Length / 2]; Array.Copy(good, half, half.Length);
            foreach (var bad in new[] { half, new byte[0], new byte[] { 1, 2, 3 }, null })
                Assert.Throws<InvalidDataException>(() => WorldSave.Read(bad, out _));
        }
        [Test] public void ADamagedFileFallsBackToThePreviousWorldAndDoesNotReplaceIt()
        {
            Assert.IsNull(WorldFile.TryRead(Path1, out _), "No file yet.");
            var world = Lived(1, 20); WorldFile.Write(Path1, WorldSave.Write(world, 1));
            for (int i = 0; i < 20; i++) world.Step();
            WorldFile.Write(Path1, WorldSave.Write(world, 1));
            Assert.AreEqual(40, WorldFile.TryRead(Path1, out _).Tick);
            File.WriteAllText(Path1, "broken");
            Assert.AreEqual(20, WorldFile.TryRead(Path1, out uint seed).Tick); Assert.AreEqual(1, seed);
            for (int i = 0; i < 20; i++) world.Step();
            WorldFile.Write(Path1, WorldSave.Write(world, 1));
            Assert.AreEqual(60, WorldFile.TryRead(Path1, out _).Tick);
            File.Delete(Path1);
            Assert.AreEqual(20, WorldFile.TryRead(Path1, out _).Tick, "The broken file must not have become the backup.");
            File.WriteAllText(WorldFile.BackupOf(Path1), ""); Assert.IsNull(WorldFile.TryRead(Path1, out _));
        }
    }
}

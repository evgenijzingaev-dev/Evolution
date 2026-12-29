using System.Collections.Generic;
using Evolution.Core;
using Evolution.Localization;
using NUnit.Framework;
namespace Evolution.Tests
{
    public sealed class SpeciesTreeTests
    {
        static readonly EvolutionJournal Journal = new EvolutionJournal();
        static Cell[] Cells(int count)
        {
            var cells = new Cell[count];
            for (int i = 0; i < count; i++) cells[i] = new Cell { Id = i + 1, Genes = StarterPopulation.Species(22) };
            return cells;
        }
        static void Change(Cell[] cells, int from, int to)
        {
            for (int i = from; i < to; i++) { cells[i].Genes.Photosynthesis = 0; cells[i].Genes.Predation = 1; cells[i].Genes.Membrane = 1; }
        }
        [Test] public void OnlyAGroupOfClearlyDifferentCellsBecomesASpecies()
        {
            var tree = new SpeciesTree(); var cells = Cells(40); tree.Begin(cells, 40, 0);
            tree.Survey(cells, 40, 100, Journal); Assert.AreEqual(1, tree.Count);
            Change(cells, 0, SpeciesTree.FoundingCells - 1);
            tree.Survey(cells, 40, 200, Journal); Assert.AreEqual(1, tree.Count, "Too few cells.");
            Change(cells, 0, SpeciesTree.FoundingCells);
            tree.Survey(cells, 40, 300, Journal); Assert.AreEqual(2, tree.Count); Assert.AreEqual(2, tree.Living);
            var hunter = tree[1];
            Assert.AreEqual(1, hunter.ParentId); Assert.AreEqual(SpeciesKind.Hunter, hunter.Kind); Assert.AreEqual(14, hunter.Mark);
            Assert.AreEqual(SpeciesTree.FoundingCells, hunter.Population); Assert.AreEqual(300, hunter.AppearedTick);
            for (int i = 0; i < 40; i++) Assert.AreEqual(i < SpeciesTree.FoundingCells ? 2 : 1, cells[i].SpeciesId);
            Assert.AreEqual(EvolutionRecordKind.SpeciesAppeared, Journal.GetRecent(0).Kind);
            tree.Survey(cells, SpeciesTree.FoundingCells, 400, Journal);
            Assert.IsFalse(tree[0].Alive); Assert.AreEqual(400, tree[0].ExtinctTick); Assert.AreEqual(1, tree.Living);
            Assert.AreEqual(EvolutionRecordKind.SpeciesExtinct, Journal.GetRecent(0).Kind);
        }
        [Test] public void ALongStoryKeepsLivingSpeciesAndAValidTree()
        {
            var tree = new SpeciesTree(); var random = new RandomSource(5); var cells = Cells(60); tree.Begin(cells, 60, 0);
            for (int round = 1; round < 1500; round++) {
                int start = round % 3 * 20; var g = Genome.EcologicalFounder(Genome.Founder(ref random), random.State);
                for (int i = start; i < start + 20; i++) cells[i].Genes = g;
                tree.Survey(cells, 60, round, Journal);
            }
            Assert.Greater(tree.Total, SpeciesTree.Capacity); Assert.LessOrEqual(tree.Count, SpeciesTree.Capacity);
            int people = 0; var names = new HashSet<string>();
            for (int i = 0; i < tree.Count; i++) {
                var s = tree[i]; people += s.Population;
                if (i > 0) { Assert.Greater(s.Id, tree[i - 1].Id); Assert.Less(s.ParentId, s.Id); Assert.IsTrue(tree.TryFind(s.ParentId, out _)); }
                Assert.IsTrue(names.Add(GameText.SpeciesName((int)s.Kind, s.Mark, s.Ordinal)));
            }
            Assert.AreEqual(60, people);
            var rows = new List<int>(); var depths = new List<int>(); tree.Order(rows, depths, true);
            Assert.AreEqual(tree.Count, rows.Count); Assert.AreEqual(tree.Count, new HashSet<int>(rows).Count);
            for (int i = 1; i < rows.Count; i++) {
                int above = i - 1; while (depths[above] >= depths[i]) above--;
                Assert.AreEqual(tree[rows[above]].Id, tree[rows[i]].ParentId);
            }
            tree.Order(rows, depths, false); Assert.LessOrEqual(rows.Count, tree.Count);
            int living = 0; foreach (int row in rows) if (tree[row].Alive) living++;
            Assert.AreEqual(tree.Living, living);
        }
        [Test] public void EveryKindAndTraitHasAWord()
        {
            Assert.AreEqual(4, GameText.Get(TextKey.SpeciesKinds).Split(' ').Length);
            Assert.AreEqual(SpeciesTree.Traits * 2, GameText.Get(TextKey.SpeciesMarks).Split(' ').Length);
            Assert.AreEqual("Ловец зубастый", GameText.SpeciesName(3, 14, 1)); Assert.AreEqual("Солнечник первородный", GameText.SpeciesName(1, -1, 1));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class UnifiedDiffTests
    {
        private static string Numbered(params string[] lines) => string.Concat(lines.Select(l => l + "\n"));

        private static readonly string TenLines = Numbered("1", "2", "3", "4", "5", "6", "7", "8", "9", "10");
        private static readonly string TenLinesChanged = Numbered("1", "two", "3", "4", "5", "6", "7", "8", "nine", "10");

        [Test]
        public async Task OneChangedLine()
        {
            var diff = UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n");

            var hunk = await Assert.That(diff.Hunks).HasSingleItem();
            await Assert.That((hunk.OldStart, hunk.OldCount, hunk.NewStart, hunk.NewCount)).IsEqualTo((1, 3, 1, 3));
            await Assert.That(hunk.Lines.Length).IsEqualTo(4);
            await AssertLine(hunk.Lines[0], DiffLineKind.Context, "a", 1, 1);
            await AssertLine(hunk.Lines[1], DiffLineKind.Deleted, "b", 2, null);
            await AssertLine(hunk.Lines[2], DiffLineKind.Inserted, "B", null, 2);
            await AssertLine(hunk.Lines[3], DiffLineKind.Context, "c", 3, 3);
            foreach (var l in hunk.Lines)
                await Assert.That(l.LineEnding).IsEqualTo("\n");
        }

        private static async Task AssertLine(DiffLine line, DiffLineKind kind, string text, int? oldLineNumber, int? newLineNumber)
        {
            await Assert.That(line.Kind).IsEqualTo(kind);
            await Assert.That(line.Text).IsEqualTo(text);
            await Assert.That(line.OldLineNumber).IsEqualTo(oldLineNumber);
            await Assert.That(line.NewLineNumber).IsEqualTo(newLineNumber);
        }

        [Test]
        public async Task IdenticalTexts()
        {
            var diff = UnifiedDiff.Create("a\nb\n", "a\nb\n");

            await Assert.That(diff.Hunks).IsEmpty();
            await Assert.That(diff.ToText()).IsEqualTo("");
            await Assert.That(diff.ToText("old", "new")).IsEqualTo("");
        }

        [Test]
        public async Task WindowsLineEndings()
        {
            var lines = (await Assert.That(UnifiedDiff.Create("a\r\nb\r\n", "a\r\nc\r\n").Hunks).HasSingleItem()).Lines;

            var deleted = await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Deleted);
            var inserted = await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Inserted);
            await Assert.That((deleted.Text, deleted.LineEnding)).IsEqualTo(("b", "\r\n"));
            await Assert.That((inserted.Text, inserted.LineEnding)).IsEqualTo(("c", "\r\n"));
        }

        [Test]
        public async Task DistantChangesGiveTwoHunks()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 1 });

            await Assert.That(diff.Hunks.Length).IsEqualTo(2);
            await Assert.That((diff.Hunks[0].OldStart, diff.Hunks[0].OldCount)).IsEqualTo((1, 3));
            await Assert.That((diff.Hunks[1].OldStart, diff.Hunks[1].OldCount)).IsEqualTo((8, 3));
        }

        [Test]
        public async Task CloseChangesShareAHunk()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 3 });

            var hunk = await Assert.That(diff.Hunks).HasSingleItem();
            await Assert.That((hunk.OldStart, hunk.OldCount)).IsEqualTo((1, 10));
            var all = await Assert.That(UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = int.MaxValue }).Hunks).HasSingleItem();
            await Assert.That((all.OldStart, all.OldCount, all.NewStart, all.NewCount)).IsEqualTo((1, 10, 1, 10));
        }

        [Test]
        public void NegativeContextLinesThrows()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { ContextLines = -1 }));
        }

        [Test]
        public void UndefinedOrLineInlineGranularityThrows()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { InlineGranularity = (DiffGranularity)42 }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Line }));
        }

        [Test]
        public void NullArgumentsThrow()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => UnifiedDiff.Create(null!, "b"));
            Assert.ThrowsExactly<ArgumentNullException>(() => UnifiedDiff.Create("a", null!));
            var diff = UnifiedDiff.Create("a", "b");
            Assert.ThrowsExactly<ArgumentNullException>(() => diff.ToText(null!, "new"));
            Assert.ThrowsExactly<ArgumentNullException>(() => diff.ToText("old", null!));
        }

        [Test]
        public async Task CancellationThrows()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Assert.That(() => UnifiedDiff.Create("a\n", "b\n", cancellationToken: cts.Token)).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task WordLevelInlineChange()
        {
            var lines = (await Assert.That(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n").Hunks).HasSingleItem()).Lines;

            await Assert.That((await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Deleted)).Changes).IsEquivalentTo(new[] { new InlineChange(4, 3) }, CollectionOrdering.Matching);
            await Assert.That((await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Inserted)).Changes).IsEquivalentTo(new[] { new InlineChange(4, 4) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task CharacterLevelInlineChange()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Character };
            var lines = (await Assert.That(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n", options).Hunks).HasSingleItem()).Lines;

            await Assert.That((await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Deleted)).Changes).IsEmpty();
            await Assert.That((await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Inserted)).Changes).IsEquivalentTo(new[] { new InlineChange(6, 1) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoInlineChanges()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = null };
            var lines = (await Assert.That(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n", options).Hunks).HasSingleItem()).Lines;

            foreach (var l in lines)
                await Assert.That(l.Changes).IsEmpty();
        }

        [Test]
        public async Task InlineChangesAreProjectedOntoLinesWithoutLineEndings()
        {
            // One line split into two: the block is diffed as a whole, and each range is clipped to its line's text.
            var lines = (await Assert.That(UnifiedDiff.Create("x\none two\ny\n", "x\none\r\ntwo\ny\n").Hunks).HasSingleItem()).Lines;

            var deleted = await Assert.That(lines).HasSingleItem(l => l.Kind == DiffLineKind.Deleted);
            await Assert.That(deleted.Changes).IsEquivalentTo(new[] { new InlineChange(3, 1) }, CollectionOrdering.Matching);
            var inserted = lines.Where(l => l.Kind == DiffLineKind.Inserted).ToList();
            await Assert.That(inserted.Count).IsEqualTo(2);
            await Assert.That((inserted[0].Text, inserted[0].LineEnding)).IsEqualTo(("one", "\r\n"));
            await Assert.That(inserted[0].Changes).IsEmpty();
            await Assert.That(inserted[1].Text).IsEqualTo("two");
            await Assert.That(inserted[1].Changes).IsEmpty();
            foreach (var l in lines.Where(l => l.Kind == DiffLineKind.Context))
                await Assert.That(l.Changes).IsEmpty();
        }

        [Test]
        public async Task InlineChangeSpanningLinesIsSplitPerLine()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Character };
            var lines = (await Assert.That(UnifiedDiff.Create("aaa\nbbb\n", "xxx\nyyy\n", options).Hunks).HasSingleItem()).Lines;

            await Assert.That(lines.Length).IsEqualTo(4);
            foreach (var l in lines)
                await Assert.That(l.Changes).IsEquivalentTo(new[] { new InlineChange(0, 3) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task OneChangedLineAsText()
        {
            await Assert.That(UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n").ToText()).IsEqualTo("@@ -1,3 +1,3 @@\n a\n-b\n+B\n c\n");
        }

        [Test]
        public async Task InsertionWithoutContext()
        {
            var diff = UnifiedDiff.Create("a\n", "a\nb\n", new UnifiedDiffOptions { ContextLines = 0 });

            await Assert.That(diff.ToText()).IsEqualTo("@@ -1,0 +2 @@\n+b\n");
            var hunk = await Assert.That(diff.Hunks).HasSingleItem();
            await Assert.That((hunk.OldStart, hunk.OldCount, hunk.NewStart, hunk.NewCount)).IsEqualTo((2, 0, 2, 1));
        }

        [Test]
        public async Task MissingFinalLineEnding()
        {
            var diff = UnifiedDiff.Create("a\nb", "a\nc");

            await Assert.That(diff.ToText()).IsEqualTo("@@ -1,2 +1,2 @@\n a\n-b\n\\ No newline at end of file\n+c\n\\ No newline at end of file\n");
            foreach (var l in diff.Hunks[0].Lines.Skip(1))
                await Assert.That(l.LineEnding).IsEqualTo("");
        }

        [Test]
        public async Task FileNames()
        {
            await Assert.That(UnifiedDiff.Create("a\n", "b\n").ToText("old.txt", "new.txt")).IsEqualTo("--- old.txt\n+++ new.txt\n@@ -1 +1 @@\n-a\n+b\n");
        }

        [Test]
        public async Task RepeatedCreationGivesEqualOutput()
        {
            var oldText = "The quick brown fox\njumps over\nthe lazy dog.\n" + TenLines;
            var newText = "The quick red fox\njumped over\nthe lazy dog!\n" + TenLinesChanged;
            var options = new UnifiedDiffOptions { ContextLines = 2 };

            var first = UnifiedDiff.Create(oldText, newText, options);
            var second = UnifiedDiff.Create(oldText, newText, options);

            await Assert.That(second.ToText()).IsEqualTo(first.ToText());
            await Assert.That(second).IsEqualTo(first);
            await Assert.That(second.GetHashCode()).IsEqualTo(first.GetHashCode());
            await Assert.That(first.Hunks.SequenceEqual(second.Hunks)).IsTrue();
            await Assert.That(first.Hunks.SelectMany(h => h.Lines).SequenceEqual(second.Hunks.SelectMany(h => h.Lines))).IsTrue();
            await Assert.That(second.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes)).IsEquivalentTo(first.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes), CollectionOrdering.Matching);
            await Assert.That(first.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes)).IsNotEmpty();
        }

        [Test]
        public async Task LineNumbersFollowTheHunk()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 1 });

            var lines = diff.Hunks[1].Lines;
            await Assert.That(lines.Length).IsEqualTo(4);
            await AssertLine(lines[0], DiffLineKind.Context, "8", 8, 8);
            await AssertLine(lines[1], DiffLineKind.Deleted, "9", 9, null);
            await AssertLine(lines[2], DiffLineKind.Inserted, "nine", null, 9);
            await AssertLine(lines[3], DiffLineKind.Context, "10", 10, 10);
        }

        public static IEnumerable<object[]> GnuDiffCases()
            => File.ReadAllLines(Path.Combine(CorpusDirectory, "cases.txt"))
                .Where(l => l.Length > 0)
                .Select(l => l.Split(' '))
                .Select(p => new object[] { p[0], int.Parse(p[1]) });

        private static string CorpusDirectory => Path.Combine(AppContext.BaseDirectory, "GnuDiffCorpus");

        [Test]
        [MethodDataSource(nameof(GnuDiffCases))]
        public async Task HunkHeadersMatchGnuDiff(string name, int contextLines)
        {
            string Read(string file) => File.ReadAllText(Path.Combine(CorpusDirectory, file));
            var expected = Read($"{name}.U{contextLines}.diff");

            var diff = UnifiedDiff.Create(Read(name + ".old"), Read(name + ".new"), new UnifiedDiffOptions { ContextLines = contextLines });

            await Assert.That(diff.ToText("old", "new")).IsEqualTo(expected);
        }
    }
}

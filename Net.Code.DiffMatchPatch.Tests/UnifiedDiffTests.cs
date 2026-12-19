using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class UnifiedDiffTests
    {
        private static string Numbered(params string[] lines) => string.Concat(lines.Select(l => l + "\n"));

        private static readonly string TenLines = Numbered("1", "2", "3", "4", "5", "6", "7", "8", "9", "10");
        private static readonly string TenLinesChanged = Numbered("1", "two", "3", "4", "5", "6", "7", "8", "nine", "10");

        [Fact]
        public void OneChangedLine()
        {
            var diff = UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n");

            var hunk = Assert.Single(diff.Hunks);
            Assert.Equal((1, 3, 1, 3), (hunk.OldStart, hunk.OldCount, hunk.NewStart, hunk.NewCount));
            Assert.Collection(hunk.Lines,
                l => AssertLine(l, DiffLineKind.Context, "a", 1, 1),
                l => AssertLine(l, DiffLineKind.Deleted, "b", 2, null),
                l => AssertLine(l, DiffLineKind.Inserted, "B", null, 2),
                l => AssertLine(l, DiffLineKind.Context, "c", 3, 3));
            Assert.All(hunk.Lines, l => Assert.Equal("\n", l.LineEnding));
        }

        private static void AssertLine(DiffLine line, DiffLineKind kind, string text, int? oldLineNumber, int? newLineNumber)
        {
            Assert.Equal(kind, line.Kind);
            Assert.Equal(text, line.Text);
            Assert.Equal(oldLineNumber, line.OldLineNumber);
            Assert.Equal(newLineNumber, line.NewLineNumber);
        }

        [Fact]
        public void IdenticalTexts()
        {
            var diff = UnifiedDiff.Create("a\nb\n", "a\nb\n");

            Assert.Empty(diff.Hunks);
            Assert.Equal("", diff.ToText());
            Assert.Equal("", diff.ToText("old", "new"));
        }

        [Fact]
        public void WindowsLineEndings()
        {
            var lines = Assert.Single(UnifiedDiff.Create("a\r\nb\r\n", "a\r\nc\r\n").Hunks).Lines;

            var deleted = Assert.Single(lines, l => l.Kind == DiffLineKind.Deleted);
            var inserted = Assert.Single(lines, l => l.Kind == DiffLineKind.Inserted);
            Assert.Equal(("b", "\r\n"), (deleted.Text, deleted.LineEnding));
            Assert.Equal(("c", "\r\n"), (inserted.Text, inserted.LineEnding));
        }

        [Fact]
        public void DistantChangesGiveTwoHunks()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 1 });

            Assert.Collection(diff.Hunks,
                h => Assert.Equal((1, 3), (h.OldStart, h.OldCount)),
                h => Assert.Equal((8, 3), (h.OldStart, h.OldCount)));
        }

        [Fact]
        public void CloseChangesShareAHunk()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 3 });

            var hunk = Assert.Single(diff.Hunks);
            Assert.Equal((1, 10), (hunk.OldStart, hunk.OldCount));
            var all = Assert.Single(UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = int.MaxValue }).Hunks);
            Assert.Equal((1, 10, 1, 10), (all.OldStart, all.OldCount, all.NewStart, all.NewCount));
        }

        [Fact]
        public void NegativeContextLinesThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { ContextLines = -1 }));
        }

        [Fact]
        public void UndefinedOrLineInlineGranularityThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { InlineGranularity = (DiffGranularity)42 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => UnifiedDiff.Create("a", "b", new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Line }));
        }

        [Fact]
        public void NullArgumentsThrow()
        {
            Assert.Throws<ArgumentNullException>(() => UnifiedDiff.Create(null!, "b"));
            Assert.Throws<ArgumentNullException>(() => UnifiedDiff.Create("a", null!));
            var diff = UnifiedDiff.Create("a", "b");
            Assert.Throws<ArgumentNullException>(() => diff.ToText(null!, "new"));
            Assert.Throws<ArgumentNullException>(() => diff.ToText("old", null!));
        }

        [Fact]
        public void CancellationThrows()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => UnifiedDiff.Create("a\n", "b\n", cancellationToken: cts.Token));
        }

        [Fact]
        public void WordLevelInlineChange()
        {
            var lines = Assert.Single(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n").Hunks).Lines;

            Assert.Equal(new[] { new InlineChange(4, 3) }, Assert.Single(lines, l => l.Kind == DiffLineKind.Deleted).Changes);
            Assert.Equal(new[] { new InlineChange(4, 4) }, Assert.Single(lines, l => l.Kind == DiffLineKind.Inserted).Changes);
        }

        [Fact]
        public void CharacterLevelInlineChange()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Character };
            var lines = Assert.Single(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n", options).Hunks).Lines;

            Assert.Empty(Assert.Single(lines, l => l.Kind == DiffLineKind.Deleted).Changes);
            Assert.Equal(new[] { new InlineChange(6, 1) }, Assert.Single(lines, l => l.Kind == DiffLineKind.Inserted).Changes);
        }

        [Fact]
        public void NoInlineChanges()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = null };
            var lines = Assert.Single(UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n", options).Hunks).Lines;

            Assert.All(lines, l => Assert.Empty(l.Changes));
        }

        [Fact]
        public void InlineChangesAreProjectedOntoLinesWithoutLineEndings()
        {
            // One line split into two: the block is diffed as a whole, and each range is clipped to its line's text.
            var lines = Assert.Single(UnifiedDiff.Create("x\none two\ny\n", "x\none\r\ntwo\ny\n").Hunks).Lines;

            var deleted = Assert.Single(lines, l => l.Kind == DiffLineKind.Deleted);
            Assert.Equal(new[] { new InlineChange(3, 1) }, deleted.Changes);
            Assert.Collection(lines.Where(l => l.Kind == DiffLineKind.Inserted),
                l => { Assert.Equal(("one", "\r\n"), (l.Text, l.LineEnding)); Assert.Empty(l.Changes); },
                l => { Assert.Equal("two", l.Text); Assert.Empty(l.Changes); });
            Assert.All(lines.Where(l => l.Kind == DiffLineKind.Context), l => Assert.Empty(l.Changes));
        }

        [Fact]
        public void InlineChangeSpanningLinesIsSplitPerLine()
        {
            var options = new UnifiedDiffOptions { InlineGranularity = DiffGranularity.Character };
            var lines = Assert.Single(UnifiedDiff.Create("aaa\nbbb\n", "xxx\nyyy\n", options).Hunks).Lines;

            Assert.Equal(4, lines.Length);
            Assert.All(lines, l => Assert.Equal(new[] { new InlineChange(0, 3) }, l.Changes));
        }

        [Fact]
        public void OneChangedLineAsText()
        {
            Assert.Equal("@@ -1,3 +1,3 @@\n a\n-b\n+B\n c\n", UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n").ToText());
        }

        [Fact]
        public void InsertionWithoutContext()
        {
            var diff = UnifiedDiff.Create("a\n", "a\nb\n", new UnifiedDiffOptions { ContextLines = 0 });

            Assert.Equal("@@ -1,0 +2 @@\n+b\n", diff.ToText());
            var hunk = Assert.Single(diff.Hunks);
            Assert.Equal((2, 0, 2, 1), (hunk.OldStart, hunk.OldCount, hunk.NewStart, hunk.NewCount));
        }

        [Fact]
        public void MissingFinalLineEnding()
        {
            var diff = UnifiedDiff.Create("a\nb", "a\nc");

            Assert.Equal("@@ -1,2 +1,2 @@\n a\n-b\n\\ No newline at end of file\n+c\n\\ No newline at end of file\n", diff.ToText());
            Assert.All(diff.Hunks[0].Lines.Skip(1), l => Assert.Equal("", l.LineEnding));
        }

        [Fact]
        public void FileNames()
        {
            Assert.Equal("--- old.txt\n+++ new.txt\n@@ -1 +1 @@\n-a\n+b\n", UnifiedDiff.Create("a\n", "b\n").ToText("old.txt", "new.txt"));
        }

        [Fact]
        public void RepeatedCreationGivesEqualOutput()
        {
            var oldText = "The quick brown fox\njumps over\nthe lazy dog.\n" + TenLines;
            var newText = "The quick red fox\njumped over\nthe lazy dog!\n" + TenLinesChanged;
            var options = new UnifiedDiffOptions { ContextLines = 2 };

            var first = UnifiedDiff.Create(oldText, newText, options);
            var second = UnifiedDiff.Create(oldText, newText, options);

            Assert.Equal(first.ToText(), second.ToText());
            Assert.Equal(first, second);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.True(first.Hunks.SequenceEqual(second.Hunks));
            Assert.True(first.Hunks.SelectMany(h => h.Lines).SequenceEqual(second.Hunks.SelectMany(h => h.Lines)));
            Assert.Equal(first.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes), second.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes));
            Assert.NotEmpty(first.Hunks.SelectMany(h => h.Lines).SelectMany(l => l.Changes));
        }

        [Fact]
        public void LineNumbersFollowTheHunk()
        {
            var diff = UnifiedDiff.Create(TenLines, TenLinesChanged, new UnifiedDiffOptions { ContextLines = 1 });

            Assert.Collection(diff.Hunks[1].Lines,
                l => AssertLine(l, DiffLineKind.Context, "8", 8, 8),
                l => AssertLine(l, DiffLineKind.Deleted, "9", 9, null),
                l => AssertLine(l, DiffLineKind.Inserted, "nine", null, 9),
                l => AssertLine(l, DiffLineKind.Context, "10", 10, 10));
        }

        public static IEnumerable<object[]> GnuDiffCases()
            => File.ReadAllLines(Path.Combine(CorpusDirectory, "cases.txt"))
                .Where(l => l.Length > 0)
                .Select(l => l.Split(' '))
                .Select(p => new object[] { p[0], int.Parse(p[1]) });

        private static string CorpusDirectory => Path.Combine(AppContext.BaseDirectory, "GnuDiffCorpus");

        [Theory]
        [MemberData(nameof(GnuDiffCases))]
        public void HunkHeadersMatchGnuDiff(string name, int contextLines)
        {
            string Read(string file) => File.ReadAllText(Path.Combine(CorpusDirectory, file));
            var expected = Read($"{name}.U{contextLines}.diff");

            var diff = UnifiedDiff.Create(Read(name + ".old"), Read(name + ".new"), new UnifiedDiffOptions { ContextLines = contextLines });

            Assert.Equal(expected, diff.ToText("old", "new"));
        }
    }
}

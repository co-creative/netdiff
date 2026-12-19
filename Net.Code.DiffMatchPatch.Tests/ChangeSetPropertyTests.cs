using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>Properties of change sets over generated texts and edits.</summary>
    public class ChangeSetPropertyTests
    {
        const int Iterations = 500;

        internal static string RandomText(Random rnd, int length)
        {
            var sb = new StringBuilder(length);
            for (var i = 0; i < length; i++)
                sb.Append("abcXYZ\n"[rnd.Next(7)]);
            return sb.ToString();
        }

        /// <summary>Random edits over a base of <paramref name="baseLength"/>, in random order; touching edits included.</summary>
        internal static ChangeSet RandomChangeSet(Random rnd, int baseLength)
        {
            var edits = new List<TextEdit>();
            var position = 0;
            while (true)
            {
                position += rnd.Next(4);
                if (position > baseLength) break;
                var length = rnd.Next(Math.Min(4, baseLength - position) + 1);
                edits.Add(new TextEdit(position, length, RandomText(rnd, rnd.Next(4))));
                position += length;
                if (length == 0) position++;
            }
            return ChangeSet.Create(baseLength, edits.OrderBy(_ => rnd.Next()));
        }

        static IEnumerable<(string Text, ChangeSet A, ChangeSet B)> Cases(int seed)
        {
            var rnd = new Random(seed);
            for (var i = 0; i < Iterations; i++)
            {
                var text = RandomText(rnd, rnd.Next(20));
                var a = RandomChangeSet(rnd, text.Length);
                var b = RandomChangeSet(rnd, a.NewLength);
                yield return (text, a, b);
            }
        }

        [Fact]
        public void GeneratedChangeSetsAreCanonical()
        {
            foreach (var (text, a, b) in Cases(1))
            {
                ChangeSetTests.AssertCanonical(a);
                ChangeSetTests.AssertCanonical(b);
                Assert.Equal(a.NewLength, a.Apply(text).Length);
            }
        }

        [Fact]
        public void CompositionLaw()
        {
            foreach (var (text, a, b) in Cases(2))
            {
                var composed = a.Compose(b);
                ChangeSetTests.AssertCanonical(composed);
                Assert.Equal(a.BaseLength, composed.BaseLength);
                Assert.Equal(b.NewLength, composed.NewLength);
                Assert.Equal(b.Apply(a.Apply(text)), composed.Apply(text));
            }
        }

        [Fact]
        public void InvertRoundTrip()
        {
            foreach (var (text, a, _) in Cases(3))
            {
                var inverse = a.Invert(text);
                ChangeSetTests.AssertCanonical(inverse);
                Assert.Equal(a.NewLength, inverse.BaseLength);
                Assert.Equal(text, inverse.Apply(a.Apply(text)));
                Assert.Equal(text, a.Compose(inverse).Apply(text));
            }
        }

        /// <summary>
        /// Mapping a position through <c>a.Compose(b)</c> equals mapping it through <c>a</c> and then <c>b</c> for every
        /// position that touches no edit of the composition. A position at the boundary of, or inside, a composed edit
        /// lands somewhere in that edit's replacement when mapped step by step, between the composed mapping with
        /// <see cref="Association.Before"/> and with <see cref="Association.After"/>; the composition combines the steps'
        /// edits, so it cannot tell where.
        /// </summary>
        [Fact]
        public void MappingThroughACompositionEqualsMappingStepByStep()
        {
            foreach (var (text, a, b) in Cases(4))
            {
                var composed = a.Compose(b);
                for (var position = 0; position <= text.Length; position++)
                {
                    var before = composed.MapPosition(position, Association.Before).Position;
                    var after = composed.MapPosition(position, Association.After).Position;
                    var touchesNoEdit = composed.MapRange(position, 0).Kind == MappedRangeKind.Unchanged;
                    foreach (var association in new[] { Association.Before, Association.After })
                    {
                        var stepByStep = b.MapPosition(a.MapPosition(position, association).Position, association).Position;
                        if (touchesNoEdit)
                            Assert.Equal(composed.MapPosition(position, association).Position, stepByStep);
                        else
                            Assert.InRange(stepByStep, before, after);
                    }
                }
            }
        }

        [Fact]
        public void MappedRangesCoverTheirText()
        {
            // A range that is unchanged or only touched keeps its text.
            foreach (var (text, a, _) in Cases(5))
            {
                var newText = a.Apply(text);
                for (var start = 0; start <= text.Length; start++)
                {
                    for (var length = 0; length <= text.Length - start; length++)
                    {
                        var mapped = a.MapRange(start, length);
                        Assert.InRange(mapped.Start, 0, newText.Length);
                        Assert.InRange(mapped.Length, 0, newText.Length - mapped.Start);
                        if (mapped.Kind is MappedRangeKind.Unchanged or MappedRangeKind.Touched)
                            Assert.Equal(text.Substring(start, length), newText.Substring(mapped.Start, mapped.Length));
                        if (mapped.Kind == MappedRangeKind.Deleted)
                            Assert.Equal(0, mapped.Length);
                    }
                }
            }
        }

        static bool Conflicts(TextEdit x, TextEdit y, bool adjacent)
        {
            if (x.Length == 0 && y.Length == 0) return x.Start == y.Start;
            if (x.Start < y.End && y.Start < x.End) return true;
            return adjacent && (x.End == y.Start || y.End == x.Start);
        }

        /// <summary><c>MapThrough</c> agrees with a brute-force grouping of conflicting edits.</summary>
        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public void MapThroughAgreesWithBruteForce(bool adjacent, bool withText)
        {
            var rnd = new Random(adjacent ? 6 : 7);
            for (var iteration = 0; iteration < Iterations; iteration++)
            {
                var text = RandomText(rnd, rnd.Next(20));
                var ours = RandomChangeSet(rnd, text.Length);
                var theirs = RandomChangeSet(rnd, text.Length);
                var association = rnd.Next(2) == 0 ? Association.Before : Association.After;
                var mappings = ours.MapThrough(theirs, new MapThroughOptions { AdjacentEditsConflict = adjacent, BaseText = withText ? text : null, InsertionAssociation = association });
                Assert.Equal(ours.Edits.Length, mappings.Length);

                // Union-find over ours (0..n-1) and theirs (n..n+m-1).
                int n = ours.Edits.Length, m = theirs.Edits.Length;
                var parent = Enumerable.Range(0, n + m).ToArray();
                int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
                for (var i = 0; i < n; i++)
                    for (var j = 0; j < m; j++)
                        if (Conflicts(ours.Edits[i], theirs.Edits[j], adjacent))
                            parent[Find(i)] = Find(n + j);

                var theirText = theirs.Apply(text);
                for (var i = 0; i < n; i++)
                {
                    var edit = ours.Edits[i];
                    var mapping = mappings[i];
                    Assert.Equal(edit, mapping.Edit);
                    var direct = theirs.Edits.Where(t => Conflicts(edit, t, adjacent)).ToArray();
                    Assert.Equal<TextEdit>(direct, mapping.ConflictingEdits);
                    if (direct.Length == 0)
                    {
                        Assert.Equal(EditMappingOutcome.Mapped, mapping.Outcome);
                        var mapped = mapping.MappedEdit!.Value;
                        Assert.Equal(edit.NewText, mapped.NewText);
                        Assert.Equal(text.Substring(edit.Start, edit.Length), theirText.Substring(mapped.Start, mapped.Length));
                        continue;
                    }
                    Assert.Null(mapping.MappedEdit);
                    var root = Find(i);
                    var groupOurs = Enumerable.Range(0, n).Where(k => Find(k) == root).Select(k => ours.Edits[k]).ToList();
                    var groupTheirs = Enumerable.Range(0, m).Where(k => Find(n + k) == root).Select(k => theirs.Edits[k]).ToList();
                    bool same;
                    if (withText)
                    {
                        var start = Math.Min(groupOurs.Min(e => e.Start), groupTheirs.Min(e => e.Start));
                        var end = Math.Max(groupOurs.Max(e => e.End), groupTheirs.Max(e => e.End));
                        var union = text.Substring(start, end - start);
                        string Apply(List<TextEdit> edits) => ChangeSet.Create(union.Length, edits.Select(e => new TextEdit(e.Start - start, e.Length, e.NewText))).Apply(union);
                        same = Apply(groupOurs) == Apply(groupTheirs);
                    }
                    else
                    {
                        same = groupOurs.Count == 1 && groupTheirs.Count == 1 && groupOurs[0] == groupTheirs[0];
                    }
                    Assert.Equal(same ? EditMappingOutcome.AlreadyApplied : EditMappingOutcome.Conflict, mapping.Outcome);
                }
            }
        }
        [Fact]
        public void SharedBetweenThreads()
        {
            var rnd = new Random(8);
            var text = RandomText(rnd, 2000);
            var a = RandomChangeSet(rnd, text.Length);
            var b = RandomChangeSet(rnd, a.NewLength);
            var other = RandomChangeSet(rnd, text.Length);
            string Run() => string.Join("|",
                a.Apply(text), a.Compose(b).Apply(text), a.Invert(text).Apply(a.Apply(text)),
                string.Join(",", Enumerable.Range(0, text.Length + 1).Select(p => a.MapPosition(p, Association.After))),
                string.Join(",", Enumerable.Range(0, text.Length).Select(p => a.MapRange(p, Math.Min(5, text.Length - p)))),
                string.Join(",", a.MapThrough(other, new MapThroughOptions { BaseText = text }).Select(m => m.ToString())));
            var expected = Run();
            var results = new string[16];
            System.Threading.Tasks.Parallel.For(0, results.Length, i => results[i] = Run());
            Assert.All(results, r => Assert.Equal(expected, r));
        }
    }
}

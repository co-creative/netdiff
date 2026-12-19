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
    }
}

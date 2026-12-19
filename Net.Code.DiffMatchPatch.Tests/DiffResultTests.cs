using System;
using System.Collections.Generic;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffResultTests
    {
        [Fact]
        public void ValueEquality()
        {
            var computed = Diff.Compute("The cat sat.", "The cart sat.");
            var created = DiffResult.Create(new[] { Diff.Equal("The ca"), Diff.Insert("r"), Diff.Equal("t sat.") });
            var other = DiffResult.Create(new[] { Diff.Equal("The cat sat.") });

            Assert.True(computed.Equals(created));
            Assert.True(computed.Equals((object)created));
            Assert.True(computed == created);
            Assert.False(computed != created);
            Assert.Equal(computed.GetHashCode(), created.GetHashCode());
            Assert.False(computed.Equals(other));
            Assert.True(computed != other);
            Assert.True(default(DiffResult) == DiffResult.Create(Array.Empty<Diff>()));
            Assert.Equal(default(DiffResult).GetHashCode(), DiffResult.Create(Array.Empty<Diff>()).GetHashCode());
        }

        [Fact]
        public void CreateValidates()
        {
            Assert.Throws<ArgumentNullException>(() => DiffResult.Create(null!));
            Assert.Throws<ArgumentException>(() => DiffResult.Create(new[] { default(Diff) }));
            Assert.Equal(2, DiffResult.Create(new List<Diff> { Diff.Delete("a"), Diff.Insert("b") }).Count);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class PatchListTests
    {
        [Fact]
        public void ValueEquality()
        {
            var a = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            var b = PatchList.Parse(a.ToText());
            var c = Patch.Compute("The quick brown fox.", "The quick red fox.");

            Assert.IsType<PatchList>(a);
            Assert.True(a.Equals(b));
            Assert.True(a.Equals((object)b));
            Assert.True(a == b);
            Assert.False(a != b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.False(a.Equals(c));
            Assert.True(a != c);
            Assert.False(a.Equals(null));
        }

        [Fact]
        public void EmptyAndCreate()
        {
            Assert.Empty(PatchList.Empty);
            Assert.Equal(PatchList.Empty, PatchList.Create(Array.Empty<Patch>()));
            Assert.Equal(PatchList.Empty, Patch.Compute("abc", "abc"));

            var patches = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            var copy = PatchList.Create(patches.ToList());
            Assert.Equal(patches, copy);
            Assert.Equal(patches.Count, copy.Count);
            Assert.Equal(patches[0], copy[0]);
            Assert.Equal(patches.ToText(), copy.ToText());
        }
    }
}

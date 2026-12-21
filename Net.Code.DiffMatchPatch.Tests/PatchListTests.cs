using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class PatchListTests
    {
        [Test]
        public async Task ValueEquality()
        {
            var a = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            var b = PatchList.Parse(a.ToText());
            var c = Patch.Compute("The quick brown fox.", "The quick red fox.");

            await Assert.That(a).IsTypeOf<PatchList>();
            await Assert.That(a.Equals(b)).IsTrue();
            await Assert.That(a.Equals((object)b)).IsTrue();
            await Assert.That(a == b).IsTrue();
            await Assert.That(a != b).IsFalse();
            await Assert.That(b.GetHashCode()).IsEqualTo(a.GetHashCode());
            await Assert.That(a.Equals(c)).IsFalse();
            await Assert.That(a != c).IsTrue();
            await Assert.That(a.Equals(null)).IsFalse();
        }

        [Test]
        public async Task EmptyAndCreate()
        {
            await Assert.That(PatchList.Empty).IsEmpty();
            await Assert.That(PatchList.Create(Array.Empty<Patch>())).IsEqualTo(PatchList.Empty);
            await Assert.That(Patch.Compute("abc", "abc")).IsEqualTo(PatchList.Empty);

            var patches = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            var copy = PatchList.Create(patches.ToList());
            await Assert.That(copy).IsEqualTo(patches);
            await Assert.That(copy.Count).IsEqualTo(patches.Count);
            await Assert.That(copy[0]).IsEqualTo(patches[0]);
            await Assert.That(copy.ToText()).IsEqualTo(patches.ToText());
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffResultTests
    {
        [Test]
        public async Task ValueEquality()
        {
            var computed = Diff.Compute("The cat sat.", "The cart sat.");
            var created = DiffResult.Create(new[] { Diff.Equal("The ca"), Diff.Insert("r"), Diff.Equal("t sat.") });
            var other = DiffResult.Create(new[] { Diff.Equal("The cat sat.") });

            await Assert.That(computed.Equals(created)).IsTrue();
            await Assert.That(computed.Equals((object)created)).IsTrue();
            await Assert.That(computed == created).IsTrue();
            await Assert.That(computed != created).IsFalse();
            await Assert.That(created.GetHashCode()).IsEqualTo(computed.GetHashCode());
            await Assert.That(computed.Equals(other)).IsFalse();
            await Assert.That(computed != other).IsTrue();
            await Assert.That(default(DiffResult) == DiffResult.Create(Array.Empty<Diff>())).IsTrue();
            await Assert.That(DiffResult.Create(Array.Empty<Diff>()).GetHashCode()).IsEqualTo(default(DiffResult).GetHashCode());
        }

        [Test]
        public async Task CreateValidates()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => DiffResult.Create(null!));
            Assert.ThrowsExactly<ArgumentException>(() => DiffResult.Create(new[] { default(Diff) }));
            await Assert.That(DiffResult.Create(new List<Diff> { Diff.Delete("a"), Diff.Insert("b") }).Count).IsEqualTo(2);
        }
    }
}

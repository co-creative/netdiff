using System;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffList_FromDeltaTests
    {
        [Test]
        public async Task InvalidDeltaThrowsAtCall()
        {
            // The result is never enumerated: the delta must be validated by the call itself.
            Assert.ThrowsExactly<ArgumentException>(() => { DiffList.FromDelta("abc", "=2\t-5"); });
            Assert.ThrowsExactly<ArgumentException>(() => { DiffList.FromDelta("abc", "=1"); });
            Assert.ThrowsExactly<ArgumentException>(() => { DiffList.FromDelta("abc", "*3"); });

            DiffResult result = DiffList.FromDelta("abc", "=1\t-1\t+x\t=1");
            await Assert.That(result).IsEquivalentTo(new[] { Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("x"), Diff.Equal("c") }, CollectionOrdering.Matching);
        }
    }
}

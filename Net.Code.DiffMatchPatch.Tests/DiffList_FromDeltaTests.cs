using System;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffList_FromDeltaTests
    {
        [Fact]
        public void InvalidDeltaThrowsAtCall()
        {
            // The result is never enumerated: the delta must be validated by the call itself.
            Assert.Throws<ArgumentException>(() => { DiffList.FromDelta("abc", "=2\t-5"); });
            Assert.Throws<ArgumentException>(() => { DiffList.FromDelta("abc", "=1"); });
            Assert.Throws<ArgumentException>(() => { DiffList.FromDelta("abc", "*3"); });

            DiffResult result = DiffList.FromDelta("abc", "=1\t-1\t+x\t=1");
            Assert.Equal(new[] { Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("x"), Diff.Equal("c") }, result);
        }
    }
}

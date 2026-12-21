using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class HalfMatchResultTests
    {
        [Test]
        public async Task HalfMatchResult_Reverse_ReversesPrefixAndSuffix()
        {
            var r = -new HalfMatchResult("p1", "s1", "p2", "s2", "m");
            await Assert.That(r).IsEqualTo(new("p2", "s2", "p1", "s1", "m"));
            await Assert.That(-(-r)).IsEqualTo(r);
        }
        [Test]
        public async Task HalfMatchResult_IsEmpty_WhenCommonMiddleNotEmpty_ReturnsFalse()
        {
            var r = new HalfMatchResult("p1", "s1", "p2", "s2", "m");
            await Assert.That(r.IsEmpty).IsFalse();
        }
        [Test]
        public async Task HalfMatchResult_IsEmpty_WhenCommonMiddleEmpty_ReturnsTrue()
        {
            var r = new HalfMatchResult("p1", "s1", "p2", "s2", "");
            await Assert.That(r.IsEmpty).IsTrue();
        }
        [Test]
        public async Task HalfMatchResult_LargerThan_SmallerThan()
        {
            var r1 = new HalfMatchResult("", "", "", "", "abc");
            var r2 = new HalfMatchResult("", "", "", "", "abcd");
            await Assert.That(r2 > r1).IsTrue();
            await Assert.That(r1 < r2).IsTrue();
        }
    }
}

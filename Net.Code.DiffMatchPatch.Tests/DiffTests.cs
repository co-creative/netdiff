using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffTests
    {
        [Test]
        public async Task DefaultDiffHasEmptyText()
        {
            var diff = default(Diff);
            await Assert.That(diff.Text).IsEqualTo("");
            await Assert.That(diff.TextLength).IsEqualTo(0);
            await Assert.That(diff.IsEmpty).IsTrue();
            await Assert.That(diff.TextSpan.Length).IsEqualTo(0);
        }
    }
}

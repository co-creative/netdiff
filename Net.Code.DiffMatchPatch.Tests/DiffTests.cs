using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class DiffTests
    {
        [Fact]
        public void DefaultDiffHasEmptyText()
        {
            var diff = default(Diff);
            Assert.Equal("", diff.Text);
            Assert.Equal(0, diff.TextLength);
            Assert.True(diff.IsEmpty);
            Assert.Equal(0, diff.TextSpan.Length);
        }
    }
}

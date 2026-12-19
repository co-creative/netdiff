using Xunit;
using Original;

namespace Net.Code.DiffMatchPatch.Original.Tests
{
    [Collection(Net.Code.DiffMatchPatch.Tests.TimingCollection.Name)]
    public class OriginalTests
    {
        [Fact]
        public void AllOriginalTestsPass()
        {
            diff_match_patchTest.OriginalMain(null);
        }
    }
}
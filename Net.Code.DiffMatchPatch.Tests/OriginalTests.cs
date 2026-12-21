using Original;

namespace Net.Code.DiffMatchPatch.Original.Tests
{
    // Measures elapsed time: runs on its own, so that other tests do not compete for the CPU.
    [NotInParallel]
    public class OriginalTests
    {
        [Test]
        public void AllOriginalTestsPass()
        {
            diff_match_patchTest.OriginalMain([]);
        }
    }
}

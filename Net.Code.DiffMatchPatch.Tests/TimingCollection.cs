using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>
    /// Tests that measure elapsed time run on their own, so that other tests do not compete for the CPU.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class TimingCollection
    {
        public const string Name = "Timing";
    }
}

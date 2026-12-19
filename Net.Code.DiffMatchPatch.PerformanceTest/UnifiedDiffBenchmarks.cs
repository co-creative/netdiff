using System.IO;
using BenchmarkDotNet.Attributes;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// <see cref="UnifiedDiff.Create"/> without inline changes (<see cref="UnifiedDiffOptions.InlineGranularity"/>
    /// <see langword="null"/>) and with word-level inline changes, on Speedtest1.txt to Speedtest2.txt and on a fully
    /// rewritten file: Speedtest1.txt against a copy in which every letter is changed, so every line with a letter is changed.
    /// </summary>
    [MemoryDiagnoser]
    public class UnifiedDiffBenchmarks
    {
        private string _text1 = null!;
        private string _text2 = null!;
        private string _rewritten = null!;
        private UnifiedDiffOptions _options = null!;

        [Params(false, true)]
        public bool InlineChanges { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _text1 = File.ReadAllText("Speedtest1.txt");
            _text2 = File.ReadAllText("Speedtest2.txt");
            _rewritten = ApplyBenchmark.MakeFailing(_text1);
            _options = new UnifiedDiffOptions { InlineGranularity = InlineChanges ? DiffGranularity.Word : null };
        }

        [Benchmark]
        public object SpeedtestFiles() => UnifiedDiff.Create(_text1, _text2, _options);

        [Benchmark]
        public object FullyRewritten() => UnifiedDiff.Create(_text1, _rewritten, _options);
    }
}

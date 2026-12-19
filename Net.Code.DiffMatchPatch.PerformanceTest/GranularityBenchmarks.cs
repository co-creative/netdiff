using System;
using System.IO;
using BenchmarkDotNet.Attributes;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// <see cref="Diff.Compute"/> at each <see cref="DiffGranularity"/>, on Speedtest1.txt to Speedtest2.txt and on the
    /// synthetic <see cref="ProseCorpus"/>, which has more distinct words than the word-token cap. No time limit and no
    /// cleanup (the defaults), so every granularity computes the exact diff of its tokens.
    /// </summary>
    [MemoryDiagnoser]
    public class GranularityBenchmarks
    {
        /// <summary>The texts to diff.</summary>
        public enum Texts { Speedtest, Prose }

        private string _text1 = null!;
        private string _text2 = null!;
        private DiffOptions _options = null!;

        [Params(Texts.Speedtest, Texts.Prose)]
        public Texts Corpus { get; set; }

        [ParamsAllValues]
        public DiffGranularity Granularity { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            if (Corpus == Texts.Speedtest)
            {
                _text1 = File.ReadAllText("Speedtest1.txt");
                _text2 = File.ReadAllText("Speedtest2.txt");
            }
            else
            {
                (_text1, _text2) = ProseCorpus.Create();
                var distinct = ProseCorpus.CountDistinctWords(_text1);
                if (distinct <= 43_690)
                    throw new InvalidOperationException($"The prose corpus has {distinct} distinct words; it must exceed the word-token cap of 43,690.");
            }
            _options = new DiffOptions { Granularity = Granularity };
        }

        [Benchmark]
        public object Compute() => Diff.Compute(_text1, _text2, _options);
    }
}

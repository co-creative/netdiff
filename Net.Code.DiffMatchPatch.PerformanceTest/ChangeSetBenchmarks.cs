using System;
using System.Collections.Generic;
using System.IO;
using BenchmarkDotNet.Attributes;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// Change set operations over Speedtest1.txt: <see cref="ChangeSet.MapRange"/> on a set with many edits,
    /// <see cref="ChangeSet.Compose"/> of two such sets, and <see cref="ChangeSet.MapThrough"/> of one through another
    /// with and without the base text. The sets come from <c>Diff.Compute</c> (Speedtest1 to Speedtest2) and from
    /// generated edits every few characters.
    /// </summary>
    [MemoryDiagnoser]
    public class ChangeSetBenchmarks
    {
        private string _base = null!;
        private ChangeSet _diffEdits = null!;
        private ChangeSet _manyEdits = null!;
        private ChangeSet _otherEdits = null!;
        private ChangeSet _nextEdits = null!;
        private (int Start, int Length)[] _ranges = null!;
        private MapThroughOptions _withBase = null!;

        [GlobalSetup]
        public void Setup()
        {
            _base = File.ReadAllText("Speedtest1.txt");
            var text2 = File.ReadAllText("Speedtest2.txt");
            _diffEdits = Diff.Compute(_base, text2, new DiffOptions { Timeout = TimeSpan.FromSeconds(5) }).ToChangeSet();
            _manyEdits = Generate(new Random(1), _base.Length, 20);
            _otherEdits = Generate(new Random(2), _base.Length, 20);
            _nextEdits = Generate(new Random(3), _manyEdits.NewLength, 20);
            var rnd = new Random(4);
            _ranges = new (int, int)[1000];
            for (var i = 0; i < _ranges.Length; i++)
            {
                var start = rnd.Next(_base.Length);
                _ranges[i] = (start, Math.Min(rnd.Next(200), _base.Length - start));
            }
            _withBase = new MapThroughOptions { BaseText = _base };
        }

        // An edit (replace, insert or delete up to 3 characters) about every `spacing` characters.
        private static ChangeSet Generate(Random rnd, int baseLength, int spacing)
        {
            var edits = new List<TextEdit>();
            for (var position = rnd.Next(spacing); position < baseLength - 3; position += 4 + rnd.Next(spacing))
                edits.Add(new TextEdit(position, rnd.Next(4), new string('x', rnd.Next(4))));
            return ChangeSet.Create(baseLength, edits);
        }

        [Benchmark(OperationsPerInvoke = 1000)]
        public int MapRangeManyEdits()
        {
            var sum = 0;
            foreach (var (start, length) in _ranges)
                sum += _manyEdits.MapRange(start, length).Start;
            return sum;
        }

        [Benchmark]
        public object ComposeManyEdits() => _manyEdits.Compose(_nextEdits);

        [Benchmark]
        public object MapThroughManyEdits() => _manyEdits.MapThrough(_otherEdits);

        [Benchmark]
        public object MapThroughManyEditsWithBaseText() => _manyEdits.MapThrough(_otherEdits, _withBase);

        [Benchmark]
        public object MapThroughDiff() => _diffEdits.MapThrough(_manyEdits, _withBase);
    }
}

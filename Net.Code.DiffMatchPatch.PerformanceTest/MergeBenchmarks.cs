using System;
using System.IO;
using System.Text;
using BenchmarkDotNet.Attributes;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// <see cref="Merge.Compute"/> at <see cref="DiffGranularity.Line"/> and <see cref="DiffGranularity.Word"/> with
    /// Speedtest1.txt as the base. Each side inserts a word in the middle of some lines: a few lines far apart
    /// (no conflicts), every fourth line on alternating sides (many changes, no conflicts), or the same lines with different
    /// words (every third line conflicts).
    /// </summary>
    [MemoryDiagnoser]
    public class MergeBenchmarks
    {
        private string _base = null!;
        private string _fewOurs = null!;
        private string _fewTheirs = null!;
        private string _manyOurs = null!;
        private string _manyTheirs = null!;
        private string _conflictOurs = null!;
        private string _conflictTheirs = null!;
        private MergeOptions _options = null!;

        [Params(DiffGranularity.Line, DiffGranularity.Word)]
        public DiffGranularity Granularity { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _base = File.ReadAllText("Speedtest1.txt");
            _fewOurs = InsertInLines(_base, line => line is 10 or 20 or 30, "ours");
            _fewTheirs = InsertInLines(_base, line => line is 150 or 170 or 190, "theirs");
            _manyOurs = InsertInLines(_base, line => line % 4 == 0, "ours");
            _manyTheirs = InsertInLines(_base, line => line % 4 == 2, "theirs");
            _conflictOurs = InsertInLines(_base, line => line % 3 == 0, "ours");
            _conflictTheirs = InsertInLines(_base, line => line % 3 == 0, "theirs");
            _options = new MergeOptions { Granularity = Granularity };

            if (Merge.Compute(_base, _fewOurs, _fewTheirs, _options).HasConflicts
                || Merge.Compute(_base, _manyOurs, _manyTheirs, _options).HasConflicts
                || !Merge.Compute(_base, _conflictOurs, _conflictTheirs, _options).HasConflicts)
                throw new InvalidOperationException("The merge inputs do not conflict as intended.");
        }

        // Inserts " <word>" before the first space after the middle of each selected line that has one.
        private static string InsertInLines(string text, Func<int, bool> select, string word)
        {
            var sb = new StringBuilder(text.Length + text.Length / 10);
            var lineNumber = 0;
            var start = 0;
            while (start < text.Length)
            {
                var end = text.IndexOf('\n', start);
                end = end < 0 ? text.Length : end + 1;
                var space = select(lineNumber) ? text.IndexOf(' ', start + (end - start) / 2, (end - start) / 2) : -1;
                if (space < 0)
                {
                    sb.Append(text, start, end - start);
                }
                else
                {
                    sb.Append(text, start, space - start).Append(' ').Append(word).Append(text, space, end - space);
                }
                lineNumber++;
                start = end;
            }
            return sb.ToString();
        }

        [Benchmark]
        public object FewChanges() => Merge.Compute(_base, _fewOurs, _fewTheirs, _options);

        [Benchmark]
        public object ManyChanges() => Merge.Compute(_base, _manyOurs, _manyTheirs, _options);

        [Benchmark]
        public object ManyConflicts() => Merge.Compute(_base, _conflictOurs, _conflictTheirs, _options);
    }
}

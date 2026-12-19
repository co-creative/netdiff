using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BenchmarkDotNet.Attributes;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// Applies the patches from Speedtest1.txt to Speedtest2.txt to three targets: the exact source text,
    /// a drifted and slightly altered copy (fuzzy matches), and a text on which no patch matches.
    /// </summary>
    [MemoryDiagnoser]
    public class ApplyBenchmark
    {
        private PatchList _patches = null!;
        private string _exact = null!;
        private string _fuzzy = null!;
        private string _failing = null!;

        [GlobalSetup]
        public void Setup()
        {
            var text1 = File.ReadAllText("Speedtest1.txt");
            var text2 = File.ReadAllText("Speedtest2.txt");
            _patches = Patch.Compute(text1, text2, new PatchOptions { Timeout = TimeSpan.FromSeconds(5) });
            _exact = text1;
            _fuzzy = MakeFuzzy(text1);
            _failing = MakeFailing(text1);
        }

        // Inserts a short marker every 400 characters (drift) and changes every 97th letter (content mismatch).
        internal static string MakeFuzzy(string text)
        {
            var sb = new StringBuilder(text.Length + text.Length / 50);
            for (var i = 0; i < text.Length; i++)
            {
                if (i % 400 == 0) sb.Append("[x]");
                var c = text[i];
                sb.Append(i % 97 == 0 && char.IsLetter(c) ? (c == 'e' ? 'a' : 'e') : c);
            }
            return sb.ToString();
        }

        // Shifts every ASCII letter by one, so no patch context or deleted text occurs.
        internal static string MakeFailing(string text)
        {
            var chars = text.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                if (c is >= 'a' and < 'z' or >= 'A' and < 'Z') chars[i] = (char)(c + 1);
                else if (c == 'z') chars[i] = 'a';
                else if (c == 'Z') chars[i] = 'A';
            }
            return new string(chars);
        }

        [Benchmark]
        public object ApplyExact() => _patches.Apply(_exact);

        [Benchmark]
        public object ApplyFuzzy() => _patches.Apply(_fuzzy);

        [Benchmark]
        public object ApplyFailing() => _patches.Apply(_failing);
    }
}

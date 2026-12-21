using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class TokenCompressorTests
    {
        private static TokenCompressor Lines() => new(DiffGranularity.Line);

        /// <summary>
        /// Turns the encoded text back into text by the token lengths, and checks that every character
        /// stands for the same token text wherever it occurs (also across texts, through <paramref name="seen"/>).
        /// </summary>
        private static async Task<string> Decompress(TokenCompressor compressor, string encoded, string source, Dictionary<char, string> seen)
        {
            var result = new StringBuilder();
            var position = 0;
            foreach (var c in encoded)
            {
                var token = source.Substring(position, compressor.TokenLength(c));
                if (seen.TryGetValue(c, out var known))
                    await Assert.That(token).IsEqualTo(known);
                else
                    seen.Add(c, token);
                result.Append(token);
                position += token.Length;
            }
            return result.ToString();
        }

        [Test]
        public async Task Compress_Words()
        {
            var compressor = new TokenCompressor(DiffGranularity.Word);
            var result1 = compressor.Compress("the cat, the hat");
            var result2 = compressor.Compress("a cat");
            await Assert.That(result1).IsEqualTo("\u0000\u0001\u0002\u0003\u0001\u0000\u0001\u0004");
            await Assert.That(result2).IsEqualTo("\u0005\u0001\u0002");
        }

        [Test]
        public async Task Compress_RestOfTheTextIsOneTokenAtTheCap()
        {
            var compressor = new TokenCompressor(DiffGranularity.Word);
            var text = "a b c d";
            var result = compressor.Compress(text, 2);
            await Assert.That(result).IsEqualTo("\u0000\u0001\u0002");
            await Assert.That(compressor.TokenLength('\u0002')).IsEqualTo("b c d".Length);
            await Assert.That(await Decompress(compressor, result, text, new())).IsEqualTo(text);
        }

        [Test]
        public async Task Compress_ConvertsLinesToChars()
        {
            var compressor = Lines();
            var result1 = compressor.Compress("alpha\nbeta\nalpha\n");
            var result2 = compressor.Compress("beta\nalpha\nbeta\n");
            await Assert.That(result1).IsEqualTo("\u0000\u0001\u0000");
            await Assert.That(result2).IsEqualTo("\u0001\u0000\u0001");
        }

        [Test]
        public async Task Compress_WhenCalled_EmptyText_ReturnsEmptyString()
        {
            var compressor = Lines();
            var result = compressor.Compress(string.Empty);
            await Assert.That(result).IsEqualTo("");
        }

        [Test]
        public async Task Compress_OneLine()
        {
            var d = Lines();
            var result = d.Compress("a");
            await Assert.That(result).IsEqualTo("\u0000");
        }

        [Test]
        public async Task Compress_MultipleLines()
        {
            var d = Lines();
            var result = d.Compress("line1\r\nline2\r\n");
            await Assert.That(result).IsEqualTo("\u0000\u0001");
        }

        [Test]
        public async Task Decompress_RoundTrips()
        {
            var d = Lines();
            var input = "line1\r\nline2\r\n";
            var compressed = d.Compress(input);
            var result = await Decompress(d, compressed, input, new());
            await Assert.That(result).IsEqualTo(input);
        }

        [Test]
        public async Task Decompress_OneLine()
        {
            var compressor = Lines();
            var result = compressor.Compress("a");
            await Assert.That(result).IsEqualTo("\u0000");
        }

        [Test]
        public async Task Compress_DisjunctStrings()
        {
            var compressor = Lines();
            var result1 = compressor.Compress("a");
            var result2 = compressor.Compress("b");

            await Assert.That(result1).IsEqualTo("\u0000");
            await Assert.That(result2).IsEqualTo("\u0001");
        }

        [Test]
        public async Task Compress_MoreThan300Entries()
        {
            // More than 256 to reveal any 8-bit limitations.
            var n = 300;
            var lineList = new StringBuilder();
            var charList = new StringBuilder();
            for (var x = 0; x < n; x++)
            {
                lineList.Append(x + "\n");
                charList.Append(Convert.ToChar(x));
            }

            var lines = lineList.ToString();
            var chars = charList.ToString();
            await Assert.That(chars.Length).IsEqualTo(n);

            var compressor = Lines();
            var result = compressor.Compress(lines);

            await Assert.That(result).IsEqualTo(chars);
        }

        [Test]
        public async Task Compress_MoreThan65535Lines_DecompressesCorrectly()
        {
            // More than 65536 to verify any 16-bit limitation.
            var lineList = new StringBuilder();
            for (int i = 0; i < 66000; i++)
            {
                lineList.Append(i + "\n");
            }
            var chars = lineList.ToString();

            var compressor = Lines();

            var result = compressor.Compress(chars, sizeof(char));
            var decompressed = await Decompress(compressor, result, chars, new());

            await Assert.That(decompressed).IsEqualTo(chars);
        }

        [Test]
        public async Task MultipleTexts()
        {
            var text1 = Enumerable.Range(1, 70000).Aggregate(new StringBuilder(), (sb, i) => sb.Append(i).AppendLine()).ToString();
            var text2 = Enumerable.Range(20000, 999999).Aggregate(new StringBuilder(), (sb, i) => sb.Append(i).AppendLine()).ToString();

            var compressor = Lines();

            var compressed1 = compressor.Compress(text1, 40000);
            var compressed2 = compressor.Compress(text2);

            var seen = new Dictionary<char, string>();
            var decompressed1 = await Decompress(compressor, compressed1, text1, seen);
            var decompressed2 = await Decompress(compressor, compressed2, text2, seen);

            await Assert.That(decompressed1).IsEqualTo(text1);
            await Assert.That(decompressed2).IsEqualTo(text2);
        }
    }
}

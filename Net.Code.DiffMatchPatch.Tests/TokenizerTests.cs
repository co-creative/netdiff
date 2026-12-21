using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class TokenizerTests
    {
        private static async Task<string[]> Tokens(string text, DiffGranularity granularity)
        {
            var tokens = new List<string>();
            var position = 0;
            while (position < text.Length)
            {
                var end = Tokenizer.TokenEnd(granularity, text, position, text.Length);
                await Assert.That(end > position).IsTrue().Because($"no progress at {position}");
                tokens.Add(text.Substring(position, end - position));
                position = end;
            }
            return tokens.ToArray();
        }

        [Test]
        // Spec scenario "Last line without a line feed".
        [Arguments("a\nb", new[] { "a\n", "b" })]
        // Spec scenario "A changed line ending is a changed line": \r is an ordinary character of its line.
        [Arguments("a\r\nb\n", new[] { "a\r\n", "b\n" })]
        [Arguments("\n\n", new[] { "\n", "\n" })]
        [Arguments("a\rb", new[] { "a\rb" })]
        [Arguments("single", new[] { "single" })]
        public async Task Lines(string text, string[] expected)
        {
            await Assert.That(await Tokens(text, DiffGranularity.Line)).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        // Punctuation is a token of its own.
        [Arguments("Hello, world!", new[] { "Hello", ",", " ", "world", "!" })]
        // Combining marks stay inside the word (e + U+0301).
        [Arguments("cafe\u0301 cre\u0300me", new[] { "cafe\u0301", " ", "cre\u0300me" })]
        // Numbers and connector punctuation are word code points.
        [Arguments("snake_case 42x", new[] { "snake_case", " ", "42x" })]
        // Limits documented in design D3.
        [Arguments("don't 3.14", new[] { "don", "'", "t", " ", "3", ".", "14" })]
        // Ideographs and kana are tokens one by one.
        [Arguments("我爱猫", new[] { "我", "爱", "猫" })]
        [Arguments("ひらがなカタカナ", new[] { "ひ", "ら", "が", "な", "カ", "タ", "カ", "ナ" })]
        // Ideographic iteration mark (Lm) and ideographic zero (Nl) are single tokens, not word runs.
        [Arguments("人々\u3007", new[] { "人", "々", "\u3007" })]
        // Halfwidth katakana (U+FF66-U+FF9F), including the prolonged sound mark U+FF70 (Lm).
        [Arguments("ｶｰﾄ", new[] { "ｶ", "ｰ", "ﾄ" })]
        // An ideograph next to Latin letters ends the word.
        [Arguments("abc猫def", new[] { "abc", "猫", "def" })]
        // Hangul is written with spaces and stays in word runs.
        [Arguments("한국어 문장", new[] { "한국어", " ", "문장" })]
        // Line breaks are tokens of their own: \r\n, \n and \r.
        [Arguments("one\r\ntwo\nthree\rfour", new[] { "one", "\r\n", "two", "\n", "three", "\r", "four" })]
        [Arguments("\r\r\n\n", new[] { "\r", "\r\n", "\n" })]
        // White-space runs: Zs, \t, \v and \f.
        [Arguments("a \t\u00A0\v\f b", new[] { "a", " \t\u00A0\v\f ", "b" })]
        // A white-space run stops at a line break.
        [Arguments("a  \n  b", new[] { "a", "  ", "\n", "  ", "b" })]
        // Other separators and controls are single code points.
        [Arguments("a\u2028\u2028b\u0085", new[] { "a", "\u2028", "\u2028", "b", "\u0085" })]
        // A surrogate pair (emoji) is one code point, one token.
        [Arguments("I \U0001F600\U0001F600 it", new[] { "I", " ", "\U0001F600", "\U0001F600", " ", "it" })]
        // A supplementary letter (U+10400, Lu) is a word code point.
        [Arguments("a\U00010400b c", new[] { "a\U00010400b", " ", "c" })]
        // A supplementary ideograph (U+20000) is a token of its own.
        [Arguments("a\U00020000b", new[] { "a", "\U00020000", "b" })]
        public async Task Words(string text, string[] expected)
        {
            await Assert.That(await Tokens(text, DiffGranularity.Word)).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        public async Task LoneSurrogatesAreCodePointsOfTheirOwn()
        {
            // Not in [InlineData]: attribute strings can not hold lone surrogates.
            await Assert.That(await Tokens("a\uD800b\uDC00\uDC00", DiffGranularity.Word)).IsEquivalentTo(new[] { "a", "\uD800", "b", "\uDC00", "\uDC00" }, CollectionOrdering.Matching);
            await Assert.That(await Tokens("x\uD83D", DiffGranularity.Word)).IsEquivalentTo(new[] { "x", "\uD83D" }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task WordEndStopsAtTheEndOfTheRange()
        {
            await Assert.That(Tokenizer.TokenEnd(DiffGranularity.Word, "abcdef", 0, 3)).IsEqualTo(3);
            // A surrogate pair cut by the end of the range is a lone surrogate.
            await Assert.That(Tokenizer.TokenEnd(DiffGranularity.Word, "\U0001F600", 0, 1)).IsEqualTo(1);
            await Assert.That(Tokenizer.TokenEnd(DiffGranularity.Word, "\r\n", 0, 1)).IsEqualTo(1);
        }

        [Test]
        public async Task LineEndStopsAtTheEndOfTheRange()
        {
            await Assert.That(Tokenizer.TokenEnd(DiffGranularity.Line, "abc\n", 0, 2)).IsEqualTo(2);
        }
    }
}

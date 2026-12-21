#pragma warning disable IDE0057
using System;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class TextUtilHalfMatchTests
    {
        [Test]
        public async Task WhenLeftIsEmptyReturnsEmpty()
        {
            var result = TextUtil.HalfMatch("", "12345");
            await Assert.That(result.IsEmpty).IsTrue();
        }

        [Test]
        public async Task WhenRightIsEmptyReturnsEmpty()
        {
            var result = TextUtil.HalfMatch("12345", "");
            await Assert.That(result.IsEmpty).IsTrue();
        }

        [Test]
        public async Task WhenTextDoesNotMatchReturnsNull()
        {
            // No match.
            var result = TextUtil.HalfMatch("1234567890", "abcdef");
            await Assert.That(result.IsEmpty).IsTrue();
        }

        [Test]
        public async Task WhenSubstringIsLessThanHalfTheOriginalStringReturnsNull()
        {
            var result = TextUtil.HalfMatch("12345", "23");
            await Assert.That(result.IsEmpty).IsTrue();
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringReturnsResult1()
        {

            var result = TextUtil.HalfMatch("1234567890", "a345678z");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("12", "90", "a", "z", "345678"));
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringReturnsResult2()
        {
            var result = TextUtil.HalfMatch("a345678z", "1234567890");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("a", "z", "12", "90", "345678"));
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringReturnsResult3()
        {
            var result = TextUtil.HalfMatch("abc56789z", "1234567890");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("abc", "z", "1234", "0", "56789"));

        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringReturnsResult4()
        {
            var result = TextUtil.HalfMatch("a23456xyz", "1234567890");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("a", "xyz", "1", "7890", "23456"));
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringMultipleMatchesReturnsLongestSubstring1()
        {

            var result = TextUtil.HalfMatch("121231234123451234123121", "a1234123451234z");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("12123", "123121", "a", "z", "1234123451234"));

        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringMultipleMatchesReturnsLongestSubstring2()
        {
            var result = TextUtil.HalfMatch("x-=-=-=-=-=-=-=-=-=-=-=-=", "xx-=-=-=-=-=-=-=");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("", "-=-=-=-=-=", "x", "", "x-=-=-=-=-=-=-="));
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringMultipleMatchesReturnsLongestSubstring3()
        {

            var result = TextUtil.HalfMatch("-=-=-=-=-=-=-=-=-=-=-=-=y", "-=-=-=-=-=-=-=yy");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("-=-=-=-=-=", "", "", "y", "-=-=-=-=-=-=-=y"));
        }

        [Test]
        public async Task WhenSubstringIsMoreThanHalfTheOriginalStringNonOptimal()
        {
            // Non-optimal halfmatch.
            // Optimal diff would be -q+x=H-i+e=lloHe+Hu=llo-Hew+y not -qHillo+x=HelloHe-w+Hulloy
            var result = TextUtil.HalfMatch("qHilloHelloHew", "xHelloHeHulloy");
            await Assert.That(result).IsEqualTo(new HalfMatchResult("qHillo", "w", "x", "Hulloy", "HelloHe"));
        }

        [Test]
        public async Task diff_halfmatchTest()
        {
            // No match.
            await Assert.That(diff_halfMatch("a345678z", "1234567890")).IsEquivalentTo(new string[] { "a", "z", "12", "90", "345678" }, CollectionOrdering.Matching);

            await Assert.That(diff_halfMatch("1234567890", "abcdef")).IsNull();

            await Assert.That(diff_halfMatch("12345", "23")).IsNull();

            // Single Match.
            await Assert.That(diff_halfMatch("1234567890", "a345678z")).IsEquivalentTo(new string[] { "12", "90", "a", "z", "345678" }, CollectionOrdering.Matching);


            await Assert.That(diff_halfMatch("abc56789z", "1234567890")).IsEquivalentTo(new string[] { "abc", "z", "1234", "0", "56789" }, CollectionOrdering.Matching);

            await Assert.That(diff_halfMatch("a23456xyz", "1234567890")).IsEquivalentTo(new string[] { "a", "xyz", "1", "7890", "23456" }, CollectionOrdering.Matching);

            // Multiple Matches.
            await Assert.That(diff_halfMatch("121231234123451234123121", "a1234123451234z")).IsEquivalentTo(new string[] { "12123", "123121", "a", "z", "1234123451234" }, CollectionOrdering.Matching);

            await Assert.That(diff_halfMatch("x-=-=-=-=-=-=-=-=-=-=-=-=", "xx-=-=-=-=-=-=-=")).IsEquivalentTo(new string[] { "", "-=-=-=-=-=", "x", "", "x-=-=-=-=-=-=-=" }, CollectionOrdering.Matching);

            await Assert.That(diff_halfMatch("-=-=-=-=-=-=-=-=-=-=-=-=y", "-=-=-=-=-=-=-=yy")).IsEquivalentTo(new string[] { "-=-=-=-=-=", "", "", "y", "-=-=-=-=-=-=-=y" }, CollectionOrdering.Matching);

            // Non-optimal halfmatch.
            // Optimal diff would be -q+x=H-i+e=lloHe+Hu=llo-Hew+y not -qHillo+x=HelloHe-w+Hulloy
            await Assert.That(diff_halfMatch("qHilloHelloHew", "xHelloHeHulloy")).IsEquivalentTo(new string[] { "qHillo", "w", "x", "Hulloy", "HelloHe" }, CollectionOrdering.Matching);

        }


        protected string[]? diff_halfMatch(string text1, string text2)
        {
            string longtext = text1.Length > text2.Length ? text1 : text2;
            string shorttext = text1.Length > text2.Length ? text2 : text1;
            if (longtext.Length < 4 || shorttext.Length * 2 < longtext.Length)
            {
                return null;  // Pointless.
            }

            // First check if the second quarter is the seed for a half-match.
            string[]? hm1 = diff_halfMatchI(longtext, shorttext,
                                           (longtext.Length + 3) / 4);
            // Check again based on the third quarter.
            string[]? hm2 = diff_halfMatchI(longtext, shorttext,
                                           (longtext.Length + 1) / 2);
            string[] hm;
            if (hm1 == null)
            {
                if (hm2 == null)
                {
                    return null;
                }

                hm = hm2;
            }
            else if (hm2 == null)
            {
                hm = hm1;
            }
            else
            {
                // Both matched.  Select the longest.
                hm = hm1[4].Length > hm2[4].Length ? hm1 : hm2;
            }

            // A half-match was found, sort out the return data.
            if (text1.Length > text2.Length)
            {
                return hm;
                //return new string[]{hm[0], hm[1], hm[2], hm[3], hm[4]};
            }
            else
            {
                return new string[] { hm[2], hm[3], hm[0], hm[1], hm[4] };
            }
        }

        /**
         * Does a Substring of shorttext exist within longtext such that the
         * Substring is at least half the length of longtext?
         * @param longtext Longer string.
         * @param shorttext Shorter string.
         * @param i Start index of quarter length Substring within longtext.
         * @return Five element string array, containing the prefix of longtext, the
         *     suffix of longtext, the prefix of shorttext, the suffix of shorttext
         *     and the common middle.  Or null if there was no match.
         */
        private string[]? diff_halfMatchI(string longtext, string shorttext, int i)
        {
            // Start with a 1/4 length Substring at position i as a seed.
            string seed = longtext.Substring(i, longtext.Length / 4);
            int j = -1;
            string best_common = string.Empty;
            string best_longtext_a = string.Empty, best_longtext_b = string.Empty;
            string best_shorttext_a = string.Empty, best_shorttext_b = string.Empty;
            while (j < shorttext.Length && (j = shorttext.IndexOf(seed, j + 1,
                StringComparison.Ordinal)) != -1)
            {
                int prefixLength = diff_commonPrefix(longtext.Substring(i),
                                                     shorttext.Substring(j));
                int suffixLength = diff_commonSuffix(longtext.Substring(0, i),
                                                     shorttext.Substring(0, j));
                if (best_common.Length < suffixLength + prefixLength)
                {
                    best_common = shorttext.Substring(j - suffixLength, suffixLength)
                        + shorttext.Substring(j, prefixLength);
                    best_longtext_a = longtext.Substring(0, i - suffixLength);
                    best_longtext_b = longtext.Substring(i + prefixLength);
                    best_shorttext_a = shorttext.Substring(0, j - suffixLength);
                    best_shorttext_b = shorttext.Substring(j + prefixLength);
                }
            }
            if (best_common.Length * 2 >= longtext.Length)
            {
                return new string[] { best_longtext_a, best_longtext_b, best_shorttext_a, best_shorttext_b, best_common };
            }
            else
            {
                return null;
            }
        }
        private static int diff_commonSuffix(string text1, string text2)
        {
            // Performance analysis: http://neil.fraser.name/news/2007/10/09/
            int text1_length = text1.Length;
            int text2_length = text2.Length;
            int n = Math.Min(text1.Length, text2.Length);
            for (int i = 1; i <= n; i++)
            {
                if (text1[text1_length - i] != text2[text2_length - i])
                {
                    return i - 1;
                }
            }
            return n;
        }
        private static int diff_commonPrefix(string text1, string text2)
        {
            // Performance analysis: http://neil.fraser.name/news/2007/10/09/
            int n = Math.Min(text1.Length, text2.Length);
            for (int i = 0; i < n; i++)
            {
                if (text1[i] != text2[i])
                {
                    return i;
                }
            }
            return n;
        }
    }
}

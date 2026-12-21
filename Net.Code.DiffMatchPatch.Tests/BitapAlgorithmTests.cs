using System.Collections.Generic;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class BitapAlgorithmTests
    {
        [Test]
        public async Task InitAlphabet_UniqueSet_ReturnsExpectedBitmask()
        {
            var bitmask = new Dictionary<char, int>
            {
                {'a', 4},
                {'b', 2},
                {'c', 1}
            };
            await Assert.That(BitapAlgorithm.InitAlphabet("abc")).IsEquivalentTo(bitmask, CollectionOrdering.Matching);

        }

        [Test]
        public async Task InitAlphabet_SetWithDuplicates_ReturnsExpectedBitmask()
        {

            var bitmask = new Dictionary<char, int>
            {
                {'a', 37},
                {'b', 18},
                {'c', 8}
            };
            await Assert.That(BitapAlgorithm.InitAlphabet("abcaba")).IsEquivalentTo(bitmask, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Match_Exact1()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "fgh", 5).Index).IsEqualTo(5);
        }
        [Test]
        public async Task Match_Exact2()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "fgh", 0).Index).IsEqualTo(5);
        }


        [Test]
        public async Task Match_Fuzzy1()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "efxhi", 0).Index).IsEqualTo(4);
        }
        [Test]
        public async Task Match_Fuzzy2()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "cdefxyhijk", 5).Index).IsEqualTo(2);
        }
        [Test]
        public async Task Match_Fuzzy3()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "bxy", 1).Index).IsEqualTo(-1);
        }

        [Test]
        public async Task Match_Overflow()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("123456789xx0", "3456789x0", 2).Index).IsEqualTo(2);
        }


        [Test]
        public async Task Match_BeforeStartMatch()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdef", "xxabc", 4).Index).IsEqualTo(0);
        }

        [Test]
        public async Task Match_BeyondEndMatch()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdef", "defyy", 4).Index).IsEqualTo(3);
        }

        [Test]
        public async Task Match_OversizedPattern()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdef", "xabcdefy", 0).Index).IsEqualTo(0);
        }

        [Test]
        public async Task Match_Treshold1()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.4f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "efxyhi", 1).Index).IsEqualTo(4);

        }
        [Test]
        public async Task Match_Treshold2()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.3f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "efxyhi", 1).Index).IsEqualTo(-1);

        }
        [Test]
        public async Task Match_Treshold3()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.0f, 100));
            await Assert.That(dmp.Match("abcdefghijk", "bcdef", 1).Index).IsEqualTo(1);

        }

        [Test]
        public async Task Match_MultipleSelect1()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdexyzabcde", "abccde", 3).Index).IsEqualTo(0);
        }
        [Test]
        public async Task Match_MultipleSelect2()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(dmp.Match("abcdexyzabcde", "abccde", 5).Index).IsEqualTo(8);
        }

        [Test]
        public async Task Match_DistanceTest1()
        {

            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 10));
            await Assert.That(dmp.Match("abcdefghijklmnopqrstuvwxyz", "abcdefg", 24).Index).IsEqualTo(-1);
        }

        [Test]
        public async Task Match_DistanceTest2()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 10));
            await Assert.That(dmp.Match("abcdefghijklmnopqrstuvwxyz", "abcdxxefg", 1).Index).IsEqualTo(0);
        }
        [Test]
        public async Task Match_DistanceTest3()
        {
            var dmp = new BitapAlgorithm(new MatchSettings(0.5f, 1000));
            await Assert.That(dmp.Match("abcdefghijklmnopqrstuvwxyz", "abcdefg", 24).Index).IsEqualTo(0);
        }

        [Test]
        public async Task ExactAtLocationScoresZero()
        {
            var bitap = new BitapAlgorithm(new MatchSettings(0.5f, 100));
            await Assert.That(bitap.Match("abcdefghijk", "fgh", 5)).IsEqualTo((5, 0.0));
        }

        [Test]
        [Arguments("abcdefghijk", "fgh", 0, 0.5f, 100)]
        [Arguments("abcdefghijk", "efxhi", 0, 0.5f, 100)]
        [Arguments("abcdefghijk", "cdefxyhijk", 5, 0.5f, 100)]
        [Arguments("abcdefghijk", "efxyhi", 1, 0.4f, 100)]
        [Arguments("abcdexyzabcde", "abccde", 5, 0.5f, 100)]
        [Arguments("abcdefghijklmnopqrstuvwxyz", "abcdxxefg", 1, 0.5f, 10)]
        public async Task ScoreIsWithinThreshold(string text, string pattern, int location, float threshold, int distance)
        {
            var (index, score) = new BitapAlgorithm(new MatchSettings(threshold, distance)).Match(text, pattern, location);
            await Assert.That(index).IsNotEqualTo(-1);
            await Assert.That(score).IsBetween(double.Epsilon, threshold).Inclusive();
        }
    }
}

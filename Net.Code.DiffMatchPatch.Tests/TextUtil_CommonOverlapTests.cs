using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class TextUtilTests
    {
        [Test]
        public async Task CommonOverlapEmptyStringNoOverlap()
        {
            // Detect any suffix/prefix overlap.
            // Null case.
            await Assert.That(TextUtil.CommonOverlap("", "abcd")).IsEqualTo(0);
        }
        [Test]
        public async Task CommonOverlapFirstIsPrefixOfSecondFullOverlap()
        {

            // Whole case.
            await Assert.That(TextUtil.CommonOverlap("abc", "abcd")).IsEqualTo(3);
        }
        [Test]
        public async Task CommonOverlapRecurringPatternOverlap()
        {

            await Assert.That(TextUtil.CommonOverlap("xyz1212", "1212abc")).IsEqualTo(4);
        }
        [Test]
        public async Task CommonOverlapDisjunctStringsNoOverlap()
        {

            // No overlap.
            await Assert.That(TextUtil.CommonOverlap("123456", "abcd")).IsEqualTo(0);
        }
        [Test]
        public async Task CommonOverlapPatternInTheMiddle_NoOverlap()
        {

            await Assert.That(TextUtil.CommonOverlap("123456xxx", "efgxxxabcd")).IsEqualTo(0);
        }
        [Test]
        public async Task CommonOverlapFirstEndsWithStartOfSecondOverlap()
        {

            // Overlap.
            await Assert.That(TextUtil.CommonOverlap("123456xyz", "xyzabcd")).IsEqualTo(3);
        }
        [Test]
        public async Task CommonOverlapUnicodeLigaturesAndComponentLettersNoOverlap()
        {
            // Unicode.
            // Some overly clever languages (C#) may treat ligatures as equal to their
            // component letters.  E.g. U+FB01 == 'fi'
            await Assert.That(TextUtil.CommonOverlap("fi", "\ufb01i")).IsEqualTo(0);
        }

        [Test]
        public async Task CommonPrefixDisjunctStringsNoCommonPrefix()
        {
            // Detect any common suffix.
            // Null case.
            await Assert.That(TextUtil.CommonPrefix("abc", "xyz")).IsEqualTo(0);
        }

        [Test]
        public async Task CommonPrefixBothStringsStartWithSameCommonPrefixIsDetected()
        {
            // Non-null case.
            await Assert.That(TextUtil.CommonPrefix("1234abcdef", "1234xyz")).IsEqualTo(4);
        }
        [Test]
        public async Task CommonPrefixBothStringsStartWithSameCommonPrefixIsDetected2()
        {
            // Non-null case.
            await Assert.That(TextUtil.CommonPrefix("abc1234abcdef", "efgh1234xyz", 3, 4)).IsEqualTo(4);
        }

        [Test]
        public async Task CommonPrefixFirstStringIsSubstringOfSecondCommonPrefixIsDetected()
        {

            // Whole case.
            await Assert.That(TextUtil.CommonPrefix("1234", "1234xyz")).IsEqualTo(4);
        }

        [Test]
        public async Task CommonSuffixDisjunctStringsNoCommonSuffix()
        {
            // Detect any common suffix.
            // Null case.
            await Assert.That(TextUtil.CommonSuffix("abc", "xyz")).IsEqualTo(0);
        }

        [Test]
        public async Task CommonSuffixBothStringsEndWithSameCommonSuffixIsDetected()
        {
            // Non-null case.
            await Assert.That(TextUtil.CommonSuffix("abcdef1234", "xyz1234")).IsEqualTo(4);
        }
        [Test]
        public async Task CommonSuffixBothStringsEndWithSameCommonSuffixIsDetected2()
        {
            // Non-null case.
            await Assert.That(TextUtil.CommonSuffix("abcdef1234abcd", "xyz1234efgh", 10, 7)).IsEqualTo(4);
        }

        [Test]
        public async Task CommonSuffixFirstStringIsSubstringOfSecondCommonSuffixIsDetected()
        {
            // Whole case.
            await Assert.That(TextUtil.CommonSuffix("1234", "xyz1234")).IsEqualTo(4);
        }
    }
}

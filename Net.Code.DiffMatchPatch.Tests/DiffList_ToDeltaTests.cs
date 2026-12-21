using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_ToDeltaTests
    {
        IReadOnlyCollection<Diff> diffs = new List<Diff>
        {
            Diff.Equal("jump"),
            Diff.Delete("s"),
            Diff.Insert("ed"),
            Diff.Equal(" over "),
            Diff.Delete("the"),
            Diff.Insert("a"),
            Diff.Equal(" lazy"),
            Diff.Insert("old dog")
        };

        [Test]
        public async Task Verify()
        {
            var text1 = diffs.Text1();
            await Assert.That(text1).IsEqualTo("jumps over the lazy");

        }

        [Test]
        public async Task ToDelta_GeneratesExpectedOutput()
        {
            var delta = diffs.ToDelta();
            await Assert.That(delta).IsEqualTo("=4\t-1\t+ed\t=6\t-3\t+a\t=5\t+old dog");
        }
        [Test]
        public async Task FromDelta_EmptyTokensAreOk()
        {
            var delta = "\t\t";
            var diffs = DiffList.FromDelta("", delta);
            await Assert.That(diffs).IsEmpty();
        }

        [Test]
        public async Task FromDelta_GeneratesExpectedDiffs()
        {
            var delta = diffs.ToDelta();
            var result = DiffList.FromDelta(diffs.Text1(), delta);
            await Assert.That(result.ToList()).IsEquivalentTo(diffs, CollectionOrdering.Matching);

        }
        [Test]
        public void FromDelta_InputTooLong_Throws()
        {
            var delta = diffs.ToDelta();
            var text1 = diffs.Text1() + "x";
            Assert.ThrowsExactly<ArgumentException>(() =>
                DiffList.FromDelta(text1, delta).ToList());
        }

        [Test]
        public void FromDelta_InvalidInput_Throws()
        {
            var delta = "=x";
            Assert.ThrowsExactly<ArgumentException>(() =>
                DiffList.FromDelta("", delta).ToList());
        }
        [Test]
        public void ToDelta_InputTooShort_Throws()
        {
            var delta = diffs.ToDelta();
            var text1 = diffs.Text1()[1..];
            Assert.ThrowsExactly<ArgumentException>(() =>
                DiffList.FromDelta(text1, delta).ToList());
        }

        [Test]
        public async Task Delta_SpecialCharacters_Works()
        {
            var zero = (char)0;
            var one = (char)1;
            var two = (char)2;
            var diffs = new List<Diff>
            {
                Diff.Equal("\u0680 " + zero + " \t %"),
                Diff.Delete("\u0681 " + one + " \n ^"),
                Diff.Insert("\u0682 " + two + " \\ |")
            };
            var text1 = diffs.Text1();
            await Assert.That(text1).IsEqualTo("\u0680 " + zero + " \t %\u0681 " + one + " \n ^");

            var delta = diffs.ToDelta();
            // Lowercase, due to UrlEncode uses lower.
            await Assert.That(delta).IsEqualTo("=7\t-7\t+%da%82 %02 %5c %7c");

            await Assert.That(DiffList.FromDelta(text1, delta).ToList()).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }


        [Test]
        public async Task Delta_FromUnchangedCharacters_Succeeds()
        {
            // Verify pool of unchanged characters.
            var expected = new List<Diff>
            {
                Diff.Insert("A-Z a-z 0-9 - _ . ! ~ * ' ( ) ; / ? : @ & = + $ , # ")
            };
            var text2 = expected.Text2();
            await Assert.That(text2).IsEqualTo("A-Z a-z 0-9 - _ . ! ~ * \' ( ) ; / ? : @ & = + $ , # ");

            var delta = expected.ToDelta();
            await Assert.That(delta).IsEqualTo("+A-Z a-z 0-9 - _ . ! ~ * \' ( ) ; / ? : @ & = + $ , # ");

            // Convert delta string into a diff.
            var actual = DiffList.FromDelta("", delta);
            await Assert.That(actual.ToList()).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Delta_LargeString()
        {

            // 160 kb string.
            string a = "abcdefghij";
            for (int i = 0; i < 14; i++)
            {
                a += a;
            }
            var diffs2 = new List<Diff> { Diff.Insert(a) };
            var delta = diffs2.ToDelta();
            await Assert.That(delta).IsEqualTo("+" + a);

            // Convert delta string into a diff.
            await Assert.That(DiffList.FromDelta("", delta).ToList()).IsEquivalentTo(diffs2, CollectionOrdering.Matching);

        }
    }
}

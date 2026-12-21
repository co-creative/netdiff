using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class PatchTests
    {
        [Test]
        public async Task ToString_ReturnsExpectedString()
        {
            // Patch Object.
            var p = new Patch(20, 18, 21, 17, new[]
            {
                Diff.Equal("jump"),
                Diff.Delete("s"),
                Diff.Insert("ed"),
                Diff.Equal(" over "),
                Diff.Delete("the"),
                Diff.Insert("a"),
                Diff.Equal("\nlaz")
            }.ToImmutableArray());
            var strp = "@@ -21,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n %0alaz\n";
            await Assert.That(p.ToString()).IsEqualTo(strp);
        }

        [Test]
        public async Task DiffsAreImmutableArrayWithValueEquality()
        {
            ImmutableArray<Diff> diffs = ImmutableArray.Create(Diff.Equal("a"), Diff.Insert("b"));
            var p1 = new Patch(0, 1, 0, 2, diffs);
            var p2 = new Patch(0, 1, 0, 2, ImmutableArray.Create(Diff.Equal("a"), Diff.Insert("b")));
            var p3 = new Patch(0, 1, 0, 2, ImmutableArray.Create(Diff.Equal("a"), Diff.Insert("c")));

            await Assert.That(p1.Diffs).IsTypeOf<ImmutableArray<Diff>>();
            await Assert.That(p1.Equals(p2)).IsTrue();
            await Assert.That(p1 == p2).IsTrue();
            await Assert.That(p2.GetHashCode()).IsEqualTo(p1.GetHashCode());
            await Assert.That(p1.Equals(p3)).IsFalse();
            await Assert.That(p1 != p3).IsTrue();
        }

        [Test]
        public async Task FromDiffsWithText1ReturnsPatchList()
        {
            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";
            var diffs = Diff.Compute(text1, text2);

            PatchList patches = Patch.FromDiffs(text1, diffs);

            await Assert.That(patches).IsEqualTo(Patch.FromDiffs(diffs));
            await Assert.That(patches.Apply(text1).Text).IsEqualTo(text2);
        }

        [Test]
        public async Task FromDiffsWithText1UsesMargin()
        {
            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";
            var diffs = Diff.Compute(text1, text2);
            var original = new Original.diff_match_patch { Patch_Margin = 2 };
            var originalDiffs = diffs
                .Select(d => new Original.Diff((Original.Operation)Enum.Parse(typeof(Original.Operation), d.Operation.ToString().ToUpperInvariant()), d.Text))
                .ToList();
            var expected = original.patch_toText(original.patch_make(text1, originalDiffs));

            var patches = Patch.FromDiffs(text1, diffs, patchMargin: 2);

            await Assert.That(patches.ToText()).IsEqualTo(expected);
            await Assert.That(patches.ToText()).IsNotEqualTo(Patch.FromDiffs(text1, diffs).ToText());
        }

        [Test]
        [Arguments(4, 4)]
        [Arguments(2, 6)]
        [Arguments(8, 1)]
        public async Task ComputeWithOptionsMatchesOriginal(int margin, int editCost)
        {
            var original = new Original.diff_match_patch { Diff_Timeout = 0, Patch_Margin = (short)margin, Diff_EditCost = (short)editCost };
            const string alphabet = "abcdefghij \n";
            foreach (var (a, b) in DifferentialTests.Pairs(margin * 100 + editCost, 400, alphabet))
            {
                // The original's patch_make(text1, text2), on the diff that Diff.Compute (with the line speed-up) returns:
                // in line mode the original can leave two equalities side by side, which changes the cleanups.
                var diffs = Diff.Compute(a, b)
                    .Select(d => new Original.Diff((Original.Operation)Enum.Parse(typeof(Original.Operation), d.Operation.ToString().ToUpperInvariant()), d.Text))
                    .ToList();
                original.diff_cleanupSemantic(diffs);
                original.diff_cleanupEfficiency(diffs);
                var expected = original.patch_toText(original.patch_make(a, diffs));
                var patches = Patch.Compute(a, b, new PatchOptions { Margin = margin, EditCost = editCost });
                await Assert.That(patches.ToText()).IsEqualTo(expected);
                if (margin == 4 && editCost == 4)
                    await Assert.That(Patch.Compute(a, b)).IsEqualTo(patches);
            }
        }

        [Test]
        public async Task ComputeCancelledThrows()
        {
            await Assert.That(() => Patch.Compute("a", "b", null, new System.Threading.CancellationToken(true))).Throws<OperationCanceledException>();
            await Assert.That(() =>
                Patch.Compute("The quick brown fox.", "The slow brown dog.", new PatchOptions { Timeout = TimeSpan.FromSeconds(10) }, new System.Threading.CancellationToken(true))).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task Parse_EmptyString_YieldsEmptyList()
        {
            var patches = PatchList.Parse("");
            await Assert.That(patches.Any()).IsFalse();
        }

        [Test]
        public async Task FromTextTest1()
        {

            var strp = "@@ -21,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n %0alaz\n";
            await Assert.That(PatchList.Parse(strp)[0].ToString()).IsEqualTo(strp);
        }

        [Test]
        public async Task FromTextTest2()
        {

            await Assert.That(PatchList.Parse("@@ -1 +1 @@\n-a\n+b\n")[0].ToString()).IsEqualTo("@@ -1 +1 @@\n-a\n+b\n");
        }

        [Test]
        public async Task FromTextTest3()
        {

            await Assert.That(PatchList.Parse("@@ -1,3 +0,0 @@\n-abc\n")[0].ToString()).IsEqualTo("@@ -1,3 +0,0 @@\n-abc\n");
        }

        [Test]
        public async Task FromTextTest4()
        {
            await Assert.That(PatchList.Parse("@@ -0,0 +1,3 @@\n+abc\n")[0].ToString()).IsEqualTo("@@ -0,0 +1,3 @@\n+abc\n");
        }

        [Test]
        public void Parse_WhenBadPatch_Throws()
        {
            Assert.ThrowsExactly<ArgumentException>(() => PatchList.Parse("Bad\nPatch\n"));
        }

        [Test]
        public async Task ToText_Test1()
        {

            var strp = "@@ -21,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n  laz\n";
            var patches = PatchList.Parse(strp);
            var result = patches.ToText();
            await Assert.That(result).IsEqualTo(strp);
        }

        [Test]
        public async Task ToText_Test2()
        {
            var strp = "@@ -1,9 +1,9 @@\n-f\n+F\n oo+fooba\n@@ -7,9 +7,9 @@\n obar\n-,\n+.\n  tes\n";
            var patches = PatchList.Parse(strp);
            var result = patches.ToText();
            await Assert.That(result).IsEqualTo(strp);
        }

        [Test]
        public async Task AddContext_SimpleCase()
        {
            var p = PatchList.Parse("@@ -21,4 +21,10 @@\n-jump\n+somersault\n")[0];
            var builder = p.Diffs.ToBuilder();
            (int s1, int l1, int s2, int l2) = builder.AddContext("The quick brown fox jumps over the lazy dog.", p.Start1, p.Length1, p.Start2, p.Length2);
            p = new Patch(s1, l1, s2, l2, builder.ToImmutable());
            await Assert.That(p.ToString()).IsEqualTo("@@ -17,12 +17,18 @@\n fox \n-jump\n+somersault\n s ov\n");

        }

        [Test]
        public async Task AddContext_NotEnoughTrailingContext()
        {
            var p = PatchList.Parse("@@ -21,4 +21,10 @@\n-jump\n+somersault\n")[0];
            var builder = p.Diffs.ToBuilder();
            (int s1, int l1, int s2, int l2) = builder.AddContext("The quick brown fox jumps.", p.Start1, p.Length1, p.Start2, p.Length2);
            p = new Patch(s1, l1, s2, l2, builder.ToImmutable());
            await Assert.That(p.ToString()).IsEqualTo("@@ -17,10 +17,16 @@\n fox \n-jump\n+somersault\n s.\n");
        }

        [Test]
        public async Task AddContext_NotEnoughLeadingContext()
        {
            var p = PatchList.Parse("@@ -3 +3,2 @@\n-e\n+at\n")[0];
            var builder = p.Diffs.ToBuilder();
            (int s1, int l1, int s2, int l2) = builder.AddContext("The quick brown fox jumps.", p.Start1, p.Length1, p.Start2, p.Length2);
            p = new Patch(s1, l1, s2, l2, builder.ToImmutable());
            await Assert.That(p.ToString()).IsEqualTo("@@ -1,7 +1,8 @@\n Th\n-e\n+at\n  qui\n");
        }

        [Test]
        public async Task AddContext_Ambiguity()
        {
            var p = PatchList.Parse("@@ -3 +3,2 @@\n-e\n+at\n")[0];
            var builder = p.Diffs.ToBuilder();
            (int s1, int l1, int s2, int l2) = builder.AddContext("The quick brown fox jumps.  The quick brown fox crashes.", p.Start1, p.Length1, p.Start2, p.Length2);
            p = new Patch(s1, l1, s2, l2, builder.ToImmutable());
            await Assert.That(p.ToString()).IsEqualTo("@@ -1,27 +1,28 @@\n Th\n-e\n+at\n  quick brown fox jumps. \n");
        }

        [Test]
        public async Task Compute_FromEmptyString_Succeeds()
        {
            var patches = Patch.Compute("", "");
            await Assert.That(patches.ToText()).IsEqualTo("");
        }

        [Test]
        public async Task Compute_FromTwoStrings_Reversed_Succeeds()
        {

            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";
            var expectedPatch =
                "@@ -1,8 +1,7 @@\n Th\n-at\n+e\n  qui\n@@ -21,17 +21,18 @@\n jump\n-ed\n+s\n  over \n-a\n+the\n  laz\n";
            // The second patch must be "-21,17 +21,18", not "-22,17 +21,18" due to rolling context.
            var patches = Patch.Compute(text2, text1);
            await Assert.That(patches.ToText()).IsEqualTo(expectedPatch);
        }

        [Test]
        public async Task Compute_FromTwoStrings_Succeeds()
        {
            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";

            var expectedPatch =
                "@@ -1,11 +1,12 @@\n Th\n-e\n+at\n  quick b\n@@ -22,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n  laz\n";
            var patches = Patch.Compute(text1, text2);
            await Assert.That(patches.ToText()).IsEqualTo(expectedPatch);
        }

        [Test]
        public async Task Compute_FromDiffs_Succeeds()
        {
            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";
            var diffs = Diff.Compute(text1, text2, new DiffOptions { LineSpeedup = false });
            var patches = Patch.FromDiffs(diffs);
            var expectedPatch =
                "@@ -1,11 +1,12 @@\n Th\n-e\n+at\n  quick b\n@@ -22,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n  laz\n";
            await Assert.That(patches.ToText()).IsEqualTo(expectedPatch);
        }

        [Test]
        public async Task Compute_FromTextAndDiffs_Succeeds()
        {
            var text1 = "The quick brown fox jumps over the lazy dog.";
            var text2 = "That quick brown fox jumped over a lazy dog.";
            var diffs = Diff.Compute(text1, text2, new DiffOptions { LineSpeedup = false });
            var expectedPatch =
                "@@ -1,11 +1,12 @@\n Th\n-e\n+at\n  quick b\n@@ -22,18 +22,17 @@\n jump\n-s\n+ed\n  over \n-the\n+a\n  laz\n";
            var patches = Patch.FromDiffs(text1, diffs);
            await Assert.That(patches.ToText()).IsEqualTo(expectedPatch);
        }

        [Test]
        public async Task Compute_CharacterEncoding()
        {

            var patches = Patch.Compute("`1234567890-=[]\\;',./", "~!@#$%^&*()_+{}|:\"<>?");
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,21 +1,21 @@\n-%601234567890-=%5b%5d%5c;',./\n+~!@#$%25%5e&*()_+%7b%7d%7c:%22%3c%3e?\n");
        }

        [Test]
        public async Task Compute_CharacterDecoding()
        {


            var diffs = new List<Diff>
            {
                Diff.Delete("`1234567890-=[]\\;',./"),
                Diff.Insert("~!@#$%^&*()_+{}|:\"<>?")
            };
            await Assert.That(PatchList.Parse("@@ -1,21 +1,21 @@\n-%601234567890-=%5B%5D%5C;',./\n+~!@#$%25%5E&*()_+%7B%7D%7C:%22%3C%3E?\n")[0]
                    .Diffs).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Compute_LongStringWithRepeats()
        {
            var text1 = "";
            for (var x = 0; x < 100; x++)
            {
                text1 += "abcdef";
            }
            var text2 = text1 + "123";
            var expectedPatch = "@@ -573,28 +573,31 @@\n cdefabcdefabcdefabcdefabcdef\n+123\n";
            var patches = Patch.Compute(text1, text2);
            await Assert.That(patches.ToText()).IsEqualTo(expectedPatch);

        }

        [Test]
        public async Task SplitMaxTest1()
        {
            var patches = PatchList.Create(Patch
                .Compute("abcdefghijklmnopqrstuvwxyz01234567890", "XabXcdXefXghXijXklXmnXopXqrXstXuvXwxXyzX01X23X45X67X89X0")
                .AsFragments().SplitMax().Select(f => f.Patch));
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,32 +1,46 @@\n+X\n ab\n+X\n cd\n+X\n ef\n+X\n gh\n+X\n ij\n+X\n kl\n+X\n mn\n+X\n op\n+X\n qr\n+X\n st\n+X\n uv\n+X\n wx\n+X\n yz\n+X\n 012345\n@@ -25,13 +39,18 @@\n zX01\n+X\n 23\n+X\n 45\n+X\n 67\n+X\n 89\n+X\n 0\n");
        }

        [Test]
        public async Task SplitMaxTest2()
        {
            var patches = Patch.Compute("abcdef1234567890123456789012345678901234567890123456789012345678901234567890uvwxyz", "abcdefuvwxyz");
            var oldToText = patches.ToText();
            var patches2 = PatchList.Create(patches.AsFragments().SplitMax().Select(f => f.Patch));
            await Assert.That(patches2.ToText()).IsEqualTo(oldToText);
        }

        [Test]
        public async Task SplitMaxTest3()
        {

            var patches = PatchList.Create(Patch
                .Compute("1234567890123456789012345678901234567890123456789012345678901234567890", "abc")
                .AsFragments().SplitMax().Select(f => f.Patch));
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,32 +1,4 @@\n-1234567890123456789012345678\n 9012\n@@ -29,32 +1,4 @@\n-9012345678901234567890123456\n 7890\n@@ -57,14 +1,3 @@\n-78901234567890\n+abc\n");

        }

        [Test]
        public async Task SplitMaxTest4()
        {
            var patches = PatchList.Create(Patch
                .Compute("abcdefghij , h : 0 , t : 1 abcdefghij , h : 0 , t : 1 abcdefghij , h : 0 , t : 1", "abcdefghij , h : 1 , t : 1 abcdefghij , h : 1 , t : 1 abcdefghij , h : 0 , t : 1")
                .AsFragments().SplitMax().Select(f => f.Patch));
            await Assert.That(patches.ToText()).IsEqualTo("@@ -2,32 +2,32 @@\n bcdefghij , h : \n-0\n+1\n  , t : 1 abcdef\n@@ -29,32 +29,32 @@\n bcdefghij , h : \n-0\n+1\n  , t : 1 abcdef\n");
        }

        [Test]
        public async Task AddPadding_Empty()
        {
            var patches = Patch.Compute("", "");
            await Assert.That(patches.ToText()).IsEqualTo("");
            var patches2 = PatchList.Create(patches.AddPadding(PatchList.NullPadding).Select(f => f.Patch));
            await Assert.That(patches2.ToText()).IsEqualTo("");
        }

        [Test]
        public async Task AddPadding_BothEdgesFull()
        {
            var patches = Patch.Compute("", "test");
            await Assert.That(patches.ToText()).IsEqualTo("@@ -0,0 +1,4 @@\n+test\n");
            var patches2 = PatchList.Create(patches.AddPadding(PatchList.NullPadding).Select(f => f.Patch));
            await Assert.That(patches2.ToText()).IsEqualTo("@@ -1,8 +1,12 @@\n %01%02%03%04\n+test\n %01%02%03%04\n");
        }

        [Test]
        public async Task AddPadding_BothEdgesPartial()
        {
            var patches = Patch.Compute("XY", "XtestY");
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,2 +1,6 @@\n X\n+test\n Y\n");
            var patches2 = PatchList.Create(patches.AddPadding(PatchList.NullPadding).Select(f => f.Patch));
            await Assert.That(patches2.ToText()).IsEqualTo("@@ -2,8 +2,12 @@\n %02%03%04X\n+test\n Y%01%02%03\n");
        }

        [Test]
        public async Task AddPadding_BothEdgesNone()
        {
            var patches = Patch.Compute("XXXXYYYY", "XXXXtestYYYY");
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,8 +1,12 @@\n XXXX\n+test\n YYYY\n");
            var patches2 = PatchList.Create(patches.AddPadding(PatchList.NullPadding).Select(f => f.Patch));
            await Assert.That(patches2.ToText()).IsEqualTo("@@ -5,8 +5,12 @@\n XXXX\n+test\n YYYY\n");
        }

        [Test]
        public async Task Apply_EmptyString()
        {
            var patches = Patch.Compute("", "");
            var results = patches.Apply("Hello world.");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray.Length;
            await Assert.That(resultStr).IsEqualTo("Hello world.\t0");
        }

        [Test]
        public async Task Apply_ExactMatch()
        {
            var patches = Patch.Compute("The quick brown fox jumps over the lazy dog.", "That quick brown fox jumped over a lazy dog.");
            var results = patches.Apply("The quick brown fox jumps over the lazy dog.");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("That quick brown fox jumped over a lazy dog.\tTrue\tTrue");

        }

        [Test]
        public async Task Apply_PartialMatch()
        {
            var patches = Patch.Compute("The quick brown fox jumps over the lazy dog.", "That quick brown fox jumped over a lazy dog.");
            var results = patches.Apply("The quick red rabbit jumps over the tired tiger.");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("That quick red rabbit jumped over a tired tiger.\tTrue\tTrue");
        }

        [Test]
        public async Task Apply_FailedMatch()
        {

            var patches = Patch.Compute("The quick brown fox jumps over the lazy dog.", "That quick brown fox jumped over a lazy dog.");
            var results = patches.Apply("I am the very model of a modern major general.");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("I am the very model of a modern major general.\tFalse\tFalse");
        }

        [Test]
        public async Task Apply_BigDeleteSmallChange()
        {
            var patches = Patch.Compute("x1234567890123456789012345678901234567890123456789012345678901234567890y", "xabcy");
            var results = patches.Apply("x123456789012345678901234567890-----++++++++++-----123456789012345678901234567890y");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("xabcy\tTrue\tTrue");
        }

        [Test]
        public async Task Apply_BidgDeleteBigChange1()
        {

            var patches = Patch.Compute("x1234567890123456789012345678901234567890123456789012345678901234567890y", "xabcy");
            var results = patches.Apply("x12345678901234567890---------------++++++++++---------------12345678901234567890y");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("xabc12345678901234567890---------------++++++++++---------------12345678901234567890y\tFalse\tTrue");

        }

        [Test]
        public async Task Apply_BigDeleteBigChange2()
        {
            var patches = Patch.Compute("x1234567890123456789012345678901234567890123456789012345678901234567890y", "xabcy");
            var results = patches.Apply("x12345678901234567890---------------++++++++++---------------12345678901234567890y", MatchSettings.Default, new PatchSettings(0.6f, 4));
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("xabcy\tTrue\tTrue");

        }

        [Test]
        public async Task Apply_CompensateForFailedPatch()
        {
            var patches = Patch.Compute("abcdefghijklmnopqrstuvwxyz--------------------1234567890", "abcXXXXXXXXXXdefghijklmnopqrstuvwxyz--------------------1234567YYYYYYYYYY890");
            var results = patches.Apply("ABCDEFGHIJKLMNOPQRSTUVWXYZ--------------------1234567890", new MatchSettings(0.0f, 0));
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0] + "\t" + boolArray[1];
            await Assert.That(resultStr).IsEqualTo("ABCDEFGHIJKLMNOPQRSTUVWXYZ--------------------1234567YYYYYYYYYY890\tFalse\tTrue");

        }

        [Test]
        public async Task Apply_NoSideEffects()
        {
            var patches = Patch.Compute("", "test");
            var patchStr = patches.ToText();
            patches.Apply("");
            await Assert.That(patches.ToText()).IsEqualTo(patchStr);

        }

        [Test]
        public async Task Apply_NoSideEffectsWithMajorDelete()
        {
            var patches = Patch.Compute("The quick brown fox jumps over the lazy dog.", "Woof");
            var patchStr = patches.ToText();
            patches.Apply("The quick brown fox jumps over the lazy dog.");
            await Assert.That(patches.ToText()).IsEqualTo(patchStr);
        }

        [Test]
        public async Task Apply_EdgeExactMatch()
        {

            var patches = Patch.Compute("", "test");
            var results = patches.Apply("");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0];
            await Assert.That(resultStr).IsEqualTo("test\tTrue");
        }

        [Test]
        public async Task Apply_NearEdgeExactMatch()
        {

            var patches = Patch.Compute("XY", "XtestY");
            var results = patches.Apply("XY");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0];
            await Assert.That(resultStr).IsEqualTo("XtestY\tTrue");

        }

        [Test]
        public async Task Apply_EdgePartialMatch()
        {
            var patches = Patch.Compute("y", "y123");
            var results = patches.Apply("x");
            var boolArray = results.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray();
            var resultStr = results.Text + "\t" + boolArray[0];
            await Assert.That(resultStr).IsEqualTo("x123\tTrue");
        }

        [Test]
        public async Task LargeEquality()
        {
            var diffs = new List<Diff>
            {
                Diff.Insert(" "),
                Diff.Equal("a"),
                Diff.Insert("nd"),
                Diff.Equal(" [[Pennsylvania]]"),
                Diff.Delete(" and [[New")
            };

            var patch = Patch.FromDiffs(diffs);

            await Assert.That(Diff.Compute("a [[Pennsylvania]] and [[New", " and [[Pennsylvania]]", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }

        [Test]
        public void Parse_InvalidPatchMode_Throws()
        {
            Assert.ThrowsExactly<ArgumentException>(() => PatchList.Parse("@@ -1,3 +1,3 @@\n abc\n*x\n").ToList());
        }
    }

    static class PatchListTestExtensions
    {
        /// <summary>The patches as unpadded fragments of themselves, as <c>SplitMax</c> takes them.</summary>
        public static IEnumerable<ApplyFragment> AsFragments(this IEnumerable<Patch> patches)
            => patches.Select((p, i) => new ApplyFragment(p, i, 0, 0));
    }
}

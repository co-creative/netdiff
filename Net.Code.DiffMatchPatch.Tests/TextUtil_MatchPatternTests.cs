using System.Threading.Tasks;
/*
* Copyright 2008 Google Inc. All Rights Reserved.
* Author: fraser@google.com (Neil Fraser)
* Author: anteru@developer.shelter13.net (Matthaeus G. Chajdas)
*
* Licensed under the Apache License, Version 2.0 (the "License");
* you may not use this file except in compliance with the License.
* You may obtain a copy of the License at
*
*   http://www.apache.org/licenses/LICENSE-2.0
*
* Unless required by applicable law or agreed to in writing, software
* distributed under the License is distributed on an "AS IS" BASIS,
* WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
* See the License for the specific language governing permissions and
* limitations under the License.
*
* Diff Match and Patch -- Test Harness
* http://code.google.com/p/google-diff-match-patch/
*/


namespace Net.Code.DiffMatchPatch.Tests
{

    public class TextUtil_MatchPatternTests
    {
        [Test]
        public async Task EqualStrings_FullMatch()
        {
            await Assert.That("abcdef".FindBestMatchIndex("abcdef", 1000)).IsEqualTo(0);
        }

        [Test]
        public async Task EmptyString_NoMatch()
        {
            await Assert.That("".FindBestMatchIndex("abcdef", 1)).IsEqualTo(-1);
        }

        [Test]
        public async Task EmptyPattern()
        {
            await Assert.That("abcdef".FindBestMatchIndex("", 3)).IsEqualTo(3);
        }

        [Test]
        public async Task ExactMatch()
        {
            await Assert.That("abcdef".FindBestMatchIndex("de", 3)).IsEqualTo(3);
        }
        [Test]
        public async Task MatchBeyondEnd()
        {
            await Assert.That("abcdef".FindBestMatchIndex("defy", 4)).IsEqualTo(3);
        }
        [Test]
        public async Task OversizedPattern()
        {
            await Assert.That("abcdef".FindBestMatchIndex("abcdefy", 0)).IsEqualTo(0);
        }

        [Test]
        public async Task ComplexMatch()
        {
            var input = "I am the very model of a modern major general.";
            var match = input.FindBestMatch(" that berry ", 5, new MatchSettings(0.7f, 1000)).Index;
            await Assert.That(match).IsEqualTo(4);
        }

        [Test]
        public async Task WholeTextShortcutScoreIsWithinThreshold()
        {
            var (index, score) = "abc".FindBestMatch("abc", 2, new MatchSettings(0.5f, 0));
            await Assert.That(index).IsEqualTo(0);
            await Assert.That(score).IsBetween(0.0, 0.5).Inclusive();
        }
    }
}

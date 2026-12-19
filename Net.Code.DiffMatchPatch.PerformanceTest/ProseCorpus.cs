using System;
using System.Collections.Generic;
using System.Text;

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// A synthetic prose corpus: pseudo-words made by a fixed-seed generator, not real text. Each run produces the same
    /// two texts. The first has more distinct words than the word-token cap of <see cref="DiffGranularity.Word"/>
    /// (43,690 distinct tokens in the first text); the second is the first with scattered word edits.
    /// </summary>
    internal static class ProseCorpus
    {
        // Frequent short words, as function words are in English prose.
        private static readonly string[] CommonWords =
        {
            "the", "of", "and", "to", "a", "in", "is", "it", "that", "was", "for", "on", "are", "as", "with", "his",
            "they", "at", "be", "this", "from", "have", "or", "by", "one", "had", "not", "but", "what", "all", "were",
            "when", "we", "there", "can", "an", "your", "which", "their", "said", "if", "do", "will", "each", "about",
            "how", "up", "out", "them", "then", "she", "many", "some", "so", "these", "would", "other", "into", "has",
        };

        // Relative frequency of word lengths 2 to 14, roughly that of longer English content words.
        private static readonly int[] LengthWeights = { 4, 8, 12, 14, 14, 12, 10, 8, 6, 5, 3, 2, 2 };

        private const string Consonants = "bcdfghjklmnprstvwz";
        private const string Vowels = "aeiou";

        /// <summary>Creates the original text and the edited text.</summary>
        /// <param name="distinctWords">How many distinct pseudo-words the original text uses, besides the common words.</param>
        public static (string Original, string Edited) Create(int distinctWords = 50_000)
        {
            var random = new Random(20261219);
            var vocabulary = Vocabulary(random, distinctWords);
            var words = new List<Word>(distinctWords * 2);
            var sentenceLength = NextSentenceLength(random);
            var sentencesLeft = NextParagraphLength(random);
            // Every vocabulary word once, in random order, with common words in between.
            foreach (var word in vocabulary)
            {
                while (random.Next(10) < 6)
                    Add(CommonWords[random.Next(CommonWords.Length)]);
                Add(word);
            }
            words[words.Count - 1] = words[words.Count - 1] with { EndsSentence = true, EndsParagraph = true };
            var original = Render(words);

            // About one edit in 150 words: a replaced, a deleted or an inserted word.
            var edited = new List<Word>(words.Count);
            foreach (var word in words)
            {
                switch (random.Next(450))
                {
                    case 0:
                        edited.Add(word with { Text = NewWord(random) });
                        break;
                    case 1 when !word.EndsSentence:
                        break;
                    case 2:
                        edited.Add(new Word(NewWord(random), false, false));
                        edited.Add(word);
                        break;
                    default:
                        edited.Add(word);
                        break;
                }
            }
            return (original, Render(edited));

            void Add(string text)
            {
                var endsSentence = --sentenceLength == 0;
                var endsParagraph = false;
                if (endsSentence)
                {
                    sentenceLength = NextSentenceLength(random);
                    endsParagraph = --sentencesLeft == 0;
                    if (endsParagraph) sentencesLeft = NextParagraphLength(random);
                }
                words.Add(new Word(text, endsSentence, endsParagraph));
            }
        }

        private static int NextSentenceLength(Random random) => 6 + random.Next(18);

        private static int NextParagraphLength(Random random) => 2 + random.Next(6);

        private static List<string> Vocabulary(Random random, int count)
        {
            var seen = new HashSet<string>(CommonWords);
            var vocabulary = new List<string>(count);
            while (vocabulary.Count < count)
            {
                var word = NewWord(random);
                if (seen.Add(word)) vocabulary.Add(word);
            }
            return vocabulary;
        }

        private static string NewWord(Random random)
        {
            var total = 0;
            foreach (var weight in LengthWeights) total += weight;
            var pick = random.Next(total);
            var length = 2;
            while (pick >= LengthWeights[length - 2])
            {
                pick -= LengthWeights[length - 2];
                length++;
            }
            var chars = new char[length];
            var vowel = random.Next(3) == 0;
            for (var i = 0; i < length; i++)
            {
                chars[i] = vowel ? Vowels[random.Next(Vowels.Length)] : Consonants[random.Next(Consonants.Length)];
                vowel = !vowel || random.Next(5) == 0;
            }
            return new string(chars);
        }

        private static string Render(List<Word> words)
        {
            var sb = new StringBuilder(words.Count * 7);
            var startOfSentence = true;
            foreach (var word in words)
            {
                if (startOfSentence)
                {
                    sb.Append(char.ToUpperInvariant(word.Text[0])).Append(word.Text, 1, word.Text.Length - 1);
                }
                else
                {
                    sb.Append(word.Text);
                }
                startOfSentence = word.EndsSentence;
                if (word.EndsParagraph) sb.Append(".\n\n");
                else if (word.EndsSentence) sb.Append(". ");
                else sb.Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>Counts the distinct runs of letters in a text, ignoring case.</summary>
        public static int CountDistinctWords(string text)
        {
            var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var start = -1;
            for (var i = 0; i <= text.Length; i++)
            {
                var letter = i < text.Length && char.IsLetter(text[i]);
                if (letter && start < 0) start = i;
                else if (!letter && start >= 0)
                {
                    words.Add(text.Substring(start, i - start));
                    start = -1;
                }
            }
            return words.Count;
        }

        private readonly record struct Word(string Text, bool EndsSentence, bool EndsParagraph);
    }
}

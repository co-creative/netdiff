using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Components;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>A part of a line, with the piece it belongs to when it is part of a change.</summary>
internal sealed record SidePart(string Text, ReviewPiece? Change);

/// <summary>A line of one side, with its number from 1.</summary>
internal sealed record SideLine(int Number, ImmutableArray<SidePart> Parts);

/// <summary>Two lines next to each other; null where a side has no line.</summary>
internal sealed record SideRow(SideLine? Left, SideLine? Right)
{
    /// <summary>Whether a change touches the row.</summary>
    public bool Changed { get; } = Left is null || Right is null || Left.Parts.Any(part => part.Change is not null) || Right.Parts.Any(part => part.Change is not null);
}

/// <summary>Consecutive rows; <paramref name="Folded"/> for a long part without changes.</summary>
internal sealed record SideSection(ImmutableArray<SideRow> Rows, bool Folded);

/// <summary>
/// The base on the left and, on the right, the text with the changes that are not rejected (add-review-app, design D10).
/// Made from the same pieces as the view in place, not from a second diff, so both views have the same changes. Linear in
/// the text and the changes.
/// </summary>
internal static class SideBySide
{
    /// <summary>The unchanged rows shown around a change.</summary>
    private const int Context = 3;

    /// <summary>Fewer rows than this are not worth folding.</summary>
    private const int ShortestFold = 4;

    public static ImmutableArray<SideRow> Rows(ImmutableArray<ReviewPiece> pieces) => new Builder().Build(pieces);

    /// <summary>The rows with the long parts without changes folded.</summary>
    public static ImmutableArray<SideSection> Fold(ImmutableArray<SideRow> rows)
    {
        var sections = ImmutableArray.CreateBuilder<SideSection>();
        var shown = 0; // the first row that is in no section yet
        for (var i = 0; i < rows.Length;)
        {
            if (rows[i].Changed)
            {
                i++;
                continue;
            }

            var end = i;
            while (end < rows.Length && !rows[end].Changed)
            {
                end++;
            }

            var from = i == 0 ? 0 : i + Context;
            var to = end == rows.Length ? end : end - Context;
            if (to - from >= ShortestFold)
            {
                Add(shown, from, folded: false);
                Add(from, to, folded: true);
                shown = to;
            }

            i = end;
        }

        Add(shown, rows.Length, folded: false);
        return sections.ToImmutable();

        void Add(int from, int to, bool folded)
        {
            if (to > from)
            {
                sections.Add(new SideSection(rows[from..to], folded));
            }
        }
    }

    // Collects the lines of both sides up to a line feed that both share, a block, and then aligns the lines of the block.
    private sealed class Builder
    {
        private readonly ImmutableArray<SideRow>.Builder _rows = ImmutableArray.CreateBuilder<SideRow>();
        private readonly Side _left = new();
        private readonly Side _right = new();

        // The lines of the block that have base text in common, with the length of it.
        private readonly List<(int Left, int Right, int Common)> _pairs = [];

        public ImmutableArray<SideRow> Build(ImmutableArray<ReviewPiece> pieces)
        {
            foreach (var piece in pieces)
            {
                Add(piece);
            }

            _left.EndOfText();
            _right.EndOfText();
            Flush();
            return _rows.ToImmutable();
        }

        private void Add(ReviewPiece piece)
        {
            var change = piece.ChangeId is null ? null : piece;
            var left = piece.Kind != PieceKind.Inserted;
            var right = piece.Kind != PieceKind.Deleted;
            for (var start = 0; start < piece.Text.Length;)
            {
                var feed = piece.Text.IndexOf('\n', start);
                var end = feed < 0 ? piece.Text.Length : feed + 1;
                var part = new SidePart(piece.Text[start..end], change);
                if (left && right)
                {
                    Pair(part.Text.AsSpan().Trim().Length, feed >= 0);
                }

                if (left)
                {
                    _left.Add(part, feed >= 0);
                }

                if (right)
                {
                    _right.Add(part, feed >= 0);
                }

                if (left && right && feed >= 0)
                {
                    Flush();
                }

                start = end;
            }
        }

        // Pairs come in the order of both sides. When two compete for a line, the one with more text in common stays; a
        // shared line feed alone counts only when nothing competes.
        private void Pair(int common, bool feed)
        {
            if (common == 0 && !feed)
            {
                return;
            }

            var (left, right) = (_left.Lines.Count, _right.Lines.Count);
            if (_pairs.Count > 0 && _pairs[^1] is var last && (last.Left == left || last.Right == right))
            {
                if (last.Left == left && last.Right == right)
                {
                    _pairs[^1] = last with { Common = last.Common + common };
                }
                else if (common > last.Common)
                {
                    _pairs[^1] = (left, right, common);
                }
            }
            else
            {
                _pairs.Add((left, right, common));
            }
        }

        private void Flush()
        {
            var (left, right) = (0, 0);
            foreach (var pair in _pairs)
            {
                Between(pair.Left, pair.Right);
                _rows.Add(new SideRow(_left.Lines[pair.Left], _right.Lines[pair.Right]));
                (left, right) = (pair.Left + 1, pair.Right + 1);
            }

            Between(_left.Lines.Count, _right.Lines.Count);
            _left.Lines.Clear();
            _right.Lines.Clear();
            _pairs.Clear();

            // Lines with nothing in common stand next to each other from the top; the longer side goes on alone.
            void Between(int leftEnd, int rightEnd)
            {
                while (left < leftEnd || right < rightEnd)
                {
                    _rows.Add(new SideRow(left < leftEnd ? _left.Lines[left++] : null, right < rightEnd ? _right.Lines[right++] : null));
                }
            }
        }
    }

    private sealed class Side
    {
        private readonly ImmutableArray<SidePart>.Builder _line = ImmutableArray.CreateBuilder<SidePart>();
        private int _number;

        /// <summary>The complete lines of the block.</summary>
        public List<SideLine> Lines { get; } = [];

        public void Add(SidePart part, bool endOfLine)
        {
            _line.Add(part);
            if (endOfLine)
            {
                End();
            }
        }

        /// <summary>The last line, when the text does not end with a line feed.</summary>
        public void EndOfText()
        {
            if (_line.Count > 0)
            {
                End();
            }
        }

        private void End() => Lines.Add(new SideLine(++_number, _line.DrainToImmutable()));
    }
}

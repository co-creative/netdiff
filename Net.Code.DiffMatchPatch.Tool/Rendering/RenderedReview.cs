using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Components;

namespace Net.Code.DiffMatchPatch.Tool.Rendering;

/// <summary>Where a rendered block is: in both texts, or only in one.</summary>
public enum Presence
{
    /// <summary>In both texts.</summary>
    Both,

    /// <summary>Only in the document.</summary>
    Removed,

    /// <summary>Only in the text with the changes.</summary>
    Added,
}

/// <summary>Text with one formatting, of one piece of the review.</summary>
public sealed class RenderedText(string text, InlineStyle? style, int piece)
{
    /// <summary>What is seen.</summary>
    public string Text { get; } = text;

    /// <summary>The formatting; null for plain text.</summary>
    public InlineStyle? Style { get; } = style;

    /// <summary>The index of the piece in <see cref="RenderedReview.Pieces"/>.</summary>
    public int Piece { get; } = piece;
}

/// <summary>A block as the page draws it; <see cref="IsSource"/> for one that shows its source.</summary>
public sealed record RenderedBlock(BlockKind Kind, Presence Presence, ImmutableArray<RenderedBlock> Children, ImmutableArray<RenderedText> Texts)
{
    /// <summary>Whether the block shows its source.</summary>
    public bool IsSource { get; init; }

    /// <summary>The kind of list, the language of code, or the alignment of a cell.</summary>
    public string Attribute { get; init; } = string.Empty;

    /// <summary>The level of a heading or the number of a list item.</summary>
    public int Number { get; init; }

    /// <summary>Whether a list has paragraphs rather than lines.</summary>
    public bool Loose { get; init; }

    /// <summary>The number of a list item when a change is in it.</summary>
    public ImmutableArray<RenderedText> Marker { get; init; } = [];

    /// <summary>Whether a change touches the block.</summary>
    public bool Changed { get; init; }
}

/// <summary>
/// A Markdown document with its changes in it (markdown-display, design D3–D5). Both texts are parsed, blocks that share text
/// become one block, and each changed character must then be seen, in the text or in a block that is added or removed. Where
/// one is not, the block around it shows its source. Linear in the text for each round; a round follows only when a block has
/// to show its source.
/// </summary>
public sealed class RenderedReview
{
    /// <summary>After this many rounds the whole document shows its source.</summary>
    private const int MaxRounds = 12;

    private RenderedReview(ImmutableArray<ReviewPiece> pieces, ImmutableArray<RenderedBlock> blocks)
    {
        Pieces = pieces;
        Blocks = blocks;
        foreach (var text in Texts(blocks))
        {
            if (pieces[text.Piece] is { ChangeId: { } id } piece && (!Targets.TryGetValue(id, out var target) || (piece.Kind == PieceKind.Inserted && pieces[target.Piece].Kind == PieceKind.Deleted)))
            {
                Targets[id] = text;
            }
        }
    }

    /// <summary>The pieces it was made from.</summary>
    public ImmutableArray<ReviewPiece> Pieces { get; }

    /// <summary>The blocks of the document, in order.</summary>
    public ImmutableArray<RenderedBlock> Blocks { get; }

    /// <summary>The text to scroll to for each change: its first inserted text, else its first text.</summary>
    public Dictionary<string, RenderedText> Targets { get; } = new(StringComparer.Ordinal);

    /// <summary>Every text of the blocks, in order.</summary>
    public static IEnumerable<RenderedText> Texts(IEnumerable<RenderedBlock> blocks) => blocks.SelectMany(block => block.Marker.Concat(block.Texts).Concat(Texts(block.Children)));

    /// <summary>The rendered review, or null when the text cannot be parsed.</summary>
    public static RenderedReview? Create(ImmutableArray<ReviewPiece> pieces)
    {
        pieces = AtLineStarts(pieces);
        var stream = new Stream(pieces);
        MarkdownText old, proposed;
        try
        {
            old = MarkdownText.Parse(stream.Old);
            proposed = stream.Proposed == stream.Old ? old : MarkdownText.Parse(stream.Proposed);
        }
        catch (ArgumentException)
        {
            // Markdig refuses a text that is nested too deep.
            return null;
        }

        var forced = new List<Interval>();
        for (var round = 0; round < MaxRounds; round++)
        {
            var merge = new Merge(stream, old, proposed, forced);
            var blocks = merge.Run();
            var hidden = merge.Hidden();
            if (hidden.Count == 0)
            {
                return new RenderedReview(pieces, blocks);
            }

            forced.AddRange(hidden);
        }

        return new RenderedReview(pieces, [new Merge(stream, old, proposed, []).Source(new Interval(0, stream.Length))]);
    }

    // A diff can place a new item after the mark it shares with the next one: "- [b\n- ]c" is "[- b\n]- c". Both texts stay
    // the same, and the change is a whole item.
    private static ImmutableArray<ReviewPiece> AtLineStarts(ImmutableArray<ReviewPiece> pieces)
    {
        ImmutableArray<ReviewPiece>.Builder? moved = null;
        for (var i = 1; i < pieces.Length - 1; i++)
        {
            var (before, change, after) = ((moved?[i - 1] ?? pieces[i - 1]), pieces[i], pieces[i + 1]);
            if (before.ChangeId is not null || after.ChangeId is not null || change.Kind is not (PieceKind.Inserted or PieceKind.Deleted) || !change.Text.Contains('\n', StringComparison.Ordinal))
            {
                continue;
            }

            var shared = before.Text[(before.Text.LastIndexOf('\n') + 1)..];
            if (shared.Length > 0 && change.Text.EndsWith("\n" + shared, StringComparison.Ordinal))
            {
                moved ??= pieces.ToBuilder();
                moved[i - 1] = before with { Text = before.Text[..^shared.Length] };
                moved[i] = change with { Text = shared + change.Text[..^shared.Length] };
                moved[i + 1] = after with { Text = shared + after.Text };
            }
        }

        return moved?.ToImmutable() ?? pieces;
    }

    /// <summary>A part of the stream, from its start up to its end.</summary>
    private readonly record struct Interval(int Start, int End)
    {
        public Interval With(Interval other) => new(Math.Min(Start, other.Start), Math.Max(End, other.End));

        public bool Overlaps(Interval other) => Start < other.End && other.Start < End;

        public bool Touches(Interval other) => Start <= other.End && other.Start <= End;

        public bool Contains(Interval other) => Start <= other.Start && other.End <= End;
    }

    /// <summary>The characters of all pieces in order, with their place in each text; -1 where a text does not have one.</summary>
    private sealed class Stream
    {
        public Stream(ImmutableArray<ReviewPiece> pieces)
        {
            Pieces = pieces;
            Length = pieces.Sum(piece => piece.Text.Length);
            (Characters, Piece, InOld, InProposed) = (new char[Length], new int[Length], new int[Length], new int[Length]);
            Ranges = new Interval[pieces.Length];
            var (old, proposed) = (new System.Text.StringBuilder(), new System.Text.StringBuilder());
            var (at, chosen) = (0, new HashSet<int>());
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                // Of alternatives at one place, only the first is in the proposed text.
                var other = piece.Alternative && i > 0 && pieces[i - 1].Kind == PieceKind.Inserted && pieces[i - 1].Alternative;
                var (inOld, inProposed) = (piece.Kind != PieceKind.Inserted, piece.Kind != PieceKind.Deleted && !other);
                Ranges[i] = new Interval(at, at + piece.Text.Length);
                for (var c = 0; c < piece.Text.Length; c++, at++)
                {
                    Characters[at] = piece.Text[c];
                    Piece[at] = i;
                    InOld[at] = inOld ? old.Length + c : -1;
                    InProposed[at] = inProposed ? proposed.Length + c : -1;
                }

                old.Append(inOld ? piece.Text : string.Empty);
                proposed.Append(inProposed ? piece.Text : string.Empty);
            }

            (Old, Proposed) = (old.ToString(), proposed.ToString());
            (FromOld, FromProposed) = (new int[Old.Length], new int[Proposed.Length]);
            for (var i = 0; i < Length; i++)
            {
                if (InOld[i] >= 0)
                {
                    FromOld[InOld[i]] = i;
                }

                if (InProposed[i] >= 0)
                {
                    FromProposed[InProposed[i]] = i;
                }
            }
        }

        public ImmutableArray<ReviewPiece> Pieces { get; }

        public int Length { get; }

        public char[] Characters { get; }

        public int[] Piece { get; }

        public int[] InOld { get; }

        public int[] InProposed { get; }

        public int[] FromOld { get; }

        public int[] FromProposed { get; }

        public Interval[] Ranges { get; }

        public string Old { get; }

        public string Proposed { get; }

        /// <summary>Text that both texts have; not deleted, inserted or an alternative.</summary>
        public bool Shared(int at) => InOld[at] >= 0 && InProposed[at] >= 0;
    }

    /// <summary>A block with its place in the stream.</summary>
    private readonly record struct Placed(Interval Place, RenderedBlock Block);

    /// <summary>One round: the blocks, given the places that must show their source.</summary>
    private sealed class Merge(Stream stream, MarkdownText old, MarkdownText proposed, List<Interval> forced)
    {
        private readonly bool[] _seen = new bool[stream.Length];

        // The characters of blocks that are added or removed, with their marks.
        private readonly bool[] _inWhole = new bool[stream.Length];
        private ImmutableArray<RenderedBlock> _blocks = [];

        public ImmutableArray<RenderedBlock> Run()
            => _blocks = [.. Children(old.Root.Children, proposed.Root.Children, forced).Select(placed => placed.Block)];

        /// <summary>The places of the changes that nobody would see completely.</summary>
        public List<Interval> Hidden()
        {
            var shown = Changes(Texts(_blocks));
            // The marks of a block that is added or removed need no showing, nor do the white space and the bars around it.
            var whole = Changes(Texts(Wholes(_blocks)));
            var hidden = new List<Interval>();
            for (var i = 0; i < stream.Pieces.Length; i++)
            {
                if (stream.Pieces[i].ChangeId is not { } id)
                {
                    continue;
                }

                var range = stream.Ranges[i];
                var lost = !shown.Contains(id);
                for (var at = range.Start; at < range.End && !lost; at++)
                {
                    lost = !_seen[at] && !stream.Shared(at) && !(whole.Contains(id) && (_inWhole[at] || char.IsWhiteSpace(stream.Characters[at]) || stream.Characters[at] == '|'));
                }

                if (lost)
                {
                    hidden.Add(range);
                }
            }

            return hidden;

            HashSet<string> Changes(IEnumerable<RenderedText> texts) => [.. texts.Select(text => stream.Pieces[text.Piece].ChangeId).OfType<string>()];

            static IEnumerable<RenderedBlock> Wholes(IEnumerable<RenderedBlock> blocks) => blocks.SelectMany(block => block.Presence == Presence.Both ? Wholes(block.Children) : [block]);
        }

        /// <summary>A block that shows its source, with the changes in it.</summary>
        public RenderedBlock Source(Interval place)
        {
            var texts = new TextBuilder(this);
            for (var at = place.Start; at < place.End; at++)
            {
                var hidden = stream.Pieces[stream.Piece[at]].ChangeId is null && Visible(old, stream.InOld[at]) != Visibility.Text && Visible(proposed, stream.InProposed[at]) != Visibility.Text && !char.IsWhiteSpace(stream.Characters[at]);
                texts.Add(at, null, hidden ? new InlineStyle(InlineKind.Mark, null, null) : null);
            }

            return Finish(new RenderedBlock(BlockKind.Verbatim, Presence.Both, [], texts.Finish()) { IsSource = true });
        }

        private static Visibility Visible(MarkdownText text, int position) => position < 0 ? Visibility.Hidden : text.VisibilityOf(position);

        private RenderedBlock Finish(RenderedBlock block)
            => block with { Changed = block.Presence != Presence.Both || block.Children.Any(child => child.Changed) || block.Texts.Concat(block.Marker).Any(text => stream.Pieces[text.Piece].ChangeId is not null) };

        private Interval PlaceOfOld(MarkdownBlock block) => block.End <= block.Start ? default : new(stream.FromOld[block.Start], stream.FromOld[block.End - 1] + 1);

        private Interval PlaceOfProposed(MarkdownBlock block) => block.End <= block.Start ? default : new(stream.FromProposed[block.Start], stream.FromProposed[block.End - 1] + 1);

        // Pairs the blocks of both texts, and gives them in the order of the stream without overlaps.
        private List<Placed> Children(ImmutableArray<MarkdownBlock> before, ImmutableArray<MarkdownBlock> after, List<Interval> source)
        {
            var groups = new Groups(before.Length + after.Length);
            var linked = new bool[before.Length + after.Length];
            for (var i = 0; i < before.Length; i++)
            {
                var j = -1;
                for (var position = before[i].Start; position < before[i].End; position++)
                {
                    var at = stream.InProposed[stream.FromOld[position]];
                    if (at < 0 || char.IsWhiteSpace(old.Text[position]) || old.VisibilityOf(position) != Visibility.Text || proposed.VisibilityOf(at) != Visibility.Text || (j >= 0 && Holds(after[j], at)))
                    {
                        continue;
                    }

                    j = Find(after, at);
                    if (j >= 0)
                    {
                        groups.Join(i, before.Length + j);
                        linked[i] = linked[before.Length + j] = true;
                    }
                }
            }

            // Blocks that share only their marks, such as "## Old" and "## New", are at the same place.
            for (int i = 0, j = 0; i < before.Length && j < after.Length;)
            {
                var (left, right) = (PlaceOfOld(before[i]), PlaceOfProposed(after[j]));
                if (left.Overlaps(right) && !linked[i] && !linked[before.Length + j])
                {
                    groups.Join(i, before.Length + j);
                    linked[i] = linked[before.Length + j] = true;
                }

                if (left.End <= right.End)
                {
                    i++;
                }
                else
                {
                    j++;
                }
            }

            var result = new List<Placed>();
            foreach (var group in Enumerable.Range(0, before.Length + after.Length).GroupBy(groups.Root))
            {
                var members = group.ToList();
                var place = members.Select(member => member < before.Length ? PlaceOfOld(before[member]) : PlaceOfProposed(after[member - before.Length])).Aggregate((first, next) => first.With(next));
                RenderedBlock? block = members switch
                {
                    [var one] when one < before.Length => Whole(before[one], old, stream.FromOld, Presence.Removed),
                    [var one] => Whole(after[one - before.Length], proposed, stream.FromProposed, Presence.Added),
                    [var one, var other] when one < before.Length && other >= before.Length => Pair(before[one], after[other - before.Length], place, source),
                    _ => null,
                };
                result.Add(new Placed(place, block ?? Source(place) with
                {
                    Presence = members is not [var only] ? Presence.Both : only < before.Length ? Presence.Removed : Presence.Added,
                }));
            }

            result.Sort((first, next) => first.Place.Start.CompareTo(next.Place.Start));
            for (var i = 1; i < result.Count; i++)
            {
                if (result[i - 1].Place.Overlaps(result[i].Place))
                {
                    var place = result[i - 1].Place.With(result[i].Place);
                    result[i - 1] = new Placed(place, Source(place));
                    result.RemoveAt(i--);
                }
            }

            foreach (var place in source)
            {
                if (!result.Any(placed => placed.Place.Contains(place) && Passes(placed.Block)))
                {
                    ShowSource(result, place);
                }
            }

            return result;
        }

        // A block with blocks in it has already looked for the smallest one.
        private static bool Passes(RenderedBlock block)
            => block.IsSource || (block.Presence == Presence.Both && block.Kind is BlockKind.List or BlockKind.Quote or BlockKind.Item);

        private void ShowSource(List<Placed> result, Interval place)
        {
            var touched = result.Where(placed => placed.Place.Touches(place)).ToList();
            if (touched.Count == 0 && result.Count > 0 && place.Start < result[^1].Place.End)
            {
                touched.Add(result.LastOrDefault(placed => placed.Place.End <= place.Start) is { Block: not null } previous ? previous : result[0]);
            }

            // White space after the last block is shown by itself.
            if (result.Count > 0 && place.Start >= result[^1].Place.End && Enumerable.Range(place.Start, place.End - place.Start).All(at => char.IsWhiteSpace(stream.Characters[at])))
            {
                touched.Clear();
            }

            foreach (var placed in touched)
            {
                place = place.With(placed.Place);
            }

            result.RemoveAll(placed => placed.Place.Overlaps(place) || touched.Contains(placed));
            var index = result.FindIndex(placed => placed.Place.Start >= place.Start);
            result.Insert(index < 0 ? result.Count : index, new Placed(place, Source(place)));
        }

        // The same block in both texts; null when it has to show its source.
        private RenderedBlock? Pair(MarkdownBlock before, MarkdownBlock after, Interval place, List<Interval> source)
        {
            if (before.Kind != after.Kind || before.Attribute != after.Attribute)
            {
                return null;
            }

            var inside = source.Where(place.Contains).ToList();
            var block = new RenderedBlock(after.Kind, Presence.Both, [], []) { Attribute = after.Attribute, Number = after.Number, Loose = after.Loose };
            switch (after.Kind)
            {
                case BlockKind.List or BlockKind.Quote or BlockKind.Item:
                    if (after.Kind == BlockKind.Item)
                    {
                        // Its own marks come before its first block.
                        var first = Math.Min(FirstChild(before, stream.FromOld, place.End), FirstChild(after, stream.FromProposed, place.End));
                        if (inside.Any(part => part.Start < first))
                        {
                            return null;
                        }

                        block = block with { Marker = Marker(before, after, new Interval(place.Start, first)) };
                    }

                    return Finish(block with { Children = [.. Children(before.Children, after.Children, inside).Select(child => child.Block)] });
                case BlockKind.Table:
                    if (inside.Count > 0)
                    {
                        return null;
                    }

                    var rows = Children(before.Children, after.Children, []);
                    return rows.Any(row => row.Block.IsSource) ? null : Finish(block with { Children = [.. rows.Select(row => row.Block)] });
                case BlockKind.Row:
                    if (before.Children.Length != after.Children.Length)
                    {
                        return null;
                    }

                    var cells = ImmutableArray.CreateBuilder<RenderedBlock>();
                    for (var i = 0; i < after.Children.Length; i++)
                    {
                        if (Leaf(before.Children[i], after.Children[i]) is not { } cell)
                        {
                            return null;
                        }

                        cells.Add(Finish(new RenderedBlock(BlockKind.Cell, Presence.Both, [], cell) { Attribute = after.Children[i].Attribute }));
                    }

                    return Finish(block with { Children = cells.ToImmutable() });
                default:
                    return inside.Count > 0 || Leaf(before, after) is not { } texts ? null : Finish(block with { Texts = texts });
            }
        }

        private static int FirstChild(MarkdownBlock block, int[] places, int end) => block.Children.IsEmpty ? end : places[block.Children[0].Start];

        // The number of an item, only when a change is in it; otherwise the list counts.
        private ImmutableArray<RenderedText> Marker(MarkdownBlock before, MarkdownBlock after, Interval place)
        {
            var changed = false;
            var texts = new TextBuilder(this);
            for (var at = place.Start; at < place.End; at++)
            {
                var (inOld, inProposed) = (stream.InOld[at], stream.InProposed[at]);
                var isMarker = (Holds(before, inOld) && old.VisibilityOf(inOld) == Visibility.Marker) || (Holds(after, inProposed) && proposed.VisibilityOf(inProposed) == Visibility.Marker);
                if (isMarker)
                {
                    changed |= !stream.Shared(at);
                    texts.Add(at, null, null, seen: false);
                }
            }

            if (!changed)
            {
                return [];
            }

            for (var at = place.Start; at < place.End; at++)
            {
                if (Visible(old, stream.InOld[at]) == Visibility.Marker || Visible(proposed, stream.InProposed[at]) == Visibility.Marker)
                {
                    _seen[at] = true;
                }
            }

            return texts.Finish();
        }

        // The text of a block without blocks in it; null when text that stays gets another formatting.
        private ImmutableArray<RenderedText>? Leaf(MarkdownBlock before, MarkdownBlock after)
        {
            var (left, right) = (PlaceOfOld(before), PlaceOfProposed(after));
            var place = left == default ? right : right == default ? left : left.With(right);
            var texts = new TextBuilder(this);
            InlineStyle? last = null;
            for (var at = place.Start; at < place.End; at++)
            {
                var (inOld, inProposed) = (stream.InOld[at], stream.InProposed[at]);
                var seenBefore = Holds(before, inOld) && old.VisibilityOf(inOld) == Visibility.Text;
                var seenAfter = Holds(after, inProposed) && proposed.VisibilityOf(inProposed) == Visibility.Text;
                if (inOld < 0 && inProposed < 0)
                {
                    // An alternative that is not the first is in neither text: as it is written.
                    texts.Add(at, null, last);
                    continue;
                }

                if (seenBefore && seenAfter && (old.StyleOf(inOld) != proposed.StyleOf(inProposed) || old.ShownAt(inOld) != proposed.ShownAt(inProposed)))
                {
                    return null;
                }

                if (stream.Shared(at) && seenBefore != seenAfter && !char.IsWhiteSpace(stream.Characters[at]))
                {
                    return null;
                }

                if (seenAfter)
                {
                    texts.Add(at, proposed.ShownAt(inProposed), last = proposed.StyleOf(inProposed));
                }
                else if (seenBefore)
                {
                    texts.Add(at, old.ShownAt(inOld), last = old.StyleOf(inOld));
                }
            }

            return texts.Finish();
        }

        // A block of one text only; null when an address in it would not be seen, when it has nothing to see, or when it has
        // text that the other text has too, elsewhere.
        private RenderedBlock? Whole(MarkdownBlock block, MarkdownText text, int[] places, Presence presence)
        {
            for (var position = block.Start; position < block.End; position++)
            {
                if (text.VisibilityOf(position) == Visibility.Text && !char.IsWhiteSpace(text.Text[position]) && stream.Shared(places[position]))
                {
                    return null;
                }

                for (var style = text.StyleOf(position); style is not null; style = style.Parent)
                {
                    if (style.Address is not null)
                    {
                        return null;
                    }
                }
            }

            var whole = Draw(block);
            return Texts([whole]).Any() ? whole : null;

            RenderedBlock Draw(MarkdownBlock part)
            {
                var texts = new TextBuilder(this);
                for (var position = part.Start; position < part.End; position++)
                {
                    var at = places[position];
                    if (part.Children.IsEmpty && text.VisibilityOf(position) == Visibility.Text)
                    {
                        texts.Add(at, text.ShownAt(position), text.StyleOf(position));
                    }

                    _inWhole[at] = true;
                }

                return Finish(new RenderedBlock(part.Kind, presence, [.. part.Children.Select(Draw)], texts.Finish()) { Attribute = part.Attribute, Number = part.Number, Loose = part.Loose });
            }
        }

        private static bool Holds(MarkdownBlock block, int position) => position >= block.Start && position < block.End;

        private static int Find(ImmutableArray<MarkdownBlock> blocks, int position)
        {
            var (low, high) = (0, blocks.Length - 1);
            while (low <= high)
            {
                var middle = (low + high) / 2;
                if (position < blocks[middle].Start)
                {
                    high = middle - 1;
                }
                else if (position >= blocks[middle].End)
                {
                    low = middle + 1;
                }
                else
                {
                    return middle;
                }
            }

            return -1;
        }

        /// <summary>Joins characters with the same piece and formatting.</summary>
        private sealed class TextBuilder(Merge merge)
        {
            private readonly ImmutableArray<RenderedText>.Builder _texts = ImmutableArray.CreateBuilder<RenderedText>();
            private readonly System.Text.StringBuilder _text = new();
            private InlineStyle? _style;
            private int _piece = -1;

            public void Add(int at, string? shown, InlineStyle? style, bool seen = true)
            {
                var piece = merge.PieceAt(at);
                if (piece != _piece || !(ReferenceEquals(style, _style) || style == _style))
                {
                    Flush();
                    (_piece, _style) = (piece, style);
                }

                if (shown is null)
                {
                    _text.Append(merge.CharacterAt(at));
                }
                else
                {
                    _text.Append(shown);
                }

                if (seen)
                {
                    merge._seen[at] = true;
                }
            }

            public ImmutableArray<RenderedText> Finish()
            {
                Flush();
                return _texts.ToImmutable();
            }

            private void Flush()
            {
                if (_text.Length > 0)
                {
                    _texts.Add(new RenderedText(_text.ToString(), _style, _piece));
                    _text.Clear();
                }
            }
        }

        private int PieceAt(int at) => stream.Piece[at];

        private char CharacterAt(int at) => stream.Characters[at];
    }

    /// <summary>Which blocks belong together.</summary>
    private sealed class Groups(int count)
    {
        private readonly int[] _parent = [.. Enumerable.Range(0, count)];

        public int Root(int item)
        {
            while (_parent[item] != item)
            {
                item = _parent[item] = _parent[_parent[item]];
            }

            return item;
        }

        public void Join(int first, int second) => _parent[Root(second)] = Root(first);
    }
}

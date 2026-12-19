using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>A place in the base where an <see cref="UnanchoredEdit"/> might belong: the text <c>Before + Find + After</c> matched there.</summary>
/// <param name="Start">The zero-based offset in the base where the place starts.</param>
/// <param name="Length">The length of the place.</param>
/// <param name="Line">The 1-based line of <paramref name="Start"/>; <c>"\r\n"</c>, <c>"\n"</c> and <c>"\r"</c> end a line.</param>
/// <param name="Column">The 1-based column of <paramref name="Start"/> in its line, in UTF-16 code units.</param>
/// <param name="Score">The share of errors at the place, from 0 to 1, or <see langword="null"/> where there is none.</param>
[Experimental("DMP0001")]
public sealed record AnchorCandidate(int Start, int Length, int Line, int Column, double? Score);

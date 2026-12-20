namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>The Code mode's state for the address: the sample shown, or null for the reader's own code, and the code.</summary>
public sealed record CodeState(string? Sample, string Code);

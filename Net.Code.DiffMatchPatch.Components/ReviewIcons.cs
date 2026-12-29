namespace Net.Code.DiffMatchPatch.Components;

/// <summary>The icons of the review, by what they mean (changes-beside-the-text, design D15).</summary>
public enum IconName
{
    Accept,
    Reject,
    Rewrite,
    Ask,
    AcceptAll,
    RejectAll,
    Reopen,
    Split,
    Previous,
    Next,
    Cycle,
    Undo,
    StartOver,
    History,
    InPlace,
    SideBySide,
    Result,
    Rendered,
    Source,
    Reason,
    Unexplained,
    Unplaced,
    OutOfDate,
    Together,
    Blocked,
    Waiting,
    New,
    Apply,
}

/// <summary>
/// The shapes of the icons, as SVG paths on a grid of 24: lines of 2 with round ends, as on the documentation sites. Most
/// have a second line in the accent colour, and some a soft surface below both.
/// </summary>
internal static class ReviewIcons
{
    public static (string Line, string? Accent, string? Surface) Shape(IconName name) => name switch
    {
        IconName.Accept => ("M5 12.5l4.5 4.5L19 7.5", null, null),
        IconName.Reject => ("M6.5 6.5l11 11M17.5 6.5l-11 11", null, null),
        IconName.Rewrite => ("M4 20l1-4.5L16 4.5a2.1 2.1 0 0 1 3 0l.5.5a2.1 2.1 0 0 1 0 3L8.5 19z", "M14 20h6", null),
        IconName.Ask => ("M6 4h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-6l-4.5 4v-4H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z", "M8.5 8.5h7M8.5 12h4", "M6 4h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-6l-4.5 4v-4H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z"),
        IconName.AcceptAll => ("M2.5 13l4 4L15 7.5", "M11.8 15.8L13 17l8.5-9.5", null),
        IconName.RejectAll => ("M3.5 7l9 10M12.5 7l-9 10", "M17 7h4M17 12h4M17 17h4", null),
        IconName.Reopen => ("M6.34 6.34A8 8 0 1 1 4 12", "M6 2.5v4h4", null),
        IconName.Split => ("M9 7H6a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h3M15 7h3a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2h-3", "M12 4v16", null),
        IconName.Previous => ("M12 19V5M6 11l6-6 6 6", null, null),
        IconName.Next => ("M12 5v14M6 13l6 6 6-6", null, null),
        IconName.Cycle => ("M4 11V9a3 3 0 0 1 3-3h12M16 3l3 3-3 3", "M20 13v2a3 3 0 0 1-3 3H5M8 15l-3 3 3 3", null),
        IconName.Undo => ("M5 9h10a5 5 0 0 1 0 10H9", "M8.5 5l-4 4 4 4", null),
        IconName.StartOver => ("M12.5 6L7 12l5.5 6M7.5 12h13", "M3.5 5v14", null),
        IconName.History => ("M4 12a8 8 0 1 0 16 0a8 8 0 1 0-16 0z", "M12 7.5V12l3 2", "M4 12a8 8 0 1 0 16 0a8 8 0 1 0-16 0z"),
        IconName.InPlace => ("M4 5.5h16M4 12h4M4 18.5h16", "M12 12h8", null),
        IconName.SideBySide => ("M5.5 4.5H8A1.5 1.5 0 0 1 9.5 6v12A1.5 1.5 0 0 1 8 19.5H5.5A1.5 1.5 0 0 1 4 18V6A1.5 1.5 0 0 1 5.5 4.5z", "M16 4.5h2.5A1.5 1.5 0 0 1 20 6v12a1.5 1.5 0 0 1-1.5 1.5H16a1.5 1.5 0 0 1-1.5-1.5V6A1.5 1.5 0 0 1 16 4.5z", "M16 4.5h2.5A1.5 1.5 0 0 1 20 6v12a1.5 1.5 0 0 1-1.5 1.5H16a1.5 1.5 0 0 1-1.5-1.5V6A1.5 1.5 0 0 1 16 4.5z"),
        IconName.Result => ("M7 3.5h7l5 5V19a1.5 1.5 0 0 1-1.5 1.5H7A1.5 1.5 0 0 1 5.5 19V5A1.5 1.5 0 0 1 7 3.5z", "M9 14l2.2 2.2 4.3-4.7", "M7 3.5h7l5 5V19a1.5 1.5 0 0 1-1.5 1.5H7A1.5 1.5 0 0 1 5.5 19V5A1.5 1.5 0 0 1 7 3.5z"),
        IconName.Rendered => ("M3.5 18.5l5-13 5 13M5.2 14.5h6.6", "M17 8.5h4M17 13.5h4M17 18.5h4", null),
        IconName.Source => ("M7.5 7l-5 5 5 5M16.5 7l5 5-5 5", "M13.5 5.5l-3 13", null),
        IconName.Reason => ("M5 4v12.5a2 2 0 0 0 2 2h5M5 9.5h7", "M15 9.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0-5 0zM15 18.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0-5 0z", "M15 9.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0-5 0zM15 18.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0-5 0z"),
        IconName.Unexplained => ("M4 12a8 8 0 1 0 16 0a8 8 0 1 0-16 0z", "M9.6 9.3a2.5 2.5 0 1 1 3.6 2.6c-.8.4-1.2.9-1.2 1.6M12 16.8v.01", "M4 12a8 8 0 1 0 16 0a8 8 0 1 0-16 0z"),
        IconName.Unplaced => ("M12 3v4M12 17v4M3 12h4M17 12h4", "M10 10l4 4M14 10l-4 4", null),
        IconName.OutOfDate => ("M7 3.5h7l5 5V19a1.5 1.5 0 0 1-1.5 1.5H7A1.5 1.5 0 0 1 5.5 19V5A1.5 1.5 0 0 1 7 3.5z", "M9.8 11.8l5 5M14.8 11.8l-5 5", "M7 3.5h7l5 5V19a1.5 1.5 0 0 1-1.5 1.5H7A1.5 1.5 0 0 1 5.5 19V5A1.5 1.5 0 0 1 7 3.5z"),
        IconName.Together => ("M9 7H6a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h3M15 7h3a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2h-3", "M8.5 12h7", null),
        IconName.Blocked => ("M7 10.5h10a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-5.5a2 2 0 0 1 2-2zM8 10.5v-3a4 4 0 0 1 8 0v3", "M12 14.5v1.5", "M7 10.5h10a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-5.5a2 2 0 0 1 2-2z"),
        IconName.Waiting => ("M6.5 3.5h11M7.5 3.5V7l4.5 5 4.5-5V3.5", "M6.5 20.5h11M7.5 20.5V17l4.5-5 4.5 5v3.5", "M7.5 20.5V17l4.5-5 4.5 5v3.5z"),
        IconName.New => ("M12 4H7a3 3 0 0 0-3 3v10a3 3 0 0 0 3 3h10a3 3 0 0 0 3-3v-5", "M18 2.5v7M14.5 6h7", null),
        IconName.Apply => ("M8.5 3.5H7A1.5 1.5 0 0 0 5.5 5v14A1.5 1.5 0 0 0 7 20.5h10a1.5 1.5 0 0 0 1.5-1.5V5A1.5 1.5 0 0 0 17 3.5h-1.5", "M12 3v11M8 10.5l4 4 4-4", null),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };
}

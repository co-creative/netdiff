using CoCreative.DocSite;
using Net.Code.DiffMatchPatch.Site;

// Builds the documentation site from docs/ (kit site runs it): <docs folder> <output folder> [--keep <folder>]... [--version <version>].
return DocSite.Run(args, new TryItExtension(), new ScreenshotExtension());

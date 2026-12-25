#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The playground's vendored CodeMirror bundle (spec playground, requirement "Editor bundle", design D9): the
/// bundle and its licences are committed, and the versions in the bundle are the pinned ones.
/// </summary>
public sealed partial class PlaygroundEditorBundleTests
{
    private static readonly string Root = RepositoryRoot();
    private static readonly string Tools = Path.Combine(Root, "tools", "playground-editor");
    private static readonly string Bundle = Path.Combine(Root, "Net.Code.DiffMatchPatch.Playground", "wwwroot", "lib", "codemirror");

    [Test]
    public async Task BundleAndLicences_AreCommitted()
    {
        await Assert.That(File.Exists(Path.Combine(Bundle, "editor.js"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Bundle, "LICENSES.txt"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Tools, "package-lock.json"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Tools, "build.sh"))).IsTrue();
    }

    [Test]
    public async Task PackageJson_PinsExactVersions_OfCodeMirrorAndEsbuild()
    {
        var dependencies = Dependencies("dependencies");
        var development = Dependencies("devDependencies");

        await Assert.That(dependencies.Keys).Contains("@codemirror/legacy-modes");
        await Assert.That(dependencies.Keys).Contains("@codemirror/view");
        await Assert.That(dependencies.Keys).Contains("@codemirror/lang-json");
        await Assert.That(development.Keys).Contains("esbuild");
        foreach (var package in dependencies.Concat(development))
            await Assert.That(package.Value).Matches(@"^\d+\.\d+\.\d+$");
    }

    [Test]
    public async Task Bundle_NamesThePinnedVersions_OfEveryDirectDependency()
    {
        var bundled = await BundledPackages();

        await Assert.That(Dependencies("dependencies")).All(package => bundled.TryGetValue(package.Key, out var version) && version == package.Value);
        await Assert.That(bundled.Keys).DoesNotContain("esbuild");
    }

    [Test]
    public async Task Bundle_MatchesTheLockFile_AndEveryPackageHasItsMitLicence()
    {
        using var lockFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(Tools, "package-lock.json")));
        var locked = lockFile.RootElement.GetProperty("packages");
        var licences = File.ReadAllText(Path.Combine(Bundle, "LICENSES.txt"));

        foreach (var (name, version) in await BundledPackages())
        {
            var entry = locked.GetProperty("node_modules/" + name);
            await Assert.That(entry.GetProperty("version").GetString()).IsEqualTo(version);
            var licence = entry.GetProperty("license").GetString();
            await Assert.That(licence == "MIT").IsTrue().Because($"{name}@{version} has the licence {licence}; the bundle may only contain MIT packages.");
            await Assert.That(licences).Contains($"{name}@{version} (MIT)");
        }
    }

    // editor.js used json() without importing it: the Review tab's JSON editor never loaded.
    [Test]
    public async Task EditorScript_ImportsEveryBundleExportItUses()
    {
        var script = File.ReadAllText(Path.Combine(Bundle, "..", "..", "js", "editor.js"));
        var import = Regex.Match(script, @"import \{(?<names>[^}]*)\} from");
        var imported = import.Groups["names"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var body = Regex.Replace(script[(import.Index + import.Length)..], @"//.*|/\*[\s\S]*?\*/|""[^""]*""", " ");
        var exports = Regex.Matches(File.ReadAllText(Path.Combine(Tools, "src", "editor.js")), @"export \{(?<names>[^}]*)\}")
            .SelectMany(match => match.Groups["names"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

        await Assert.That(exports.Where(name => Regex.IsMatch(body, $@"(?<![\w.]){name}\b(?!\s*:)")).Except(imported)).IsEmpty();
    }

    private static async Task<Dictionary<string, string>> BundledPackages()
    {
        using var reader = new StreamReader(Path.Combine(Bundle, "editor.js"));
        var banner = reader.ReadLine() + "\n" + reader.ReadLine();
        var match = Packages().Match(banner);
        await Assert.That(match.Success).IsTrue().Because("The bundle doesn't start with its package list.");
        return match.Groups["list"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => (Name: item[..item.LastIndexOf('@')], Version: item[(item.LastIndexOf('@') + 1)..]))
            .ToDictionary(item => item.Name, item => item.Version, StringComparer.Ordinal);
    }

    private static Dictionary<string, string> Dependencies(string section)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Tools, "package.json")));
        return document.RootElement.GetProperty(section).EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Net.Code.DiffMatchPatch.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root (Net.Code.DiffMatchPatch.slnx) not found.");
    }

    [GeneratedRegex(@"packages: (?<list>[^*]+) \*/")]
    private static partial Regex Packages();
}

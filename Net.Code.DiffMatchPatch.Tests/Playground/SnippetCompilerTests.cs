#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Tests.Documentation;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The Code mode's compiler and runner (design D4), with the reference assemblies the playground embeds: what compiles
/// here compiles in the browser.
/// </summary>
// Redirects the console: runs on its own.
[NotInParallel]
public sealed class SnippetCompilerTests
{
    public static IEnumerable<string> SampleNames()
    {
        var data = new List<string>();
        foreach (var sample in Samples.All)
        {
            data.Add(sample.Name);
        }

        return data;
    }

    [Test]
    [MethodDataSource(nameof(SampleNames))]
    public async Task Every_sample_compiles_and_prints_what_its_page_states(string name)
    {
        var sample = Samples.Find(name)!;

        var compiled = SnippetCompiler.Shared.Compile(sample.Code);

        await Assert.That(compiled.Diagnostics).DoesNotContain(diagnostic => diagnostic.IsError);
        var run = await SnippetRunner.RunAsync(compiled.Image!);
        await Assert.That(run.Exception).IsNull();
        await Assert.That(Lines(run.Output)).IsEquivalentTo(DocumentationExample.ExpectedOutput(sample.Code), CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_error_is_reported_at_its_line_and_column()
    {
        var compiled = SnippetCompiler.Shared.Compile("Console.WriteLine(1);\n    int x = \"text\";\n");

        await Assert.That(compiled.Image).IsNull();
        var error = await Assert.That(compiled.Diagnostics).HasSingleItem(diagnostic => diagnostic.IsError);
        await Assert.That((error.Id, error.Line, error.Column, error.EndLine, error.EndColumn)).IsEqualTo(("CS0029", 2, 13, 2, 19));
        await Assert.That(error.ToString()).IsEqualTo("Line 2: error CS0029: Cannot implicitly convert type 'string' to 'int'");
    }

    [Test]
    public async Task Warnings_do_not_prevent_running()
    {
        var compiled = SnippetCompiler.Shared.Compile("string s = null;\nConsole.WriteLine(s?.Length ?? 0);\n");

        await Assert.That(compiled.Image).IsNotNull();
        await Assert.That(compiled.Diagnostics).Contains(diagnostic => !diagnostic.IsError && diagnostic.Id == "CS8600");
    }

    [Test]
    public async Task The_experimental_review_api_compiles_without_DMP0001()
    {
        var compiled = SnippetCompiler.Shared.Compile("""
            using Net.Code.DiffMatchPatch.Review;
            var proposal = Proposal.FromEdits("a b", [new Intent("i1", "x")], [new AgentEdit("i1", "b", "c")]);
            Console.WriteLine(proposal.Changes.Length);
            """);

        await Assert.That(compiled.Image).IsNotNull();
        await Assert.That(compiled.Diagnostics).DoesNotContain(diagnostic => diagnostic.Id == "DMP0001");
    }

    [Test]
    public async Task An_exception_comes_with_the_output_before_it()
    {
        var compiled = SnippetCompiler.Shared.Compile("""
            using Net.Code.DiffMatchPatch;
            Console.WriteLine("before");
            DiffList.FromDelta("abc", "not a delta");
            """);

        var run = await SnippetRunner.RunAsync(compiled.Image!);

        await Assert.That(Lines(run.Output)).IsEquivalentTo(["before"], CollectionOrdering.Matching);
        await Assert.That(run.Exception).IsAssignableTo<ArgumentException>();
    }

    [Test]
    public async Task A_program_runs_in_the_invariant_culture()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("nl-BE");
        try
        {
            var run = await SnippetRunner.RunAsync(SnippetCompiler.Shared.Compile("Console.WriteLine(1.5);").Image!);

            await Assert.That(run.Output.Trim()).IsEqualTo("1.5");
            await Assert.That(System.Globalization.CultureInfo.CurrentCulture.Name).IsEqualTo("nl-BE");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Test]
    public async Task The_references_are_the_playground_assemblies_and_the_compiler_facades()
    {
        var names = SnippetCompiler.Shared.References.Select(reference => reference.Display!).Order(StringComparer.Ordinal);

        await Assert.That(names).IsEquivalentTo([
            "Net.Code.DiffMatchPatch.dll", "System.Collections.Immutable.dll", "System.Collections.dll", "System.Console.dll",
            "System.Linq.dll", "System.Memory.dll", "System.Net.Http.dll", "System.Runtime.Extensions.dll", "System.Runtime.dll",
            "System.Text.Json.dll", "System.Text.RegularExpressions.dll", "System.Threading.Tasks.dll", "System.Threading.dll",
            "netstandard.dll",
        ], CollectionOrdering.Matching);
    }

    private static List<string> Lines(string output)
        => [.. output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.Trim())];
}

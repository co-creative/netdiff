#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Tests.Documentation;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>
/// The Code mode's compiler and runner (design D4), with the reference assemblies the playground embeds: what compiles
/// here compiles in the browser.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class SnippetCompilerTests
{
    public static TheoryData<string> SampleNames()
    {
        var data = new TheoryData<string>();
        foreach (var sample in Samples.All)
        {
            data.Add(sample.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SampleNames))]
    public async Task Every_sample_compiles_and_prints_what_its_page_states(string name)
    {
        var sample = Samples.Find(name)!;

        var compiled = SnippetCompiler.Shared.Compile(sample.Code);

        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.IsError);
        var run = await SnippetRunner.RunAsync(compiled.Image!);
        Assert.Null(run.Exception);
        Assert.Equal(DocumentationExample.ExpectedOutput(sample.Code), Lines(run.Output));
    }

    [Fact]
    public void An_error_is_reported_at_its_line_and_column()
    {
        var compiled = SnippetCompiler.Shared.Compile("Console.WriteLine(1);\n    int x = \"text\";\n");

        Assert.Null(compiled.Image);
        var error = Assert.Single(compiled.Diagnostics, diagnostic => diagnostic.IsError);
        Assert.Equal(("CS0029", 2, 13, 2, 19), (error.Id, error.Line, error.Column, error.EndLine, error.EndColumn));
        Assert.Equal("Line 2: error CS0029: Cannot implicitly convert type 'string' to 'int'", error.ToString());
    }

    [Fact]
    public void Warnings_do_not_prevent_running()
    {
        var compiled = SnippetCompiler.Shared.Compile("string s = null;\nConsole.WriteLine(s?.Length ?? 0);\n");

        Assert.NotNull(compiled.Image);
        Assert.Contains(compiled.Diagnostics, diagnostic => !diagnostic.IsError && diagnostic.Id == "CS8600");
    }

    [Fact]
    public void The_experimental_review_api_compiles_without_DMP0001()
    {
        var compiled = SnippetCompiler.Shared.Compile("""
            using Net.Code.DiffMatchPatch.Review;
            var proposal = Proposal.FromEdits("a b", [new Intent("i1", "x")], [new AgentEdit("i1", "b", "c")]);
            Console.WriteLine(proposal.Changes.Length);
            """);

        Assert.NotNull(compiled.Image);
        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.Id == "DMP0001");
    }

    [Fact]
    public async Task An_exception_comes_with_the_output_before_it()
    {
        var compiled = SnippetCompiler.Shared.Compile("""
            using Net.Code.DiffMatchPatch;
            Console.WriteLine("before");
            DiffList.FromDelta("abc", "not a delta");
            """);

        var run = await SnippetRunner.RunAsync(compiled.Image!);

        Assert.Equal(["before"], Lines(run.Output));
        Assert.IsAssignableFrom<ArgumentException>(run.Exception);
    }

    [Fact]
    public async Task A_program_runs_in_the_invariant_culture()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("nl-BE");
        try
        {
            var run = await SnippetRunner.RunAsync(SnippetCompiler.Shared.Compile("Console.WriteLine(1.5);").Image!);

            Assert.Equal("1.5", run.Output.Trim());
            Assert.Equal("nl-BE", System.Globalization.CultureInfo.CurrentCulture.Name);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void The_references_are_the_playground_assemblies_and_the_compiler_facades()
    {
        var names = SnippetCompiler.Shared.References.Select(reference => reference.Display).Order(StringComparer.Ordinal);

        Assert.Equal(
        [
            "Net.Code.DiffMatchPatch.dll", "System.Collections.Immutable.dll", "System.Collections.dll", "System.Console.dll",
            "System.Linq.dll", "System.Memory.dll", "System.Net.Http.dll", "System.Runtime.Extensions.dll", "System.Runtime.dll",
            "System.Text.Json.dll", "System.Text.RegularExpressions.dll", "System.Threading.Tasks.dll", "System.Threading.dll",
            "netstandard.dll",
        ], names);
    }

    private static List<string> Lines(string output)
        => [.. output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.Trim())];
}

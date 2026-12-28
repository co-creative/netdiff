using System.CommandLine;
using System.CommandLine.Parsing;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>The <c>netdiff</c> command line: its commands, options and exit codes.</summary>
internal static class NetdiffCommand
{
    /// <summary>Runs the command line: results go to <paramref name="output"/>, one message per failure to <paramref name="error"/>.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, Action<Uri>? openBrowser = null, CancellationToken cancellationToken = default)
    {
        var root = Create(output, error, openBrowser ?? Browser.Open);
        // A document may have a name that starts with "@": no response files.
        var parsed = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
        if (parsed.Errors.Count > 0)
        {
            await error.WriteLineAsync($"{parsed.Errors[0].Message} See 'netdiff --help'.");
            return ExitCodes.Error;
        }

        try
        {
            return await parsed.InvokeAsync(new InvocationConfiguration { Output = output, Error = error, EnableDefaultExceptionHandler = false }, cancellationToken);
        }
        catch (ToolException e)
        {
            await error.WriteLineAsync(e.Message);
            return e.ExitCode;
        }
    }

    private static RootCommand Create(TextWriter output, TextWriter error, Action<Uri> openBrowser) => new("Review the changes proposed to a text file, reason by reason, and write what you accept.")
    {
        Review(output, error, openBrowser),
        Show(output),
        Apply(output),
    };

    private static Command Review(TextWriter output, TextWriter error, Action<Uri> openBrowser)
    {
        var document = Document();
        var other = new Argument<string?>("other")
        {
            Description = "Another version of the document: every difference becomes a change to decide",
            Arity = ArgumentArity.ZeroOrOne,
        };
        var name = new Option<string?>("--as") { Description = "The name stored with each decision; by default your user name", HelpName = "name" };
        var noOpen = new Option<bool>("--no-open") { Description = "Print the address of the page without opening the browser" };
        var force = new Option<bool>("--force") { Description = "With two files, replace a stored proposal and its decisions" };
        var encoding = EncodingOption();
        var command = new Command("review", "Open the review of a document in a local page.") { document, other, name, noOpen, force, encoding };
        command.SetAction((result, cancellationToken) => ReviewOperation.RunAsync(
            new ReviewRequest(result.GetRequiredValue(document), result.GetValue(other))
            {
                Actor = result.GetValue(name),
                Force = result.GetValue(force),
                Encoding = result.GetValue(encoding),
            },
            output,
            error,
            result.GetValue(noOpen) ? null : openBrowser,
            cancellationToken));
        return command;
    }

    private static Command Show(TextWriter output)
    {
        var document = Document();
        var json = new Option<bool>("--json") { Description = "Print one JSON object" };
        var encoding = EncodingOption();
        var command = new Command("show", "Report a review: exit code 0 when it is finished, 1 when something is pending or needs attention.") { document, json, encoding };
        command.SetAction(result =>
        {
            var report = ShowReport.Create(new ProposalStore(result.GetRequiredValue(document)), result.GetValue(encoding));
            if (result.GetValue(json))
            {
                output.WriteLine(report.ToJson());
            }
            else
            {
                output.Write(report.ToText());
            }

            return report.ExitCode;
        });
        return command;
    }

    private static Command Apply(TextWriter output)
    {
        var document = Document();
        var to = new Option<string?>("--output", "-o") { Description = "Write to this file and leave the document as it is", HelpName = "file" };
        var partial = new Option<bool>("--partial") { Description = "Leave out the changes that are still to decide" };
        var encoding = EncodingOption();
        var command = new Command("apply", "Write the document with the accepted changes.") { document, to, partial, encoding };
        command.SetAction(result =>
        {
            output.WriteLine(ApplyOperation.Run(new ProposalStore(result.GetRequiredValue(document)), result.GetValue(encoding), result.GetValue(partial), result.GetValue(to)));
            return ExitCodes.Ok;
        });
        return command;
    }

    private static Argument<string> Document() => new("document") { Description = "The text file under review" };

    private static Option<string?> EncodingOption() => new("--encoding")
    {
        Description = "The encoding of a file without a byte order mark; by default utf-8",
        HelpName = "name",
    };
}

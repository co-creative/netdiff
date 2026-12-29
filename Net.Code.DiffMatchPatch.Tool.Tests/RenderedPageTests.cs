using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Tool.Pages;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class RenderedPageTests
{
    // Rendering without a browser calls no script.
    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }

    // The text section of the page.
    private static async Task<string> PageAsync(string name, string before, string after, string? format = null, Func<ReviewSession, Task>? prepare = null)
    {
        using var workspace = new Workspace();
        using var session = ReviewOperation.Open(new ReviewRequest(workspace.Write(name, before), workspace.Write("other.txt", after)) { Format = format });
        session.TextView = TextView.InPlace;
        await (prepare?.Invoke(session) ?? Task.CompletedTask);
        await using var services = new ServiceCollection().AddLogging().AddSingleton(session).AddSingleton<IJSRuntime, NoScript>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var page = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<ReviewPage>()).ToHtmlString());
        return Regex.Match(page, "<section class=\"document\".*?</section>", RegexOptions.Singleline).Value;
    }

    [Test]
    [Arguments("a.md", null, true)]
    [Arguments("A.MD", null, true)]
    [Arguments("a.markdown", null, true)]
    [Arguments("a.txt", null, false)]
    [Arguments("a", null, false)]
    [Arguments("a", "markdown", true)]
    [Arguments("a.md", "text", false)]
    public async Task The_name_of_the_document_or_the_format_decides(string name, string? format, bool rendered)
    {
        var page = await PageAsync(name, "# One\n", "# Two\n", format);

        await Assert.That(page.Contains("role=\"heading\"", StringComparison.Ordinal)).IsEqualTo(rendered);
        await Assert.That(page.Contains("id=\"source\"", StringComparison.Ordinal)).IsEqualTo(rendered);
        await Assert.That(page.Contains("# <span", StringComparison.Ordinal)).IsEqualTo(!rendered);
    }

    [Test]
    public async Task The_format_does_not_change_the_stored_proposal()
    {
        using var workspace = new Workspace();
        var (first, second) = (workspace.Write("a.md", "# One **two**\n"), workspace.Write("b.md", "# One *three*\n"));
        var stored = new List<string>();
        foreach (var format in new[] { "markdown", "text" })
        {
            ReviewOperation.Open(new ReviewRequest(first, second) { Format = format, Force = true }).Dispose();
            // Each proposal has an id of its own.
            stored.Add(Regex.Replace(workspace.Read("a.md.proposal.json"), "\"id\":\"[0-9a-f]{32}\"", ""));
        }

        await Assert.That(stored[0]).IsEqualTo(stored[1]);
    }

    [Test]
    public async Task An_unknown_format_is_refused()
    {
        using var workspace = new Workspace();

        var (exitCode, _, error) = await Workspace.RunAsync("review", workspace.Write("a.md", "a"), "--format", "html", "--no-open");

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains("markdown").And.Contains("text");
    }

    [Test]
    public async Task A_hostile_document_gives_no_elements_and_no_addresses_to_open()
    {
        const string Hostile = "<script>alert(1)</script>\n\n[free](javascript:alert(2)) ![pic](https://example.com/x.png \"\\\" onload=alert(3)\")\n\n<img src=x onerror=alert(4)>\n\n| <b>a</b> |\n|---|\n| [x](https://example.com) |\n\n```\"><script>\nx\n```\n\n<https://example.com>\n";
        foreach (var view in new[] { TextView.InPlace, TextView.SideBySide, TextView.Result })
        {
            var page = await PageAsync("a.md", Hostile + "\nold\n", Hostile + "\nnew\n", prepare: session =>
            {
                session.TextView = view;
                return Task.CompletedTask;
            });

            await Assert.That(Regex.Matches(page, "<(?:script|img|a|b|iframe|object|style|link)[ >]")).IsEmpty();
            // The names of the attributes, without their values.
            var tags = Regex.Matches(page, "<[a-z][^>]*>").Select(tag => Regex.Replace(tag.Value, "\"[^\"]*\"", ""));
            await Assert.That(tags.Where(tag => Regex.IsMatch(tag, " (?:href|src|srcset|style|on[a-z]+)="))).IsEmpty();
            await Assert.That(WebUtility.HtmlDecode(page)).Contains(view == TextView.SideBySide ? "https://example.com" : "<script>alert(1)</script>");
            if (view == TextView.SideBySide)
            {
                // The unchanged part is folded.
                continue;
            }

            await Assert.That(page).Contains("free").And.Contains("pic");
        }
    }

    [Test]
    public async Task A_change_is_marked_in_its_cell_and_can_be_chosen()
    {
        var page = await PageAsync("a.md", "| A |\n|--:|\n| 4 hours |\n", "| A |\n|--:|\n| 1 hour |\n");

        await Assert.That(page).Matches("<td class=\"right\"><span class=\"deleted pending\" role=\"button\"[^>]*>4 hours</span><span id=\"piece-c1\" class=\"inserted pending\" role=\"button\"[^>]*>1 hour</span></td>");
    }

    [Test]
    public async Task Side_by_side_shows_an_added_row_on_the_right_only()
    {
        var page = await PageAsync("a.md", "| A |\n|---|\n| x |\n", "| A |\n|---|\n| x |\n| y |\n", prepare: session =>
        {
            session.TextView = TextView.SideBySide;
            return Task.CompletedTask;
        });

        await Assert.That(Regex.Matches(page, "<table").Count).IsEqualTo(2);
        await Assert.That(Regex.Matches(page, "<tr").Count).IsEqualTo(5);
        await Assert.That(Regex.Matches(page, "id=\"piece-c1\"").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Side_by_side_shows_a_rewritten_paragraph_next_to_the_old_one()
    {
        var page = await PageAsync("a.md", "First.\n\nold\n", "First.\n\nnew\n", prepare: session =>
        {
            session.TextView = TextView.SideBySide;
            return Task.CompletedTask;
        });

        await Assert.That(page).Matches("role=\"row\"><div role=\"cell\"><p[^>]*><span class=\"deleted[^>]*>old</span></p></div><div role=\"cell\"><p[^>]*><span id=\"piece-c1\"[^>]*>new</span></p></div></div>");
    }

    [Test]
    public async Task The_result_is_formatted_and_says_which_change_wrote_a_part()
    {
        var page = await PageAsync("a.md", "in 5 days.\n", "in **ten weeks**.\n", prepare: async session =>
        {
            session.TextView = TextView.Result;
            await session.DecideAsync(ReviewAction.Unexplained(ReviewActionKind.AcceptUnexplained));
        });

        await Assert.That(page).Matches("<mark class=\"accepted\" title=\"No reason given \\(c1\\)\"><strong>ten weeks</strong></mark>");
        await Assert.That(page).DoesNotContain("**").And.DoesNotContain("Shown as source");
    }

    [Test]
    public async Task What_cannot_be_rendered_shows_its_source()
    {
        var deep = new string('>', 20_000);

        var page = await PageAsync("a.md", deep + " old", deep + " new");

        await Assert.That(page).Contains("id=\"not-rendered\"").And.Contains("id=\"piece-c1\"");
    }
}

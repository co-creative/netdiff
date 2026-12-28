using System.Text;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class TextDocumentTests
{
    [Test]
    [Arguments("utf-8", true)]
    [Arguments("utf-8", false)]
    [Arguments("utf-16", true)]
    [Arguments("utf-16BE", true)]
    [Arguments("utf-32", true)]
    [Arguments("utf-32BE", true)]
    public async Task The_byte_order_mark_and_the_line_endings_come_back(string name, bool mark)
    {
        using var workspace = new Workspace();
        var encoding = Encoding.GetEncoding(name);
        const string Text = "één\r\ntwee\ndrie 🎉\r\n";
        byte[] bytes = [.. mark ? encoding.GetPreamble() : [], .. encoding.GetBytes(Text)];

        var document = TextDocument.Read(workspace.Write("a.txt", bytes), null);

        await Assert.That(document.Text).IsEqualTo(Text);
        await Assert.That(document.Encode(Text)).IsEquivalentTo(bytes);
    }

    [Test]
    [Arguments(new byte[] { 0x63, 0x61, 0x66, 0xE9 })] // "café" in windows-1252
    [Arguments(new byte[] { 0xEF, 0xBB, 0xBF, 0x63, 0xE9 })] // the same after a mark
    [Arguments(new byte[] { 0x61, 0x00, 0x62, 0x00 })] // UTF-16 without a mark
    public async Task A_file_that_cannot_be_decoded_is_refused_and_names_the_option(byte[] bytes)
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.txt", bytes);

        var refused = await Assert.That(() => TextDocument.Read(path, null)).Throws<ToolException>();

        await Assert.That(refused!.Message).Contains("--encoding").And.Contains(path);
        await Assert.That(refused.ExitCode).IsEqualTo(2);
    }

    [Test]
    public async Task A_given_encoding_is_used_and_refuses_what_it_cannot_write()
    {
        using var workspace = new Workspace();
        var document = TextDocument.Read(workspace.Write("a.txt", [0x63, 0x61, 0x66, 0xE9]), "windows-1252");

        await Assert.That(document.Text).IsEqualTo("café");
        await Assert.That(document.Encode("thé €")).IsEquivalentTo(new byte[] { 0x74, 0x68, 0xE9, 0x20, 0x80 });
        await Assert.That(() => document.Encode("🎉")).Throws<ToolException>();
        await Assert.That(() => TextDocument.Read(workspace.PathOf("a.txt"), "klingon")).Throws<ToolException>();
    }

    [Test]
    public async Task A_failed_write_leaves_the_old_file_and_no_other()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.txt", "old");
        // Another program has the file open: it cannot be replaced on Windows. Elsewhere a folder in its place cannot.
        using (var open = OperatingSystem.IsWindows() ? File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None) : null)
        {
            var target = OperatingSystem.IsWindows() ? path : Directory.CreateDirectory(workspace.PathOf("folder")).FullName;
            await Assert.That(() => SafeFile.Write(target, "new"u8)).Throws<Exception>();
        }

        await Assert.That(workspace.Read("a.txt")).IsEqualTo("old");
        await Assert.That(workspace.Files).IsEquivalentTo(["a.txt"]);

        SafeFile.Write(path, "new"u8);
        await Assert.That(workspace.Read("a.txt")).IsEqualTo("new");
        await Assert.That(workspace.Files).IsEquivalentTo(["a.txt"]);
    }
}

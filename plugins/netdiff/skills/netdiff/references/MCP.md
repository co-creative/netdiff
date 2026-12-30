<!-- Generated from docs/MCP.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# The netdiff MCP server

`netdiff mcp` lets an agent propose changes to your text files and read what you decided, through the [Model Context Protocol](https://modelcontextprotocol.io/). The agent proposes, you review in the page of [`netdiff review`](CLI.md#review), and what you ask for goes back to the agent. The server has no tool to accept, reject or apply a change.

1. You ask the agent for a change to `contract.md`. It calls `propose`; the document stays as it is.
2. You run `netdiff review contract.md` and decide. For a change that is almost right, you choose **Ask for a revision** and write what should be different.
3. You tell the agent that you are done. It calls `status`, reads your comment, and answers with `revise`. The new version appears in the open page with its reason, marked as new, and your other decisions stay.
4. You apply the result.

The server is part of the [`netdiff` tool](CLI.md#install) and runs on your own machine, over standard input and output.

## Configure a host

Name the folder the agent may use, allow it to store proposals, and give it a name.

### Claude Code

```sh
claude mcp add netdiff -- netdiff mcp --allow-write --as claude
```

Or, for everyone who works in a repository, in `.mcp.json` at its root:

```json
{
  "mcpServers": {
    "netdiff": { "command": "netdiff", "args": ["mcp", "--allow-write", "--as", "claude"] }
  }
}
```

### Claude Desktop

In `claude_desktop_config.json`, which some versions open from Settings, Developer, Edit Config. If the file already has settings, add `mcpServers` beside them. Claude Desktop does not start the server in your folder, so name it, and `--open` shows you the review without a terminal:

```json
{
  "mcpServers": {
    "netdiff": {
      "command": "netdiff",
      "args": ["mcp", "--root", "C:\\Users\\me\\Documents\\contracts", "--allow-write", "--open", "--as", "claude"]
    }
  }
}
```

Then quit Claude Desktop (File, Exit; closing the window may leave it running) and start it again. Depending on the version, the server is listed under Plugins or under Settings, Developer.

### VS Code

In `.vscode/mcp.json`:

```json
{
  "servers": {
    "netdiff": { "type": "stdio", "command": "netdiff", "args": ["mcp", "--root", "${workspaceFolder}", "--allow-write", "--as", "copilot"] }
  }
}
```

## Options

| Option | Meaning |
|---|---|
| `--root <folder>` | A folder the tools may use; repeat it for more. By default the working directory of the server. |
| `--allow-write` | Store proposals beside the documents. Without it, the tools only check the edits and say that nothing was stored. |
| `--as <name>` | The name of the agent. The review shows it with each reason. |
| `--open` | Open the review in your browser after the first proposal for a document. Needs `--allow-write`. |

## Tools

| Tool | What it does |
|---|---|
| `propose` | Stores edits to a document, grouped by intent, as a proposal to review. |
| `explain` | Compares a document with its new version, and stores the differences with the agent's reasons for them. |
| `status` | Reads the review: decisions and comments, open requests, edits without a place, and whether the document still matches. |
| `revise` | Corrects edits without a place and answers your requests, in one call. An answer states its reason again, so that the reason fits the new text. |

An edit is [text to find and its replacement](AGENT_EDITS.md), never a position. `propose` and `explain` fail when the document already has a proposal, so that no decision is lost: the agent uses `revise`, and only you can remove the proposal file or replace it with `--force` on the command line.

`explain` also reports the differences that no reason covers, and the reasons that match no difference. It cannot check that a reason is honest: read the change, not only its reason.

### Results

A result is the JSON of [the command with the same name](CLI.md#propose-revise-and-explain) (for `status`, of `netdiff show --json`), with a `message` from the server that says what was done and what comes next. Text of the document is only in the JSON fields, never in the message. A result is at most 32 KiB; a longer one is shortened, and `omitted` says how many items of each list were left out.

## What the server can touch

- **Folders.** Every path is made absolute, `..` is resolved and links are followed; the result must lie under a root. When the client reports roots of its own, only the overlap counts.
- **Files.** It writes only `<document>.proposal.json`, and only with `--allow-write`. It never writes a document.
- **Names.** The name of the agent comes from `--as`. A `producer` in the agent's own JSON is ignored, and without `--as` there is no name.
- **The review page.** With `--open`, the page opens in your browser, and its address is in no result: the page can accept.

### What it does not protect against

These rules stop mistakes and shortcuts, not an agent that means harm. An agent with a shell or a file tool can edit the document or the proposal file itself, or run `netdiff apply`; the permissions of the host decide that. A document can also hold text written to mislead an agent. The server marks such text as content of a file, but cannot stop an agent from following it. Read the changes before you apply them.

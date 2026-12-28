# The agent skill

The `netdiff` skill teaches a coding agent to use Net.Code.DiffMatchPatch: the call for each task, the rules to follow, and the fix for each error. A skill is a Markdown file that an agent loads by itself when a task matches its description, so nobody has to point it to the documentation. Its text is the page [For agents](FOR_AGENTS.md), with links that work outside this site.

## Claude Code

Add the repository as a plugin marketplace and install the plugin:

```text
/plugin marketplace add co-creative/netdiff
/plugin install netdiff@netdiff
```

## Other agents

Download [SKILL.md](https://raw.githubusercontent.com/co-creative/netdiff/master/plugins/netdiff/skills/netdiff/SKILL.md) and save it in the repository where the agent works, for example with GitHub Copilot as `.github/skills/netdiff/SKILL.md`:

```bash
curl --create-dirs -o .github/skills/netdiff/SKILL.md https://raw.githubusercontent.com/co-creative/netdiff/master/plugins/netdiff/skills/netdiff/SKILL.md
```

An agent without support for skills can read the same text at [FOR_AGENTS.md](https://co-creative.github.io/netdiff/FOR_AGENTS.md), and find every other page through [llms.txt](https://co-creative.github.io/netdiff/llms.txt).

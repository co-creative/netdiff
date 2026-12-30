# The agent skill

The `netdiff` skill teaches a coding agent to use Net.Code.DiffMatchPatch: the call for each task, the rules to follow, and the fix for each error. A skill is a Markdown file that an agent loads by itself when a task matches its description, so nobody has to point it to the documentation. Its text is the page [For agents](FOR_AGENTS.md), with the pages it links to in the folder `references`, so the agent can read them without a network.

## Claude Code

Add the [co-creative plugin marketplace](https://github.com/co-creative/plugins), which has the skills of all co-creative libraries, and install the plugin:

```text
/plugin marketplace add co-creative/plugins
/plugin install netdiff@co-creative
```

This installs the skill for you, in every project.

## In a project, for any agent

[APM](https://microsoft.github.io/apm/) installs the skill in a repository, for everyone who works there and for Claude Code, Codex, GitHub Copilot and OpenCode. It uses the same marketplace. Run it at the root of the repository:

```bash
apm marketplace add co-creative/plugins
apm install netdiff@co-creative --skill netdiff
```

`--skill` writes the skill as plain files, which every agent reads; without it, APM installs the whole plugin, which not every agent loads. APM installs for the agents it finds in the repository, such as Claude Code when there is a `.claude` folder. Add `--target claude,codex,copilot,opencode` to name them yourself.

Commit the files it writes, with `apm.yml` and `apm.lock.yaml`, which records the version. Your colleagues then need only `apm install`. `apm update` gets a newer version; whoever runs it needs the marketplace, added as above.

## By hand

Copy the folder [skills/netdiff](https://github.com/co-creative/netdiff/tree/master/plugins/netdiff/skills/netdiff) into the repository where the agent works, for example with GitHub Copilot as `.github/skills/netdiff`:

```bash
mkdir -p .github/skills
curl -sL https://github.com/co-creative/netdiff/archive/refs/heads/master.tar.gz | tar -xz -C .github/skills --strip-components=4 netdiff-master/plugins/netdiff/skills/netdiff
```

An agent without support for skills can read the same text at [FOR_AGENTS.md](https://co-creative.github.io/netdiff/FOR_AGENTS.md), and find every other page through [llms.txt](https://co-creative.github.io/netdiff/llms.txt).

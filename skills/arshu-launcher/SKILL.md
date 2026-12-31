---
name: arshu-launcher
description: Start an Arshu session by asking the user what to do - load one of the skills configured in runArshuLauncher.json, install the launcher's prerequisites (arshu-launcher-install) or troubleshoot them (arshu-launcher-doctor) - then do it. The arshu-session launcher starts the harness on this skill when no skill is given.
---

# arshu-launcher

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Arshu session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in
`<working folder>/.arshu/arshu-launcher/session.json` (no such file: `Arshu session browser: no session file`).
Skip it when this conversation already shows that line.

**Second step: watch the first page.** At the start of every session (after the first output, before anything else), start
`{{launch}} --watch-page` in the working directory as a background task of this harness (Claude Code: the Bash tool with
`run_in_background: true`). The launcher only launches and exits, so this task is what answers the first page's Install and
Uninstall buttons while the session's browser is open. Read its one ready line (`[arshu-launcher] watching the first page ...`) once and
never poll it. A line starting `Error: --watch-page` says why it could not start: tell the user; the buttons then need the
harness (see "Install a skill the first page offers"). A harness with no background tasks skips this step the same way. When
the task ends, or when the user asks, say what it installed or removed (its output), and that a harness may need a restart to
see a newly installed skill.

The user opened an Arshu session with the launcher (`{{launch}}`, run from this folder): this
terminal plus a shared browser whose DevTools protocol answers on the `cdp` address of the session file (below). Any
browser tool that can attach to a running Chromium over CDP (e.g. a Playwright MCP server started with
`--cdp-endpoint <that address>`) acts on the window the user watches. Never assume a port. The launcher records the session in
`<working folder>/.arshu/arshu-launcher/session.json` (`cdp`, `harness`, `skill`). Every session starts on this skill. When it was given arguments, their first word names the skill to load and the rest are
that skill's arguments: skip the question and do "2. Do it" with that skill. Without arguments, ask what to do, then do it.

## 1. Ask

Read `runArshuLauncher.json` in the working directory, the folder this harness was started in (not this skill's own
folder under the harness's skills folder; it may not exist yet: then no skills are configured). Its `Skills` object
maps each configured skill's name to its SKILL.md path (relative to that working directory unless absolute). A skill is available
only while that file exists: check each one, do not assume.

Ask the user to choose (with your question tool if you have one, else as a numbered list): one option per available
skill (the description from its SKILL.md frontmatter), then `arshu-launcher-install` (install or update the
prerequisites), `arshu-launcher-doctor` (check the prerequisites and troubleshoot a launch that went wrong),
`arshu-browser` (drive the shared browser with Playwright, or review a page or flow together) and "something else"
(the user says what to work on). Name configured skills whose file is missing
in the question text as "not available", never as options.

## 2. Do it

- A skill named in this skill's arguments: its SKILL.md is at its path in `Skills` of `runArshuLauncher.json`, else
  `skills/<name>/SKILL.md` in the working directory, else the harness's skills folder. Read it and follow it from its start, with
  the remaining arguments as its arguments. No such file: say so, then ask as in "1. Ask". A launcher skill
  (`arshu-launcher...`) is read from the harness's skills folder only, never from `skills/`: the launcher writes that copy
  with its own defaults file name.
- A configured skill: read its SKILL.md and follow it from its start; it asks for its own arguments.
- `arshu-browser`, `arshu-launcher-install` or `arshu-launcher-doctor`: skills beside this one in the same skills
  folder; load the chosen one and follow it.
- Something else: do what the user asks, using the shared browser (the session file's `cdp`) where it helps.

To skip this question next time, the user passes `--skill <name>` to the launcher (it then becomes `DefaultSkill` in
`runArshuLauncher.json`).

## Install a skill the first page offers

The first page's Remote Skills offers a free skill that is not installed with "Say `install <name>` to the harness". When
the user says `install <name>` (at any point, also instead of answering the question above):

1. Say what it is, from its row on the page or `skills.json`: its description, its kind, and for a `node`, `native` or
   `mixed` skill that it ships code that runs on this PC. Ask the user to confirm; the launcher's own question cannot be
   answered from here, so their yes is the `--yes` below. A skill offered by email is not downloaded: give its "Ask for it
   by email" link instead.
2. Run, in the working directory: `{{launch}} --skill <name> --yes`. Inside this harness the launcher downloads the skill
   into the skills folder, checks every file against its SHA-256 before it writes any, and then says that `--skill` has
   nothing to start here (exit code 1): that line is expected. Any other refusal is the answer: show it, install nothing else.
3. Check that `skills/<name>/SKILL.md` is there, then run `{{launch}} --status-page`: the first page is written again with
   the skill under Installed Skills.
4. Load the skill: read its SKILL.md and follow it from its start.

## From a harness already running

Run from a harness, the launcher opens no terminal and no new harness: `{{launch --harness claude}}` (or `codex`, `pi`,
which also installs `arshu-browser` for it) opens the shared browser beside this terminal and returns. `--position` and
`--ratio` place them; when this terminal's window cannot be moved, the browser takes its share of the screen alone. Run the
launcher directly, not through a `.bat` wrapper: its `pause` would hang your shell. Then drive it with `arshu-browser`.

# Arshu Launcher

<!-- disclaimer-launcher:start v=2 ai -->
> [!WARNING]
> **Fully vibe engineered and verified.** Written entirely with an AI coding assistant (Claude) and checked by [behaviour](https://launcher.arshucs.com/Verification/behaviour-report.html) and [structure](https://launcher.arshucs.com/Verification/structure-report.html) verification. No warranty ([0BSD](https://launcher.arshucs.com/license.html)): use at your own risk.
>
> **Verification index:** [Verification/README.md](Verification/README.md) lists the reports; the screen recordings are being re-made with the current launcher.
>
> **Working today, not perfect.** Verified means it passed our checks on the dates shown; a check may be missing or wrong. [Verification report](https://launcher.arshucs.com/Verification/verification-report.html).
<!-- disclaimer-launcher:end -->

<!-- code-checks:start -->
Code checks of 2026-12-25: shape, proof and function shape all pass: [report](Verification/structure-report.md).
<!-- code-checks:end -->

**One command opens your AI assistant (the Claude or Codex desktop app, or a terminal) beside a browser you share, and you watch every click.**

[![GitHub stars](https://img.shields.io/github/stars/Arshu/ArshuLauncher?style=flat)](https://github.com/Arshu/ArshuLauncher/stargazers)
[![Last commit](https://img.shields.io/github/last-commit/Arshu/ArshuLauncher?label=last%20updated)](https://github.com/Arshu/ArshuLauncher/commits/main)
[![License: 0BSD](https://img.shields.io/github/license/Arshu/ArshuLauncher)](LICENSE)

**Free.** Your assistant may need its own account. Changes are in the [commit history](https://github.com/Arshu/ArshuLauncher/commits/main).

![In Claude Desktop the user asks for the launcher; the app moves to the left half of the screen and the shared browser opens on the right half](assets/launcher-app-opens.gif)

![In the same session the assistant opens Hacker News in the shared browser, with the AI cost bar at the bottom](assets/launcher-app-browser.gif)

## Three ways to use it

The launcher opens the windows; a **skill** tells the assistant what to do in them.

| | What you do with the assistant | Example | Get it |
|---|---|---|---|
| **Active Browsing** | Browse a site together: you read, the page gets new options as you go | [arshu-hackernews](https://hackernews.arshucs.com/): topic tabs, fast risers and thread summaries on Hacker News, read-only, with the AI cost on screen | free, one command |
| **Active Learning** | Learn hands-on: the assistant teaches a lesson in the shared browser and runs and checks each step on your machine | [Local AI Learning](https://localai.arshucs.com/): run, measure and serve a language model on an NVIDIA, Intel, AMD or Apple GPU, on your PC, over SSH or on RunPod. [Edge AI Learning](https://edgeai.arshucs.com/): serve a model with vLLM on a rented NVIDIA GPU | free, Windows 11 |
| **Active Testing** | Test a site: run scenarios and watch each step live, with recordings and a report | [arshu-launcher-verify](https://launcherverify.arshucs.com/): the skill this launcher is verified with | on request |

Pick an example on the launcher's first page (catalog: [`skills/skills.json`](skills/skills.json)) or pass `--skill <name>`. Or just ask in plain words ([RECIPES.md](docs/RECIPES.md)).

The two windows:

- on one side, your **AI assistant**: the Claude or Codex **desktop app**, or a **terminal** with Claude Code, Codex or pi;
- on the other side, a **browser window** that you and the assistant share.

The assistant opens pages, fills forms and checks flows **in that browser, in front of you**. You can stop it or click around yourself.

```
┌──────────────────────┬──────────────────────────────────────────┐
│  Assistant           │  Shared browser                          │
│                      │                                          │
│  > Check the sign-up │   ┌──────────────────────────────┐       │
│    page of my site   │   │  Sign up                     │       │
│                      │   │  Email  [ann@example.com   ] │       │
│  Opening the page…   │   │  [ Create account ]          │       │
│  Filling the email…  │   └──────────────────────────────┘       │
│  ✓ Account created   │                                          │
└──────────────────────┴──────────────────────────────────────────┘
```

**Website:** https://launcher.arshucs.com/

## Who is it for?

Developers and QA people testing a site, and anyone browsing or learning with an assistant beside them. For example:

- *"Walk through my checkout and tell me what is broken."*
- *"Fill the sign-up form with test data and check the thank-you message appears."*
- *"Review this page with me, one step at a time."*

A button that does nothing, a page error or a pop-up is reported, not skipped. You need to be comfortable typing a few commands ([INSTALL.md](docs/INSTALL.md)).

### How it differs from other tools

- **Playwright MCP and Browser Use** give an assistant a browser to drive on its own, usually out of sight. Arshu
  Launcher is about the *pairing*: your terminal and a visible browser are arranged side by side, you can click in the
  same window, and it adds a review workflow. It drives the browser with Playwright underneath (the `arshu-browser` skill).
- **Claude in Chrome** works inside your everyday Chrome and its sign-ins. Arshu Launcher starts a **fresh, empty
  browser profile** each session, and works with the Claude and Codex desktop apps, Claude Code, Codex and pi.

## What you need

| | What | Why |
|---|---|---|
| 1 | Windows 11, macOS or Ubuntu (Windows 10 is untested) | to run it on |
| 2 | An AI assistant: the **Claude** or **Codex desktop app**, or the command-line **Claude Code**, **Codex** or **pi** | the one you chat with (a terminal is opened only for the command-line ones) |
| 3 | A Chromium-based browser: **Chrome** or **Edge** | the shared window (Windows already has Edge) |
| 4 | **.NET 10 or newer** (the SDK) | runs the launcher from its source file, the way to start it |
| 5 | *Optional:* **Node.js 20 or newer** | lets the assistant drive the browser |

Install these once ([INSTALL.md](docs/INSTALL.md)). The launcher is **one source file**, [`runArshuLauncher.cs`](csharp/Tools/ArshuLauncher/runArshuLauncher.cs). The start menu skill, `arshu-launcher`, is built into it. Its first run downloads one skill, `arshu-browser` (AI cost bar), and lists what is left to fix.

## Install: let your AI assistant do it

Open **Claude**, **Codex** or **pi**, paste the text from [Install with your AI assistant](docs/INSTALL-WITH-CLAUDE.md) and answer its questions. It installs what is missing, with your permission, and starts the launcher.

## Quick start (one line)

With .NET 10, your assistant signed in, Chrome or Edge and Node.js 20+, paste one line. `--doctor` lists anything missing.

- **Windows (PowerShell):** `mkdir $HOME\AIWork -Force; cd $HOME\AIWork; iwr https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs -OutFile runArshuLauncher.cs; dotnet run runArshuLauncher.cs -- --harness claude`
- **Mac / Linux:** `mkdir -p ~/AIWork && cd ~/AIWork && curl -fsSL https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs -o runArshuLauncher.cs && dotnet run runArshuLauncher.cs -- --harness claude`

**In the Claude or Codex desktop app instead:** open its chat in your folder and ask it to run the same command with
`--harness claudeapp` (Claude Desktop) or `--harness codexapp` (Codex Desktop). The app moves to one half of the screen and the browser opens
on the other half. Placing the app's window works on Windows only for now; on a Mac the browser opens and the app stays where it is.

In a clone, run `runArshuLauncher.bat` (Windows), `./runArshuLauncher.sh` (Linux) or `runArshuLauncher.command` (Mac).

## Learn more

- [INSTALL.md](docs/INSTALL.md): what to install on Windows, Mac and Linux, as plain text an assistant can follow.
- [USAGE.md](docs/USAGE.md): how to use the launcher, what to expect, and fixes for common
  problems.
- [FEATURE.md](docs/FEATURE.md): everything it can do, explained simply.
- [RECIPES.md](docs/RECIPES.md): prompts to copy for testing and reviewing a site.
- [LICENSE](LICENSE): 0BSD, free to use, share and change.

## Questions and support

Ask or report a problem in [GitHub Issues](https://github.com/Arshu/ArshuLauncher/issues). Run
`dotnet run runArshuLauncher.cs -- --doctor` first and paste
what it prints.

## Is it safe?

- The launcher is **one readable file**. It installs nothing by itself except its own skills and a skill you ask for (SHA-256 checked, confirmed first).

<!-- contributing:start v=1 ai -->
## Contributing

Free and open source under the [0BSD License](LICENSE).

**Code contributions are not accepted.** To suggest a change, fork the repository and open an issue with a link to your fork; report problems and ideas there too. A fork may be used as a reference (you are credited in the release notes) but is not merged. Unreviewed LLM-written contributions are not welcome. Issues are handled when time is available.
<!-- contributing:end -->

## License

[0BSD](LICENSE) © 2026 Sridharan Srinivasan

The 0BSD license has no condition to keep a copyright or license notice, so you can fork, rename and rebrand this project as your own without acknowledging Arshu. Notices of third-party components stay with those components.

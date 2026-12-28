# Arshu Launcher

<!-- disclaimer-launcher:start v=2 ai -->
> [!WARNING]
> **Fully vibe engineered and verified.** This software was written entirely with an AI coding assistant, Claude, and verified in two ways. [Behaviour Verification](https://launcher.arshucs.com/Verification/behaviour-report.html) is the screen recordings made with the [C# Launcher](https://launcher.arshucs.com) (being re-made), and the tests that apply. [Structure Verification](https://launcher.arshucs.com/Verification/structure-report.html) is the shape, proof and function shape checks against a backing Lean4 implementation. It comes with no warranty (see the [0BSD License](https://launcher.arshucs.com/license.html)): use it at your own risk.
>
> **Verification index:** [Verification/README.md](Verification/README.md) lists the reports; the screen recordings are being re-made with the current launcher.
>
> **Working today, not perfect.** Verified here means it passed the checks we wrote, on the dates shown. A requirement or a check may be missing or wrong, so the honest claim is that it works as far as we know today; it will improve as issues are found. Read the [verification report](https://launcher.arshucs.com/Verification/verification-report.html).
>
> **Contributing:** code contributions are not accepted; see [Contributing](#contributing).
<!-- disclaimer-launcher:end -->

<!-- code-checks:start -->
Code checks of 2026-12-25: shape, proof and function shape all pass: [report](Verification/structure-report.md).
<!-- code-checks:end -->

**Work side by side with your AI assistant. One command opens your AI assistant (the Claude or Codex desktop app, or a terminal) and a browser side by side, and you watch every click.**

[![GitHub stars](https://img.shields.io/github/stars/Arshu/ArshuLauncher?style=flat)](https://github.com/Arshu/ArshuLauncher/stargazers)
[![Last commit](https://img.shields.io/github/last-commit/Arshu/ArshuLauncher?label=last%20updated)](https://github.com/Arshu/ArshuLauncher/commits/main)
[![License: 0BSD](https://img.shields.io/github/license/Arshu/ArshuLauncher)](LICENSE)

**Launcher: free. Works with the Claude or Codex desktop app, or the Claude Code, Codex or pi you already have** (the assistant may need its own
account or subscription; the launcher adds no cost). Changes are listed in the
[commit history](https://github.com/Arshu/ArshuLauncher/commits/main).

*Active Browsing · Active Learning · Active Testing.*

![In Claude Desktop the user asks for the launcher; the app moves to the left half of the screen and the shared browser opens on the right half](assets/launcher-app-opens.gif)

![In the same session the assistant opens Hacker News in the shared browser, with the AI cost bar at the bottom](assets/launcher-app-browser.gif)

## Three ways to use it

The launcher gives you the two windows; a **skill** tells the assistant what to do in them. Each way has an example skill:

| | What you do with the assistant | Example | Get it |
|---|---|---|---|
| **Active Browsing** | Browse a site together: you read, the page gets new options as you go | [arshu-hackernews](https://hackernews.arshucs.com/): topic tabs, fast risers and thread summaries on Hacker News, read-only, with the AI cost on screen | free, one command |
| **Active Learning** | Learn hands-on: the assistant teaches a lesson in the shared browser and runs and checks each step on your machine | [Local AI Learning](https://localai.arshucs.com/): run, measure and serve a language model on an NVIDIA, Intel, AMD or Apple GPU, on your PC, over SSH or on RunPod. [Edge AI Learning](https://edgeai.arshucs.com/): serve a model with vLLM on a rented NVIDIA GPU | free, Windows 11 |
| **Active Testing** | Test a site: run scenarios and watch each step live, with recordings and a report | [arshu-launcher-verify](https://github.com/Arshu/arshu-launcher-verify): the skill this launcher is verified with | on request |

The free example skills are in the launcher's catalog ([`skills/skills.json`](skills/skills.json)): pick one on the launcher's first
page, or start it directly, for example `dotnet run runArshuLauncher.cs -- --harness claude --skill arshu-hackernews`.
Or skip the skills and ask in plain words, for your own site (see [RECIPES.md](docs/RECIPES.md)).

Arshu Launcher opens two windows on your screen with one command:

- on one side, your **AI assistant**: the Claude or Codex **desktop app**, or a **terminal** with Claude Code, Codex or pi;
- on the other side, a **browser window** that you and the assistant share.

When you ask the assistant to open a web page, fill a form or check a sign-up flow, it does it **in that browser, in
front of you**. You can watch every step, stop it, or click around yourself.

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

People who want to **watch an AI assistant work in a browser live**, instead of reading a report afterwards: developers
and QA people testing or reviewing a site, and anyone browsing or learning with an assistant beside them. For example:

- *"Walk through my checkout and tell me what is broken."*
- *"Fill the sign-up form with test data and check the thank-you message appears."*
- *"Review this page with me, one step at a time."*

Every action is checked, and a button that does nothing, a page error or a pop-up is reported, not skipped. More
prompts to copy are in [RECIPES.md](docs/RECIPES.md). You need to be comfortable typing a few commands into a terminal;
[INSTALL.md](docs/INSTALL.md) walks through each one.

### How it differs from other tools

- **Playwright MCP and Browser Use** give an assistant a browser to drive on its own, usually out of sight. Arshu
  Launcher is about the *pairing*: your terminal and a visible browser are arranged side by side, you can click in the
  same window, and it adds a review workflow. It drives the browser with Playwright underneath (the `arshu-browser` skill).
- **Claude in Chrome** works inside your everyday Chrome and its sign-ins. Arshu Launcher starts a **fresh, empty
  browser profile** each session, and works with the Claude and Codex desktop apps, Claude Code, Codex and pi.

## Platforms

Tested: **Windows 11, macOS and Ubuntu Linux**. Windows 10 has not been tested, so it is unknown whether it works.

## What you need

| | What | Why |
|---|---|---|
| 1 | Windows 11, macOS or Ubuntu (see Platforms) | to run it on |
| 2 | An AI assistant: the **Claude** or **Codex desktop app**, or the command-line **Claude Code**, **Codex** or **pi** | the one you chat with (a terminal is opened only for the command-line ones) |
| 3 | A Chromium-based browser: **Chrome** or **Edge** | the shared window (Windows already has Edge) |
| 4 | **.NET 10 or newer** (the SDK) | runs the launcher from its source file, the way to start it |
| 5 | *Optional:* **Node.js 20 or newer** | lets the assistant drive the browser |

You only install these once. [INSTALL.md](docs/INSTALL.md) gives the exact install steps for each one, for Windows, Mac and Linux. The launcher is
**one source file**, [`runArshuLauncher.cs`](csharp/Tools/ArshuLauncher/runArshuLauncher.cs), that `dotnet run` starts. On its first run it downloads two small skill files from this repository
(`arshu-launcher`, the start menu, and `arshu-browser`, which shows the AI cost bar) into a `skills` folder beside it, and prints what it checked
and what is left to fix; that takes an internet connection.

## Install: let your AI assistant do it

Open **Claude**, **Codex** or **pi**, paste the ready-made text from [Install with your AI assistant](docs/INSTALL-WITH-CLAUDE.md), and answer its questions. It checks your computer, installs what is missing (.NET 10, a browser, Node.js) with your permission, downloads the launcher's source file and starts it. You type no commands and set no paths.

## Quick start (one line)

With your assistant installed and signed in, a Chromium browser, and Node.js 20+ (`dotnet run runArshuLauncher.cs -- --doctor`
lists anything missing, with the fix), paste one line into a terminal. It makes a work folder, downloads the launcher's
source file and starts it:

> **This needs .NET 10 or newer.** Check with `dotnet --version` (it should print 10 or higher); to install it see
> [INSTALL.md](docs/INSTALL.md).

- **Windows (PowerShell):** `mkdir $HOME\AIWork -Force; cd $HOME\AIWork; iwr https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs -OutFile runArshuLauncher.cs; dotnet run runArshuLauncher.cs -- --harness claude`
- **Mac / Linux:** `mkdir -p ~/AIWork && cd ~/AIWork && curl -fsSL https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs -o runArshuLauncher.cs && dotnet run runArshuLauncher.cs -- --harness claude`

## Get started in 3 steps

1. **Install** the things above, **.NET 10** included (see [INSTALL.md](docs/INSTALL.md)).
2. **Download** [`runArshuLauncher.cs`](https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs) into the folder you want to work in
   (the exact command is in [INSTALL.md → Get the launcher](docs/INSTALL.md#get-the-launcher)).
3. **Run** it from a terminal opened in that folder:

   ```
   dotnet run runArshuLauncher.cs -- --harness claude
   ```

   (Use `--harness codex` or `--harness pi` if that is your assistant.)

   **In the Claude or Codex desktop app instead:** open its chat in your folder and ask it to run the same command with
   `--harness claudeapp` (Claude Desktop) or `--harness codexapp` (Codex Desktop). The app moves to one half of the screen and the browser opens
   on the other half. Placing the app's window works on Windows only for now; on a Mac the browser opens and the app stays where it is.

The two windows open, and the assistant asks you what you'd like to do.

In a clone of this repository, `runArshuLauncher.bat` (Windows), `./runArshuLauncher.sh` (Linux) or `runArshuLauncher.command` (Mac) runs the source file
from the clone's folder (these need .NET too).

## Learn more

- [INSTALL.md](docs/INSTALL.md): what to install on Windows, Mac and Linux, as plain text an assistant can follow.
- [USAGE.md](docs/USAGE.md): how to use the launcher, what to expect, and fixes for common
  problems.
- [FEATURE.md](docs/FEATURE.md): everything it can do, explained simply.
- [RECIPES.md](docs/RECIPES.md): prompts to copy for testing and reviewing a site.
- Example skills: [arshu-hackernews](https://hackernews.arshucs.com/) (Active Browsing),
  [Local AI Learning](https://localai.arshucs.com/) (Active Learning) and
  [arshu-launcher-verify](https://github.com/Arshu/arshu-launcher-verify) (Active Testing). See [USAGE.md → Optional skills](docs/USAGE.md#optional-skills).
- [LICENSE](LICENSE): 0BSD, free to use, share and change.

## Questions and support

Ask or report a problem in [GitHub Issues](https://github.com/Arshu/ArshuLauncher/issues). Run
`dotnet run runArshuLauncher.cs -- --doctor` first and paste
what it prints.

## Is it safe?

- The launcher is built from **one readable file** ([`runArshuLauncher.cs`](csharp/Tools/ArshuLauncher/runArshuLauncher.cs)). It installs
  nothing by itself except its own two skill files, downloaded from this repository (`SkillsRemote` in `runArshuLauncher.json`, listed in
  [`skills/skills.json`](skills/skills.json)), and a skill you ask for, which is checked against its SHA-256 and confirmed with you first.
  When anything else is missing, the assistant asks before installing it.
- When your assistant installs the launcher for you, it is told to **check for vulnerabilities first**: read the launcher file and every
  installer, take each program only from its official source, look up known advisories, and report before you say yes.
- The shared browser uses a **fresh, empty profile** every time: it can't see your normal browser's passwords,
  bookmarks or history.
- The browser's remote control port (`127.0.0.1:9222`) only accepts connections from **your own computer**.

<!-- contributing:start v=1 ai -->
## Contributing

This is a free and open source project under the [0BSD License](LICENSE). You are free to use, share and change it, even in a paid service.

**Code contributions are not accepted.** Only the maintainer changes this repository.

If you want to change something:

1. **Fork** the repository and make the change in your fork.
2. Open an issue in this repository with a link to your fork, so others can find it. You can also use an issue to suggest a feature or report a problem.

Your fork may be used as a reference when the maintainer works on the issue (you will be credited in the release notes), but it will not be merged as it is. Contributions written by an LLM without your own review are not welcome.

Issues for bug fixes and fine-tuning are handled when time is available, so please be patient.
<!-- contributing:end -->

## License

[0BSD](LICENSE) © 2026 Sridharan Srinivasan

The 0BSD license has no condition to keep a copyright or license notice, so you can fork, rename and rebrand this project as your own without acknowledging Arshu. Notices of third-party components stay with those components.

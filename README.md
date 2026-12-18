# Arshu Launcher

<!-- disclaimer-launcher:start v=2 ai -->
> [!WARNING]
> **Fully vibe engineered and verified.** This software was written entirely with an AI coding assistant, Claude, and verified in two ways. [Behaviour Verification](https://launcher.arshucs.com/Verification/behaviour-report.html) is the screen recordings made with the [C# Launcher](https://launcher.arshucs.com), listed in the Verification Index, and the tests that apply. [Structure Verification](https://launcher.arshucs.com/Verification/structure-report.html) is the shape, proof and function shape checks against a backing Lean4 implementation. It comes with no warranty (see the [MIT License](https://launcher.arshucs.com/license.html)): use it at your own risk.
>
> **Verification index:** [Verification/README.md](Verification/README.md) has a screen recording of each Launcher feature on Windows 11, macOS and Ubuntu Linux.
>
> **Working today, not perfect.** Verified here means it passed the checks we wrote, on the dates shown. A requirement or a check may be missing or wrong, so the honest claim is that it works as far as we know today; it will improve as issues are found. Read the [verification report](https://launcher.arshucs.com/Verification/verification-report.html).
>
> **Contributing:** code contributions are not accepted; see [Contributing](#contributing).
<!-- disclaimer-launcher:end -->

<!-- code-checks:start -->

<!-- code-checks:end -->

**Work side by side with your AI assistant. One command opens a terminal and a browser side by side, and you watch every click.**

[![Latest release](https://img.shields.io/github/v/release/Arshu/ArshuLauncher?label=release)](https://github.com/Arshu/ArshuLauncher/releases/latest)
[![GitHub stars](https://img.shields.io/github/stars/Arshu/ArshuLauncher?style=flat)](https://github.com/Arshu/ArshuLauncher/stargazers)
[![Last commit](https://img.shields.io/github/last-commit/Arshu/ArshuLauncher?label=last%20updated)](https://github.com/Arshu/ArshuLauncher/commits/main)
[![License: MIT](https://img.shields.io/github/license/Arshu/ArshuLauncher)](LICENSE)

**Launcher: free. Works with the Claude Code, Codex or pi you already have** (the assistant may need its own
account or subscription; the launcher adds no cost). Changes are listed in the
[releases](https://github.com/Arshu/ArshuLauncher/releases).

*Active Browsing · Active Learning · Active Testing.*

![The launcher puts the assistant in a terminal on the left and the shared browser on the right; asked to open a page, the assistant opens it in the shared browser](assets/launcher-opens-page.gif)

## Three ways to use it

The launcher gives you the two windows; a **skill** tells the assistant what to do in them. Each way has an example skill:

| | What you do with the assistant | Example | Get it |
|---|---|---|---|
| **Active Browsing** | Browse a site together: you read, the page gets new options as you go | [joint-hackernews](https://github.com/Arshu/joint-hackernews): topic tabs, fast risers and thread summaries on Hacker News, read-only, with the AI cost on screen | free, one command |
| **Active Learning** | Learn hands-on: the assistant teaches a lesson in the shared browser and runs and checks each step on your machine | [Local AI Learning](https://localai.arshucs.com/): run, measure and serve a language model on your own NVIDIA or Intel GPU | free, Windows 11 |
| **Active Testing** | Test a site: run scenarios and watch each step live, with recordings and a report | [joint-launcher-verify](https://github.com/Arshu/joint-launcher-verify): the skill this launcher is verified with, and its [verification index](https://github.com/Arshu/joint-launcher-verify/blob/main/Verification/README.md) | on request |

The free example skills are in the launcher's catalog ([`skills/skills.json`](skills/skills.json)): pick one on the launcher's first
page, or start it directly, for example `dotnet run runJointLauncher.cs -- --harness claude --skill joint-hackernews`.
Or skip the skills and ask in plain words, for your own site (see [RECIPES.md](docs/RECIPES.md)).

Arshu Launcher opens two windows on your screen with one command:

- on one side, a **terminal** where you chat with an AI assistant (Claude Code, Codex or pi);
- on the other side, a **browser window** that you and the assistant share.

When you ask the assistant to open a web page, fill a form or check a sign-up flow, it does it **in that browser, in
front of you**. You can watch every step, stop it, or click around yourself.

```
┌──────────────────────┬──────────────────────────────────────────┐
│  Terminal            │  Shared browser                          │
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
[USAGE.md](docs/USAGE.md) walks through each one.

### How it differs from other tools

- **Playwright MCP and Browser Use** give an assistant a browser to drive on its own, usually out of sight. Arshu
  Launcher is about the *pairing*: your terminal and a visible browser are arranged side by side, you can click in the
  same window, and it adds a review workflow. It drives the browser with Playwright underneath (the `joint-browser` skill).
- **Claude in Chrome** works inside your everyday Chrome and its sign-ins. Arshu Launcher starts a **fresh, empty
  browser profile** each session, and works with Claude Code, Codex and pi.

## Platforms

Tested: **Windows 11, macOS and Ubuntu Linux**. Windows 10 has not been tested, so it is unknown whether it works.

## What you need

| | What | Why |
|---|---|---|
| 1 | Windows 11, macOS or Ubuntu (see Platforms) | to run it on |
| 2 | An AI assistant: **Claude Code**, **Codex** or **pi** | the one you chat with |
| 3 | A Chromium-based browser: **Chrome** or **Edge** | the shared window (Windows already has Edge) |
| 4 | **.NET 10 or newer** (the SDK) | runs the launcher from its source file, the default way to start it; *not needed* if you use the single-file program instead |
| 5 | *Optional:* **Node.js 20 or newer** | lets the assistant drive the browser |

You only install these once. [USAGE.md](docs/USAGE.md) gives the exact install steps for each one. The launcher is
**one source file**, [`runJointLauncher.cs`](csharp/Tools/ArshuLauncher/runJointLauncher.cs), that `dotnet run` starts. **No
.NET?** Download the **single-file program** for your computer instead: it needs nothing else installed. On its first run it downloads two small skill files from this repository
(`joint-launcher`, the start menu, and `joint-browser`, which shows the AI cost bar) into a `skills` folder beside it, and prints what it checked
and what is left to fix; that takes an internet connection.

## Quick start (one line)

With your assistant installed and signed in, a Chromium browser, and Node.js 20+ (`dotnet run runJointLauncher.cs -- --doctor`
lists anything missing, with the fix), paste one line into a terminal. It makes a work folder, downloads the launcher's
source file and starts it:

> **This needs .NET 10 or newer.** Check with `dotnet --version` (it should print 10 or higher); to install it see
> [USAGE.md → 1e](docs/USAGE.md#1e-net-10-or-newer-to-run-the-launcher-from-its-source-file). Without .NET, use the
> single-file program line further down instead.

- **Windows (PowerShell):** `mkdir $HOME\AIWork -Force; cd $HOME\AIWork; iwr https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runJointLauncher.cs -OutFile runJointLauncher.cs; dotnet run runJointLauncher.cs -- --harness claude`
- **Mac / Linux:** `mkdir -p ~/AIWork && cd ~/AIWork && curl -fsSL https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runJointLauncher.cs -o runJointLauncher.cs && dotnet run runJointLauncher.cs -- --harness claude`

**No .NET?** The single-file program needs nothing else installed:

- **Windows (PowerShell):** `mkdir $HOME\AIWork -Force; cd $HOME\AIWork; iwr https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-win-x64.exe -OutFile runJointLauncher.exe; .\runJointLauncher.exe --harness claude`
- **Mac / Linux:** see the line for your computer on [launcher.arshucs.com](https://launcher.arshucs.com/#start), or the steps below.

## Get started in 3 steps

1. **Install** the things above, **.NET 10** included (see [USAGE.md → Step 1](docs/USAGE.md#step-1-install-what-you-need)).
2. **Download** [`runJointLauncher.cs`](https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runJointLauncher.cs) into the folder you want to work in
   (the exact command is in [USAGE.md → Step 2](docs/USAGE.md#step-2-download-the-launcher)).
3. **Run** it from a terminal opened in that folder:

   ```
   dotnet run runJointLauncher.cs -- --harness claude
   ```

   (Use `--harness codex` or `--harness pi` if that is your assistant.)

The two windows open, and the assistant asks you what you'd like to do.

### No .NET? Use the single-file program

> **The steps above need .NET 10 or newer.** If you don't have it and don't want to install it, download the program
> file for your computer from the [latest release](https://github.com/Arshu/ArshuLauncher/releases/latest) instead. It
> is the same launcher compiled to one file that needs nothing else installed.

| Computer | File |
|---|---|
| Windows | [`runJointLauncher-win-x64.exe`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-win-x64.exe) |
| Windows on ARM | [`runJointLauncher-win-arm64.exe`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-win-arm64.exe) |
| Mac (Apple silicon) | [`runJointLauncher-osx-arm64`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-osx-arm64) |
| Mac (Intel) | [`runJointLauncher-osx-x64`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-osx-x64) |
| Linux | [`runJointLauncher-linux-x64`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-linux-x64) |
| Linux on ARM | [`runJointLauncher-linux-arm64`](https://github.com/Arshu/ArshuLauncher/releases/latest/download/runJointLauncher-linux-arm64) |

Save it in your folder as `runJointLauncher` (`runJointLauncher.exe` on Windows) and run `./runJointLauncher --harness claude`
in place of `dotnet run runJointLauncher.cs -- --harness claude`; every option is the same. In a clone of this repository,
`runJointLauncher.bat` (Windows), `./runJointLauncher.sh` (Linux) or `runJointLauncher.command` (Mac) runs the source file
from the clone's folder (these need .NET too).

## Learn more

- [USAGE.md](docs/USAGE.md): step-by-step guide for Windows, Mac and Linux, what to expect, and fixes for common
  problems.
- [FEATURE.md](docs/FEATURE.md): everything it can do, explained simply.
- [RECIPES.md](docs/RECIPES.md): prompts to copy for testing and reviewing a site.
- Example skills: [joint-hackernews](https://github.com/Arshu/joint-hackernews) (Active Browsing) and
  [Local AI Learning](https://github.com/Arshu/LocalAI) (Active Learning). See [USAGE.md → Optional skills](docs/USAGE.md#optional-skills).
- [LICENSE](LICENSE): MIT, free to use, share and change.

## Questions and support

Ask or report a problem in [GitHub Issues](https://github.com/Arshu/ArshuLauncher/issues). Run
`dotnet run runJointLauncher.cs -- --doctor` (or `./runJointLauncher --doctor` with the single-file program) first and paste
what it prints.

## Is it safe?

- The launcher is built from **one readable file** ([`runJointLauncher.cs`](csharp/Tools/ArshuLauncher/runJointLauncher.cs)). It installs
  nothing by itself except its own two skill files, downloaded from this repository (`SkillsRemote` in `runJointLauncher.json`, listed in
  [`skills/skills.json`](skills/skills.json)): when anything else is missing, the assistant asks before installing it.
- The shared browser uses a **fresh, empty profile** every time: it can't see your normal browser's passwords,
  bookmarks or history.
- The browser's remote control port (`127.0.0.1:9222`) only accepts connections from **your own computer**.

<!-- contributing:start v=1 ai -->
## Contributing

This is a free and open source project under the [MIT License](LICENSE). You are free to use, share and change it, even in a paid service.

**Code contributions are not accepted.** Only the maintainer changes this repository.

If you want to change something:

1. **Fork** the repository and make the change in your fork.
2. Open an issue in this repository with a link to your fork, so others can find it. You can also use an issue to suggest a feature or report a problem.

Your fork may be used as a reference when the maintainer works on the issue (you will be credited in the release notes), but it will not be merged as it is. Contributions written by an LLM without your own review are not welcome.

Issues for bug fixes and fine-tuning are handled when time is available, so please be patient.
<!-- contributing:end -->

## License

[MIT](LICENSE) © 2026 Sridharan Srinivasan

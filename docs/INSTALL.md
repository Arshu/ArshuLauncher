# Install Arshu Launcher: what it needs, for each computer

This page is plain text on purpose: no pictures, so nothing on it goes out of date when an app changes its screens. It is written for two readers.

- **An AI assistant** (Claude Desktop, Codex Desktop, Claude Code, Codex, pi) that a person asked to install the launcher: follow it, section by section.
- **A person who prefers to do it by hand** in a terminal: the same steps, as commands.

Last checked: 2026-12-18 on Windows 11. The macOS and Linux sections are not yet checked on a clean machine.

## Rules for an assistant following this page

1. Ask the person before you install anything, and say in one plain sentence what it is for.
2. The person is not technical. Never ask them to open a terminal, edit a path, or install `curl`, Homebrew, git or any other helper first. Run every command yourself.
3. Use the vendor's installer or the system's own installer: `winget` on Windows (it is part of Windows 11), the official `.pkg` or download page on a Mac, `apt` on Ubuntu or Debian. Use Homebrew only if it is already installed.
4. Change nothing outside the `AIWork` folder in the person's home folder, except the programs they agreed to and their own user PATH.
5. After installing a program, check it from a **new** terminal (a program installed a moment ago is often not found by a terminal opened before it).
6. If a step fails, show the exact message, say what it means in plain words, and fix it from the table at the end. Do not stop at the first error.
7. Do not enter passwords or sign in for the person. When a sign-in is needed, tell them and wait.

## What the launcher needs

| # | Needs | What it is for | Check |
|---|---|---|---|
| 1 | An AI assistant: the **Claude** or **Codex desktop app** (the launcher runs inside it), or a command-line one: Claude Code (`claude`), Codex (`codex`) or pi (`pi`) | the launcher puts the app or a terminal beside the browser | `claude --version`, `codex --version` or `pi --version` |
| 2 | **.NET 10 SDK** or newer | runs the launcher's one source file | `dotnet --version` prints 10 or higher |
| 3 | A **Chromium-based browser**: Chrome or Edge | the shared browser window | Windows has Edge; else look for Chrome |
| 4 | **Node.js 20** or newer | lets the assistant drive the shared browser | `node --version` prints v20 or higher |
| 5 | **Playwright**, installed by the launcher's own skill | the browser driver (no browser download) | `node skills/arshu-browser/browser.mjs status` shows a Playwright version |
| 6 | Windows only: **Windows Terminal** | the terminal the launcher opens | Windows 11 has it |

The desktop apps and the command line are different programs. The Claude desktop app and the Codex desktop app do **not** put a `claude` or `codex` command on the computer. When the person uses a desktop app, the launcher runs inside it and places the app's window and the browser side by side (1:1, Windows only for now). The command-line version is needed only when the launcher has to open a terminal of its own (item 1 above).

## Windows 11

1. **.NET 10:** `winget install --id Microsoft.DotNet.SDK.10 -e`
2. **Node.js:** `winget install --id OpenJS.NodeJS.LTS -e`
3. **Browser:** Edge is installed. For Chrome: `winget install --id Google.Chrome -e`
4. **Assistant, command-line version** (only when the launcher should open its own terminal):
   - Claude Code: `winget install --id Anthropic.ClaudeCode -e`
   - Codex: `npm install -g @openai/codex` (needs Node.js from step 2)
   - pi: `npm install -g @earendil-works/pi-coding-agent`

   Then run the command once in a **new** terminal (`claude`, `codex` or `pi`) so the person can sign in with the same account as their desktop app.
5. **PATH:** open a **new** terminal and check `dotnet --version` and `node --version`. If one is not found, add its folder to the user PATH (`[Environment]::SetEnvironmentVariable('Path', $env:Path + ';<folder>', 'User')`), say which folder, and check again in another new terminal. Usual folders: `C:\Program Files\dotnet`, `C:\Program Files\nodejs`, `%USERPROFILE%\.local\bin` (Claude Code).
6. Continue at **Get the launcher** below.

## macOS

1. **.NET 10:** download the **.NET 10 SDK installer for macOS** (a `.pkg`, Apple silicon or Intel to match the Mac) from https://dotnet.microsoft.com/download and open it. It asks for the Mac's administrator password: tell the person. The command `brew install --cask dotnet-sdk` is for a Mac that already has Homebrew.
2. **Node.js:** download the **LTS** macOS installer from https://nodejs.org and open it (it asks for the administrator password too).
3. **Browser:** Chrome from https://www.google.com/chrome/ (the Mac's Safari does not work here).
4. **Assistant, command-line version** (only when the launcher should open its own terminal):
   - Claude Code: `npm install -g @anthropic-ai/claude-code` (Node.js from step 2). Anthropic's own installer is `curl -fsSL https://claude.ai/install.sh | bash`; `curl` is part of macOS, but if that address answers with an error use the npm command.
   - Codex: `npm install -g @openai/codex`
   - pi: `npm install -g @earendil-works/pi-coding-agent`

   If npm refuses with a permission error, do not use `sudo`: set npm's global folder inside the home folder (`npm config set prefix ~/.npm-global`, then add `~/.npm-global/bin` to the PATH in `~/.zshrc`).
5. **PATH:** open a **new** terminal and check `dotnet --version` and `node --version`. If one is missing add its folder in `~/.zshrc` (`export PATH="$PATH:<folder>"`), say what you changed, and check again in a new terminal.
6. **Placing the desktop app's window** on a Mac is not supported yet. The launcher opens the browser and leaves the app where it is.
7. Continue at **Get the launcher** below.

## Linux (Ubuntu, Debian)

There is no Claude or Codex desktop app for Linux: use the command-line assistants.

1. **.NET 10:** `sudo apt install dotnet-sdk-10.0` (if the package is not found, use Microsoft's instructions at https://dotnet.microsoft.com/download).
2. **Node.js 20 or newer:** Ubuntu's own `nodejs` package may be older (18). Check `node --version`; if it is older than 20 use the NodeSource LTS package: `curl -fsSL https://deb.nodesource.com/setup_lts.x | sudo -E bash - && sudo apt install -y nodejs`.
3. **Browser:** Chrome from https://www.google.com/chrome/ (download the `.deb` and open it).
4. **Assistant:** Claude Code `npm install -g @anthropic-ai/claude-code`, Codex `npm install -g @openai/codex`, pi `npm install -g @earendil-works/pi-coding-agent`. Run the command once to sign in.
5. The launcher needs an X11 desktop session to place windows (Wayland lets no app place windows: the windows open where the desktop puts them).
6. Continue at **Get the launcher** below.

## Get the launcher

1. Make a folder `AIWork` in the home folder.
2. Download https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/csharp/Tools/ArshuLauncher/runArshuLauncher.cs into it (Windows PowerShell: `iwr <address> -OutFile runArshuLauncher.cs`; Mac and Linux: `curl -fsSL <address> -o runArshuLauncher.cs`).
3. In that folder run `dotnet run runArshuLauncher.cs -- --doctor`. It lists what is still missing, with the fix. Fix each item the same way and run it again until nothing important is missing.
4. Install Playwright for the browser skill: `node skills/arshu-browser/browser.mjs setup` (the launcher puts the skill there on its first run; run the launcher once first if the file is missing). It needs no browser download and no administrator rights.
5. Start it:
   - **inside a desktop app:** run the command from the app's own chat: `dotnet run runArshuLauncher.cs -- --harness claudeapp` in Claude Desktop, `--harness codexapp` in Codex Desktop. The browser opens beside the app, half the screen each.
   - **in a terminal:** `dotnet run runArshuLauncher.cs -- --harness claude` (or `codex`, `pi`). A terminal and the browser open side by side.

## When something goes wrong

| What you see | Meaning and fix |
|---|---|
| `dotnet` or `node` is not recognized / not found | not installed, or the terminal was opened before the install: open a **new** terminal; if still missing, add its folder to the user PATH (see the section for the computer) |
| `winget` is not recognized | Windows 10 without App Installer: install the program from its own download page instead |
| `.NET 10 or newer is needed` | `dotnet --version` prints 8 or 9: install the .NET 10 SDK |
| `127.0.0.1:9222 is already in use` | another launcher session or a browser still holds the port: close it, or attach to it |
| the browser opens but there is no cost bar | Playwright is not installed: step 4 of **Get the launcher** |
| `claude: command not found` after installing Claude Code | its folder (`~/.local/bin`, `%USERPROFILE%\.local\bin`) is not on the PATH: add it and open a new terminal |
| the Anthropic installer's address answers with an error or a web page | use the npm command for the same program (it needs Node.js) |
| the Codex app refuses to open windows | Codex runs commands in a sandbox: allow the command when it asks, or start the launcher from a terminal |
| the launcher says "the browser alone" | it could not tell which window it runs in; nothing is wrong: place the windows yourself or use a terminal |

If it still fails, run `dotnet run runArshuLauncher.cs -- --doctor` and open an issue at https://github.com/Arshu/ArshuLauncher/issues with what it prints.

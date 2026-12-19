# Install Arshu Launcher with your AI assistant

This is the main way to install the launcher. You do not type commands, set paths or install anything yourself first: your AI assistant does the installation, in plain words, and asks before each step.

## 1. Have an AI assistant

Use **Claude**, **Codex** or **pi**. If you have none yet, the quickest is the **Claude desktop app**: download it from [claude.com/download](https://claude.com/download), run its installer like any program (Windows and Mac; no terminal needed), sign in with a paid Claude plan, open the **Code** tab and choose a new empty folder. Claude Code can also be installed from a terminal; see [Anthropic's setup page](https://code.claude.com/docs/en/setup).

## 2. Paste this into it

```text
Please install Arshu Launcher on this computer and start it.
Read the instructions at https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/docs/INSTALL.md
(the same page is at https://launcher.arshucs.com/docs/INSTALL.html)
and follow them for my operating system.
I am not technical: explain every step in plain words and ask me before you install anything.
First check for vulnerabilities, before anything is installed:
read runArshuLauncher.cs and every installer or command you would run, take each program (.NET, Node.js,
a browser, an assistant) only from its official vendor address over https, and look up known security
advisories for the versions you would install. Tell me what you found in plain words
and wait for my yes before you go on.
If you cannot open that address, tell me, and I will paste the page here.
When everything is installed, start the launcher from this chat with --harness claudeapp
if you are Claude Desktop, codexapp if you are Codex Desktop
(claude, codex or pi if you are the command-line version),
and tell me which two windows should appear.
```

## Desktop app or command line?

The Claude and Codex **desktop apps** and their **command-line versions** are separate programs (the desktop app does not put a command on your computer). The installation page says which one is needed when, and the assistant follows it.

## What you get

The assistant reads the [installation page](INSTALL.md), installs what is missing (.NET, Node.js, a browser, Playwright, and the command-line assistant when needed) after asking you, fixes your PATH, downloads the launcher's single source file and starts it. Inside a desktop app, the app's window and the shared browser then sit side by side, half the screen each.

## Doing it yourself

The same steps as plain text, for Windows, Mac and Linux, are in [INSTALL.md](INSTALL.md).

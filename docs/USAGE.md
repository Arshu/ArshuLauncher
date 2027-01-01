# How to use Arshu Launcher

How to use the launcher. To install it, see [INSTALL.md](INSTALL.md).

- [Start a session](#start-a-session)
- [Work with the assistant](#work-with-the-assistant)
- [Changing the layout](#changing-the-layout)
- [Ending a session](#ending-a-session)
- [If something goes wrong](#if-something-goes-wrong)

---

## First: how to open a terminal

A **terminal** is a window where you type commands. Each command is one line: type it (or paste it), then press
**Enter**.

| Computer | How to open a terminal |
|---|---|
| **Windows** | Press the **Windows key**, type `Terminal`, press **Enter**. (On older Windows, type `PowerShell` instead.) |
| **Mac** | Press **⌘ Command + Space**, type `Terminal`, press **Enter**. |
| **Linux** | Press **Ctrl + Alt + T**, or find **Terminal** in your applications menu. |

> **Tip:** to paste into a terminal, use **Ctrl + V** on Windows, **⌘ + V** on Mac, **Ctrl + Shift + V** on Linux.

---

## Start a session

1. Open a terminal and go to your folder: the one that holds `runArshuLauncher.cs` (made when you [installed it](INSTALL.md)).
2. **Check everything is ready** (this opens nothing, it only checks):

   ```
   dotnet run runArshuLauncher.cs -- --doctor
   ```

   Every line should say `[ok]`. A line saying `[missing]` tells you what to install and how. `[optional]` lines
   are fine to ignore.

3. **Start the session** (use your assistant's name):

   ```
   dotnet run runArshuLauncher.cs -- --harness claude
   ```

The first time takes a little longer. Then **two windows open**: the terminal with your assistant, and the shared
browser. The assistant asks what you want to do:

| Choice | What it does |
|---|---|
| **arshu-browser** | the assistant works in the shared browser with you: open pages, fill forms, check a flow |
| **arshu-launcher-install** | installs anything still missing, asking you before each install |
| **arshu-launcher-doctor** | finds out what is wrong when something didn't work |
| **Something else** | just tell it what you want |

### In the Claude or Codex desktop app

If you use a desktop app instead of a terminal, open its chat in your folder and ask it to run the start command with the app's harness name:

```
dotnet run runArshuLauncher.cs -- --harness claudeapp
```

Use `--harness codexapp` in Codex Desktop. No terminal opens: the app takes one half of the screen and the shared browser the other (1:1; placing the app's
window works on Windows only for now, on a Mac the browser opens and the app stays where it is). `--skill`, `--skillargs` and `--group` are not taken inside an
app: tell the assistant which skill to use in the chat instead.

> **The first time only:** your assistant may ask whether you **trust this folder**. Say yes if it is your own work
> folder. On a **Mac**, it may also ask to let the terminal **control Terminal**: click **OK**.

### Other ways to run it

The source file runs from a downloaded copy or from a clone of this repository, all the same launcher:

| How | Command | The folder you work in |
|---|---|---|
| The downloaded file | `dotnet run runArshuLauncher.cs --` | your folder |
| Clone this repository (`git clone https://github.com/Arshu/ArshuLauncher.git`), then in the clone | `dotnet run csharp/Tools/ArshuLauncher/runArshuLauncher.cs --` | the clone |
| The same, with the clone's script | `runArshuLauncher.bat` (Windows), `./runArshuLauncher.sh` (Linux), `./runArshuLauncher.command` or double-click it (Mac) | the clone |
| In the clone, from the launcher's own folder (`cd csharp/Tools/ArshuLauncher`) | `dotnet run runArshuLauncher.cs --` | `csharp/Tools/ArshuLauncher` |

The folder you run it from is the folder the assistant works in, and where the launcher keeps its settings file
(`runArshuLauncher.json`).

### Go straight to the browser next time

Add `--skill arshu-browser` and the assistant starts working in the browser without asking first:

```
dotnet run runArshuLauncher.cs -- --harness claude --skill arshu-browser
```

The launcher remembers that choice (in the settings file `runArshuLauncher.json` it creates in your folder). Running
`dotnet run runArshuLauncher.cs` with nothing after it only shows the help.

---

## Work with the assistant

Just type what you want in the assistant's window (the terminal, or the desktop app's chat), in plain words. Some examples:

- *"Open https://example.com and tell me what's on the page."*
- *"Go to my site at http://localhost:3000 and walk me through the sign-up, one step at a time."*
- *"Fill the contact form with test data and check that the thank-you message appears."*
- *"Review the checkout page with me and list anything that looks broken."*

The assistant does each step **in the shared browser** while you watch, and tells you what happened. If something
didn't work (a button that does nothing, an error on the page), it tells you that too.

The first time it drives the browser, the assistant may ask to run a one-time setup (it installs a small, standard
tool called Playwright into a folder of your own). Say yes.

You can also click and type in the shared browser yourself at any time.

---

## Changing the layout

| You want | Add this to the start command |
|---|---|
| Terminal on the left, browser on the right (the default) | `--position left:right` |
| Terminal on the right | `--position right:left` |
| Terminal on top, browser below | `--position top:bottom` |
| Terminal at the bottom | `--position bottom:top` |
| A smaller terminal | `--ratio 1:4` (the terminal gets one fifth) |
| Half and half | `--ratio 1:1` |

Example: `dotnet run runArshuLauncher.cs -- --position bottom:top --ratio 1:3`

The launcher **remembers** your choice for next time.

---

## Ending a session

Close the two windows: the terminal (or the desktop app's session) and the shared browser. That's it. Nothing keeps running in the background.

---

## If something goes wrong

First run the check: `dotnet run runArshuLauncher.cs -- --doctor` (program file: `./runArshuLauncher --doctor`). It names every problem and how to fix it.

| You see | What to do |
|---|---|
| `dotnet` is not recognized / not found | .NET is not installed, or the terminal was opened before it was: install it ([INSTALL.md](INSTALL.md)) and open a new terminal. |
| `Couldn't find a project to run` or `runArshuLauncher.cs` not found | the terminal is not in the folder you downloaded it to: `cd` into it. |
| `runArshuLauncher` is not recognized / not found (program file) | the terminal is not in the folder you downloaded it to (`cd` into it), or you left out the `./` in front. In the old Command Prompt (cmd), type `runArshuLauncher` without `./`. |
| `permission denied` (Mac/Linux, program file) | run `chmod +x runArshuLauncher` in your folder. |
| macOS says the file can't be opened or is from an unidentified developer | run `xattr -d com.apple.quarantine runArshuLauncher` in your folder (only needed when it was downloaded with the browser). |
| `claude is not on PATH` (or codex, pi) | install the assistant ([INSTALL.md](INSTALL.md)), then open a **new** terminal. |
| `127.0.0.1:9222 is already in use` | a shared browser from an earlier session is still open. Close it and try again. |
| `could not prepare the session's browser profile` | a browser from an earlier session still holds the shared browser's profile. Close it and try again. |
| `runArshuLauncher.json has DefaultPosition …` (or `DefaultRatio`, `DefaultHarness`, `DefaultSkill`) | the settings file holds a value the launcher can't use; the message says which values work. Fix it, or delete the file to start over. |
| `--doctor` says `a launch with claude on the defaults` is missing | the skill named in `DefaultSkill` has no SKILL.md where `Skills` says, or its path holds a character such as `'` or `&`. Fix the path in the settings file. |
| `no harness` | add `--harness claude` (or codex, pi; `claudeapp` or `codexapp` when you run it inside Claude Desktop or Codex Desktop) to the command. |
| The assistant started in the **same** terminal instead of opening new windows | something is missing (it says what). Let it help you install it, then close it and run the start command again. |
| The windows are not side by side (Linux) | your desktop uses **Wayland**, which doesn't let apps arrange windows. Arrange them yourself, or log in with **"Ubuntu on Xorg"**. |
| The browser opens and closes at once (Ubuntu 23.10 or newer) | install Google Chrome from google.com/chrome, it works best on Ubuntu. |
| `Node.js 18… is too old` | install Node.js 20 or newer ([INSTALL.md](INSTALL.md)). |
| Still stuck | start with `dotnet run runArshuLauncher.cs -- --skill arshu-launcher-doctor` and tell the assistant what happened. |

---

## More options

| Option | What it does |
|---|---|
| `--doctor` | checks every prerequisite and prints the fix; opens nothing |
| `--newterminal` | opens a terminal of its own for the assistant, even when started from inside one |
| `--group <name>` | tracks the launch in a session group; the AI cost bar adds up each group |
| `--status-page` | opens the session's first page again if its tab was closed |
| `--feedback` | writes a redacted feedback file (nothing is sent) |

`dotnet run runArshuLauncher.cs -- --help` lists all of them.

---

## Advanced: the settings file

`runArshuLauncher.json` (in your folder, created on the first session):

```json
{
  "DefaultHarness": "claude",
  "DefaultSkill": "",
  "DefaultPosition": "left:right",
  "DefaultRatio": "1:2",
  "Skills": {},
  "DefaultBrowser": "auto",
  "SkillsRemote": "https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/skills"
}
```

| Setting | Meaning |
|---|---|
| `DefaultHarness` | your command-line assistant: `claude`, `codex` or `pi` (`claudeapp` and `codexapp`, the desktop apps, are given with `--harness` for one run) |
| `DefaultSkill` | what to start on (empty = the assistant asks); `--skill <name>` sets it |
| `DefaultPosition` / `DefaultRatio` | the layout; `--position` and `--ratio` set them |
| `Skills` | your own assistant skills: a name and the path of its `SKILL.md` |
| `DefaultBrowser` | `auto` (finds Chrome, Edge or Chromium), empty (Google Chrome), or the full path of the browser to use |
| `SkillsRemote` | where the launcher downloads the skills it needs but does not find in its `skills` folder (`arshu-browser`; the list is `skills.json` there, with a built-in list as the fallback); empty = never download |
| `SkillsSources` | more places to list skills from, added on the first page's **Remote** tab, where you also pick which one is shown or remove it; each is an https folder that holds `skills.json` |
| `SkillsSelected` | the added source the Remote tab shows; left out, it is `SkillsRemote` |
| `SkillsPageSize` | how many skills a list on the first page shows at a time (10); each list can be searched by skill name |

If the file gets broken, delete it: the next session creates a fresh one.

The launcher writes its skills into your folder (`.claude/skills` for Claude, `.agents/skills` for Codex and pi) and **never
overwrites** them. To get an updated copy after downloading a newer launcher, delete those `arshu-…` folders and
start a session again.

## Optional skills

Besides its own skills, the launcher's catalog ([`skills/skills.json`](../skills/skills.json)) lists free example skills,
one for each way to use it. Each lives in a repository of its own. Pick one on the launcher's first page (**Install**, and
**Uninstall** to remove it), or start on it directly, which downloads it the first time:

```
dotnet run runArshuLauncher.cs -- --harness claude --skill <name>
```

| Skill | Way | What it does | Repository |
|---|---|---|---|
| `arshu-hackernews` | Active Browsing | Opens news.ycombinator.com in the shared browser and adds options to the pages you visit (topic groups, fast risers, high-karma submitters, comment folding, bookmarks, thread summaries), with the AI cost on screen. Read-only: it never posts, replies or votes. One command to try it is in its README. | [hackernews.arshucs.com](https://hackernews.arshucs.com/) · [repository](https://github.com/Arshu/arshu-hackernews) |
| `arshu-local-ai` | Active Learning | A hands-on lesson: run, measure and serve a language model on an NVIDIA, Intel, AMD or Apple GPU (your PC, over SSH or on RunPod), each step run and checked. Windows 11. | [localai.arshucs.com](https://localai.arshucs.com/) · [repository](https://github.com/Arshu/arshu-local-ai) |
| `arshu-edge-ai` | Active Learning | A hands-on lesson: serve, measure and route a language model with vLLM on a rented NVIDIA RunPod pod, which costs money. | [edgeai.arshucs.com](https://edgeai.arshucs.com/) · [repository](https://github.com/Arshu/arshu-edge-ai) |

All three need Node.js 20+ (and `arshu-browser` sets up Playwright when you ask). Active Testing, [arshu-launcher-verify](https://launcherverify.arshucs.com/), is shared on request.

A skill is installed from the catalog, or from an address and a SHA-256 you were given (`--install-skill <url>@sha256:<hex>`); `--update-skill <name>` and
`--remove-skill <name>` update and remove one. Each asks you first, and each opens no session.

To use a skill of your own, add it to `runArshuLauncher.json` (`"Skills": { "<name>": "<path of its SKILL.md>" }`, the path as
it is from the folder you launch in) and start with `--skill <name>`.

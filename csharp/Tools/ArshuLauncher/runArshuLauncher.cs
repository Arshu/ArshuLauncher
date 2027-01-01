#!/usr/bin/dotnet run
#:property StartupObject=RunArshuLauncher
#define EMBEDDED_COST

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Linq;
using System.Globalization;
using System.Buffers;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using static ProcessAST;
using static SkillCoreAST;
using static SkillRecordAST;
using static SkillFetchAST;
using static SkillCatalogAST;
using static SkillCatalogIOAST;
using static SkillManifestAST;
using static SkillDownloadIOAST;
using static SkillCarryAST;
using static FeedbackAST;
using static LauncherLogAST;
using static HostLayoutAST;
using static PathAST;
using static PathCombineAllAST;
using static PathFileNameAST;
using static SkillOciAST;
using static SkillCatalogIOAST.SkillCatalogIO;
using static PathDirectoryAST;
using static SkillOciPackIOAST;
using static ZipAST;
using static SkillZipAST;
using static PathFromAST;
using static HarnessCoreAST;
using static FreePortNative;
using static CdpPortCoreAST;
using static HttpGetNative;
using static HttpPutNative;
using static StatusPageAST;
using static SkillZipIOAST;
using static CalendarAST;
using static Fixed4AST;
using static PathFullAST;
using Instant = System.DateTimeOffset;

/// <summary>
/// ArshuCore.CostReader, the csharp side of lean4/ArshuCore/ArshuCore/CostReaderAST.lean: where the tools look for the cost reader
/// (ArshuCostAST.cs) and how they start its watcher, byte for byte with the lean4 defs. A core file is plain code for
/// `#:include ../ArshuCore/CostReaderAST.cs`: constants and pure static members, no Main, no top-level statements. Finding the file
/// (FindCostReader) and starting the process stay in each tool: they are effects.
/// </summary>
static class CostReaderAST
{
    public const string CostReaderName = "ArshuCostAST.cs";

    public const string CostReaderBinaryName = "ArshuCostAST";

    public const string CostReaderMissing = "ArshuCostAST cost reader unavailable: this session's cost is not captured";

    public const string CostReaderFix = "install ArshuCostAST (.exe on Windows) or ArshuCostAST.cs beside the launcher, or use a launcher with embedded cost support";

    /// <summary>Where the cost reader is looked for, in order: beside the tool, else in ../ArshuCost.</summary>
    public static List<string> CostReaderCandidates(string tool) =>
        new() { Combine(tool, CostReaderName), CombineAll(tool, "..", "ArshuCost", CostReaderName) };

    /// <summary>The arguments of the cost reader's watcher on the workspace folder for the harness.</summary>
    public static List<string> CostWatchArgs(string reader, string workspaceDir, string harness) =>
        new() { "run", reader, "--", "--watch", "--folder", workspaceDir, "--harness", harness };

    /// <summary>
    /// Every place the cost reader is looked for, in order: the source candidates (CostReaderCandidates), then the NativeAOT
    /// binary beside the tool, in ../ArshuCost, and in ../../ArshuCost/&lt;tool folder&gt; (the Tools/&lt;lang&gt;/&lt;Tool&gt;/&lt;platform&gt; layout).
    /// </summary>
    public static List<string> CostReaderAllCandidates(string tool, bool windows)
    {
        string binary = windows ? CostReaderBinaryName + ".exe" : CostReaderBinaryName;
        var all = CostReaderCandidates(tool);
        all.Add(Combine(tool, binary));
        all.Add(CombineAll(tool, "..", "ArshuCost", binary));
        all.Add(CombineAll(tool, "..", "..", "ArshuCost", FileName(tool), binary));
        return all;
    }

    /// <summary>Select the watcher invocation by packaging mode. Standalone readers never receive --cost.</summary>
    public static (string File, List<string> Args) CostReaderCommand(string reader, string workspaceDir, string harness, bool embedded = false) =>
        embedded ? EmbeddedCostReaderCommand(reader, workspaceDir, harness) : reader.EndsWith(".cs")
            ? ("dotnet", CostWatchArgs(reader, workspaceDir, harness))
            : (reader, new List<string> { "--watch", "--folder", workspaceDir, "--harness", harness });

    /// <summary>An embedded reader is dispatched through its launcher, including the inlined script form.</summary>
    public static (string File, List<string> Args) EmbeddedCostReaderCommand(string reader, string workspaceDir, string harness)
    {
        var args = new List<string> { "--cost", "--watch", "--folder", workspaceDir, "--harness", harness };
        return reader.EndsWith(".cs")
            ? ("dotnet", new List<string> { "run", reader, "--" }.Concat(args).ToList())
            : (reader, args);
    }

    /// <summary>The names a standalone cost reader has: a reader of any other name is a tool that carries it.</summary>
    public static readonly string[] StandaloneReaderNames = { CostReaderName, CostReaderBinaryName, CostReaderBinaryName + ".exe" };

    /// <summary>The program and arguments that start the watcher of the reader found: the reader's own, or a carrying tool's --cost.</summary>
    public static (string File, List<string> Args) CostReaderStart(string reader, string workspaceDir, string harness) =>
        StandaloneReaderNames.Contains(FileName(reader))
            ? CostReaderCommand(reader, workspaceDir, harness)
            : EmbeddedCostReaderCommand(reader, workspaceDir, harness);
}

/// <summary>
/// ArshuCore.Path, Path.GetFileName: the csharp side of lean4/ArshuCore/ArshuCore/PathFileNameAST.lean, ported from the lean4 text. A pure
/// static member, no Main; a tool says `using static PathFileNameAST;` after `#:include ../ArshuCore/PathFileNameAST.cs` (beside PathAST.cs).
/// </summary>
static class PathFileNameAST
{
    /// <summary>The path's last component (Path.GetFileName).</summary>
    internal static string FileName(string path)
    {
        int start = path.Length;
        while (start > 0 && !PathAST.IsSep(path[start - 1])) start--;
        return path[start..];
    }
}

/// <summary>
/// ArshuCore.Path, Path.Combine of several parts: the csharp side of lean4/ArshuCore/ArshuCore/PathCombineAllAST.lean, ported from the lean4
/// text. A pure static member, no Main; a tool says `using static PathCombineAllAST;` after `#:include ../ArshuCore/PathCombineAllAST.cs`
/// (beside PathAST.cs).
/// </summary>
static class PathCombineAllAST
{
    /// <summary>The parts combined from the left (Path.Combine of several).</summary>
    internal static string CombineAll(params string[] parts) =>
        parts.Length == 0 ? "" : parts.Skip(1).Aggregate(parts[0], PathAST.Combine);
}

/// <summary>
/// ArshuCore.Path, the separators, a drive, whether a path is rooted and Path.Combine of two parts (what every tool that builds a path calls):
/// the csharp side of lean4/ArshuCore/ArshuCore/PathAST.lean, ported from the lean4 text, on either operating system (IsWindows decides). The
/// other System.IO.Path functions the tools use are in the Path*AST files beside it, one per group of tools that call them. Pure static members,
/// no Main; a tool says `using static PathAST;` after `#:include ../ArshuCore/PathAST.cs`.
/// </summary>
static class PathAST
{
    /// <summary>Whether the build targets Windows.</summary>
    internal static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>A directory separator: the slash everywhere, the backslash on Windows.</summary>
    internal static bool IsSep(char c) => c == '/' || (IsWindows && c == '\\');

    /// <summary>The operating system's separator.</summary>
    internal static string Sep => IsWindows ? "\\" : "/";

    /// <summary>Whether the characters begin with a drive letter and a colon (Windows only).</summary>
    internal static bool HasDrive(string cs) => cs.Length >= 2 && cs[1] == ':' && IsWindows && char.IsAsciiLetter(cs[0]);

    /// <summary>Path.IsPathRooted.</summary>
    internal static bool IsRooted(string path) => path.Length > 0 && (IsSep(path[0]) || HasDrive(path));

    /// <summary>Path.Combine of two parts: the second when it is rooted, else joined by one separator.</summary>
    internal static string Combine(string first, string second) =>
        IsRooted(second) || first.Length == 0 ? second
        : second.Length == 0 ? first
        : IsSep(first[^1]) ? first + second : first + Sep + second;
}

/// <summary>
/// ArshuCore.Process, the csharp side of lean4/ArshuCore/ArshuCore/ProcessAST.lean: running a tool to its end. A core file is plain code
/// for `#:include ../ArshuCore/ProcessAST.cs`: pure static members, no Main, no top-level statements.
/// </summary>
static partial class ProcessAST
{
    /// <summary>What a finished tool hands back: its standard output, plus its errors when it failed (lean4 toolOutput).</summary>
    public static string ToolOutput(int exitCode, string stdout, string stderr) => exitCode == 0 ? stdout : stdout + stderr;

    /// <summary>What RunTool answers for a child that ended; a child that says it could not execute the program (Unix, lean4's spawn) is
    /// answered as one that could not start, -1 (lean4 toolResult).</summary>
    public static (string Output, int ExitCode) ToolResult(string file, int exitCode, string stdout, string stderr) =>
        exitCode == 255 && stderr == $"could not execute external process '{file}'\n" ? (stderr, -1) : (ToolOutput(exitCode, stdout, stderr), exitCode);

    /// <summary>Runs a tool to completion and returns its standard output (plus its errors when it fails) with its exit code, which is -1 when it could not start (lean4 runTool).</summary>
    public static (string Output, int ExitCode) RunTool(string file, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return ToolResult(file, process.ExitCode, output, errors.Result);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return (e.Message, -1);
        }
    }
}

/// <summary>
/// ArshuCore.Process, what a finished tool's exit means to its caller: the csharp side of lean4/ArshuCore/ArshuCore/ProcessExitAST.lean. The part of
/// ProcessAST.cs (the same partial class) that only the downloads and the feedback mail use (FeedbackIOAST.cs, SkillDownloadIOAST.cs), so a tool that
/// runs programs without them (the Host) includes ProcessAST.cs alone. A core file for `#:include ../ArshuCore/ProcessExitAST.cs` (after TextAST.cs).
/// </summary>
static partial class ProcessAST
{
    /// <summary>Why a tool did not do its work, from what RunTool answered: null when it exited 0, else its output without the blanks around it (lean4 toolExitProblem).</summary>
    public static string? ToolExitProblem(string output, int code) => code == 0 ? null : TextAST.AsciiTrim(output);

    /// <summary>What a tool that was asked for a text hands back: its output and no problem when it exited 0, else no text and why not (lean4 toolReadResult).</summary>
    public static (string? Text, string Problem) ToolReadResult(string output, int code) => code == 0 ? (output, "") : (null, TextAST.AsciiTrim(output));
}

/// <summary>
/// ArshuCore.Text, the csharp side of lean4/ArshuCore/ArshuCore/TextAST.lean: text is read by ASCII rules only, the same in every
/// language: whitespace is space, tab, CR and LF; letters are A-Z. A core file is plain code for
/// `#:include ../ArshuCore/TextAST.cs` (trim and lower; the number readers are in TextNumberAST.cs and TextLongAST.cs, so a tool compiles only what it uses): pure static members, no Main, no top-level statements.
/// </summary>
static partial class TextAST
{
    /// <summary>The text without space, tab, CR and LF at both ends.</summary>
    public static string AsciiTrim(string source) => source.Trim(' ', '\t', '\r', '\n');

    /// <summary>The character with A-Z folded to a-z and every other character unchanged.</summary>
    public static char AsciiLowerChar(char c) => c is >= 'A' and <= 'Z' ? (char)(c + ('a' - 'A')) : c;

    /// <summary>The text with A-Z folded to a-z, character by character.</summary>
    public static string AsciiLower(string source)
    {
        var lower = new StringBuilder(source.Length);
        foreach (char c in source) lower.Append(AsciiLowerChar(c));
        return lower.ToString();
    }
}

/// <summary>
/// ArshuCore.SkillCore, the name rule of a skill: the csharp side of lean4/ArshuCore/ArshuCore/SkillCoreNameAST.lean. The part of SkillCoreAST.cs (the same
/// partial class) that the packer shares with the launchers: ArshuBuildAST checks a skill's name by it and includes no other skill rule. A core file for
/// `#:include ../ArshuCore/SkillCoreNameAST.cs`: pure static members, no Main; a tool calls them as `SkillCore.IsSkillName(...)`.
/// </summary>
static partial class SkillCoreAST
{
    internal static partial class SkillCore
    {
        public static bool IsSkillNameChar(char c) => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');

        /// <summary>^[a-z0-9]+(-[a-z0-9]+)*$, read left to right: a letter or digit after each hyphen and at both ends.</summary>
        public static bool IsSkillName(string name)
        {
            bool afterHyphen = true;
            foreach (char c in name)
            {
                if (IsSkillNameChar(c)) afterHyphen = false;
                else if (c == '-' && !afterHyphen) afterHyphen = true;
                else return false;
            }
            return !afterHyphen;
        }
    }
}

/// <summary>
/// ArshuCore.SkillCore, the csharp side of lean4/ArshuCore/ArshuCore/SkillCoreAST.lean: the pure skill rules the Launcher, Session and Editor
/// (desktop and web) share, as a nested class of its own (a nested class's member has the class's name in front in lean4:
/// SkillCore.IsSkillName = skillCoreIsSkillName). A core file for `#:include ../ArshuCore/SkillCoreAST.cs` (after SkillCoreNameAST.cs, the same partial class): pure static members, no Main;
/// a tool calls them as `SkillCore.IsSkillName(...)`. What takes a tool's own harness, defaults or skills list stays with the tool.
/// </summary>
static partial class SkillCoreAST
{
    /// <summary>The skill rules: functions of their arguments only (no harness table, no file), so a lean4 port can prove them.</summary>
    internal static partial class SkillCore
    {
        /// <summary>The skills not embedded: a launch copies them from the tracked skills folder (FindSkillsFolder), one source for every tool.</summary>
        public const string SkillsFolderName = "skills";

        /// <summary>A character the first message's skill arguments may hold: ASCII letters and digits, and space - _ , . / = :</summary>
        public static bool SafeSkillArgChar(char c) => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_' or ',' or '.' or '/' or '=' or ':';

        public static bool SafeSkillArgs(string text) => text.All(SafeSkillArgChar);

        public static bool IsRemoteChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '~' or '/' or '-';

        /// <summary>A skills remote: empty (no download), or an https URL plain enough for the install skill to put on a command line.</summary>
        public static bool ValidSkillsRemote(string text) => text.Length == 0 || (text.StartsWith("https://", StringComparison.Ordinal) && text.Length > 8 && text[8..].All(IsRemoteChar));

        /// <summary>A local test server as a skills remote (owner 2026-12-12): http://127.0.0.1:&lt;port&gt;, the port 1 to 65535 in at most five
        /// digits, then nothing or a path of / and the plain characters of IsRemoteChar. Only the loopback address: a test never reaches another
        /// machine (lean4 skillCoreLocalSkillsRemote).</summary>
        public static bool LocalSkillsRemote(string text)
        {
            const string prefix = "http://127.0.0.1:";
            if (!text.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string after = text[prefix.Length..];
            int digits = 0;
            while (digits < after.Length && char.IsAsciiDigit(after[digits])) digits++;
            if (digits == 0 || digits > 5) return false;
            int port = int.Parse(after[..digits], System.Globalization.CultureInfo.InvariantCulture);
            string rest = after[digits..];
            return port >= 1 && port <= 65535 && (rest.Length == 0 || (rest[0] == '/' && rest.All(IsRemoteChar)));
        }

        /// <summary>The skills remote the AST tools take (SkillsRemote of the defaults file, --skillsremote): a valid one (ValidSkillsRemote) or a
        /// local test server (LocalSkillsRemote). The published tools keep ValidSkillsRemote alone (lean4 skillCoreValidRemoteOrLocal).</summary>
        public static bool ValidRemoteOrLocal(string text) => ValidSkillsRemote(text) || LocalSkillsRemote(text);

        /// <summary>Why a --skillsremote value cannot be used: it is neither "" (no download), a plain https address nor a local test server (the
        /// rule of SkillsRemote in the defaults file); null when it can (lean4 skillCoreRemoteProblem).</summary>
        public static string? RemoteProblem(string value) =>
            ValidRemoteOrLocal(value) ? null : $"Error: --skillsremote '{value}' is neither \"\" (no download), an https URL of letters, digits and . _ ~ / - nor http://127.0.0.1:<port>/ (a local test server).";

        /// <summary>The SkillsRemote a run uses: --skillsremote (override) when given, else the defaults' (fromDefaults, null when they cannot be
        /// read), else the tool's initial one (lean4 skillCoreRemoteOf).</summary>
        public static string RemoteOf(string? @override, string? fromDefaults, string initial) => @override ?? fromDefaults ?? initial;

        /// <summary>How a harness start reads in a message: on the skill's prompt, or with none.</summary>
        public static string OnSkill(string skillPrompt) => skillPrompt.Length == 0 ? "with no skill" : "on: " + skillPrompt;
    }
}

/// <summary>
/// ArshuCore.SkillRecord, the csharp side of lean4/ArshuCore/ArshuCore/SkillRecordAST.lean: the two records of the skills a tool carries
/// (the ones embedded in the tool, the ones read from the skills folder) and the files of an embedded skill, shared by the Launcher,
/// Session and Editor and their Web tools. A core file for `#:include ../ArshuCore/SkillRecordAST.cs`: no Main; a tool says
/// `using static SkillRecordAST;`.
/// </summary>
static class SkillRecordAST
{
    /// <summary>
    /// A skill embedded in the tool (EmbeddedSkills), written to the harness's skills folder when it is not there yet;
    /// a copy already there is the user's and is never overwritten.
    /// </summary>
    internal sealed record ArshuSkill(string Name, string Text, string HelperName = "", string HelperText = "");

    /// <summary>A skill read from the skills folder: its name and the files its folder holds.</summary>
    internal sealed record FolderSkill(string Name, string[] Files);

    /// <summary>The files the skill folder holds: SKILL.md, and the helper when the skill has one.</summary>
    internal static IEnumerable<(string Name, string Text)> Files(ArshuSkill skill)
    {
        yield return ("SKILL.md", skill.Text);
        if (skill.HelperName.Length > 0) yield return (skill.HelperName, skill.HelperText);
    }
}

/// <summary>
/// ArshuCore.SkillFetch, the csharp side of lean4/ArshuCore/ArshuCore/SkillFetchAST.lean: the address of the skills catalog, `skills.json` at
/// SkillsRemote (also the name of a folder's own catalog). The older `skills` list a launcher downloaded folder skills by is gone (owner
/// 2026-12-15: no backward compatibility); the default skills are the catalog's `default: true` entries (SkillDownloadIO). A core file for
/// `#:include ../ArshuCore/SkillFetchAST.cs`: no Main; a tool says `using static SkillFetchAST;`.
/// </summary>
static class SkillFetchAST
{
    internal static class SkillFetch
    {
        /// <summary>The manifest's name, beside the skill folders at SkillsRemote.</summary>
        public const string ManifestName = "skills.json";

        /// <summary>SkillsRemote without its trailing slashes.</summary>
        public static string Base(string remote) => remote.TrimEnd('/');

        /// <summary>The address of the manifest.</summary>
        public static string ManifestUrl(string remote) => Base(remote) + "/" + ManifestName;
    }
}

/// <summary>
/// ArshuCore.Json, the csharp side of lean4/ArshuCore/ArshuCore/JsonAST.lean: a member of a JSON object. lean4 parses JSON with its own reader
/// and writers (`parse`, `JsonValue.member?`, `jsonString` and the rest); csharp reads with System.Text.Json, so those defs are declared in
/// csharp/ToolsStructure/bclSubstitutes.json and only `Member` is code here. A core file for `#:include ../ArshuCore/JsonAST.cs`: a pure static
/// member, no Main; a tool says `using static JsonAST;`.
/// </summary>
static class JsonAST
{
    /// <summary>A member of a JSON object; an element that is none when the object has none.</summary>
    internal static JsonElement Member(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;
}

/// <summary>
/// ArshuCore.Path, Path.GetDirectoryName of a full path: the csharp side of lean4/ArshuCore/ArshuCore/PathDirectoryAST.lean, ported from the
/// lean4 text. Unlike the BCL's it answers "" (never null) for a path with no separator and keeps the separators the path has. A pure static
/// member, no Main; a tool says `using static PathDirectoryAST;` after `#:include ../ArshuCore/PathDirectoryAST.cs` (beside PathAST.cs).
/// </summary>
static class PathDirectoryAST
{
    /// <summary>The path without its last component (Path.GetDirectoryName of a full path).</summary>
    internal static string DirectoryName(string path)
    {
        int end = path.Length;
        while (end > 0 && !PathAST.IsSep(path[end - 1])) end--;
        string rest = path[..end];
        return rest.Length > 1 && !(PathAST.HasDrive(rest) && rest.Length == 3) ? rest[..^1] : rest;
    }
}

/// <summary>
/// ArshuCore.Path, a rooted path's components with "." and ".." resolved, and the rooted path in canonical form: the csharp side of
/// lean4/ArshuCore/ArshuCore/PathNormalAST.lean, ported from the lean4 text. Pure static members, no Main; a tool says
/// `using static PathNormalAST;` after `#:include ../ArshuCore/PathNormalAST.cs` (beside PathAST.cs).
/// </summary>
static class PathNormalAST
{
    /// <summary>The components of a rooted path with "." and ".." resolved (never above the root).</summary>
    internal static List<string> ResolveComponents(IEnumerable<string> components)
    {
        var kept = new List<string>();
        foreach (string c in components)
        {
            if (c.Length == 0 || c == ".") continue;
            if (c == "..") { if (kept.Count > 0) kept.RemoveAt(kept.Count - 1); continue; }
            kept.Add(c);
        }
        return kept;
    }

    /// <summary>A UNC path (Windows, two leading separators) names its own machine.</summary>
    internal static bool IsUncPath(string path) => PathAST.IsWindows && path.Length >= 2 && PathAST.IsSep(path[0]) && PathAST.IsSep(path[1]);

    /// <summary>A rooted path in canonical form: the root, then the resolved components joined by the separator.</summary>
    internal static string NormalizeRooted(string path)
    {
        bool drive = PathAST.HasDrive(path);
        string root = drive ? path[..2] : "";
        string rest = drive ? path[2..] : path;
        var components = ResolveComponents(rest.Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }));
        bool trailing = path.Length > 0 && PathAST.IsSep(path[^1]) && components.Count > 0;
        // A UNC path (Windows, two leading separators) keeps both of them as its root.
        bool unc = !drive && IsUncPath(path);
        return (unc ? PathAST.Sep : root) + PathAST.Sep + string.Join(PathAST.Sep, components) + (trailing ? PathAST.Sep : "");
    }
}

/// <summary>
/// ArshuCore.Path, Path.GetFullPath(path, basePath): the csharp side of lean4/ArshuCore/ArshuCore/PathFromAST.lean, ported from the lean4 text.
/// A pure static member, no Main; a tool says `using static PathFromAST;` after `#:include ../ArshuCore/PathFromAST.cs` (beside PathNormalAST.cs
/// and PathAST.cs).
/// </summary>
static class PathFromAST
{
    /// <summary>The root a rooted path takes from its base: the drive, or the \server\share of a UNC base.</summary>
    internal static string BaseRootOf(string basePath)
    {
        if (PathAST.HasDrive(basePath)) return basePath[..2];
        if (!PathNormalAST.IsUncPath(basePath)) return "";
        var parts = PathNormalAST.ResolveComponents(basePath.Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }));
        return parts.Count >= 2 ? PathAST.Sep + PathAST.Sep + parts[0] + PathAST.Sep + parts[1] : "";
    }

    /// <summary>Path.GetFullPath(path, basePath): the path made absolute against basePath (an absolute path) and normalised, a trailing
    /// separator kept and a UNC path (Windows) taking no root. Not PathFullAST.FullPath(cwd, path), the one-argument form.</summary>
    internal static string FullPathFrom(string path, string basePath)
    {
        if (PathAST.HasDrive(path)) return PathNormalAST.NormalizeRooted(path);
        if (!PathAST.IsRooted(path)) return PathNormalAST.NormalizeRooted(PathAST.Combine(basePath, path));
        // A UNC path (Windows, two leading separators) already names its machine: it takes no root. Any other rooted path
        // takes its base's root.
        return PathNormalAST.NormalizeRooted((PathNormalAST.IsUncPath(path) ? "" : BaseRootOf(basePath)) + path);
    }
}

/// <summary>
/// ArshuCore.SkillCatalog, the part a tool includes when it only names a skill's kind (ArshuBuildAST's `--skill-manifest`), the csharp side of
/// lean4/ArshuCore/ArshuCore/SkillKindAST.lean: what a skill runs on the user's PC, the word for it, and the file extensions the kinds are told by.
/// The rest of the catalog is SkillCatalogAST.cs (the same partial class). A core file for `#:include ../ArshuCore/SkillKindAST.cs` (after
/// TextAST.cs): no Main; a tool says `using static SkillCatalogAST;`.
/// </summary>
static partial class SkillCatalogAST
{
    internal static partial class SkillCatalog
    {
        /// <summary>What a skill runs on the user's PC. Unknown is every word the catalog does not define: it is never read as markdown.</summary>
        public enum SkillKind { Markdown, Node, Native, Mixed, Unknown }

        /// <summary>The kind a catalog's word names; any other word, and no word, is Unknown.</summary>
        public static SkillKind KindOf(string word) => word switch
        {
            "markdown" => SkillKind.Markdown,
            "node" => SkillKind.Node,
            "native" => SkillKind.Native,
            "mixed" => SkillKind.Mixed,
            _ => SkillKind.Unknown,
        };

        /// <summary>What the page says of a kind: its word, and what it warns of ("" for markdown, which the harness only reads).</summary>
        public static (string Word, string Warning) KindTexts(SkillKind kind) => kind switch
        {
            SkillKind.Markdown => ("markdown", ""),
            SkillKind.Node => ("node", "It ships JavaScript that Node.js runs on this PC."),
            SkillKind.Native => ("native", "It ships a program that runs on this PC."),
            SkillKind.Mixed => ("mixed", "It ships JavaScript and a program that run on this PC."),
            _ => ("unknown kind", "Its kind is not stated: treat it as a program that runs on this PC."),
        };

        /// <summary>The kind's word on the page.</summary>
        public static string KindWord(SkillKind kind) => KindTexts(kind).Word;

        /// <summary>The lower-case extension of a file name, without its dot; "" when the name has none.</summary>
        public static string Extension(string file)
        {
            string[] parts = file.Split(".");
            return parts.Length >= 2 ? TextAST.AsciiLower(parts[^1]) : "";
        }

        /// <summary>A file Node.js runs.</summary>
        public static bool ScriptFile(string file) => Extension(file) is "mjs" or "js" or "cjs";

        /// <summary>A C# script, run by `dotnet run`: a program in the `code` part, so a `node` skill may not carry it.</summary>
        public static bool CSharpFile(string file) => Extension(file) == "cs";
    }
}

/// <summary>
/// ArshuCore.SkillCatalog, the csharp side of lean4/ArshuCore/ArshuCore/SkillCatalogAST.lean: the catalog of skills a launcher shows on its first
/// page (PLAN_SKILLS_DOWNLOAD.md): the `"catalog"` object of a `skills.json` (version 2: pointers only, a description, a kind, how the skill is
/// obtained and links, never the skill's files), the rules each field keeps, the four groups (embedded, folder, local, remote), and the section of the
/// page that lists them (remote, local, folder, embedded). Functions of their arguments only: reading the files and the remote address is each tool's (SkillCatalogIOAST.cs). A core
/// file for `#:include ../ArshuCore/SkillCatalogAST.cs` (after JsonAST.cs, TextAST.cs, SkillCoreAST.cs, SkillRecordAST.cs, SkillFetchAST.cs and
/// CalendarAST.cs): no Main; a tool says `using static SkillCatalogAST;`. lean4's `htmlEncode` is WebUtility.HtmlEncode and `roundTripUtc` is
/// .NET's "o" format here (csharp/ToolsStructure/bclSubstitutes.json); lean4's String.length, take and drop count code points, so the length
/// rules count runes.
/// </summary>
static partial class SkillCatalogAST
{
    internal static partial class SkillCatalog
    {
        /// <summary>How a skill is obtained: a free download from its source, or a mail request (every skill that is not public, free or paid; owner 2026-12-14).</summary>
        public enum SkillAccess { Free, Email }

        /// <summary>What the page warns of for a kind; "" for markdown, which the harness only reads.</summary>
        public static string KindWarning(SkillKind kind) => KindTexts(kind).Warning;

        /// <summary>The access's word in a launch's messages; the page's tag says the cost alone (CostWord).</summary>
        public static string AccessWord(SkillAccess access) => access switch
        {
            SkillAccess.Free => "free",
            _ => "by email",
        };

        /// <summary>The cost a row's tag says: the price, or free when the entry has none. How the skill is obtained is the button's to say
        /// (lean4 skillCatalogCostWord; owner 2026-12-28: cost and action are not mixed).</summary>
        public static string CostWord(string price) => price.Length == 0 ? "free" : price;

        /// <summary>A file the harness only reads.</summary>
        public static bool TextFile(string file) => Extension(file) is "md" or "txt";

        /// <summary>A file that runs as a program on the user's PC (owner 2026-12-15, skills-sim: a skill no catalog describes is told native or mixed by
        /// these): a binary, or a script a shell, Python or .NET runs. Here beside its one reader, KindOfFiles (lean4 skillCatalogProgramFile).</summary>
        public static bool ProgramFile(string path) => Extension(path) is "exe" or "dll" or "so" or "dylib" or "ps1" or "psm1" or "bat" or "cmd" or "sh" or "py" or "cs";

        /// <summary>The kind the names of a skill's files show, by what runs on this PC: every file is text, a page, a script Node.js runs or a program,
        /// and then markdown when nothing runs, node when scripts run, native when programs run and mixed when both do; unknown when a file is none of
        /// these (no file at all is unknown too). The statement on the page for a skill no catalog describes (owner 2026-12-15, skills-sim: its
        /// SKILL.md, page, helper and PowerShell were "unknown kind").</summary>
        public static SkillKind KindOfFiles(IReadOnlyList<string> files)
        {
            bool scripts = files.Any(ScriptFile), programs = files.Any(ProgramFile);
            return files.Count == 0 ? SkillKind.Unknown
                : !files.All(file => SkillManifestAST.SkillManifest.Fits(SkillKind.Node, file) || ProgramFile(file)) ? SkillKind.Unknown
                : scripts && programs ? SkillKind.Mixed
                : programs ? SkillKind.Native
                : scripts ? SkillKind.Node
                : SkillKind.Markdown;
        }

        /// <summary>One skill of a catalog. Source, Request and Price are "" when the entry has none; Source is the address of the skill's OCI manifest.
        /// An older entry's payment is not read: a price is information only.</summary>
        public sealed record CatalogEntry(string Name)
        {
            public string Description { get; init; } = "";
            public SkillKind Kind { get; init; } = SkillKind.Unknown;
            public SkillAccess Access { get; init; } = SkillAccess.Free;
            public bool IsDefault { get; init; }
            public string Source { get; init; } = "";
            public string Request { get; init; } = "";
            public string Price { get; init; } = "";
            public IReadOnlyList<string> Requires { get; init; } = Array.Empty<string>();
            public IReadOnlyList<string> Platforms { get; init; } = Array.Empty<string>();
            public IReadOnlyList<(string Name, string Url)> Links { get; init; } = Array.Empty<(string, string)>();
            /// <summary>The skill this one belongs with: the page shows it under that skill, and Share can pack both (owner 2027-01-02); "" for none.</summary>
            public string PartOf { get; init; } = "";

            /// <summary>Field by field, the lists by their items (lean4's derived BEq).</summary>
            public bool Equals(CatalogEntry? other) =>
                other is not null && Name == other.Name && Description == other.Description && Kind == other.Kind && Access == other.Access && IsDefault == other.IsDefault
                && Source == other.Source && Request == other.Request && Price == other.Price && PartOf == other.PartOf
                && Requires.SequenceEqual(other.Requires) && Platforms.SequenceEqual(other.Platforms) && Links.SequenceEqual(other.Links);

            public override int GetHashCode() => HashCode.Combine(Name, Description, Kind, Access, IsDefault, Source, Request, HashCode.Combine(Price, Requires.Count, Platforms.Count, Links.Count));
        }

        /// <summary>The longest description.</summary>
        public const int DescriptionMax = 300;

        /// <summary>The longest price, requirement or platform word.</summary>
        public const int WordMax = 40;

        private static int CodePoints(string text) => text.EnumerateRunes().Count();

        /// <summary>Text of one line: no control character (per code point).</summary>
        public static bool PlainText(string text) => text.EnumerateRunes().All(rune => 32 <= rune.Value && rune.Value != 127);

        /// <summary>A short word of one line (a price, a requirement, a platform).</summary>
        public static bool Word(string text) => PlainText(text) && CodePoints(text) <= WordMax;

        /// <summary>A character a link may hold: ASCII letters and digits, and - . _ ~ / ? = &amp; % # : + , @ (no quote, no angle bracket, no space).</summary>
        public static bool IsLinkChar(char c) => char.IsAsciiLetterOrDigit(c) || "-._~/?=&%#:+,@".Contains(c);

        /// <summary>A link the page may show: https, then at least one link character and nothing else.</summary>
        public static bool HttpsLink(string text) =>
            text.StartsWith("https://", StringComparison.Ordinal) && text.Length > 8 && text[8..].All(IsLinkChar);

        /// <summary>A character of a mail address's two halves.</summary>
        public static bool IsMailChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+';

        /// <summary>Where an email request goes: `mailto:`, a name, one `@` and a host, and nothing else (no subject, no second address).</summary>
        public static bool Mailto(string text)
        {
            if (!text.StartsWith("mailto:", StringComparison.Ordinal)) return false;
            string address = text[7..];
            int at = address.IndexOf('@');
            string user = at < 0 ? address : address[..at];
            string host = at < 0 ? "" : address[(at + 1)..];
            return user.Length > 0 && host.Length > 0 && user.All(IsMailChar) && host.All(IsMailChar);
        }

        /// <summary>The names a catalog's links may have, in the page's order.</summary>
        public static readonly string[] LinkNames = { "site", "repo", "video", "docs" };

        /// <summary>The rules of an entry, each with the field it is about. A free skill alone may have a Source (a pointer to files that are not public
        /// must not be public) and be a default; an email skill has a Request that is "" (it cannot be requested) or a mailto, and no other entry has
        /// one; only an email skill has a Price.</summary>
        public static List<(string Field, bool Ok)> EntryRules(CatalogEntry entry) => new()
        {
            ("name", SkillCore.IsSkillName(entry.Name)),
            ("description", PlainText(entry.Description) && CodePoints(entry.Description) <= DescriptionMax),
            ("source", entry.Source.Length == 0 || (entry.Access == SkillAccess.Free && SkillCore.ValidSkillsRemote(entry.Source))),
            ("default", !entry.IsDefault || entry.Access == SkillAccess.Free),
            ("request", entry.Access == SkillAccess.Email ? entry.Request.Length == 0 || Mailto(entry.Request) : entry.Request.Length == 0),
            ("price", Word(entry.Price) && (entry.Access == SkillAccess.Email || entry.Price.Length == 0)),
            ("requires", entry.Requires.All(Word)),
            ("platforms", entry.Platforms.All(Word)),
            ("links", entry.Links.All(link => LinkNames.Contains(link.Name) && HttpsLink(link.Url))),
            ("partOf", entry.PartOf.Length == 0 || (SkillCore.IsSkillName(entry.PartOf) && entry.PartOf != entry.Name)),
        };

        /// <summary>The field of the first rule an entry breaks; null when it keeps them all.</summary>
        public static string? EntryProblem(CatalogEntry entry) => EntryRules(entry).Where(rule => !rule.Ok).Select(rule => rule.Field).FirstOrDefault();

        /// <summary>A free entry whose `source` is a local test server, in a catalog read from a local test server (owner 2026-12-13, slice 5): only a
        /// test catalog on this PC points at files on this PC. The published tools never read such a catalog, so for them nothing changes.</summary>
        public static bool LocalSource(string catalogUrl, CatalogEntry entry) =>
            entry.Access == SkillAccess.Free && SkillCore.LocalSkillsRemote(catalogUrl) && SkillCore.LocalSkillsRemote(entry.Source);

        /// <summary>The field of the first rule an entry of the catalog at `catalogUrl` breaks: the rules of EntryProblem, with a local source in a
        /// local catalog (LocalSource) taken as no source.</summary>
        public static string? EntryProblemAt(string catalogUrl, CatalogEntry entry) =>
            EntryProblem(LocalSource(catalogUrl, entry) ? entry with { Source = "" } : entry);

        /// <summary>A source written relative to its catalog (owner 2026-12-15): the plain characters of a skills remote, and steps that are neither
        /// empty nor `.` or `..`, so it names a file under the catalog's folder. An address with a scheme is never relative (`:` is no such character)
        /// (lean4 skillCatalogRelativeSource).</summary>
        public static bool RelativeSource(string source) =>
            source.Length > 0 && source.All(SkillCore.IsRemoteChar) && source.Split('/').All(step => step.Length > 0 && step != "." && step != "..");

        /// <summary>The folder of a catalog's address: the address up to and including its last `/` (lean4 skillCatalogFolderOf).</summary>
        public static string FolderOf(string catalogUrl) => catalogUrl[..(catalogUrl.LastIndexOf('/') + 1)];

        /// <summary>The source an entry of the catalog at `catalogUrl` names: a relative source is read in the catalog's folder when the catalog came
        /// from an https address or a local test server, so one tree serves from any address it is published at; any other source as written
        /// (lean4 skillCatalogSourceAt).</summary>
        public static string SourceAt(string catalogUrl, string source) =>
            RelativeSource(source) && catalogUrl.Length > 0 && (SkillCore.ValidSkillsRemote(catalogUrl) || SkillCore.LocalSkillsRemote(catalogUrl))
                ? FolderOf(catalogUrl) + source
                : source;

        /// <summary>A text member that may be absent: "" then; null when it is there and no string.</summary>
        public static string? Text(JsonElement value, string key)
        {
            var member = JsonAST.Member(value, key);
            return member.ValueKind == JsonValueKind.Undefined ? "" : member.ValueKind == JsonValueKind.String ? member.GetString()! : null;
        }

        /// <summary>A true/false member that may be absent: false then; null when it is there and neither.</summary>
        public static bool? Flag(JsonElement value, string key)
        {
            var member = JsonAST.Member(value, key);
            return member.ValueKind switch
            {
                JsonValueKind.Undefined => false,
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null,
            };
        }

        /// <summary>A list-of-strings member that may be absent: empty then; null when it is there and no array of strings.</summary>
        public static List<string>? Texts(JsonElement value, string key)
        {
            var member = JsonAST.Member(value, key);
            if (member.ValueKind == JsonValueKind.Undefined) return new List<string>();
            if (member.ValueKind != JsonValueKind.Array) return null;
            var items = new List<string>();
            foreach (var item in member.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String) return null;
                items.Add(item.GetString()!);
            }
            return items;
        }

        /// <summary>One named link of a `links` object: none listed when absent; null when it is there and no string.</summary>
        public static List<(string Name, string Url)>? Link(JsonElement links, string name)
        {
            var member = JsonAST.Member(links, name);
            return member.ValueKind == JsonValueKind.Undefined ? new List<(string, string)>()
                : member.ValueKind == JsonValueKind.String ? new List<(string, string)> { (name, member.GetString()!) } : null;
        }

        /// <summary>The links of an entry, in the page's order; a name the catalog does not define is not read. Null when `links` is no object or a link no string.</summary>
        public static List<(string Name, string Url)>? Links(JsonElement value)
        {
            var links = JsonAST.Member(value, "links");
            if (links.ValueKind == JsonValueKind.Undefined) return new List<(string, string)>();
            if (links.ValueKind != JsonValueKind.Object) return null;
            var all = new List<(string Name, string Url)>();
            foreach (string name in LinkNames)
            {
                var link = Link(links, name);
                if (link == null) return null;
                all.AddRange(link);
            }
            return all;
        }

        /// <summary>The access a catalog's word names: "paid" (older catalogs) is read as email. No word means free only when the entry has a source; null otherwise.</summary>
        public static SkillAccess? AccessOf(string word, string source) => word switch
        {
            "free" => SkillAccess.Free,
            "email" => SkillAccess.Email,
            "paid" => SkillAccess.Email,
            "" => source.Length == 0 ? null : SkillAccess.Free,
            _ => null,
        };

        /// <summary>The kind of reason a catalog is refused for.</summary>
        public enum ProblemKind { NotJson, NotObject, Entry, Twice }

        /// <summary>Why a catalog is refused.</summary>
        public sealed record CatalogProblem(ProblemKind Kind, string Name = "", string Field = "")
        {
            public static CatalogProblem NotJson() => new(ProblemKind.NotJson);
            public static CatalogProblem NotObject() => new(ProblemKind.NotObject);
            public static CatalogProblem OfEntry(string name, string field) => new(ProblemKind.Entry, name, field);
            public static CatalogProblem OfTwice(string name) => new(ProblemKind.Twice, name);
        }

        /// <summary>The reason in words, as a launch and the page say it after the catalog's address.</summary>
        public static string ProblemMessage(CatalogProblem problem) => problem.Kind switch
        {
            ProblemKind.NotJson => "it is not JSON",
            ProblemKind.NotObject => "its \"catalog\" is not an object",
            ProblemKind.Entry => $"the entry '{problem.Name}' has a wrong {problem.Field}",
            _ => $"the entry '{problem.Name}' is there twice",
        };

        /// <summary>An entry as written, before its rules are checked; the problem names the field of the wrong JSON kind.</summary>
        public static (CatalogEntry? Entry, CatalogProblem? Problem) Read(string name, JsonElement value)
        {
            string? description = Text(value, "description"), kind = Text(value, "kind"), source = Text(value, "source"), request = Text(value, "request"), price = Text(value, "price");
            var access = Text(value, "access") is { } word ? AccessOf(word, source ?? "") : null;
            bool? isDefault = Flag(value, "default");
            var requires = Texts(value, "requires");
            var platforms = Texts(value, "platforms");
            var links = Links(value);
            string? partOf = Text(value, "partOf");
            // The first field of the wrong JSON kind, in the order the entry lists them.
            var fields = new (string Name, object? Value)[]
            {
                ("description", description), ("kind", kind), ("source", source), ("access", access), ("default", isDefault),
                ("request", request), ("price", price), ("requires", requires), ("platforms", platforms), ("links", links),
                ("partOf", partOf),
            };
            if (fields.FirstOrDefault(f => f.Value == null).Name is { } wrong) return (null, CatalogProblem.OfEntry(name, wrong));
            return (new CatalogEntry(name)
            {
                Description = description!, Kind = KindOf(kind!), Access = access!.Value, IsDefault = isDefault!.Value, Source = source!, Request = request!,
                Price = price!, Requires = requires!, Platforms = platforms!, Links = links!, PartOf = partOf!,
            }, null);
        }

        /// <summary>One entry of the catalog at `catalogUrl` (a file's path for a file), read, its source taken at the catalog's address (SourceAt),
        /// and checked; the problem names the field it is refused for.</summary>
        public static (CatalogEntry? Entry, CatalogProblem? Problem) Entry(string catalogUrl, string name, JsonElement value)
        {
            var (read, problem) = Read(name, value);
            if (problem != null) return (null, problem);
            var entry = read! with { Source = SourceAt(catalogUrl, read!.Source) };
            string? field = EntryProblemAt(catalogUrl, entry);
            return field != null ? (null, CatalogProblem.OfEntry(name, field)) : (entry, null);
        }

        /// <summary>The first name a list of entries has twice; null when none.</summary>
        public static string? Twice(IReadOnlyList<CatalogEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
                for (int j = i + 1; j < entries.Count; j++)
                    if (entries[j].Name == entries[i].Name) return entries[i].Name;
            return null;
        }

        /// <summary>Reads every string of a parsed document once: lean4's reader refuses an escape that is half a surrogate pair, while
        /// JsonDocument.Parse takes it and fails only when the string is read (InvalidOperationException, which Parse answers as not JSON).</summary>
        private static void ReadStrings(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String) _ = element.GetString();
            else if (element.ValueKind == JsonValueKind.Array) foreach (var item in element.EnumerateArray()) ReadStrings(item);
            else if (element.ValueKind == JsonValueKind.Object) foreach (var property in element.EnumerateObject()) { _ = property.Name; ReadStrings(property.Value); }
        }

        /// <summary>The entries of a catalog, {"catalog": {"&lt;name&gt;": {...}}}, in its order. A text with no `catalog` lists nothing (an old
        /// `skills.json` has only its `skills` map); a catalog is taken whole or not at all, so one wrong entry refuses it with the entry's name and field.
        /// `catalogUrl` is where it was read (a file's path for a file, never a local test address): a local test catalog may point at local sources (EntryProblemAt).</summary>
        public static (List<CatalogEntry>? Entries, CatalogProblem? Problem) Parse(string catalogUrl, string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                ReadStrings(doc.RootElement);
                var catalog = JsonAST.Member(doc.RootElement, "catalog");
                if (catalog.ValueKind == JsonValueKind.Undefined) return (new List<CatalogEntry>(), null);
                if (catalog.ValueKind != JsonValueKind.Object) return (null, CatalogProblem.NotObject());
                var entries = new List<CatalogEntry>();
                foreach (var member in catalog.EnumerateObject())
                {
                    var (entry, problem) = Entry(catalogUrl, member.Name, member.Value);
                    if (problem != null) return (null, problem);
                    entries.Add(entry!);
                }
                string? twice = Twice(entries);
                return twice != null ? (null, CatalogProblem.OfTwice(twice)) : (entries, null);
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException)
            {
                return (null, CatalogProblem.NotJson());
            }
        }

        /// <summary>A description cut to the longest the page shows, control characters dropped.</summary>
        public static string Short(string text)
        {
            var plain = text.EnumerateRunes().Where(rune => 32 <= rune.Value && rune.Value != 127).ToList();
            if (plain.Count <= DescriptionMax) return string.Concat(plain.Select(rune => rune.ToString()));
            return string.Concat(plain.Take(DescriptionMax - 3).Select(rune => rune.ToString())) + "...";
        }

        /// <summary>The lines of a SKILL.md's frontmatter: those between a first line `---` and the next one; none when the text does not start with one.</summary>
        public static List<string> Frontmatter(string text)
        {
            var lines = text.Split("\n").Select(TextAST.AsciiTrim).ToList();
            return lines.Count > 0 && lines[0] == "---" ? lines.Skip(1).TakeWhile(line => line != "---").ToList() : new List<string>();
        }

        /// <summary>The `description:` of a SKILL.md's frontmatter, as written on its line; "" when it has none.</summary>
        public static string DescriptionOf(string text)
        {
            string? line = Frontmatter(text).FirstOrDefault(l => l.StartsWith("description:", StringComparison.Ordinal));
            return line == null ? "" : TextAST.AsciiTrim(line["description:".Length..]);
        }

        /// <summary>The `part-of:` of a SKILL.md's frontmatter, the skill `name` belongs with; "" when it has none, or names no other skill.</summary>
        public static string PartOfText(string name, string text)
        {
            string? line = Frontmatter(text).FirstOrDefault(l => l.StartsWith("part-of:", StringComparison.Ordinal));
            if (line == null) return "";
            string word = TextAST.AsciiTrim(line["part-of:".Length..]);
            return SkillCore.IsSkillName(word) && word != name ? word : "";
        }

        /// <summary>The files of a skill's folder that are the skill's: a name that starts with a dot is the launcher's own (its install record, a copy's
        /// record), never the skill's.</summary>
        public static List<string> SkillFiles(IReadOnlyList<string> files) => files.Where(file => !file.StartsWith(".", StringComparison.Ordinal)).ToList();

        /// <summary>The entry of a skill no catalog describes: its description from its SKILL.md, its kind from the names of its files.</summary>
        public static CatalogEntry OfFiles(string name, string skillText, IReadOnlyList<string> files) =>
            new(name) { Description = Short(DescriptionOf(skillText)), Kind = KindOfFiles(files), PartOf = PartOfText(name, skillText) };

        /// <summary>The entry of a skill the tool carries.</summary>
        public static CatalogEntry OfEmbedded(ArshuSkill skill) => OfFiles(skill.Name, skill.Text, SkillRecordAST.Files(skill).Select(file => file.Name).ToList());


        /// <summary>A skill found on this PC besides the embedded ones: named in Skills of the defaults file or found in the skills folder. Present: its
        /// SKILL.md is there; SkillText its text and Files the names of the files beside it (both empty when it is not). InFolder: its SKILL.md is in the
        /// skills folder, so `--remove-skill` can delete it; Origin the address its install record names ("" when it has no record: the user's own).</summary>
        public sealed record LocalSkill(string Name, bool Present, string SkillText, IReadOnlyList<string> Files, bool InFolder, string Origin);

        /// <summary>A row of the page: a skill in one group. Usable: a launch can start on it now. Origin (an Installed row): where it came from, as the
        /// page says it; "" for the other groups. Removable: `--remove-skill` is offered. Update: an update is published (a Remote row of an installed skill).</summary>
        /// <remarks>`Note`: the row's notes (the shadow notes, owner 2026-12-15), shown on a line of their own after the description; "" for none.
        /// `Held`: a Remote row of a skill already on this PC, tagged installed or auto-installed and offering nothing to install (owner 2027-01-02).</remarks>
        public sealed record SkillRow(CatalogEntry Entry, bool Usable, string Origin, bool Removable, bool Update, string Note = "", bool Held = false);

        /// <summary>A row of a group that has no origin, no removal and no update: embedded, local and remote rows of a skill not installed (lean4 skillCatalogPlainRow).</summary>
        public static SkillRow PlainRow(CatalogEntry entry, bool usable) => new(entry, usable, "", false, false);

        /// <summary>The embedded group: the skills the tool carries, always usable.</summary>
        public static List<SkillRow> EmbeddedRows(IReadOnlyList<ArshuSkill> embedded) => embedded.Select(skill => PlainRow(OfEmbedded(skill), true)).ToList();

        /// <summary>The Skills the defaults name, those the tool knows (`known`, null when the defaults cannot be read): none then (lean4 skillCatalogKnownOf;
        /// defaults that cannot be read are no error hidden here: the launch reports and refuses them).</summary>
        public static List<(string Name, string Path)> KnownOf(List<(string Name, string Path)>? known) => known is { } named ? named : new List<(string Name, string Path)>();

        /// <summary>The skills found on this PC besides the embedded ones, each with the path of its SKILL.md: those the defaults name (`known`, a
        /// path being read from the working folder), then the tool's folder skills that the skills folder holds (`held`).</summary>
        public static List<(string Name, string Path)> Found(IEnumerable<(string Name, string Path)> known, string workspaceDir, string skillsFolder, IEnumerable<string> held) =>
            known.Select(skill => (skill.Name, PathFromAST.FullPathFrom(skill.Path, workspaceDir)))
                .Concat(held.Select(name => (name, PathCombineAllAST.CombineAll(skillsFolder, name, "SKILL.md")))).ToList();

        /// <summary>Whether the skill folder `a` comes before or is the folder `b` in the list of installed skills (name order) (lean4 skillCatalogNameBefore).</summary>
        public static bool NameBefore(string a, string b) => string.CompareOrdinal(a, b) <= 0;

        /// <summary>A folder of the skills folder as an installed skill: its name and the path of its SKILL.md when the name is a skill's name and the file is there (lean4 skillCatalogFoundSkill).</summary>
        public static (string Name, string Path)? FoundSkill(bool isSkillName, bool fileThere, string name, string file) =>
            isSkillName && fileThere ? (name, file) : null;

        /// <summary>The kind the catalog gives the skill `name`: null when the catalog has no entry of that name (lean4 skillCatalogEntryKind).</summary>
        public static SkillKind? EntryKind(IReadOnlyList<CatalogEntry> entries, string name) =>
            entries.FirstOrDefault(e => e.Name == name) is { } entry ? entry.Kind : null;

        /// <summary>Whether the manifest read now differs from the one the install record holds (its SHA-256 text differs), so the record is rewritten (lean4 skillCatalogRecordStale).</summary>
        public static bool RecordStale(string manifestHex, string digest) => manifestHex != digest;

        /// <summary>Whether a found skill's SKILL.md is the one in the skills folder (where `--remove-skill` deletes).</summary>
        public static bool InFolder(string skillsFolder, string name, string path) => path == PathCombineAllAST.CombineAll(skillsFolder, name, "SKILL.md");

        /// <summary>Where an installed skill came from: the source its install record names, "" when it has no record, and the problem in parentheses when its
        /// record cannot be read (the row then says why, not that the user added the skill).</summary>
        public static string OriginOf(string? record)
        {
            if (record == null) return "";
            var (installed, problem) = SkillOci.RecordRead(record);
            return installed != null ? installed.Source : $"({SkillOci.RecordProblemMessage(SkillOci.RecordName, problem!.Value)})";
        }

        /// <summary>The names of the skills an update note is about: a note with a command (`--update-skill &lt;name&gt;`); the launcher's own file has none.</summary>
        public static List<string> UpdateNames(IEnumerable<UpdateNote> notes) => notes.Where(note => note.Command.Length > 0).Select(note => note.What).ToList();

        /// <summary>What an Installed row says of its origin: the catalog address, or that the user added it.</summary>
        public static string OriginWord(string origin) => origin.Length == 0 ? "added by you" : origin;

        /// <summary>The local group: the entries of the folder's own `skills.json` catalog alone, in its order, each usable when the skill is found in
        /// the folder (owner 2026-12-10). A folder without one lists none.</summary>
        public static List<SkillRow> LocalRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<LocalSkill> found) =>
            catalog.Select(entry => PlainRow(entry, found.Any(skill => skill.Name == entry.Name && skill.Present))).ToList();

        /// <summary>The installed group (was Folder Skills): the skills found in the folder (the Skills of the defaults file and the skills folder) that
        /// the folder's `skills.json` does not list, in the order found (owner 2026-12-10: no skill is shown twice). Each says where it came from;
        /// `--remove-skill` is offered for a skill in the skills folder that is not a default (`defaults`: the names a launch downloads again). A skill
        /// whose file is missing is listed as not usable, never hidden. Its kind is what its files show, the launcher's own files (a name that starts
        /// with a dot: the install record `.skill-manifest.json`, a copy's `.arshu-written.json`) left out; a default is marked so (owner 2026-12-14).</summary>
        public static List<SkillRow> InstalledRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<string> defaults, IReadOnlyList<LocalSkill> found) =>
            found.Where(skill => !catalog.Any(entry => entry.Name == skill.Name))
                .Select(skill => new SkillRow(OfFiles(skill.Name, skill.SkillText, SkillFiles(skill.Files)) with { IsDefault = defaults.Contains(skill.Name) },
                    skill.Present, OriginWord(skill.Origin), skill.InFolder && !defaults.Contains(skill.Name), false)).ToList();

        /// <summary>An installed row with the kind the remote catalog states for the skill, when it names the skill: a download checked the package's kind
        /// against it, and the names of the files beside a SKILL.md cannot show it (a folder is no file; owner 2026-12-14). Otherwise unchanged.</summary>
        public static SkillRow WithCatalogKind(IReadOnlyList<CatalogEntry> catalog, SkillRow row) =>
            catalog.FirstOrDefault(entry => entry.Name == row.Entry.Name) is { } entry ? row with { Entry = row.Entry with { Kind = entry.Kind } } : row;

        /// <summary>An installed row with the price the remote catalog states for the skill, when it names the skill: a skill received by mail keeps its
        /// cost once installed (lean4 skillCatalogWithCatalogPrice). Otherwise unchanged.</summary>
        public static SkillRow WithCatalogPrice(IReadOnlyList<CatalogEntry> catalog, SkillRow row) =>
            catalog.FirstOrDefault(entry => entry.Name == row.Entry.Name) is { } entry ? row with { Entry = row.Entry with { Price = entry.Price } } : row;

        /// <summary>An installed row with the manifest address of the remote catalog's free entry of its name, when there is one: an installed skill whose
        /// SKILL.md is missing is installed again from there (Reinstall, owner 2026-12-15). Otherwise unchanged (lean4 skillCatalogWithCatalogSource).</summary>
        public static SkillRow WithCatalogSource(IReadOnlyList<CatalogEntry> catalog, SkillRow row) =>
            catalog.FirstOrDefault(entry => entry.Name == row.Entry.Name && entry.Access == SkillAccess.Free) is { } entry ? row with { Entry = row.Entry with { Source = entry.Source } } : row;

        /// <summary>What the installed group says under its heading.</summary>
        public const string InstalledNote = "On this PC and ready to use.";

        /// <summary>What the local group says under its heading: why the folder's `skills.json` is not used, else where its rows come from.</summary>
        public static string LocalNote(string problem) =>
            problem.Length != 0 ? problem : "Listed in this folder's skills.json.";

        /// <summary>The remote group: every entry of the catalog in its order. One already on this PC (`usable`: the names a launch can start on) is
        /// marked held, and tagged "update available" when an update is published for it (`updates`; owner 2027-01-02).</summary>
        public static List<SkillRow> RemoteRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<string> usable, IReadOnlyList<string> updates) =>
            catalog.Select(entry => new SkillRow(entry, usable.Contains(entry.Name), "", false, usable.Contains(entry.Name) && updates.Contains(entry.Name),
                Held: usable.Contains(entry.Name))).ToList();

        /// <summary>The names a launch can start on now: the embedded skills and the skills found on this PC whose file is there.</summary>
        public static List<string> Usable(IReadOnlyList<ArshuSkill> embedded, IReadOnlyList<LocalSkill> found) =>
            embedded.Select(skill => skill.Name).Concat(found.Where(skill => skill.Present).Select(skill => skill.Name)).ToList();

        /// <summary>The second address of the default catalog, tried when the first does not answer (owner decision 9: GitHub first).</summary>
        public const string SiteUrl = "https://launcher.arshucs.com/skills/skills.json";

        /// <summary>A catalog address a test may name: a local http address on 127.0.0.1 with a port, of link characters only.</summary>
        public static bool LocalUrl(string text) =>
            text.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) && text.Length > 17 && text[17..].All(IsLinkChar);

        /// <summary>The addresses the remote catalog is read from, in order. `named` is the value of ARSHU_SKILLS_CATALOG: `off` reads none, an https
        /// address or a 127.0.0.1 one is the only address, and any other value is not used. With no name: none when SkillsRemote is empty, the manifest
        /// beside the skills at SkillsRemote, and after it the launcher's site while SkillsRemote is the built-in one.</summary>
        public static List<string> Urls(string named, string remote, string builtInRemote) =>
            named == "off" ? new List<string>()
            : HttpsLink(named) || LocalUrl(named) ? new List<string> { named }
            : remote.Length == 0 ? new List<string>()
            : remote == builtInRemote ? new List<string> { SkillFetch.ManifestUrl(remote), SiteUrl }
            : new List<string> { SkillFetch.ManifestUrl(remote) };

        /// <summary>How long a read catalog is used without asking again, in 100 ns ticks: 24 hours. A launch asks the remote address at most once in
        /// that time, so it does not wait on the network every time.</summary>
        public const long CacheTicks = 24L * 3600 * 10000000;

        /// <summary>How long an address that did not answer is left alone, in 100 ns ticks: one hour.</summary>
        public const long RetryTicks = 3600L * 10000000;

        /// <summary>What the cache file holds: when the address was last asked and when it last answered with a catalog (ticks; Read 0: never), the
        /// address, and the catalog as it was read ("" when never).</summary>
        public sealed record CatalogCache(long Asked, long Read, string Url, string Text);

        /// <summary>The cache file's text: the two times and the address on a line each, then the catalog as it was read.</summary>
        public static string CacheText(CatalogCache cache) => string.Create(CultureInfo.InvariantCulture, $"{cache.Asked}\n{cache.Read}\n{cache.Url}\n{cache.Text}");

        /// <summary>ASCII digits of any length as a number (lean4's digitsNat?, long.Parse here); null when the text is no digits or too long for a long.</summary>
        private static long? DigitsNat(string source) =>
            source.Length > 0 && source.All(char.IsAsciiDigit) && long.TryParse(source, NumberStyles.None, CultureInfo.InvariantCulture, out long value) ? value : null;

        /// <summary>What a cache file holds; null when it is no cache file.</summary>
        public static CatalogCache? CacheRead(string text)
        {
            string[] parts = text.Split("\n");
            if (parts.Length < 3) return null;
            long? asked = DigitsNat(parts[0]);
            long? read = DigitsNat(parts[1]);
            return asked is { } a && read is { } r ? new CatalogCache(a, r, parts[2], string.Join("\n", parts.Skip(3))) : null;
        }

        /// <summary>Whether a cache stands in for asking now: its address is one asked now, and it was asked less than a day ago when it answered
        /// then, less than an hour ago when it did not.</summary>
        public static bool CacheUsed(long now, IReadOnlyList<string> urls, CatalogCache cache) =>
            cache.Asked <= now && now - cache.Asked < (cache.Asked == cache.Read ? CacheTicks : RetryTicks) && urls.Contains(cache.Url);

        /// <summary>The kind of thing the page says of the remote catalog under its heading.</summary>
        public enum RemoteKind { Off, Read, Old, Unread, Refused }

        /// <summary>What the page says of the remote catalog under its heading.</summary>
        public sealed record RemoteState(RemoteKind Kind, string Url = "", string Date = "", string Why = "")
        {
            public static RemoteState Off() => new(RemoteKind.Off);
            public static RemoteState OfRead(string url, string date) => new(RemoteKind.Read, url, date);
            public static RemoteState OfOld(string url, string date, string why) => new(RemoteKind.Old, url, date, why);
            public static RemoteState OfUnread(string url, string why) => new(RemoteKind.Unread, url, "", why);
            public static RemoteState OfRefused(string url, string why) => new(RemoteKind.Refused, url, "", why);
        }

        /// <summary>The sentence of a remote state.</summary>
        public static string RemoteText(RemoteState state) => state.Kind switch
        {
            RemoteKind.Off => "The remote catalog is not read: SkillsRemote is \"\" (set in the defaults file or by --skillsremote, which turns the built-in catalog off), or ARSHU_SKILLS_CATALOG is off.",
            RemoteKind.Read => $"Skills you can add. Source: {state.Url} ({state.Date}).",
            RemoteKind.Old => $"The remote catalog could not be read now ({state.Why}): this is the list read from {state.Url} on {state.Date}.",
            RemoteKind.Unread => $"The remote catalog could not be read: {state.Url} ({state.Why}).",
            _ => $"The remote catalog at {state.Url} is not used: {state.Why}.",
        };

        /// <summary>Why the value of ARSHU_SKILLS_CATALOG is not used; null when it is empty, `off` or an address that may be read.</summary>
        public static string? NamedProblem(string named) =>
            named.Length == 0 || named == "off" || HttpsLink(named) || LocalUrl(named) ? null
            : $"ARSHU_SKILLS_CATALOG '{named}' is neither off, an https address nor an http://127.0.0.1:<port>/ address: it is not used.";

        /// <summary>Whether the remote address is asked now: there is one, and no cache that stands in for it.</summary>
        public static bool Asks(long now, CatalogCache? cache, IReadOnlyList<string> urls) =>
            urls.Count > 0 && !(cache != null && CacheUsed(now, urls, cache));

        /// <summary>Whether an answer is a catalog: only such an answer is kept.</summary>
        public static bool Keeps((string Url, string Text)? answer) => answer is { } a && Parse(a.Url, a.Text).Problem == null;

        /// <summary>The cache file when the address did not answer with a catalog at `now`: what was read before for these addresses with the new time of
        /// asking, and with nothing read before, the first address with nothing read.</summary>
        public static CatalogCache CacheKept(long now, CatalogCache? cache, IReadOnlyList<string> urls) =>
            cache != null && urls.Contains(cache.Url) ? cache with { Asked = now } : new CatalogCache(now, 0, urls.Count > 0 ? urls[0] : "", "");

        /// <summary>The cache file after the address was asked at `now`: the answer when it is a catalog, else what was kept (CacheKept).</summary>
        public static CatalogCache CacheAfter(long now, (string Url, string Text)? answer, CatalogCache? cache, IReadOnlyList<string> urls) =>
            answer is { } a && Keeps(answer) ? new CatalogCache(now, now, a.Url, a.Text) : CacheKept(now, cache, urls);

        /// <summary>lean4's roundTripUtc: DateTime.UtcNow.ToString("o") of a time in 100 ns ticks since 1970-01-01 UTC.</summary>
        private static string RoundTripUtc(long ticks) => new DateTime(DateTime.UnixEpoch.Ticks + ticks, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture);

        /// <summary>Why nothing newer was read: the reason given now, else when the address was last asked without an answer.</summary>
        public static string Why(string why, CatalogCache cache) => why.Length == 0 ? $"no answer when asked on {RoundTripUtc(cache.Asked)}" : why;

        /// <summary>The remote group from the cache: read on its date when the address answered the last time it was asked, the old list with the reason
        /// when it did not, and nothing but the reason when no catalog was ever read.</summary>
        public static (RemoteState State, List<CatalogEntry> Entries) FromCache(string why, CatalogCache cache)
        {
            var (entries, problem) = Parse(cache.Url, cache.Text);
            if (problem != null || cache.Read == 0) return (RemoteState.OfUnread(cache.Url, Why(why, cache)), new List<CatalogEntry>());
            if (cache.Asked == cache.Read) return (RemoteState.OfRead(cache.Url, RoundTripUtc(cache.Read)), entries!);
            return (RemoteState.OfOld(cache.Url, RoundTripUtc(cache.Read), Why(why, cache)), entries!);
        }

        /// <summary>What the remote group shows: its state and the catalog's entries. `answer` is the address that answered
        /// now with its text (null: none was asked, or none answered, with `why`), `cache` what the cache file holds. An answer that is no catalog is
        /// said, not replaced by the cache; with no answer the cache for these addresses is shown, and with neither the first address and why.</summary>
        public static (RemoteState State, List<CatalogEntry> Entries) RemoteOf(
            long now, (string Url, string Text)? answer, string why, CatalogCache? cache, IReadOnlyList<string> urls)
        {
            if (urls.Count == 0) return (RemoteState.Off(), new List<CatalogEntry>());
            if (answer is { } a)
            {
                var (entries, problem) = Parse(a.Url, a.Text);
                return problem != null
                    ? (RemoteState.OfRefused(a.Url, ProblemMessage(problem)), new List<CatalogEntry>())
                    : (RemoteState.OfRead(a.Url, RoundTripUtc(now)), entries!);
            }
            return cache != null && urls.Contains(cache.Url)
                ? FromCache(why, cache)
                : (RemoteState.OfUnread(urls[0], why), new List<CatalogEntry>());
        }

        /// <summary>The folder's own catalog (`text`: the content of its `skills.json`, null when it has none): its entries, and why it is not used ("" when
        /// it is, or there is none).</summary>
        public static (List<CatalogEntry> Entries, string Why) LocalOf(string file, string? text)
        {
            if (text == null) return (new List<CatalogEntry>(), "");
            var (entries, problem) = Parse(file, text);
            return problem == null ? (entries!, "") : (new List<CatalogEntry>(), $"{file} is not used: {ProblemMessage(problem)}.");
        }

        /// <summary>The subject of a request mail.</summary>
        public static string RequestSubject(CatalogEntry entry) => $"Skill request: {entry.Name}";

        /// <summary>The body of a request mail: the skill, its price when there is one, and the launcher's facts, a line each.</summary>
        public static string RequestBody(CatalogEntry entry, IReadOnlyList<(string Name, string Value)> facts) =>
            $"Skill: {entry.Name}\n" + (entry.Price.Length == 0 ? "" : $"Price: {entry.Price}\n") + string.Concat(facts.Select(fact => $"{fact.Name}: {fact.Value}\n"));

        /// <summary>The mail a request for a skill opens: the catalog's address, the subject and the body (the skill, its price, the launcher's facts)
        /// percent-encoded as the Feedback mail is.</summary>
        public static string RequestLink(CatalogEntry entry, IReadOnlyList<(string Name, string Value)> facts) =>
            entry.Request + "?subject=" + FeedbackAST.Feedback.Percent(RequestSubject(entry)) + "&body=" + FeedbackAST.Feedback.Percent(RequestBody(entry, facts));

        /// <summary>What an email row says its link does; the cost is the row's tag (CostWord).</summary>
        public const string AskText = "Ask for it by email";

        /// <summary>A link of the page that opens in a new tab, so the first page stays in its own.</summary>
        public static string Anchor(string url, string label) =>
            $"<a href=\"{WebUtility.HtmlEncode(url)}\" target=\"_blank\" rel=\"noopener\">{WebUtility.HtmlEncode(label)}</a>";

        /// <summary>A link of the page drawn as a button, which opens in a new tab.</summary>
        public static string ButtonLink(string url, string label) =>
            $"<a class=\"act\" href=\"{WebUtility.HtmlEncode(url)}\" target=\"_blank\" rel=\"noopener\">{WebUtility.HtmlEncode(label)}</a>";

        /// <summary>The skill that sends the launcher's log with the feedback mail.</summary>
        public const string FeedbackSkill = "arshu-feedback";

        /// <summary>The Feedback section at the top of the skills (owner 2026-12-13; it was on the arshu-feedback row): the "Send feedback" button, a
        /// short mail without the log, how the arshu-feedback skill sends the log with it, and under Details the command that starts on that skill. ""
        /// when there is no link.</summary>
        public static string FeedbackHtml(string launch, string feedbackLink) =>
            feedbackLink.Length == 0 ? ""
            : "  <h2>Feedback</h2>\n  <div class=\"get\">" + ButtonLink(feedbackLink, "Send feedback") +
                $"<span>Opens a short mail to the launcher's author. To add the launcher's log, tell the assistant: <code>load {FeedbackSkill}</code></span></div>\n" +
                $"  <details class=\"more\"><summary>Details</summary><div>Start on it: <code>{WebUtility.HtmlEncode(launch)} --skill {FeedbackSkill}</code></div></details>\n";

        /// <summary>What an installed default skill's row says on a line of its own: the launch installed it and keeps it current (owner 2026-12-14).</summary>
        public const string DefaultText =
            "Added automatically and kept up to date at each start.";

        /// <summary>Whether a row is a default skill the launch installed: a default with an origin (an installed row).</summary>
        public static bool AutoInstalled(SkillRow row) => row.Entry.IsDefault && (row.Origin.Length != 0 || row.Held);

        // ---- Install from the page (owner 2026-12-14, skills-sim B1) ----
        // The Install button of a free row opens the page itself with `?install=<name>`. The launcher of the session reads the browser's tab
        // list (DevTools /json/list), sees the request, and writes its answer into the page: the console's question with an Install link that
        // carries a code only the page holds (`&confirm=<code>`), or why the skill cannot be installed. The script of the page asks for the answer (desk-answer.js,
        // beside the page) until the one for its request is there (lean4 SkillCatalogAST).

        /// <summary>The query word of a page request: `?install=&lt;name&gt;`.</summary>
        public const string InstallWord = "install";

        /// <summary>The query word of a page request to remove an installed skill: `?remove=&lt;name&gt;` (owner 2026-12-15, skills-sim B3).</summary>
        public const string RemoveWord = "remove";

        /// <summary>The query word of a page request to export a skill as a zip: `?export=&lt;name&gt;` (a skill of the skills folder; owner 2026-12-22).</summary>
        public const string ExportWord = "export";

        /// <summary>The query word of a page request to import a zip: `?import=&lt;hex of its path's UTF-8&gt;` (the words of a request are lower-case letters,
        /// digits and hyphens, so a path travels as hex), with `&amp;pin=&lt;SHA-256 the sender gave&gt;` when there is one.</summary>
        public const string ImportWord = "import";

        /// <summary>The query word of a request for the zips of a folder.</summary>
        public const string ListWord = "list";

        /// <summary>The query word of a request that picks a folder in the system's dialog.</summary>
        public const string ChooseWord = "choose";

        /// <summary>The query words of the sources' requests: select one, add one, remove one.</summary>
        public const string SourceWord = "source";
        public const string AddSourceWord = "addsource";
        public const string DropSourceWord = "delsource";

        /// <summary>Whether a request's verb is one of the sources' (lean4 skillCatalogSourceVerb).</summary>
        public static bool SourceVerb(string verb) => verb == SourceWord || verb == AddSourceWord || verb == DropSourceWord;

        /// <summary>The query word of an export's folder.</summary>
        public const string ToWord = "to";

        /// <summary>The query word of the time of a zip request's click.</summary>
        public const string StampWord = "at";

        /// <summary>The query word of the SHA-256 the sender gave for a zip to import.</summary>
        public const string PinWord = "pin";

        /// <summary>The query word of the answer to the page's question: `&amp;confirm=&lt;code&gt;`.</summary>
        public const string ConfirmWord = "confirm";

        /// <summary>The link of a free row's Install button: the page itself with the request.</summary>
        public static string InstallHref(string name) => $"?{InstallWord}={name}";

        /// <summary>The link of the question's Install button: the request with the code the launcher wrote into the page.</summary>
        public static string ConfirmHref(string name, string code) => $"{InstallHref(name)}&{ConfirmWord}={code}";

        /// <summary>The Install button of a free row.</summary>
        public static string InstallButton(string name) => $"<a class=\"act\" href=\"{WebUtility.HtmlEncode(InstallHref(name))}\">Install</a>";

        /// <summary>The Reinstall button of an installed row whose SKILL.md is missing: the same request as Install (owner 2026-12-15).</summary>
        public static string ReinstallButton(string name) => $"<a class=\"act\" href=\"{WebUtility.HtmlEncode(InstallHref(name))}\">Reinstall</a>";

        /// <summary>The link of an installed row's Uninstall button: the page itself with the removal request.</summary>
        public static string RemoveHref(string name) => $"?{RemoveWord}={name}";

        /// <summary>The link of the removal question's Uninstall button: the request with the code the launcher wrote into the page.</summary>
        public static string RemoveConfirmHref(string name, string code) => $"{RemoveHref(name)}&{ConfirmWord}={code}";

        /// <summary>The Uninstall button of an installed row that can be removed (owner 2026-12-15): once removed, the skill is offered in Remote again.</summary>
        public static string UninstallButton(string name) => $"<a class=\"act quiet\" href=\"{WebUtility.HtmlEncode(RemoveHref(name))}\">Uninstall</a>";

        /// <summary>The query word of the Load button's request.</summary>
        public const string LoadWord = "load";

        /// <summary>The Load button of a usable skill (owner 2026-12-29): the launcher types the skill's load command into the session's terminal.</summary>
        public static string LoadButton(string name) => $"<a class=\"act\" data-load=\"{WebUtility.HtmlEncode(name)}\" href=\"{WebUtility.HtmlEncode($"?{LoadWord}={name}")}\">Load</a>";

        /// <summary>What a row offers, as buttons and one short sentence: an update's command; for a Remote row of a skill on this PC only that it is
        /// there; the words that load a usable skill, with Uninstall when it
        /// can be removed; Reinstall for a skill whose files are missing; a default download that the next start adds; Install for a free skill; the
        /// request mail of an email skill, or that it cannot be requested. The commands are the row's Details (How).</summary>
        public static string Offer(string launch, IReadOnlyList<(string Name, string Value)> facts, SkillRow row)
        {
            var entry = row.Entry;
            if (row.Update)
                return $"<span>An update is ready. Run <code>{WebUtility.HtmlEncode(launch)} --update-skill {WebUtility.HtmlEncode(entry.Name)}</code></span>";
            if (row.Held) return "<span>Already on this PC.</span>";
            if (row.Usable)
                return $"<span>Ready. Tell the assistant: <code>load {WebUtility.HtmlEncode(entry.Name)}</code></span>" + LoadButton(entry.Name) + (row.Removable ? UninstallButton(entry.Name) : "");
            switch (entry.Access)
            {
                case SkillAccess.Email:
                    return entry.Request.Length == 0 ? "<span>Not installed. It cannot be requested (no request address).</span>"
                        : ButtonLink(RequestLink(entry, facts), AskText);
                default:
                    return row.Origin.Length != 0 && entry.Source.Length != 0 ? ReinstallButton(entry.Name) + "<span>Its files are missing.</span>"
                        : entry.IsDefault ? "<span>Not installed. The next start adds it.</span>"
                        : entry.Source.Length == 0 ? "<span>Not available: its SKILL.md is not on this PC.</span>"
                        : InstallButton(entry.Name);
            }
        }

        /// <summary>The commands of a row, a line each, for its Details: how a usable skill is started on and removed, the other ways to install a free
        /// skill, and where a free skill's files come from. None for an update (its command is the offer) and for a skill that cannot be installed.</summary>
        public static List<string> How(string launch, SkillRow row)
        {
            var entry = row.Entry;
            var lines = new List<string>();
            if (row.Update) return lines;
            if (row.Usable)
            {
                lines.Add($"Start on it: <code>{WebUtility.HtmlEncode(launch)} --skill {WebUtility.HtmlEncode(entry.Name)}</code>");
                if (row.Removable) lines.Add($"Remove it: <code>{WebUtility.HtmlEncode(launch)} --remove-skill {WebUtility.HtmlEncode(entry.Name)}</code>");
                return lines;
            }
            if (entry.Access != SkillAccess.Free || entry.Source.Length == 0) return lines;
            if (row.Origin.Length == 0 && !entry.IsDefault)
                lines.Add($"Or tell the assistant <code>install {WebUtility.HtmlEncode(entry.Name)}</code>, or run <code>{WebUtility.HtmlEncode(launch)} --skill {WebUtility.HtmlEncode(entry.Name)}</code>");
            lines.Add($"Source: <code>{WebUtility.HtmlEncode(entry.Source)}</code>");
            return lines;
        }

        /// <summary>A small label of a row.</summary>
        public static string Tag(string text) => $"<span class=\"tag\">{WebUtility.HtmlEncode(text)}</span>";

        /// <summary>A tag with a mark, which colours it: `warn` or `ok`.</summary>
        public static string MarkedTag(string mark, string text) => $"<span class=\"tag {mark}\">{WebUtility.HtmlEncode(text)}</span>";

        /// <summary>An optional line of a row: nothing when there is no text. `text` is markup already.</summary>
        public static string Line(string cls, string text) => text.Length == 0 ? "" : $"\n      <div class=\"{cls}\">{text}</div>";

        /// <summary>The state tag of a row: an update available, auto-installed (a default the launch installed; owner 2026-12-14), installed, or not installed.</summary>
        public static string StateTag(SkillRow row) =>
            row.Update ? MarkedTag("warn", "update available") : row.Usable ? MarkedTag("ok", AutoInstalled(row) ? "auto-installed" : "installed") : Tag("not installed");

        /// <summary>What the page calls a catalog link: "WebSite" for `site`, "GitRepo" for `repo`, else the link's own name.</summary>
        public static string LinkLabel(string name) => name == "site" ? "WebSite" : name == "repo" ? "GitRepo" : name;

        /// <summary>The links of a row, outside its Details so they show without opening them (owner 2027-01-01). "" for an entry without links.</summary>
        public static string LinksHtml(SkillRow row) => string.Join(" ", row.Entry.Links.Select(link => Anchor(link.Url, LinkLabel(link.Name))));

        /// <summary>The Details of a row, closed until asked for, a line each: the kind, the origin of an installed skill, that a default is kept current,
        /// what is needed and the commands.</summary>
        public static string MoreHtml(string launch, SkillRow row)
        {
            var entry = row.Entry;
            var needs = new List<string>();
            if (entry.Requires.Count > 0) needs.Add("Needs: " + string.Join(", ", entry.Requires));
            if (entry.Platforms.Count > 0) needs.Add("Runs on: " + string.Join(", ", entry.Platforms));
            var more = new List<string> { WebUtility.HtmlEncode("Type: " + KindWord(entry.Kind)) };
            if (row.Origin.Length != 0) more.Add(WebUtility.HtmlEncode("Origin: " + row.Origin));
            if (AutoInstalled(row)) more.Add(WebUtility.HtmlEncode(DefaultText));
            more.AddRange(needs.Select(need => WebUtility.HtmlEncode(need)));
            more.AddRange(How(launch, row));
            return "\n      <details class=\"more\"><summary>Details</summary>" + string.Concat(more.Select(line => $"<div>{line}</div>")) + "</details>";
        }

        /// <summary>One row: the name with its access and state, then the description, the kind's warning, the offer (its buttons and one sentence), its
        /// links (LinksHtml) and its Details (MoreHtml).</summary>
        public static string RowHtml(string launch, IReadOnlyList<(string Name, string Value)> facts, SkillRow row, string inner = "")
        {
            var entry = row.Entry;
            return $"    <li class=\"skill\">\n      <div class=\"head\"><strong>{WebUtility.HtmlEncode(entry.Name)}</strong> " +
                Tag(CostWord(entry.Price)) + " " +
                StateTag(row) + "</div>" +
                Line("desc", WebUtility.HtmlEncode(entry.Description)) +
                Line("desc", WebUtility.HtmlEncode(row.Note)) +
                Line("warn", WebUtility.HtmlEncode(KindWarning(entry.Kind))) +
                Line("get", Offer(launch, facts, row)) +
                Line("links", LinksHtml(row)) +
                MoreHtml(launch, row) + inner + "\n    </li>\n";
        }

        // ---- Related skills (owner 2027-01-02): a skill with PartOf is shown under that skill ----

        /// <summary>What joins the names of a skill and its related skills in one request of the page: a skill's name holds single hyphens only.</summary>
        public static string FamilyWord(IReadOnlyList<string> names) => string.Join("--", names);

        /// <summary>The names of a request's word: one for a single skill.</summary>
        public static List<string> FamilyNames(string word) => word.Split("--").ToList();

        /// <summary>Whether `row` is shown under another row of `rows`: the skill its entry names is there, belongs with no other, and has the same access.</summary>
        public static bool IsPart(IReadOnlyList<SkillRow> rows, SkillRow row) =>
            row.Entry.PartOf.Length != 0 && rows.Any(head => head.Entry.Name == row.Entry.PartOf && head.Entry.Name != row.Entry.Name && head.Entry.PartOf.Length == 0 &&
                head.Entry.Access == row.Entry.Access);

        /// <summary>The rows shown on their own.</summary>
        public static List<SkillRow> Heads(IReadOnlyList<SkillRow> rows) => rows.Where(row => !IsPart(rows, row)).ToList();

        /// <summary>The rows shown under `head`.</summary>
        public static List<SkillRow> PartsOf(IReadOnlyList<SkillRow> rows, SkillRow head) =>
            rows.Where(row => IsPart(rows, row) && row.Entry.PartOf == head.Entry.Name).ToList();

        /// <summary>A ticked box that takes a related skill into the head's `verb` (install, remove or export).</summary>
        public static string PartBox(string verb, string name) =>
            $"<label><input type=\"checkbox\" checked data-for=\"{verb}\" data-part=\"{WebUtility.HtmlEncode(name)}\"> {WebUtility.HtmlEncode(name)}</label>";

        /// <summary>Whether a row offers Install.</summary>
        public static bool Installable(SkillRow row) =>
            !row.Usable && !row.Update && !row.Held && row.Entry.Access == SkillAccess.Free && row.Entry.Source.Length != 0 && !row.Entry.IsDefault;

        /// <summary>What a head row holds for its related skills: the warning and update of theirs it does not have itself, the boxes of its Install or
        /// Uninstall, and their rows, closed until asked for. "" with none.</summary>
        public static string FamilyHtml(string launch, IReadOnlyList<(string Name, string Value)> facts, SkillRow head, IReadOnlyList<SkillRow> parts)
        {
            if (parts.Count == 0) return "";
            string warning = KindWarning(head.Entry.Kind).Length == 0
                ? parts.Select(part => KindWarning(part.Entry.Kind)).FirstOrDefault(text => text.Length != 0) ?? ""
                : "";
            string update = !head.Update && parts.Any(part => part.Update)
                ? "\n      <div class=\"get\">" + MarkedTag("warn", "update available for a related skill") + "</div>" : "";
            var boxes = Installable(head) ? parts.Where(Installable).Select(part => PartBox("install", part.Entry.Name)).ToList()
                : head.Removable ? parts.Where(part => part.Removable).Select(part => PartBox("remove", part.Entry.Name)).ToList()
                : new List<string>();
            string word = Installable(head) ? "Install with it:" : "Uninstall with it:";
            return Line("warn", WebUtility.HtmlEncode(warning)) + update +
                "\n      <div class=\"family\" data-family=\"" + WebUtility.HtmlEncode(head.Entry.Name) + "\">" +
                (boxes.Count == 0 ? "" : $"<div class=\"get\"><span>{word}</span> " + string.Join(" ", boxes) + "</div>") +
                "<details class=\"more\"><summary>Includes: " + WebUtility.HtmlEncode(string.Join(", ", parts.Select(part => part.Entry.Name))) + "</summary><ul class=\"parts\">\n" +
                string.Concat(parts.Select(part => RowHtml(launch, facts, part))) + "      </ul></details></div>";
        }

        /// <summary>A head row with its related skills inside it.</summary>
        public static string HeadHtml(string launch, IReadOnlyList<(string Name, string Value)> facts, IReadOnlyList<SkillRow> rows, SkillRow head) =>
            RowHtml(launch, facts, head, FamilyHtml(launch, facts, head, PartsOf(rows, head)));

        /// <summary>One group: its heading with the count, its note (plain text) and its rows, or that it lists nothing.</summary>
        public static string GroupHtml(string launch, IReadOnlyList<(string Name, string Value)> facts, string title, string note, IReadOnlyList<SkillRow> rows) =>
            $"  <h2>{WebUtility.HtmlEncode(title)} ({Heads(rows).Count})</h2>\n" +
            (note.Length == 0 ? "" : $"  <p class=\"sub\">{WebUtility.HtmlEncode(note)}</p>\n") +
            (rows.Count == 0 ? "  <p class=\"sub\">None.</p>\n" : "  <ul class=\"skills\">\n" + string.Concat(Heads(rows).Select(row => HeadHtml(launch, facts, rows, row))) + "  </ul>\n");

        /// <summary>Where the section starts in the page.</summary>
        public const string SectionStart = "<!-- skills -->\n";

        /// <summary>Where the section ends in the page.</summary>
        public const string SectionEnd = "<!-- /skills -->\n";

        /// <summary>The styles of the section, inside the section so a page of any tool takes them with it.</summary>
        public const string Style =
            "  <style>\n" +
            "    h2 { font-size: 18px; margin: 32px 0 4px; } h3 { font-size: 15px; margin: 22px 0 2px; }\n" +
            "    ul.skills { list-style: none; padding: 0; margin: 8px 0; } li.skill { margin: 0 0 10px; padding: 12px 14px; background: var(--code); border-radius: 8px; }\n" +
            "    .head { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; } .head strong { margin-right: 4px; }\n" +
            "    .tag { font-size: 12px; padding: 1px 8px; border-radius: 9px; border: 1px solid var(--muted); color: var(--muted); white-space: nowrap; }\n" +
            "    .tag.ok { border-color: #2e7d32; color: #2e7d32; } .tag.warn { border-color: #b26a00; color: #b26a00; }\n" +
            "    .desc { color: var(--muted); font-size: 14px; } .warn { color: #b26a00; font-size: 14px; }\n" +
            "    .get { display: flex; flex-wrap: wrap; gap: 8px 12px; align-items: center; font-size: 14px; margin-top: 8px; }\n" +
            "    .get > span:first-child { flex-basis: 100%; }\n" +
            "    li.skill code { background: var(--bg); }\n" +
            "    .links { display: flex; flex-wrap: wrap; gap: 4px 12px; font-size: 13px; margin-top: 6px; }\n" +
            "    details.more { margin-top: 6px; font-size: 13px; color: var(--muted); } details.more summary { cursor: pointer; padding: 4px 0; } details.more div { margin: 4px 0; }\n" +
            "    .prompt { margin: 16px 0; padding: 12px 14px; border: 1px solid #b26a00; border-radius: 8px; font-size: 14px; } .prompt p { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; margin: 6px 0; }\n" +
            "    a.act, button.act { display: inline-flex; align-items: center; justify-content: center; box-sizing: border-box; min-height: 36px; padding: 0 16px; border: 1px solid #2e7d32; border-radius: 8px; background: #2e7d32; color: #fff; font: inherit; font-size: 14px; font-weight: 600; text-decoration: none; cursor: pointer; }\n" +
            "    a.act.quiet, button.act.quiet { background: transparent; color: var(--fg); border-color: var(--muted); font-weight: 400; }\n" +
            "    button.act:disabled { opacity: 0.45; cursor: default; }\n" +
            "    .field { margin-top: 12px; font-size: 14px; } .field label, .field .label { display: block; margin-bottom: 4px; }\n" +
            "    .field input, .field select { flex: 1 1 240px; min-width: 0; box-sizing: border-box; min-height: 36px; padding: 0 10px; border: 1px solid var(--muted); border-radius: 8px; background: var(--bg); color: var(--fg); font: inherit; font-size: 14px; }\n" +
            "    @media (max-width: 600px) { a.act, button.act, .field input, .field select { min-height: 44px; } .field input, .field select { flex-basis: 100%; } }\n" +
            "    .get label, .field .get label { display: inline-flex; align-items: center; gap: 6px; margin: 0 8px 0 0; }\n" +
            "    .get label input { flex: none; min-height: 0; margin: 0; } ul.parts { list-style: none; padding: 0; margin: 8px 0; }\n" +
            "    [hidden] { display: none !important; }\n" +
            "    .tabs { display: flex; flex-wrap: wrap; gap: 4px; margin: 16px 0 12px; border-bottom: 1px solid var(--muted); position: sticky; top: 0; background: var(--bg); }\n" +
            "    .tabs button { font: inherit; font-weight: 600; background: none; border: 0; border-bottom: 3px solid transparent; color: var(--muted); padding: 10px 12px; cursor: pointer; }\n" +
            "    .tabs button[aria-selected=\"true\"] { color: var(--fg); border-bottom-color: #2e7d32; }\n" +
            "    button.copy { font: inherit; font-size: 13px; background: transparent; color: var(--fg); border: 1px solid var(--muted); border-radius: 6px; padding: 2px 10px; cursor: pointer; }\n" +
            "    li.skill .desc { display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }\n" +
            "    li.skill:has(details[open]) .desc { -webkit-line-clamp: unset; }\n" +
            "  </style>\n";

        /// <summary>A request of the page: the skill, and the code of the question it answers ("" for a click on a row).</summary>
        /// <remarks>`Remove`: the request removes the skill (the Uninstall button) rather than installs it. `Verb`: "" for an install or a removal, `export` or
        /// `import` for a request of a zip (the name of an import is the hex of the zip's path). `Pin`: the SHA-256 of an import that the sender gave; "" for none.
        /// `Folder`: the hex of the export folder an export names. `Stamp`: the time of the click of a zip request, so that a second click is a request of its own.</remarks>
        public sealed record PageRequest(string Name, string Code, bool Remove = false, string Verb = "", string Pin = "", string Folder = "", string Stamp = "");

        /// <summary>What a request of the page is: a Load button, a click on a row (answered with a question), the link of that question, or a link
        /// whose code is out of date (lean4 PageClick).</summary>
        internal enum PageClick { Load, Ask, Confirmed, Stale }

        /// <summary>Which click a request is; `asked` says whether its code is the code of the question asked. A Load button needs no code (lean4
        /// skillCatalogClick).</summary>
        internal static PageClick Click(PageRequest request, bool asked) =>
            request.Verb == LoadWord ? PageClick.Load : request.Code.Length == 0 ? PageClick.Ask : asked ? PageClick.Confirmed : PageClick.Stale;

        /// <summary>The key the page and the launcher name a request by: the skill, a colon and the code.</summary>
        public static string RequestKey(PageRequest request) =>
            request.Verb.Length == 0 ? (request.Remove ? $"{RemoveWord}:" : "") + $"{request.Name}:{request.Code}" : $"{request.Verb}:{request.Name}:{request.Pin}:{request.Folder}:{request.Stamp}:{request.Code}";

        /// <summary>Whether a character may be in a request's name or code: lower ASCII letters, digits and '-'.</summary>
        public static bool RequestChar(char c) => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-';

        /// <summary>Whether a word may be in a request: not empty, and of those characters only.</summary>
        public static bool RequestWord(string word) => word.Length > 0 && word.All(RequestChar);

        /// <summary>The value of a `name=value` pair whose name is `word`; null for any other pair.</summary>
        public static string? PairValue(string word, string pair) => pair.Split('=') is [var name, var value] && name == word ? value : null;

        /// <summary>The value of `word` in a query's `name=value` pairs; "" when it has none.</summary>
        public static string QueryValue(IReadOnlyList<string> pairs, string word) => pairs.Select(pair => PairValue(word, pair)).FirstOrDefault(value => value != null) ?? "";

        /// <summary>The request a tab's address carries: the page at `pageUri` (compared without case) with `?install=&lt;name&gt;`, or else `?remove=&lt;name&gt;`,
        /// or else `?export=&lt;name&gt;`, or else `?import=&lt;hex of a path&gt;` and maybe `&amp;pin=&lt;SHA-256&gt;`, and maybe `&amp;confirm=&lt;code&gt;`; null for any other
        /// address, or a name or code with other characters.</summary>
        public static PageRequest? RequestOf(string pageUri, string url)
        {
            if (url.Split('?') is not [var path, var query]) return null;
            string[] pairs = query.Split('&');
            string install = QueryValue(pairs, InstallWord);
            string removal = QueryValue(pairs, RemoveWord);
            string exported = QueryValue(pairs, ExportWord);
            string imported = QueryValue(pairs, ImportWord);
            string listed = QueryValue(pairs, ListWord);
            string chosen = QueryValue(pairs, ChooseWord);
            string loaded = QueryValue(pairs, LoadWord);
            string source = QueryValue(pairs, SourceWord);
            string addSource = QueryValue(pairs, AddSourceWord);
            string dropSource = QueryValue(pairs, DropSourceWord);
            string sourceVerb = source.Length > 0 ? SourceWord : addSource.Length > 0 ? AddSourceWord : dropSource.Length > 0 ? DropSourceWord : "";
            string verb = install.Length > 0 || removal.Length > 0 ? "" : exported.Length > 0 ? ExportWord : imported.Length > 0 ? ImportWord
                : listed.Length > 0 ? ListWord : chosen.Length > 0 ? ChooseWord : loaded.Length > 0 ? LoadWord : sourceVerb;
            string name = install.Length > 0 ? install : removal.Length > 0 || verb.Length == 0 ? removal : verb == ExportWord ? exported : verb == ImportWord ? imported
                : verb == ListWord ? listed : verb == LoadWord ? loaded : verb == SourceWord ? source : verb == AddSourceWord ? addSource
                : verb == DropSourceWord ? dropSource : chosen;
            bool remove = install.Length == 0 && verb.Length == 0;
            string pin = verb == ImportWord ? QueryValue(pairs, PinWord) : "";
            string folder = verb == ExportWord ? QueryValue(pairs, ToWord) : "";
            string stamp = verb.Length == 0 ? "" : QueryValue(pairs, StampWord);
            string code = QueryValue(pairs, ConfirmWord);
            return TextAST.AsciiLower(path) == TextAST.AsciiLower(pageUri) && RequestWord(name) && new[] { code, pin, folder, stamp }.All(word => word.Length == 0 || RequestWord(word))
                ? new PageRequest(name, code, remove, verb, pin, folder, stamp) : null;
        }

        /// <summary>The address of a page target of a DevTools target list; null for any other target.</summary>
        public static string? PageUrl(JsonElement target) =>
            target.ValueKind == JsonValueKind.Object && target.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "page" &&
            target.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String ? url.GetString() : null;

        /// <summary>The addresses of the pages in a DevTools target list (/json/list); none when it is not one.</summary>
        public static List<string> PageUrls(string targets)
        {
            try
            {
                using var doc = JsonDocument.Parse(targets);
                return doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().Select(PageUrl).OfType<string>().ToList() : new List<string>();
            }
            catch (JsonException)
            {
                return new List<string>();
            }
        }

        /// <summary>Where the page's answer starts.</summary>
        public const string PromptStart = "<!-- prompt -->\n";

        /// <summary>Where the page's answer ends.</summary>
        public const string PromptEnd = "<!-- /prompt -->\n";

        /// <summary>The state of an answer that asks: the page shows it and waits for a click.</summary>
        public const string PromptAsk = "ask";

        /// <summary>The state of an answer that is not ready: the page keeps asking for the answer.</summary>
        public const string PromptWait = "wait";

        /// <summary>The state of an answer that ends its request: the page drops the request from its address.</summary>
        public const string PromptDone = "done";

        /// <summary>The page's answer to a request: its key, its state and the markup inside.</summary>
        public static string PromptHtml(string key, string state, string inner) =>
            PromptStart + $"  <div id=\"arshu-prompt\" class=\"prompt\" data-key=\"{WebUtility.HtmlEncode(key)}\" data-state=\"{state}\">{inner}</div>\n" + PromptEnd;

        /// <summary>The question for a click on a row: the console's words, an Install link that answers it with `code`, and Cancel.</summary>
        public static string QuestionHtml(string name, string question, string code) =>
            PromptHtml(RequestKey(new PageRequest(name, "")), PromptAsk,
                $"<p>{WebUtility.HtmlEncode(question)}</p><p><a class=\"act\" href=\"{WebUtility.HtmlEncode(ConfirmHref(name, code))}\">Install</a> <a class=\"act quiet\" href=\"?\">Cancel</a></p>");

        /// <summary>The question for a click on an Uninstall button: the launcher's words, an Uninstall link that answers it with `code`, and Cancel.</summary>
        public static string RemoveQuestionHtml(string name, string question, string code) =>
            PromptHtml(RequestKey(new PageRequest(name, "", true)), PromptAsk,
                $"<p>{WebUtility.HtmlEncode(question)}</p><p><a class=\"act\" href=\"{WebUtility.HtmlEncode(RemoveConfirmHref(name, code))}\">Uninstall</a> <a class=\"act quiet\" href=\"?\">Cancel</a></p>");

        /// <summary>The answer while the launcher installs or removes: the page keeps asking for the answer.</summary>
        public static string WaitHtml(PageRequest request) =>
            PromptHtml(RequestKey(request), PromptWait,
                request.Verb == ImportWord ? "<p>Importing the zip ...</p>"
                : request.Verb == ExportWord ? $"<p>Exporting the {WebUtility.HtmlEncode(string.Join(", ", FamilyNames(request.Name)))} skill ...</p>"
                : request.Verb == ListWord ? "<p>Reading the folder ...</p>"
                : request.Verb == ChooseWord ? "<p>Pick the folder in the dialog that opened; it may be behind this window.</p>"
                : $"<p>{(request.Remove ? "Removing" : "Installing")} the {WebUtility.HtmlEncode(string.Join(", ", FamilyNames(request.Name)))} skill ...</p>");

        /// <summary>The link of the import question's Import button: the request with the code the launcher wrote into the page (lean4 skillCatalogImportConfirmHref).</summary>
        public static string ImportConfirmHref(PageRequest request, string code) => $"?{ImportWord}={request.Name}&{PinWord}={request.Pin}&{StampWord}={request.Stamp}&{ConfirmWord}={code}";

        /// <summary>The question for an import: the launcher's words, an Import link that answers it with `code`, and Cancel (lean4 skillCatalogImportQuestionHtml).</summary>
        public static string ImportQuestionHtml(PageRequest request, string question, string code) =>
            PromptHtml(RequestKey(request with { Code = "" }), PromptAsk,
                $"<p>{WebUtility.HtmlEncode(question)}</p><p><a class=\"act\" href=\"{WebUtility.HtmlEncode(ImportConfirmHref(request, code))}\">Import</a> <a class=\"act quiet\" href=\"?\">Cancel</a></p>");

        /// <summary>A line of a zip list: a link that puts the path into the Zip file box (lean4 skillCatalogListRow).</summary>
        public static string ListRow(string path) => $"<li><a href=\"#\" data-zip=\"{WebUtility.HtmlEncode(path)}\">{WebUtility.HtmlEncode(path)}</a></li>";

        /// <summary>The markup of a zip list's answer: its heading line, then a link a zip (lean4 skillCatalogListHtml).</summary>
        public static string ListHtml(string text)
        {
            string[] lines = text.Split('\n');
            return $"<p>{WebUtility.HtmlEncode(lines[0])}</p>" + (lines.Length == 1 ? "" : "<ul>" + string.Concat(lines.Skip(1).Select(ListRow)) + "</ul>");
        }

        /// <summary>The markup of a folder choice's answer: the folder, marked with the box it goes into; no box for a choice that could not be asked (lean4 skillCatalogChooseHtml).</summary>
        public static string ChooseHtml(string text) =>
            text.Split('\n') is not [var box, var folder] ? $"<p>{WebUtility.HtmlEncode(text)}</p>"
                : folder.Length == 0 ? "<p>No folder chosen.</p>"
                : box.Length == 0 ? $"<p>{WebUtility.HtmlEncode(folder)}</p>"
                : $"<p data-box=\"{WebUtility.HtmlEncode(box)}\" data-path=\"{WebUtility.HtmlEncode(folder)}\">Folder chosen: {WebUtility.HtmlEncode(folder)}</p>";

        /// <summary>An answer that ends a request: what happened.</summary>
        public static string AnswerHtml(PageRequest request, string text) =>
            PromptHtml(RequestKey(request), PromptDone, request.Verb == ListWord ? ListHtml(text) : request.Verb == ChooseWord ? ChooseHtml(text) : $"<p>{WebUtility.HtmlEncode(text)}</p>");

        /// <summary>A page without its answer.</summary>
        public static string WithoutPrompt(string page) =>
            page.Split(PromptStart) is [var before, var after] && after.Split(PromptEnd) is [_, var rest] ? before + rest : page;

        /// <summary>The page with `prompt` at the top of its skills section, after the section's styles, in place of the answer it had; without
        /// an answer when it has no section.</summary>
        public static string WithPrompt(string prompt, string page)
        {
            string bare = WithoutPrompt(page);
            string mark = SectionStart + Style;
            return bare.Split(mark) is [var before, var after] ? before + mark + prompt + after : bare;
        }

        /// <summary>Where the page says it is asking the launcher.</summary>
        public const string AskHtml = "  <p id=\"arshu-ask\" class=\"prompt\" hidden></p>\n";

        /// <summary>How long the page asks before it says that no launcher answered, in milliseconds.</summary>
        public const int AskLimit = 20000;

        /// <summary>The script of the section: with a request in its address and no answer for it, the page says so and asks for the launcher's answer
        /// (desk-answer.js, beside the page) every 700 ms without reloading; an answer that waits is shown in place; one that is done reloads the page
        /// once, for its lists, and drops the request from the address; after the limit it says that no launcher answered.</summary>
        public static readonly string Script =
            "  <script>\n" +
            "  (function () {\n" +
            "    var q = new URLSearchParams(location.search), name = q.get('install'), verb = '', rm = !name, p = document.getElementById('arshu-prompt'), ask = document.getElementById('arshu-ask');\n" +
            "    if (rm) name = q.get('remove');\n" +
            "    if (!name) { verb = ['export', 'import', 'list', 'choose', 'load', 'source', 'addsource', 'delsource'].filter(function (v) { return q.get(v); })[0] || ''; name = verb ? q.get(verb) : ''; rm = rm && !verb; }\n" +
            "    document.addEventListener('click', function (e) { var l = e.target.closest ? e.target.closest('a[data-load]') : null; if (l) { e.preventDefault(); location.search = 'load=' + l.getAttribute('data-load') + '&at=' + Date.now().toString(36); } });\n" +
            "    if (!name) { if (p) p.hidden = true; return; }\n" +
            "    var key = verb ? verb + ':' + name + ':' + (verb === 'import' ? q.get('pin') || '' : '') + ':' + (verb === 'export' ? q.get('to') || '' : '') + ':' + (q.get('at') || '') + ':' + (q.get('confirm') || '') : (rm ? 'remove:' : '') + name + ':' + (q.get('confirm') || ''), shown = !!p && p.getAttribute('data-key') === key;\n" +
            "    if (shown) {\n" +
            "      window.name = '';\n" +
            "      if (p.getAttribute('data-state') === 'done') { history.replaceState(null, '', location.pathname); return; }\n" +
            "      if (p.getAttribute('data-state') !== 'wait') return;\n" +
            "    }\n" +
            "    var mark = 'arshu-ask ' + key + ' ', start = window.name.indexOf(mark) === 0 ? Number(window.name.slice(mark.length)) : Date.now();\n" +
            "    if (!shown) {\n" +
            "      if (p) p.hidden = true;\n" +
            "      window.name = mark + start;\n" +
            "      ask.hidden = false;\n" +
            "      ask.textContent = 'Asking the launcher about ' + (verb.indexOf('source') >= 0 ? 'the source' : verb === 'import' ? 'the zip' : verb === 'list' || verb === 'choose' ? 'the folder' : name) + ' ...';\n" +
            "    }\n" +
            "    function show(a) {\n" +
            "      if (!p) { p = document.createElement('div'); p.id = 'arshu-prompt'; p.className = 'prompt'; ask.parentNode.insertBefore(p, ask); }\n" +
            "      p.setAttribute('data-key', a.getAttribute('data-key'));\n" +
            "      p.setAttribute('data-state', a.getAttribute('data-state'));\n" +
            "      p.innerHTML = a.innerHTML;\n" +
            "      p.hidden = false;\n" +
            "      ask.hidden = true;\n" +
            "    }\n" +
            "    function poll() {\n" +
            "      var s = document.createElement('script');\n" +
            "      s.onload = s.onerror = function () {\n" +
            "        s.remove();\n" +
            "        var box = document.createElement('div'), a;\n" +
            "        box.innerHTML = typeof window.arshuAnswer === 'string' ? window.arshuAnswer : '';\n" +
            "        a = box.querySelector('#arshu-prompt');\n" +
            "        if (a && a.getAttribute('data-key') === key) {\n" +
            "          if (a.getAttribute('data-state') === 'done') { location.reload(); return; }\n" +
            "          show(a);\n" +
            "          if (a.getAttribute('data-state') !== 'wait') { window.name = ''; return; }\n" +
            "        } else if (Date.now() - start >= " + AskLimit.ToString(CultureInfo.InvariantCulture) + ") {\n" +
            "          ask.textContent = 'The launcher did not answer. Ask the assistant to watch this page (--watch-page), or ' + (verb ? 'press the button again.' : (rm ? 'run the remove command under Details on its row' : 'tell the assistant: install ' + name) + ' instead.');\n" +
            "          window.name = '';\n" +
            "          history.replaceState(null, '', location.pathname);\n" +
            "          return;\n" +
            "        }\n" +
            "        setTimeout(poll, 700);\n" +
            "      };\n" +
            "      s.src = 'desk-answer.js?' + Date.now();\n" +
            "      document.head.appendChild(s);\n" +
            "    }\n" +
            "    poll();\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The Export button of a skill: the page itself with the export request (owner 2026-12-22; lean4 skillCatalogExportButton).</summary>
        public static string ExportButton(string name) =>
            $"<a class=\"act quiet\" href=\"{WebUtility.HtmlEncode($"?{ExportWord}={name}")}\" data-verb=\"{ExportWord}\" data-name=\"{WebUtility.HtmlEncode(name)}\">{WebUtility.HtmlEncode(name)}</a>";

        /// <summary>The script of the share block. A folder or a zip's path travels as the hex of its UTF-8 (the words of a request are lower-case letters, digits and
        /// hyphens), the SHA-256 the sender gave as it is when it is 64 hex digits; every request carries the time of its click. The folder boxes are
        /// remembered, and the history is what exports.js holds (lean4 skillCatalogShareScript).</summary>
        public const string ShareScript =
            "  <script>\n" +
            "  (function () {\n" +
            "    var form = document.getElementById('arshu-import');\n" +
            "    if (!form) return;\n" +
            "    function hex(text) { return Array.from(new TextEncoder().encode(text)).map(function (b) { return ('0' + b.toString(16)).slice(-2); }).join(''); }\n" +
            "    function value(id) { return document.getElementById(id).value.trim(); }\n" +
            "    function go(query) { location.search = query + '&at=' + Date.now().toString(36); }\n" +
            "    ['arshu-exportdir', 'arshu-zipdir'].forEach(function (id) {\n" +
            "      var box = document.getElementById(id);\n" +
            "      box.value = localStorage.getItem(id) || '';\n" +
            "      box.addEventListener('input', function () { localStorage.setItem(id, box.value); });\n" +
            "    });\n" +
            "    var picked = new URLSearchParams(location.search).get('choose') ? document.querySelector('#arshu-prompt [data-box]') : null;\n" +
            "    if (picked) {\n" +
            "      var target = document.getElementById(picked.getAttribute('data-box'));\n" +
            "      if (target) { target.value = picked.getAttribute('data-path'); localStorage.setItem(target.id, target.value); }\n" +
            "    }\n" +
            "    document.getElementById('arshu-exports').innerHTML = window.arshuExports || '';\n" +
            "    document.addEventListener('click', function (e) {\n" +
            "      var a = e.target.closest ? e.target.closest('a[data-verb], a[data-zip]') : null;\n" +
            "      if (!a) return;\n" +
            "      e.preventDefault();\n" +
            "      var zip = a.getAttribute('data-zip'), verb = a.getAttribute('data-verb');\n" +
            "      if (zip) { document.getElementById('arshu-zip').value = zip; document.getElementById('arshu-pin').focus(); return; }\n" +
            "      if (verb === 'export') {\n" +
            "        var to = value('arshu-exportdir'), names = [a.getAttribute('data-name')];\n" +
            "        Array.prototype.forEach.call(document.querySelectorAll('[data-export=\"' + names[0] + '\"] input:checked'), function (box) { names.push(box.getAttribute('data-part')); });\n" +
            "        go('?export=' + names.join('--') + (to ? '&to=' + hex(to) : '')); return;\n" +
            "      }\n" +
            "      if (verb === 'choose') { go('?choose=' + a.getAttribute('data-box')); return; }\n" +
            "      var folder = value(a.getAttribute('data-from')) || value('arshu-exportdir');\n" +
            "      if (!folder) { document.getElementById('arshu-import-note').textContent = 'Select the zip folder first.'; return; }\n" +
            "      go('?list=' + hex(folder));\n" +
            "    });\n" +
            "    form.addEventListener('submit', function (e) {\n" +
            "      e.preventDefault();\n" +
            "      var path = value('arshu-zip'), pin = value('arshu-pin').toLowerCase(), note = document.getElementById('arshu-import-note');\n" +
            "      if (!path) { note.textContent = 'Type the path of the zip.'; return; }\n" +
            "      if (pin && !/^[0-9a-f]{64}$/.test(pin)) { note.textContent = 'The SHA-256 is 64 hex digits.'; return; }\n" +
            "      go('?import=' + hex(path) + (pin ? '&pin=' + pin : ''));\n" +
            "    });\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The block that shares skills as zips (owner 2026-12-22): the export folder, an Export button for each skill of the skills folder (installed or
        /// local), the form that imports a zip received by mail (its path and the SHA-256 the sender gave), the zips of a folder and the history of the
        /// exports. The launcher answers them like the Install button (lean4 skillCatalogShareHtml).</summary>
        public static string ShareHtml(IReadOnlyList<string> names, IReadOnlyList<(string Head, IReadOnlyList<string> Parts)>? families = null) =>
            "  <h2>Share a Skill</h2>\n" +
            "  <p class=\"sub\">Send a skill to someone as a zip file, or add one you received. A zip is added only after you confirm, and only with the code (SHA-256) its sender gave you.</p>\n" +
            "  <h3>Send a skill</h3>\n" +
            "  <div class=\"field\"><label for=\"arshu-exportdir\">Save the zip in this folder</label><div class=\"get\"><input id=\"arshu-exportdir\" type=\"text\" placeholder=\"an existing folder\"> <a class=\"act quiet\" href=\"#\" data-verb=\"choose\" data-box=\"arshu-exportdir\">Select folder</a></div></div>\n" +
            (names.Count == 0 ? "  <div class=\"field\">No installed or local skill to export.</div>\n"
                : "  <div class=\"field\"><span class=\"label\">Export</span><div class=\"get\">" + string.Join(" ", names.Select(ExportButton)) + "</div></div>\n") +
            string.Concat((families ?? Array.Empty<(string, IReadOnlyList<string>)>()).Select(family =>
                "  <div class=\"field\" data-export=\"" + WebUtility.HtmlEncode(family.Head) + "\"><span class=\"label\">In the zip of " + WebUtility.HtmlEncode(family.Head) + ", also pack:</span><div class=\"get\">" +
                string.Join(" ", family.Parts.Select(part => PartBox("export", part))) + "</div></div>\n")) +
            "  <h3>Add a skill you received</h3>\n" +
            "  <form id=\"arshu-import\">\n" +
            "    <div class=\"field\"><label for=\"arshu-zip\">Zip file</label><div class=\"get\"><input id=\"arshu-zip\" type=\"text\" placeholder=\"C:\\mail\\my-skill-1.zip\"></div></div>\n" +
            "    <div class=\"field\"><label for=\"arshu-pin\">Code (SHA-256)</label><div class=\"get\"><input id=\"arshu-pin\" type=\"text\" placeholder=\"from the sender's mail\"></div></div>\n" +
            "    <div class=\"get\"><button class=\"act\" type=\"submit\">Import</button> <span id=\"arshu-import-note\"></span></div>\n" +
            "  </form>\n" +
            "  <div class=\"field\"><label for=\"arshu-zipdir\">Find zips in this folder</label><div class=\"get\"><input id=\"arshu-zipdir\" type=\"text\" placeholder=\"the export folder\"> <a class=\"act quiet\" href=\"#\" data-verb=\"choose\" data-box=\"arshu-zipdir\">Select folder</a> <a class=\"act quiet\" href=\"#\" data-verb=\"list\" data-from=\"arshu-zipdir\">List zips</a></div></div>\n" +
            "  <div id=\"arshu-exports\"></div>\n" +
            "  <script src=\"exports.js\"></script>\n" +
            ShareScript;

        /// <summary>What the section is headed by (lean4 SectionHead): the command that runs the tool, the mail link of the Feedback section ("" for none)
        /// and the launcher's facts a request mail carries.</summary>
        public sealed record SectionHead(string Launch, string FeedbackLink, IReadOnlyList<(string Name, string Value)> Facts);

        /// <summary>The rows of the section's four groups (lean4 SkillGroups).</summary>
        public sealed record SkillGroups(IReadOnlyList<SkillRow> Embedded, IReadOnlyList<SkillRow> Installed, IReadOnlyList<SkillRow> Locals, IReadOnlyList<SkillRow> Remotes);

        /// <summary>The tab bar of the section, shown by TabsScript (lean4 skillCatalogTabsHtml).</summary>
        public const string TabsHtml =
            "  <nav id=\"arshu-tabs\" class=\"tabs\" role=\"tablist\" hidden><button type=\"button\" role=\"tab\" data-tab=\"installed\">Installed</button><button type=\"button\" role=\"tab\" data-tab=\"remote\">Remote</button><button type=\"button\" role=\"tab\" data-tab=\"builtin\">Built-in</button><button type=\"button\" role=\"tab\" data-tab=\"share\">Share</button><button type=\"button\" role=\"tab\" data-tab=\"help\">Help</button></nav>\n";

        /// <summary>The script of the tabs and the Copy buttons; without it every tab shows, one below the other (lean4 skillCatalogTabsScript).</summary>
        public const string TabsScript =
            "  <script>\n" +
            "  (function () {\n" +
            "    var nav = document.getElementById('arshu-tabs');\n" +
            "    if (!nav) return;\n" +
            "    function all(s) { return Array.prototype.slice.call(document.querySelectorAll(s)); }\n" +
            "    function store(k, v) { if (v === undefined) return sessionStorage.getItem(k) || ''; sessionStorage.setItem(k, v); return ''; }\n" +
            "    function tab(id) {\n" +
            "      all('[data-tab]').forEach(function (b) { b.setAttribute('aria-selected', String(b.getAttribute('data-tab') === id)); });\n" +
            "      all('[data-pane]').forEach(function (p) { p.hidden = p.getAttribute('data-pane') !== id; });\n" +
            "      store('arshu-tab', id);\n" +
            "    }\n" +
            "    function count(id) { return all('[data-pane=\"' + id + '\"] ul.skills > li.skill').length; }\n" +
            "    var groups = ['installed', 'remote', 'builtin'];\n" +
            "    all('[data-tab]').forEach(function (b) {\n" +
            "      var id = b.getAttribute('data-tab');\n" +
            "      if (groups.indexOf(id) >= 0) b.textContent += ' (' + count(id) + ')';\n" +
            "    });\n" +
            "    var steps = document.querySelector('body > ol'), help = document.querySelector('[data-pane=\"help\"]');\n" +
            "    if (steps && help) help.insertBefore(steps, help.firstChild);\n" +
            "    all('li.skill').forEach(function (li) {\n" +
            "      var warn = li.querySelector(':scope > .warn'), head = li.querySelector('.head'), more = li.querySelector('details.more');\n" +
            "      if (!warn || !head || !more) return;\n" +
            "      var tag = document.createElement('span');\n" +
            "      tag.className = 'tag warn';\n" +
            "      tag.textContent = 'runs code';\n" +
            "      tag.title = warn.textContent;\n" +
            "      head.appendChild(tag);\n" +
            "      more.appendChild(warn);\n" +
            "    });\n" +
            "    all('.get code').forEach(function (code) {\n" +
            "      var button = document.createElement('button');\n" +
            "      button.type = 'button';\n" +
            "      button.className = 'copy';\n" +
            "      button.textContent = 'Copy';\n" +
            "      button.addEventListener('click', function () {\n" +
            "        var failed = function () { button.textContent = 'Copy failed'; };\n" +
            "        if (!navigator.clipboard) { failed(); return; }\n" +
            "        navigator.clipboard.writeText(code.textContent).then(function () { button.textContent = 'Copied'; }, failed);\n" +
            "      });\n" +
            "      code.insertAdjacentElement('afterend', button);\n" +
            "    });\n" +
            "    all('[data-tab]').forEach(function (b) { b.addEventListener('click', function () { tab(b.getAttribute('data-tab')); }); });\n" +
            "    var q = new URLSearchParams(location.search);\n" +
            "    var share = ['export', 'import', 'list', 'choose'].some(function (v) { return q.get(v); });\n" +
            "    var kept = store('arshu-tab');\n" +
            "    if (!nav.querySelector('[data-tab=\"' + kept + '\"]')) kept = '';\n" +
            "    nav.hidden = false;\n" +
            "    var source = ['source', 'addsource', 'delsource'].some(function (v) { return q.get(v); });\n" +
            "    tab(share ? 'share' : source || q.get('install') ? 'remote' : q.get('remove') ? 'installed' : kept || groups.filter(count)[0] || 'installed');\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The sources of the Remote tab: the defaults file's SkillsRemote (Primary), the added ones and the selected one ("" is Primary).</summary>
        public sealed record PageSources
        {
            public string Primary { get; init; } = "";
            public IReadOnlyList<string> Added { get; init; } = Array.Empty<string>();
            public string Selected { get; init; } = "";
        }

        /// <summary>One change of the sources: the sources after it and what the page says; a change that cannot be made leaves them as they are
        /// (lean4 skillCatalogSourceChange).</summary>
        public static (PageSources Sources, string Said) SourceChange(string verb, string url, PageSources sources)
        {
            if (url.Length == 0 || !SkillCore.ValidRemoteOrLocal(url))
                return (sources, "That is not a source address: use the https address of the folder that holds skills.json.");
            if (verb == DropSourceWord)
                return sources.Added.Contains(url)
                    ? (sources with { Added = sources.Added.Where(added => added != url).ToList(), Selected = sources.Selected == url ? "" : sources.Selected }, $"Removed the source {url}.")
                    : (sources, url == sources.Primary ? "The default source cannot be removed." : "That source is not in the list.");
            if (url == sources.Primary) return (sources with { Selected = "" }, $"Showing the skills of {url}.");
            if (sources.Added.Contains(url)) return (sources with { Selected = url }, $"Showing the skills of {url}.");
            return verb == AddSourceWord
                ? (sources with { Added = sources.Added.Append(url).ToList(), Selected = url }, $"Added the source {url}.")
                : (sources, "That source is not in the list.");
        }

        /// <summary>The script of the source picker: an address travels as the hex of its UTF-8 (lean4 skillCatalogSourceScript).</summary>
        public const string SourceScript =
            "  <script>\n" +
            "  (function () {\n" +
            "    var pick = document.getElementById('arshu-source');\n" +
            "    if (!pick) return;\n" +
            "    function hex(text) { return Array.from(new TextEncoder().encode(text)).map(function (b) { return ('0' + b.toString(16)).slice(-2); }).join(''); }\n" +
            "    function go(verb, url) { if (url) location.search = verb + '=' + hex(url) + '&at=' + Date.now().toString(36); }\n" +
            "    pick.addEventListener('change', function () { go('source', pick.value); });\n" +
            "    document.getElementById('arshu-source-add').addEventListener('submit', function (e) {\n" +
            "      e.preventDefault();\n" +
            "      go('addsource', document.getElementById('arshu-source-url').value.trim());\n" +
            "    });\n" +
            "    document.getElementById('arshu-source-drop').addEventListener('click', function () { go('delsource', pick.value); });\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The source picker above the Remote list; "" when there is no default source. A list box (size), not a drop-down: a headless
        /// browser's screencast, which the web session shows, does not draw a drop-down's popup (lean4 skillCatalogSourcesHtml).</summary>
        public static string SourcesHtml(PageSources sources)
        {
            if (sources.Primary.Length == 0) return "";
            string shown = sources.Selected.Length == 0 ? sources.Primary : sources.Selected;
            string Option(string url, string label) =>
                $"<option value=\"{WebUtility.HtmlEncode(url)}\"{(url == shown ? " selected" : "")}>{WebUtility.HtmlEncode(label)}</option>";
            return "  <form id=\"arshu-source-add\"><div class=\"field\"><label for=\"arshu-source-url\">Add a source</label><div class=\"get\"><input id=\"arshu-source-url\" type=\"text\" placeholder=\"https://... folder that holds skills.json\"> <button class=\"act\" type=\"submit\">Add</button></div></div></form>\n" +
                "  <div class=\"field\"><label for=\"arshu-source\">Source</label><div class=\"get\"><select id=\"arshu-source\" size=\"" + Math.Max(2, sources.Added.Count + 1) + "\">" +
                Option(sources.Primary, $"Default: {sources.Primary}") + string.Concat(sources.Added.Select(url => Option(url, url))) + "</select>" +
                " <button class=\"act quiet\" type=\"button\" id=\"arshu-source-drop\"" + (sources.Selected.Length == 0 ? " disabled" : "") +
                ">Remove source</button></div></div>\n" +
                SourceScript;
        }

        /// <summary>The script that searches a list by name and shows it a page at a time (lean4 skillCatalogPagingScript).</summary>
        public static string PagingScript(int size) =>
            "  <script>\n" +
            "  (function () {\n" +
            $"    var size = {size};\n" +
            "    Array.prototype.forEach.call(document.querySelectorAll('[data-pane] ul.skills'), function (list) {\n" +
            "      var rows = Array.prototype.slice.call(list.querySelectorAll(':scope > li.skill')), page = 0;\n" +
            "      if (rows.length < 2) return;\n" +
            "      var search = document.createElement('input'), pager = document.createElement('div');\n" +
            "      search.type = 'search';\n" +
            "      search.placeholder = 'Search by skill name';\n" +
            "      search.setAttribute('aria-label', 'Search by skill name');\n" +
            "      pager.className = 'get';\n" +
            "      var back = document.createElement('button'), where = document.createElement('span'), next = document.createElement('button');\n" +
            "      back.type = next.type = 'button';\n" +
            "      back.className = next.className = 'act quiet';\n" +
            "      back.textContent = 'Previous';\n" +
            "      next.textContent = 'Next';\n" +
            "      pager.append(back, ' ', where, ' ', next);\n" +
            "      function show() {\n" +
            "        var word = search.value.trim().toLowerCase();\n" +
            "        var found = rows.filter(function (li) { return Array.prototype.some.call(li.querySelectorAll('.head strong'), function (name) { return name.textContent.toLowerCase().indexOf(word) >= 0; }); });\n" +
            "        var pages = Math.max(1, Math.ceil(found.length / size));\n" +
            "        page = Math.min(page, pages - 1);\n" +
            "        rows.forEach(function (li) { li.style.display = 'none'; });\n" +
            "        found.slice(page * size, page * size + size).forEach(function (li) { li.style.display = ''; });\n" +
            "        where.textContent = found.length ? 'Page ' + (page + 1) + ' of ' + pages + ' (' + found.length + ')' : 'No skill of that name.';\n" +
            "        pager.hidden = found.length > 0 && pages < 2;\n" +
            "        back.hidden = next.hidden = pages < 2;\n" +
            "        back.disabled = page === 0;\n" +
            "        next.disabled = page === pages - 1;\n" +
            "      }\n" +
            "      search.addEventListener('input', function () { page = 0; show(); });\n" +
            "      back.addEventListener('click', function () { page--; show(); });\n" +
            "      next.addEventListener('click', function () { page++; show(); });\n" +
            "      var field = document.createElement('div'), line = document.createElement('div');\n" +
            "      field.className = 'field';\n" +
            "      line.className = 'get';\n" +
            "      line.append(search);\n" +
            "      field.append(line);\n" +
            "      list.before(field);\n" +
            "      list.after(pager);\n" +
            "      show();\n" +
            "    });\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The Share block of the skills that can be packed: a button for each head, and the boxes of its related skills.</summary>
        public static string ShareOf(IReadOnlyList<SkillRow> rows)
        {
            var heads = Heads(rows);
            return ShareHtml(heads.Select(head => head.Entry.Name).ToList(),
                heads.Select(head => (Head: head.Entry.Name, Parts: (IReadOnlyList<string>)PartsOf(rows, head).Select(part => part.Entry.Name).ToList()))
                    .Where(family => family.Parts.Count != 0).ToList());
        }

        /// <summary>The script of the boxes of related skills: a head's Install or Uninstall link names the ticked ones too.</summary>
        public const string FamilyScript =
            "  <script>\n" +
            "  (function () {\n" +
            "    Array.prototype.forEach.call(document.querySelectorAll('li.skill > .family'), function (family) {\n" +
            "      var name = family.getAttribute('data-family');\n" +
            "      ['install', 'remove'].forEach(function (verb) {\n" +
            "        var link = family.parentNode.querySelector(':scope > .get > a[href=\"?' + verb + '=' + name + '\"]');\n" +
            "        if (!link) return;\n" +
            "        function set() {\n" +
            "          var names = [name];\n" +
            "          Array.prototype.forEach.call(family.querySelectorAll(':scope > .get input[data-for=\"' + verb + '\"]:checked'), function (box) { names.push(box.getAttribute('data-part')); });\n" +
            "          link.setAttribute('href', '?' + verb + '=' + names.join('--'));\n" +
            "        }\n" +
            "        family.addEventListener('change', set);\n" +
            "        set();\n" +
            "      });\n" +
            "    });\n" +
            "  })();\n" +
            "  </script>\n";

        /// <summary>The section: the tabs Skills (installed, local, remote, embedded), Share and Help (Feedback). `head` is what it is headed by;
        /// `localNote` what the local group says under its heading (LocalNote).</summary>
public static string Section(SectionHead head, SkillGroups groups, string localNote, RemoteState remote, PageSources? sources = null, int pageSize = 5)
        {
            var (launch, feedbackLink, facts) = head;
            var (embedded, installed, locals, remotes) = groups;
            return SectionStart + Style + AskHtml + TabsHtml +
            "  <div data-pane=\"installed\">\n" +
            GroupHtml(launch, facts, "Installed Skills", InstalledNote, installed) +
            GroupHtml(launch, facts, "Local Skills", localNote, locals) +
            "  </div>\n  <div data-pane=\"remote\">\n" +
            (sources is { } picked ? SourcesHtml(picked) : "") +
            GroupHtml(launch, facts, "Remote Skills", RemoteText(remote), remotes) +
            "  </div>\n  <div data-pane=\"builtin\">\n" +
            GroupHtml(launch, facts, "Embedded Skills", "Built into the launcher.", embedded) +
            "  </div>\n  <div data-pane=\"share\">\n" +
            ShareOf(installed.Concat(locals).Where(row => row.Usable).ToList()) +
            "  </div>\n  <div data-pane=\"help\">\n" +
            FeedbackHtml(launch, feedbackLink) +
            "  </div>\n" +
            Script + PagingScript(pageSize) + TabsScript + FamilyScript + SectionEnd;
        }

        /// <summary>An update note of the first page (slice 5): what it is about (a launcher file or a skill), the words, a download link ("" for
        /// none) and a command that applies it ("" for none).</summary>
        public sealed record UpdateNote(string What, string Text, string Link, string Command);

        /// <summary>The Updates block: a heading with the count and a row a note; "" when there is none.</summary>
        public static string UpdatesHtml(IReadOnlyList<UpdateNote> notes) =>
            notes.Count == 0 ? ""
            : $"  <h2>Updates ({notes.Count})</h2>\n  <ul class=\"skills\">\n" +
                string.Concat(notes.Select(note =>
                    $"    <li class=\"skill\">\n      <div class=\"head\"><strong>{WebUtility.HtmlEncode(note.What)}</strong> " + MarkedTag("warn", "update") + "</div>" +
                    Line("desc", WebUtility.HtmlEncode(note.Text)) +
                    Line("get", (note.Link.Length == 0 ? "" : ButtonLink(note.Link, "Download it")) +
                        (note.Link.Length == 0 || note.Command.Length == 0 ? "" : " or run ") +
                        (note.Command.Length == 0 ? "" : $"<code>{WebUtility.HtmlEncode(note.Command)}</code>")) + "\n    </li>\n")) +
                "  </ul>\n";

        /// <summary>A page with the Updates block put at the top of its skills section, after the section's styles; the page as it was when it has no
        /// section or there is no note.</summary>
        public static string WithUpdates(IReadOnlyList<UpdateNote> notes, string page)
        {
            string mark = SectionStart + Style;
            int at = page.IndexOf(mark, StringComparison.Ordinal);
            return notes.Count == 0 || at < 0 ? page : page[..(at + mark.Length)] + UpdatesHtml(notes) + page[(at + mark.Length)..];
        }

        /// <summary>The names a launch downloads again whenever they are missing, so `--remove-skill` refuses them: the catalog's `default: true`
        /// entries (the older `skills` map is gone, owner 2026-12-15: no backward compatibility).</summary>
        public static List<string> Defaults(IReadOnlyList<CatalogEntry> catalog) =>
            catalog.Where(entry => entry.IsDefault).Select(entry => entry.Name).ToList();

        /// <summary>The rows whose name `names` does not hold (Installed: none of Local or Embedded, owner 2026-12-15).</summary>
        public static List<SkillRow> Apart(IReadOnlyList<string> names, IReadOnlyList<SkillRow> rows) =>
            rows.Where(row => !names.Contains(row.Entry.Name)).ToList();

        /// <summary>A row with a note after its notes ("" leaves it as it is). The page shows the notes on a line of their own, not in the description,
        /// which it may shorten (skills-sim A1, owner 2026-12-15).</summary>
        public static SkillRow WithNote(string note, SkillRow row) =>
            note.Length == 0 ? row : row with { Note = row.Note.Length == 0 ? note : row.Note + " " + note };

        /// <summary>What an Embedded row says when this folder has a skill of its name too, which Installed does not show (owner 2026-12-15); "" otherwise.</summary>
        public static string FolderNote(IReadOnlyList<string> folderNames, string name) =>
            folderNames.Contains(name) ? "This folder also has a skill of this name (Skills of the defaults file or the skills folder)." : "";

        /// <summary>The four groups: embedded, installed, local and remote. Local and Embedded list everything; Installed leaves out the names of Local and
        /// Embedded; Remote lists the whole catalog, its skills on this PC marked (owner 2027-01-02).</summary>
        public static (List<SkillRow> Embedded, List<SkillRow> Installed, List<SkillRow> Local, List<SkillRow> Remote) Groups(IReadOnlyList<ArshuSkill> embedded,
            IReadOnlyList<CatalogEntry> localCatalog, IReadOnlyList<LocalSkill> found, IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<string> updates)
        {
            var embeddedRows = EmbeddedRows(embedded);
            var locals = LocalRows(localCatalog, found);
            var installed = Apart(embeddedRows.Concat(locals).Select(row => row.Entry.Name).ToList(),
                InstalledRows(localCatalog, Defaults(catalog), found).Select(row => WithCatalogSource(catalog, WithCatalogPrice(catalog, WithCatalogKind(catalog, row)))).ToList());
            var folderNames = found.Select(skill => skill.Name).ToList();
            return (embeddedRows.Select(row => WithNote(FolderNote(folderNames, row.Entry.Name), row)).ToList(), installed, locals,
                RemoteRows(catalog, Usable(embedded, found), updates));
        }

        /// <summary>The section from what a tool gathered: the skills it carries, the folder's own catalog (its file and content), the skills found on
        /// this PC, what the remote group shows and the names of the skills with a published update (`updates`). An installed skill is in the installed
        /// group only, unless an update is published: then it is in the remote group too, tagged (slice 6, owner 2026-12-14).</summary>
        public static string SectionOf(SectionHead head, IReadOnlyList<ArshuSkill> embedded, string localFile, string? localText,
            IReadOnlyList<LocalSkill> found, (RemoteState State, List<CatalogEntry> Entries) remote, IReadOnlyList<string> updates,
            PageSources? sources = null, int pageSize = 5)
        {
            var localCatalog = LocalOf(localFile, localText);
            var groups = Groups(embedded, localCatalog.Entries, found, remote.Entries, updates);
            return Section(head, new SkillGroups(groups.Embedded, groups.Installed, groups.Local, groups.Remote), LocalNote(localCatalog.Why), remote.State, sources, pageSize);
        }

        /// <summary>The end of a page's body, which the section goes before.</summary>
        public const string BodyEnd = "</body>";

        /// <summary>The page with the section: in place of the section it already has, else before the end of its body; unchanged when it has neither.</summary>
        public static string WithSection(string page, string listing)
        {
            string[] parts = page.Split(SectionStart);
            if (parts.Length == 2)
            {
                string[] rest = parts[1].Split(SectionEnd);
                return rest.Length == 2 ? parts[0] + listing + rest[1] : page;
            }
            if (parts.Length == 1)
            {
                string[] body = page.Split(BodyEnd);
                return body.Length == 2 ? body[0] + listing + BodyEnd + body[1] : page;
            }
            return page;
        }

        /// <summary>The skill --skill names when the tool cannot start on it: a name that is not "" and that `has` does not know (the tool carries it,
        /// the defaults file or the skills folder has it); null when no skill is named. A tool whose defaults cannot be read has every name, so the
        /// launch refuses them instead of downloading (lean4 skillCatalogWanted).</summary>
        public static string? Wanted(string? skill, Func<string, bool> has) => skill is { } name && name.Length > 0 && !has(name) ? name : null;
    }
}

/// <summary>
/// ArshuCore.SkillCatalogIO, the csharp side of lean4/ArshuCore/ArshuCore/SkillCatalogIOAST.lean: what a launcher reads to list the skills on its
/// first page (PLAN_SKILLS_DOWNLOAD.md): the skills found on this PC, the folder's own `skills.json`, and the remote catalog with its cache file.
/// Every decision is SkillCatalogAST's (which address, whether it is asked, what is kept, what the page says); here are only the reads and the one
/// write of the cache file. What a tool owns (its tag, its embedded skills, its session folder, its SkillsRemote) comes in as a parameter. A core
/// file for `#:include ../ArshuCore/SkillCatalogIOAST.cs` (after SkillCatalogAST.cs, SkillFetchAST.cs, TextAST.cs, ProcessAST.cs, PathAST.cs, PathCombineAllAST.cs and
/// PathDirectoryAST.cs): no Main; a tool says `using static SkillCatalogIOAST;`. lean4's `env` is Environment.GetEnvironmentVariable and `utcTicks`
/// is DateTime.UtcNow in 100 ns ticks since 1970-01-01 (the epoch of the cache file, as lean4 writes it).
/// </summary>
static class SkillCatalogIOAST
{
    internal static class SkillCatalogIO
    {
        /// <summary>The cache of the remote catalog, in the tool's session folder.</summary>
        public const string CacheName = "skills-remote.txt";

        private static readonly UTF8Encoding Utf8 = new(false, true);

        /// <summary>Whether a path is a file that is there.</summary>
        public static bool FileThere(string file) => File.Exists(file) && !Directory.Exists(file);

        /// <summary>The skills in the skills folder: every folder named as a skill that holds a SKILL.md, as name -> path of its SKILL.md, in name
        /// order. Whether a tool carries it or Skills names it too is the tool's to decide from this list; a catalog skill the launcher downloaded
        /// is found here (lean4 skillCatalogIOSkillsIn).</summary>
        public static IReadOnlyDictionary<string, string> SkillsIn(string skillsFolder)
        {
            var found = new Dictionary<string, string>();
            if (Directory.Exists(skillsFolder))
                foreach (string dir in Directory.GetDirectories(skillsFolder).Select(d => Path.GetFileName(d)).Order(Comparer<string>.Create((a, b) => a == b ? 0 : SkillCatalog.NameBefore(a, b) ? -1 : 1)))
                {
                    string file = PathAST.Combine(PathAST.Combine(skillsFolder, dir), "SKILL.md");
                    if (SkillCatalog.FoundSkill(SkillCore.IsSkillName(dir), FileThere(file), dir, file) is var (name, path)) found[name] = path;
                }
            return found;
        }

        /// <summary>The skills a launch can start from the skills folder: its own (SkillsIn), then those a project folder there keeps in a skills
        /// folder of its own (&lt;project&gt;/skills/&lt;name&gt;/SKILL.md), in project then name order. A name is listed once: the first wins.
        /// Updating and removing skills look only at the folder's own (lean4 skillCatalogIOFoundSkills).</summary>
        public static IReadOnlyDictionary<string, string> FoundSkills(string skillsFolder)
        {
            var found = new Dictionary<string, string>(SkillsIn(skillsFolder));
            if (Directory.Exists(skillsFolder))
                foreach (string project in Directory.GetDirectories(skillsFolder).Select(d => Path.GetFileName(d)).Order(Comparer<string>.Create((a, b) => a == b ? 0 : SkillCatalog.NameBefore(a, b) ? -1 : 1)))
                    foreach (var (name, path) in SkillsIn(PathAST.Combine(PathAST.Combine(skillsFolder, project), "skills")))
                        found.TryAdd(name, path);
            return found;
        }

        /// <summary>A file's text when it is there, null when it is not.</summary>
        public static string? ReadIf(string file) => FileThere(file) ? Utf8.GetString(File.ReadAllBytes(file)) : null;

        /// <summary>A skill found on this PC with what the first page says of it: its SKILL.md's text, the names of the files beside it, whether it is in
        /// the skills folder `skillsFolder` and the source its install record there names.</summary>
        public static SkillCatalog.LocalSkill LocalAt(string skillsFolder, (string Name, string Path) found)
        {
            bool inFolder = SkillCatalog.InFolder(skillsFolder, found.Name, found.Path);
            string origin = SkillCatalog.OriginOf(ReadIf(PathAST.Combine(PathAST.Combine(skillsFolder, found.Name), SkillOciAST.SkillOci.RecordName)));
            if (!FileThere(found.Path)) return new SkillCatalog.LocalSkill(found.Name, false, "", new List<string>(), inFolder, origin);
            var beside = Directory.EnumerateFileSystemEntries(PathDirectoryAST.DirectoryName(found.Path)).Select(entry => Path.GetFileName(entry)).ToList();
            return new SkillCatalog.LocalSkill(found.Name, true, Utf8.GetString(File.ReadAllBytes(found.Path)), beside, inFolder, origin);
        }

        /// <summary>The first address that answers, with its text; else why the last one asked did not (curl, with short waits: 2 s to connect, 3 s in
        /// all, 1 MB at most).</summary>
        public static ((string Url, string Text)? Answer, string Why) Ask(IReadOnlyList<string> urls)
        {
            string why = "";
            foreach (string url in urls)
            {
                var (output, code) = ProcessAST.RunTool("curl", new[] { "-fsSL", "--connect-timeout", "2", "--max-time", "3", "--max-filesize", "1048576", url });
                if (code == 0) return ((url, output), "");
                why = TextAST.AsciiTrim(output);
            }
            return (null, why);
        }

        /// <summary>What the remote group of the first page shows. The address is asked only when no cache stands in for it (SkillCatalog.Asks), and the
        /// cache file then records the asking, so a launch waits on the network at most once a day, once an hour while the address does not answer.</summary>
        public static (SkillCatalog.RemoteState State, List<SkillCatalog.CatalogEntry> Entries) RemoteRead(
            string tag, string remote, string builtInRemote, string deskDir)
        {
            string named = Environment.GetEnvironmentVariable("ARSHU_SKILLS_CATALOG") ?? "";
            if (SkillCatalog.NamedProblem(named) is { } problem) Console.WriteLine($"[{tag}] {problem}");
            var urls = SkillCatalog.Urls(named, remote, builtInRemote);
            string cacheFile = PathAST.Combine(deskDir, CacheName);
            var cache = ReadIf(cacheFile) is { } cacheText ? SkillCatalog.CacheRead(cacheText) : null;
            long now = DateTime.UtcNow.Ticks - DateTime.UnixEpoch.Ticks;
            if (!SkillCatalog.Asks(now, cache, urls)) return SkillCatalog.RemoteOf(now, null, "", cache, urls);
            var (answer, why) = Ask(urls);
            var kept = SkillCatalog.CacheAfter(now, answer, cache, urls);
            File.WriteAllText(cacheFile, SkillCatalog.CacheText(kept), new UTF8Encoding(false));
            return SkillCatalog.RemoteOf(now, answer, why, kept, urls);
        }

        /// <summary>A tool's catalog and skills folder: `tag` the tool's name in its console lines, the catalog at `remote` (cached in `deskDir`;
        /// `builtIn` the built-in catalog) and the folder its skills are in (lean4 CatalogPlace).</summary>
        public sealed record CatalogPlace(string Tag, string Remote, string BuiltIn, string DeskDir, string SkillsFolder,
            SkillCatalog.PageSources? Sources = null, int PageSize = 5);

        /// <summary>What an added source offers: none of it is a default, so nothing of it is said to come by itself (lean4 skillCatalogIOAdded).</summary>
        public static (SkillCatalog.RemoteState State, List<SkillCatalog.CatalogEntry> Entries) Added(SkillCatalog.PageSources? sources,
            (SkillCatalog.RemoteState State, List<SkillCatalog.CatalogEntry> Entries) remote) =>
            sources is not { Selected.Length: > 0 } ? remote : (remote.State, remote.Entries.Select(entry => entry with { IsDefault = false }).ToList());

        /// <summary>The section of the first page that lists the skills: remote, installed, local and embedded. `found` are the skills of this PC besides
        /// the embedded ones, each with the path of its SKILL.md; `head` the section's command, feedback link and facts; `updates` the names of the
        /// skills with a published update.</summary>
        public static string SectionRead(CatalogPlace place, SkillCatalog.SectionHead head, string workspaceDir, IReadOnlyList<string> updates,
            IReadOnlyList<ArshuSkill> embedded, IReadOnlyList<(string Name, string Path)> found)
        {
            var (tag, remote, builtInRemote, deskDir, skillsFolder, sources, pageSize) = place;
            string localFile = PathAST.Combine(workspaceDir, SkillFetch.ManifestName);
            return SkillCatalog.SectionOf(head, embedded, localFile, ReadIf(localFile), found.Select(skill => LocalAt(skillsFolder, skill)).ToList(),
                Added(sources, RemoteRead(tag, remote, builtInRemote, deskDir)), updates, sources, pageSize);
        }

        /// <summary>The first page with its list of skills. A list that cannot be made does not stop the launch: the page goes without it and the console
        /// says why.</summary>
        public static string Page(string tag, string launch, string feedbackLink, string page, string workspaceDir, string deskDir, string remote, string builtInRemote, string skillsFolder,
            IReadOnlyList<(string Name, string Value)> facts, IReadOnlyList<string> updates, IReadOnlyList<ArshuSkill> embedded, IReadOnlyList<(string Name, string Path)> found,
            SkillCatalog.PageSources? sources = null, int pageSize = 5)
        {
            try
            {
                return SkillCatalog.WithSection(page, SectionRead(new CatalogPlace(tag, remote, builtInRemote, deskDir, skillsFolder, sources, pageSize), new SkillCatalog.SectionHead(launch, feedbackLink, facts),
                    workspaceDir, updates, embedded, found));
            }
            catch (Exception e)
            {
                Console.WriteLine($"[{tag}] the first page lists no skills: {e.Message}");
                return page;
            }
        }
    }
}

/// <summary>
/// ArshuCore.SkillManifest, the rules a skill's `skill.json` keeps and its text, the csharp side of lean4/ArshuCore/ArshuCore/SkillManifestRulesAST.lean
/// (PLAN_SKILLS_DOWNLOAD slices 4 and 5): what a path and a hash may be, which files fit a kind, the caps (50 files, 10 MB a skill, 2 MB a file:
/// decision 11), why a manifest or a download is refused, and the text the skill's build writes (decision 5). The part ArshuBuildAST's
/// `--skill-manifest` includes; reading a manifest and downloading by it is SkillManifestAST.cs (the same partial class). A core file for
/// `#:include ../ArshuCore/SkillManifestRulesAST.cs` (after TextAST.cs and SkillKindAST.cs): no Main; a tool says `using static SkillManifestAST;`.
/// </summary>
static partial class SkillManifestAST
{
    internal static partial class SkillManifest
    {
        /// <summary>The manifest's name, beside the skill's files at its source.</summary>
        public const string Name = "skill.json";

        /// <summary>At most this many files in a skill.</summary>
        public const int MaxFiles = 50;

        /// <summary>At most this many bytes in a skill, all files together: 10 MB.</summary>
        public const long MaxTotal = 10L * 1024 * 1024;

        /// <summary>At most this many bytes in one file: 2 MB.</summary>
        public const long MaxFile = 2L * 1024 * 1024;

        /// <summary>The longest path, in characters.</summary>
        public const int MaxPath = 200;

        /// <summary>The most names in a path (folders and the file).</summary>
        public const int MaxDepth = 8;

        /// <summary>A character of a name in a path: an ASCII letter or digit, `.`, `_` or `-`.</summary>
        public static bool NameChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-';

        /// <summary>One name of a path: not empty, not `.` or `..`, of name characters only.</summary>
        public static bool ValidName(string name) => name.Length > 0 && name != "." && name != ".." && name.All(NameChar);

        /// <summary>A path in a skill: names joined by single `/`, so no `..`, no empty part, no leading `/`, no drive and no backslash; at most
        /// MaxPath characters and MaxDepth names.</summary>
        public static bool ValidPath(string path)
        {
            string[] names = path.Split('/');
            return path.Length <= MaxPath && names.Length <= MaxDepth && names.All(ValidName);
        }

        /// <summary>A SHA-256 as the manifest writes it: 64 lower-case hex digits.</summary>
        public static bool ValidHash(string hash) => hash.Length == 64 && hash.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');

        /// <summary>A file a markdown skill may carry: the harness only reads it.</summary>
        public static bool TextFile(string path) => SkillCatalog.Extension(path) is "md" or "txt" or "json" or "csv" or "yaml" or "yml";

        /// <summary>A page file a node skill's helper serves to the browser (slice 5: the Local AI workshop's prebuilt lessons): html, css and svg. Not
        /// for a markdown skill, which the harness only reads.</summary>
        public static bool PageFile(string path) => SkillCatalog.Extension(path) is "html" or "htm" or "css" or "svg";

        /// <summary>Whether a file fits the kind the manifest states: a markdown skill carries text only, a node skill text, JavaScript and the pages
        /// its helper serves, a native or mixed skill anything (it says it runs a program); an unknown kind fits nothing. The kind is checked, not
        /// believed.</summary>
        public static bool Fits(SkillCatalog.SkillKind kind, string path) => kind switch
        {
            SkillCatalog.SkillKind.Markdown => TextFile(path),
            SkillCatalog.SkillKind.Node => TextFile(path) || SkillCatalog.ScriptFile(path) || PageFile(path),
            SkillCatalog.SkillKind.Native => true,
            SkillCatalog.SkillKind.Mixed => true,
            _ => false,
        };

        /// <summary>Why a manifest, or what was downloaded for it, is refused.</summary>
        public enum ProblemKind { NotJson, NoKind, NoFiles, TooManyFiles, BadPath, BadHash, Duplicate, KindDiffers, Misfit, NoSkillMd, HashMismatch, FileTooBig, TooBig }

        /// <summary>A problem with what it names: a path, a count or size, the kinds (lean4 SkillManifestProblem).</summary>
        public sealed record Problem(ProblemKind Kind, string Path = "", long Size = 0,
            SkillCatalog.SkillKind Stated = SkillCatalog.SkillKind.Unknown, SkillCatalog.SkillKind Catalog = SkillCatalog.SkillKind.Unknown);

        /// <summary>The reason in words, as a launch prints it after the skill's name.</summary>
        public static string ProblemMessage(Problem problem) => problem.Kind switch
        {
            ProblemKind.NotJson => $"its {Name} is not JSON",
            ProblemKind.NoKind => $"its {Name} has no kind of markdown, node, native or mixed",
            ProblemKind.NoFiles => $"its {Name} has no \"files\" object of paths and SHA-256 hashes",
            ProblemKind.TooManyFiles => $"it has {problem.Size} files; a skill has at most {MaxFiles}",
            ProblemKind.BadPath => $"'{problem.Path}' is no path of names (letters, digits, . _ -) joined by /",
            ProblemKind.BadHash => $"the hash of '{problem.Path}' is no SHA-256 of 64 lower-case hex digits",
            ProblemKind.Duplicate => $"'{problem.Path}' is listed twice",
            ProblemKind.KindDiffers => $"its {Name} says {SkillCatalog.KindWord(problem.Stated)}, the catalog {SkillCatalog.KindWord(problem.Catalog)}",
            ProblemKind.Misfit => $"a {SkillCatalog.KindWord(problem.Stated)} skill may not carry '{problem.Path}'",
            ProblemKind.NoSkillMd => "it has no SKILL.md",
            ProblemKind.HashMismatch => $"'{problem.Path}' does not match its SHA-256: nothing was written",
            ProblemKind.FileTooBig => $"'{problem.Path}' has {problem.Size} bytes; a file has at most {MaxFile}",
            _ => $"it has {problem.Size} bytes; a skill has at most {MaxTotal}",
        };

        /// <summary>The first path listed before, if any.</summary>
        public static string? FirstDuplicate(IEnumerable<string> paths)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in paths)
                if (!seen.Add(path)) return path;
            return null;
        }

        /// <summary>The first problem of a manifest's files for its kind: count, paths, hashes, duplicates, the fit to the kind, SKILL.md at the top.</summary>
        public static Problem? FilesProblem(SkillCatalog.SkillKind kind, IReadOnlyList<(string Path, string Hash)> files)
        {
            if (files.Count == 0) return new Problem(ProblemKind.NoFiles);
            if (files.Count > MaxFiles) return new Problem(ProblemKind.TooManyFiles, Size: files.Count);
            if (files.FirstOrDefault(f => !ValidPath(f.Path)).Path is { } badPath) return new Problem(ProblemKind.BadPath, badPath);
            if (files.FirstOrDefault(f => !ValidHash(f.Hash)).Path is { } badHash) return new Problem(ProblemKind.BadHash, badHash);
            if (FirstDuplicate(files.Select(f => f.Path)) is { } duplicate) return new Problem(ProblemKind.Duplicate, duplicate);
            if (files.FirstOrDefault(f => !Fits(kind, f.Path)).Path is { } misfit) return new Problem(ProblemKind.Misfit, misfit, Stated: kind);
            return files.Any(f => f.Path == "SKILL.md") ? null : new Problem(ProblemKind.NoSkillMd);
        }

        /// <summary>The downloaded files checked before any is written: for each (path, SHA-256 in the manifest, SHA-256 of the bytes, size), the hash
        /// must match and the file fit the per-file cap; all together fit the per-skill cap. The first problem, or null: then all are written.</summary>
        public static Problem? DownloadProblem(IReadOnlyList<(string Path, string Want, string Actual, long Size)> got)
        {
            foreach (var f in got) if (f.Want != f.Actual) return new Problem(ProblemKind.HashMismatch, f.Path);
            foreach (var f in got) if (f.Size > MaxFile) return new Problem(ProblemKind.FileTooBig, f.Path, f.Size);
            long total = got.Sum(f => f.Size);
            return total > MaxTotal ? new Problem(ProblemKind.TooBig, Size: total) : null;
        }

        /// <summary>A hex digit, lower case, of a half byte (n &lt; 16).</summary>
        public static char Nibble(int n) => (char)(n < 10 ? 48 + n : 87 + n);

        /// <summary>Bytes as the manifest writes a SHA-256: two lower-case hex digits a byte.</summary>
        public static string Hex(IEnumerable<byte> bytes) => string.Concat(bytes.Select(b => $"{Nibble(b / 16)}{Nibble(b % 16)}"));

        /// <summary>The text of a skill's manifest as the skill's build writes it (decision 5): its kind and its files sorted by path, one a line.</summary>
        public static string Text(SkillCatalog.SkillKind kind, IReadOnlyList<(string Path, string Hash)> files) =>
            $"{{\n  \"kind\": \"{SkillCatalog.KindWord(kind)}\",\n  \"files\": {{\n" +
            string.Join(",\n", files.OrderBy(f => f.Path, StringComparer.Ordinal).Select(f => $"    \"{f.Path}\": \"{f.Hash}\"")) + "\n  }\n}\n";
    }
}

/// <summary>
/// ArshuCore.SkillOci, the csharp side of lean4/ArshuCore/ArshuCore/SkillOciAST.lean: a skill packaged as an OCI artifact (PLAN_SKILLS_DOWNLOAD slice 6,
/// owner decisions 2026-12-14): an OCI image manifest whose config is `{name, version, kind, description, requires, platforms}` and whose layers are one
/// raw file each (`vnd.arshu.skill.file.v1`; the title annotation is the file's path, the part annotation the part it belongs to). Here is what the packer
/// (SkillOciPackAST.cs) and the launchers (SkillOciReadAST.cs) share, and nothing that reads a file or the network: the names, the data (layer, config,
/// manifest), the part rules and the kind/part check, why a manifest is refused, the rules of the layers, the check of a manifest against its config and
/// the manifest's JSON text. How a manifest is read, updated and recorded is SkillOciReadAST.cs; what the packer writes is SkillOciPackAST.cs (the same
/// partial class); download and install are SkillDownloadIOAST.cs. A core file for `#:include ../ArshuCore/SkillOciAST.cs` (after JsonAST.cs, TextAST.cs,
/// SkillKindAST.cs and SkillManifestRulesAST.cs): no Main; a tool says `using static SkillOciAST;`. lean4's JsonValue is System.Text.Json here
/// (JsonElement read, JsonNode written; Utf8JsonWriter's default encoder escapes `+` as \u002B as lean4's jsonString does), and lean4's Nat is a long (a number
/// past it reads as long.MaxValue, which every cap refuses).
/// </summary>
static partial class SkillOciAST
{
    internal static partial class SkillOci
    {
        // ---- Names ----

        /// <summary>The manifest's media type.</summary>
        public const string ManifestType = "application/vnd.oci.image.manifest.v1+json";

        /// <summary>The manifest's artifact type: a skill.</summary>
        public const string ArtifactType = "application/vnd.arshu.skill.v1";

        /// <summary>The config's media type.</summary>
        public const string ConfigType = "application/vnd.arshu.skill.config.v1+json";

        /// <summary>The layer's media type: a file's bytes as they are. The only layer type read for now (tar layers come later).</summary>
        public const string FileType = "application/vnd.arshu.skill.file.v1";

        /// <summary>The annotation that holds a layer's path.</summary>
        public const string TitleKey = "org.opencontainers.image.title";

        /// <summary>The annotation that holds a layer's part.</summary>
        public const string PartKey = "vnd.arshu.skill.part";

        /// <summary>The install record, kept in the skill's folder.</summary>
        public const string RecordName = ".skill-manifest.json";

        /// <summary>The manifest's file name beside its blobs.</summary>
        public const string ManifestFile = "manifest.json";

        // ---- The data ----

        /// <summary>One layer: a file of the skill, the part it belongs to, the SHA-256 of its bytes (lower-case hex) and its size.</summary>
        public sealed record OciLayer(string Path, string Part, string Hex, long Size);

        /// <summary>A skill's config.</summary>
        public sealed record OciConfig(string Name, string Version, SkillCatalog.SkillKind Kind, string Description, IReadOnlyList<string> Requires, IReadOnlyList<string> Platforms);

        /// <summary>A manifest, read: the config's SHA-256 and size and the layers in the manifest's order.</summary>
        public sealed record OciManifest(string ConfigHex, long ConfigSize, IReadOnlyList<OciLayer> Layers);

        // ---- Digests ----

        /// <summary>The text of a digest: `sha256:` and the 64 hex digits.</summary>
        public static string DigestText(string hex) => "sha256:" + hex;

        // ---- Parts ----

        /// <summary>The operating systems a native part names.</summary>
        public static readonly string[] Oses = { "win", "osx", "linux" };

        /// <summary>The architectures a native part names.</summary>
        public static readonly string[] Arches = { "x64", "arm64" };

        /// <summary>The native part of one platform.</summary>
        public static string Platform(string os, string arch) => "native-" + os + "-" + arch;

        /// <summary>A native part: `native-&lt;os&gt;-&lt;arch&gt;` for an operating system and an architecture listed.</summary>
        public static bool IsNative(string part) => Oses.Any(os => Arches.Any(arch => part == Platform(os, arch)));

        /// <summary>A part: `skill`, `pages`, `code` or a native part.</summary>
        public static bool ValidPart(string part) => part == "skill" || part == "pages" || part == "code" || IsNative(part);

        /// <summary>A page file a helper serves, images included.</summary>
        public static bool PageFile(string path) => SkillCatalog.Extension(path) is "html" or "htm" or "css" or "svg" or "png" or "jpg" or "jpeg" or "gif" or "ico" or "webp";

        /// <summary>Whether a file belongs to a part: `skill` the text files, `pages` the pages, `code` the scripts Node.js runs and C# scripts, a native part any file.</summary>
        public static bool FitsPart(string part, string path) =>
            part == "skill" ? SkillManifest.TextFile(path)
            : part == "pages" ? PageFile(path)
            : part == "code" ? SkillCatalog.ScriptFile(path) || SkillCatalog.CSharpFile(path)
            : IsNative(part);

        /// <summary>Whether a kind may carry a part: markdown `skill` and `pages`; node also `code`; native `skill`, `pages` and the native parts; mixed
        /// every part; an unknown kind none.</summary>
        public static bool KindAllows(SkillCatalog.SkillKind kind, string part) => kind switch
        {
            SkillCatalog.SkillKind.Markdown => part == "skill" || part == "pages",
            SkillCatalog.SkillKind.Node => part == "skill" || part == "pages" || part == "code",
            SkillCatalog.SkillKind.Native => part == "skill" || part == "pages" || IsNative(part),
            SkillCatalog.SkillKind.Mixed => ValidPart(part),
            _ => false,
        };

        /// <summary>Whether a kind may carry a layer: its part, and no C# script in a `node` skill (it runs a program, so the skill says native or mixed).</summary>
        public static bool KindAllowsLayer(SkillCatalog.SkillKind kind, OciLayer layer) =>
            KindAllows(kind, layer.Part) && !(kind == SkillCatalog.SkillKind.Node && SkillCatalog.CSharpFile(layer.Path));

        // ---- Why a manifest is refused ----

        /// <summary>Why a manifest, a config or what was downloaded for them is refused.</summary>
        public enum ProblemKind
        {
            NotJson, NotManifest, ArtifactType, LayerType, BadDigest, NoTitle, BadPath, BadPart, Duplicate, MisfitPart, KindPart, NoSkillMd, TooManyFiles,
            FileTooBig, TooBig, ConfigBad, NameDiffers, KindDiffers, ManifestDigest, SizeMismatch, HashMismatch,
        }

        /// <summary>A problem with what it names: Text and Other are the strings of the lean4 constructor in order (found and path of a layer type, a
        /// part and a path, the name the config gives and the one wanted, the digest wanted and the one got), Size a count or size, Stated and Catalog
        /// the kinds (lean4 SkillOciProblem).</summary>
        public sealed record SkillOciProblem(ProblemKind Kind, string Text = "", string Other = "", long Size = 0,
            SkillCatalog.SkillKind Stated = SkillCatalog.SkillKind.Unknown, SkillCatalog.SkillKind Catalog = SkillCatalog.SkillKind.Unknown);

        /// <summary>The reason in words, as a launch prints it after the skill's name.</summary>
        public static string ProblemMessage(SkillOciProblem problem) => problem.Kind switch
        {
            ProblemKind.NotJson => $"its {ManifestFile} is not JSON",
            ProblemKind.NotManifest => "its manifest is no OCI image manifest (schemaVersion 2, a config and layers)",
            ProblemKind.ArtifactType => $"its artifactType is '{problem.Text}', not {ArtifactType}",
            ProblemKind.LayerType => $"the layer '{problem.Other}' has the type {problem.Text}; this launcher reads only {FileType} (a newer launcher may read the other)",
            ProblemKind.BadDigest => $"{problem.Text} is no sha256 digest of 64 lower-case hex digits",
            ProblemKind.NoTitle => "a layer has no title (its path)",
            ProblemKind.BadPath => $"'{problem.Text}' is no path of names (letters, digits, . _ -) joined by /",
            ProblemKind.BadPart => $"'{problem.Text}' is no part (skill, pages, code or native-<os>-<arch>)",
            ProblemKind.Duplicate => $"'{problem.Text}' is listed twice",
            ProblemKind.MisfitPart => $"'{problem.Other}' does not belong to the part '{problem.Text}'",
            ProblemKind.KindPart => $"a {SkillCatalog.KindWord(problem.Stated)} skill may not carry the part '{problem.Text}'",
            ProblemKind.NoSkillMd => "it has no SKILL.md in its skill part",
            ProblemKind.TooManyFiles => $"it has {problem.Size} files; a skill has at most {SkillManifest.MaxFiles}",
            ProblemKind.FileTooBig => $"'{problem.Text}' has {problem.Size} bytes; a file has at most {SkillManifest.MaxFile}",
            ProblemKind.TooBig => $"it has {problem.Size} bytes; a skill has at most {SkillManifest.MaxTotal}",
            ProblemKind.ConfigBad => "its config is no skill config (name, version, kind, description, requires, platforms)",
            ProblemKind.NameDiffers => $"its config names the skill '{problem.Text}', not '{problem.Other}'",
            ProblemKind.KindDiffers => $"its config says {SkillCatalog.KindWord(problem.Stated)}, the catalog {SkillCatalog.KindWord(problem.Catalog)}",
            ProblemKind.ManifestDigest => $"its manifest has the SHA-256 {problem.Other}, not the {problem.Text} that was named",
            ProblemKind.SizeMismatch => $"'{problem.Text}' does not have the size its manifest declares: nothing was written",
            _ => $"'{problem.Text}' does not match its SHA-256: nothing was written",
        };

        // ---- The rules of the layers and of a config's words ----

        /// <summary>The first problem in a manifest's layers that one layer shows: more files than a skill may have, a path that is no path, a part that is
        /// no part, a digest that is no hash, a file past its cap.</summary>
        public static SkillOciProblem? LayersFieldProblem(IReadOnlyList<OciLayer> layers)
        {
            if (layers.Count > SkillManifest.MaxFiles) return new SkillOciProblem(ProblemKind.TooManyFiles, Size: layers.Count);
            if (layers.FirstOrDefault(l => !SkillManifest.ValidPath(l.Path)) is { } badPath) return new SkillOciProblem(ProblemKind.BadPath, badPath.Path);
            if (layers.FirstOrDefault(l => !ValidPart(l.Part)) is { } badPart) return new SkillOciProblem(ProblemKind.BadPart, badPart.Part);
            if (layers.FirstOrDefault(l => !SkillManifest.ValidHash(l.Hex)) is { } badHash) return new SkillOciProblem(ProblemKind.BadDigest, $"the digest of '{badHash.Path}'");
            return layers.FirstOrDefault(l => l.Size > SkillManifest.MaxFile) is { } big ? new SkillOciProblem(ProblemKind.FileTooBig, big.Path, Size: big.Size) : null;
        }

        /// <summary>The first problem of a manifest's layers: a path that is no path, a part that is no part, a digest that is no hash, a file or a skill
        /// past its cap, a path twice, a file that does not belong to its part, no SKILL.md in the skill part, more files than a skill may have.</summary>
        public static SkillOciProblem? LayersProblem(IReadOnlyList<OciLayer> layers)
        {
            if (LayersFieldProblem(layers) is { } field) return field;
            long total = layers.Sum(l => l.Size);
            if (total > SkillManifest.MaxTotal) return new SkillOciProblem(ProblemKind.TooBig, Size: total);
            if (SkillManifest.FirstDuplicate(layers.Select(l => l.Path)) is { } duplicate) return new SkillOciProblem(ProblemKind.Duplicate, duplicate);
            if (layers.FirstOrDefault(l => !FitsPart(l.Part, l.Path)) is { } misfit) return new SkillOciProblem(ProblemKind.MisfitPart, misfit.Part, misfit.Path);
            return layers.Any(l => l.Path == "SKILL.md" && l.Part == "skill") ? null : new SkillOciProblem(ProblemKind.NoSkillMd);
        }

        /// <summary>A one-line text: no control character.</summary>
        public static bool Plain(string text) => text.All(c => 32 <= c && c != 127);

        /// <summary>A short word of one line (a version, a requirement, a platform): at most 40 characters.</summary>
        public static bool Word(string text) => Plain(text) && text.EnumerateRunes().Count() <= 40;

        // ---- Checking a manifest against its config and the catalog ----

        /// <summary>The config against the name wanted (the catalog's, or the one `--install-skill` takes from the config itself), the catalog's kind
        /// when there is one, and the layers: every layer's part must be allowed by the config's kind.</summary>
        public static SkillOciProblem? Check(OciManifest manifest, OciConfig config, string wantName, SkillCatalog.SkillKind? catalogKind)
        {
            if (config.Name != wantName) return new SkillOciProblem(ProblemKind.NameDiffers, config.Name, wantName);
            if (catalogKind is { } kind && config.Kind != kind) return new SkillOciProblem(ProblemKind.KindDiffers, Stated: config.Kind, Catalog: kind);
            return manifest.Layers.FirstOrDefault(l => !KindAllowsLayer(config.Kind, l)) is { } layer
                ? new SkillOciProblem(ProblemKind.KindPart, layer.Part, Stated: config.Kind) : null;
        }

        /// <summary>The total size of layers, in bytes.</summary>
        public static long TotalSize(IReadOnlyList<OciLayer> layers) => layers.Sum(l => l.Size);

        // ---- The manifest as JSON text ----

        /// <summary>A JSON value as compact text: no space, members and items in their order, strings as Utf8JsonWriter's default encoder writes them
        /// (lean4 skillOciRender; the pair is declared in csharp/ToolsStructure/bclSubstitutes.json).</summary>
        public static string Render(JsonNode node)
        {
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer)) node.WriteTo(writer);
            return Encoding.UTF8.GetString(buffer.WrittenSpan);
        }

        /// <summary>The order of parts: skill, pages, code, then the native ones.</summary>
        public static int PartRank(string part) => part == "skill" ? 0 : part == "pages" ? 1 : part == "code" ? 2 : 3;

        /// <summary>The layers in the order the packer writes them: by part order, then part name, then path (a stable sort).</summary>
        public static List<OciLayer> SortLayers(IReadOnlyList<OciLayer> layers) =>
            layers.OrderBy(l => PartRank(l.Part)).ThenBy(l => l.Part, StringComparer.Ordinal).ThenBy(l => l.Path, StringComparer.Ordinal).ToList();

        /// <summary>A layer as JSON.</summary>
        public static JsonNode LayerValue(OciLayer layer) => new JsonObject
        {
            ["mediaType"] = FileType,
            ["digest"] = DigestText(layer.Hex),
            ["size"] = layer.Size,
            ["annotations"] = new JsonObject { [TitleKey] = layer.Path, [PartKey] = layer.Part },
        };

        /// <summary>A manifest as JSON: its config and its layers, sorted.</summary>
        public static JsonNode ManifestValue(string configHex, long configSize, IReadOnlyList<OciLayer> layers) => new JsonObject
        {
            ["schemaVersion"] = 2,
            ["mediaType"] = ManifestType,
            ["artifactType"] = ArtifactType,
            ["config"] = new JsonObject { ["mediaType"] = ConfigType, ["digest"] = DigestText(configHex), ["size"] = configSize },
            ["layers"] = new JsonArray(SortLayers(layers).Select(LayerValue).ToArray()),
        };
    }
}

/// <summary>
/// ArshuCore.SkillOci, what a launcher does with a skill's OCI manifest: the csharp side of lean4/ArshuCore/ArshuCore/SkillOciReadAST.lean
/// (PLAN_SKILLS_DOWNLOAD slice 6): how a manifest and a config are read (and the problem each refusal names), the checks against the name and the
/// download, the files this PC wants (the platform's native layers), the paths an update may remove, the files the user already had at install (kept),
/// the `url@sha256:&lt;hex&gt;` reference, the install record, where the blobs are and what the launcher says. The packer includes none of it. The shared
/// half is SkillOciAST.cs (the same partial class). A core file for `#:include ../ArshuCore/SkillOciReadAST.cs` (after SkillOciAST.cs and
/// SkillCoreAST.cs): no Main; a tool says `using static SkillOciAST;`.
/// </summary>
static partial class SkillOciAST
{
    internal static partial class SkillOci
    {
        // ---- Names ----

        /// <summary>The longest config blob the launcher reads: 64 KB.</summary>
        public const long MaxConfig = 65536;

        // ---- The data ----

        /// <summary>The install record: where the manifest came from, its SHA-256, the manifest as written and the files the user already had at install
        /// (path, SHA-256 on disk), which an update never replaces, removes nor counts as changed.</summary>
        public sealed record OciRecord(string Source, string Digest, OciManifest Manifest, IReadOnlyList<(string Path, string Hash)> Kept);

        // ---- Digests ----

        /// <summary>The 64 hex digits of `sha256:&lt;hex&gt;`; null for any other text.</summary>
        public static string? Digest(string text) =>
            text.StartsWith("sha256:", StringComparison.Ordinal) && SkillManifest.ValidHash(text[7..]) ? text[7..] : null;

        // ---- Parts ----

        /// <summary>The platform of a Lean target triple: windows, apple (osx) or else linux; aarch64 or arm64 is arm64, else x64.</summary>
        public static string PlatformOf(string target)
        {
            string os = target.Contains("windows", StringComparison.Ordinal) ? "win" : target.Contains("apple", StringComparison.Ordinal) ? "osx" : "linux";
            string arch = target.StartsWith("aarch64", StringComparison.Ordinal) || target.StartsWith("arm64", StringComparison.Ordinal) ? "arm64" : "x64";
            return Platform(os, arch);
        }

        // ---- Reading a manifest ----

        /// <summary>A string member's text; null for any other value.</summary>
        public static string? StringOf(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        /// <summary>A whole number's value (a number written without a sign, fraction or exponent); null for any other value. A number past a long is
        /// long.MaxValue.</summary>
        public static long? NatOf(JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.Number) return null;
            string raw = value.GetRawText();
            if (raw.Length == 0 || !raw.All(char.IsAsciiDigit)) return null;
            return long.TryParse(raw, out long n) ? n : long.MaxValue;
        }

        /// <summary>A layer read from its JSON: the type, the title and part annotations, the digest and the size. The rules over the layers (paths,
        /// parts, caps, duplicates) are LayersProblem's.</summary>
        public static (OciLayer? Layer, SkillOciProblem? Problem) ReadLayer(JsonElement value)
        {
            var annotations = JsonAST.Member(value, "annotations");
            string? title = StringOf(JsonAST.Member(annotations, TitleKey));
            string? part = StringOf(JsonAST.Member(annotations, PartKey));
            string found = StringOf(JsonAST.Member(value, "mediaType")) ?? "";
            if (found != FileType) return (null, new SkillOciProblem(ProblemKind.LayerType, found, title ?? ""));
            if (title == null) return (null, new SkillOciProblem(ProblemKind.NoTitle));
            if (part == null) return (null, new SkillOciProblem(ProblemKind.BadPart));
            string? hex = StringOf(JsonAST.Member(value, "digest")) is { } digest ? Digest(digest) : null;
            if (hex == null) return (null, new SkillOciProblem(ProblemKind.BadDigest, $"the digest of '{title}'"));
            if (NatOf(JsonAST.Member(value, "size")) is not { } size) return (null, new SkillOciProblem(ProblemKind.BadDigest, $"the size of '{title}'"));
            return (new OciLayer(title, part, hex, size), null);
        }

        /// <summary>The config's digest and size as the manifest names them: the config's media type, a digest, a size within MaxConfig.</summary>
        public static ((string Hex, long Size)? Ref, SkillOciProblem? Problem) ReadConfigRef(JsonElement config)
        {
            if (StringOf(JsonAST.Member(config, "mediaType")) != ConfigType) return (null, new SkillOciProblem(ProblemKind.ConfigBad));
            string? hex = StringOf(JsonAST.Member(config, "digest")) is { } digest ? Digest(digest) : null;
            if (hex == null) return (null, new SkillOciProblem(ProblemKind.BadDigest, "the digest of the config"));
            if (NatOf(JsonAST.Member(config, "size")) is not { } size) return (null, new SkillOciProblem(ProblemKind.BadDigest, "the size of the config"));
            return size > MaxConfig ? (null, new SkillOciProblem(ProblemKind.FileTooBig, "config", Size: size)) : ((hex, size), null);
        }

        /// <summary>The layers of a manifest's JSON, each read (ReadLayer) and all checked (LayersProblem).</summary>
        public static (List<OciLayer>? Layers, SkillOciProblem? Problem) ReadLayers(JsonElement root)
        {
            var items = JsonAST.Member(root, "layers");
            if (items.ValueKind != JsonValueKind.Array) return (null, new SkillOciProblem(ProblemKind.NotManifest));
            var layers = new List<OciLayer>();
            foreach (var item in items.EnumerateArray())
            {
                var (layer, problem) = ReadLayer(item);
                if (layer == null) return (null, problem);
                layers.Add(layer);
            }
            return LayersProblem(layers) is { } found ? (null, found) : (layers, null);
        }

        /// <summary>A manifest read from its JSON: schemaVersion 2, the manifest and artifact types, the config (type, digest, size) and the layers, each
        /// rule's problem named; a manifest is taken whole or not at all.</summary>
        public static (OciManifest? Manifest, SkillOciProblem? Problem) ParseValue(JsonElement root)
        {
            string artifact = StringOf(JsonAST.Member(root, "artifactType")) ?? "";
            if (NatOf(JsonAST.Member(root, "schemaVersion")) != 2) return (null, new SkillOciProblem(ProblemKind.NotManifest));
            if (StringOf(JsonAST.Member(root, "mediaType")) != ManifestType) return (null, new SkillOciProblem(ProblemKind.NotManifest));
            if (artifact != ArtifactType) return (null, new SkillOciProblem(ProblemKind.ArtifactType, artifact));
            var config = JsonAST.Member(root, "config");
            if (config.ValueKind == JsonValueKind.Undefined) return (null, new SkillOciProblem(ProblemKind.NotManifest));
            var (reference, refProblem) = ReadConfigRef(config);
            if (reference is not { } configRef) return (null, refProblem);
            var (layers, layersProblem) = ReadLayers(root);
            return layers == null ? (null, layersProblem) : (new OciManifest(configRef.Hex, configRef.Size, layers), null);
        }

        /// <summary>A manifest read from its text.</summary>
        public static (OciManifest? Manifest, SkillOciProblem? Problem) ParseText(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                return ParseValue(doc.RootElement);
            }
            catch (JsonException)
            {
                return (null, new SkillOciProblem(ProblemKind.NotJson));
            }
        }

        /// <summary>The rules of a config: a skill name, a known kind, a version and words, a description of one line of at most 300 characters.</summary>
        public static bool ConfigValid(OciConfig config) =>
            SkillCore.IsSkillName(config.Name) && config.Kind != SkillCatalog.SkillKind.Unknown && Word(config.Version) && Plain(config.Description)
            && config.Description.EnumerateRunes().Count() <= 300 && config.Requires.All(Word) && config.Platforms.All(Word);

        /// <summary>A list-of-strings member that may be absent: empty then; null when it is there and no array of strings.</summary>
        public static List<string>? Words(JsonElement value, string key)
        {
            var member = JsonAST.Member(value, key);
            if (member.ValueKind == JsonValueKind.Undefined) return new List<string>();
            if (member.ValueKind != JsonValueKind.Array) return null;
            var words = new List<string>();
            foreach (var item in member.EnumerateArray())
            {
                if (StringOf(item) is not { } word) return null;
                words.Add(word);
            }
            return words;
        }

        /// <summary>A config read from its JSON and checked by ConfigValid.</summary>
        public static (OciConfig? Config, SkillOciProblem? Problem) ConfigParseValue(JsonElement root)
        {
            var bad = (null as OciConfig, new SkillOciProblem(ProblemKind.ConfigBad));
            if (StringOf(JsonAST.Member(root, "name")) is not { } name || StringOf(JsonAST.Member(root, "version")) is not { } version
                || StringOf(JsonAST.Member(root, "kind")) is not { } kind || StringOf(JsonAST.Member(root, "description")) is not { } description
                || Words(root, "requires") is not { } requires || Words(root, "platforms") is not { } platforms) return bad!;
            var config = new OciConfig(name, version, SkillCatalog.KindOf(kind), description, requires, platforms);
            return ConfigValid(config) ? (config, null) : bad!;
        }

        /// <summary>A config read from its text.</summary>
        public static (OciConfig? Config, SkillOciProblem? Problem) ConfigParse(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                return ConfigParseValue(doc.RootElement);
            }
            catch (JsonException)
            {
                return (null, new SkillOciProblem(ProblemKind.NotJson));
            }
        }

        // ---- Checking a manifest against its config and the catalog ----

        /// <summary>The manifest's own SHA-256 against the one named in `--install-skill`: null when they are the same.</summary>
        public static SkillOciProblem? ManifestDigestProblem(string want, string got) => want == got ? null : new SkillOciProblem(ProblemKind.ManifestDigest, want, got);

        /// <summary>The layers this PC wants: every layer that is not native, and the native ones of `platform` only.</summary>
        public static List<OciLayer> Wanted(IReadOnlyList<OciLayer> layers, string platform) => layers.Where(l => !IsNative(l.Part) || l.Part == platform).ToList();

        /// <summary>The layers as a slice-5 file list (path, SHA-256), so SkillManifest.Changed and the update notes are reused.</summary>
        public static List<(string Path, string Hash)> Files(IReadOnlyList<OciLayer> layers) => layers.Select(l => (l.Path, l.Hex)).ToList();

        /// <summary>The bytes of a blob against what the manifest declares: the size, then the SHA-256.</summary>
        public static SkillOciProblem? BlobProblem(string path, string wantHex, string gotHex, long wantSize, long gotSize) =>
            gotSize != wantSize ? new SkillOciProblem(ProblemKind.SizeMismatch, path) : wantHex != gotHex ? new SkillOciProblem(ProblemKind.HashMismatch, path) : null;

        /// <summary>The layers downloaded, each with the SHA-256 and size of its bytes, checked before any is written: every size and hash as declared,
        /// then the caps of SkillManifest.DownloadProblem.</summary>
        public static SkillOciProblem? DownloadProblem(IReadOnlyList<(OciLayer Layer, string Hex, long Size)> got)
        {
            if (got.FirstOrDefault(g => g.Size != g.Layer.Size) is { Layer: not null } sized) return new SkillOciProblem(ProblemKind.SizeMismatch, sized.Layer.Path);
            if (got.FirstOrDefault(g => g.Hex != g.Layer.Hex) is { Layer: not null } hashed) return new SkillOciProblem(ProblemKind.HashMismatch, hashed.Layer.Path);
            return SkillManifest.DownloadProblem(got.Select(g => (g.Layer.Path, g.Layer.Hex, g.Hex, g.Size)).ToList()) switch
            {
                { Kind: SkillManifest.ProblemKind.FileTooBig } big => new SkillOciProblem(ProblemKind.FileTooBig, big.Path, Size: big.Size),
                { Kind: SkillManifest.ProblemKind.TooBig } total => new SkillOciProblem(ProblemKind.TooBig, Size: total.Size),
                _ => null,
            };
        }

        // ---- Updates: changed files, removed files, files the user had ----

        /// <summary>The first hash listed for a path (List.lookup); null when the path is not listed.</summary>
        public static string? Lookup(IReadOnlyList<(string Path, string Hash)> list, string path) => list.FirstOrDefault(f => f.Path == path) is { Path: not null } found ? found.Hash : null;

        /// <summary>The paths the new layers change on disk (SkillManifest.Changed), except the user's: a kept path is never counted as changed, so it
        /// never makes an endless update note.</summary>
        public static List<string> Changed(IReadOnlyList<OciLayer> layers, IReadOnlyList<(string Path, string Hash)> onDisk, IReadOnlyList<(string Path, string Hash)> kept) =>
            SkillManifest.Changed(Files(layers), onDisk).Where(path => !kept.Any(k => k.Path == path)).ToList();

        /// <summary>The paths an update removes: those the old manifest listed and the new one does not, whose SHA-256 on disk still equals the old layer's
        /// (a changed file is the user's and stays) and that are not a kept path (the user's file was never the launcher's).</summary>
        public static List<string> Removed(IReadOnlyList<OciLayer> old, IReadOnlyList<OciLayer> updated, IReadOnlyList<(string Path, string Hash)> onDisk, IReadOnlyList<(string Path, string Hash)> kept) =>
            old.Where(l => !updated.Any(n => n.Path == l.Path) && !kept.Any(k => k.Path == l.Path) && Lookup(onDisk, l.Path) == l.Hex).Select(l => l.Path).ToList();

        /// <summary>The files the user already had at install: for each layer whose path has a file on disk (`onDisk`: path, SHA-256 of the files there),
        /// that path with the SHA-256 it has. Nothing is written over them.</summary>
        public static List<(string Path, string Hash)> KeptAtInstall(IReadOnlyList<OciLayer> layers, IReadOnlyList<(string Path, string Hash)> onDisk) =>
            layers.Select(l => (l.Path, Hash: Lookup(onDisk, l.Path))).Where(f => f.Hash != null).Select(f => (f.Path, f.Hash!)).ToList();

        /// <summary>The layers to write at install: those whose path is not kept.</summary>
        public static List<OciLayer> ToWrite(IReadOnlyList<OciLayer> layers, IReadOnlyList<(string Path, string Hash)> kept) => layers.Where(l => !kept.Any(k => k.Path == l.Path)).ToList();

        /// <summary>The kept files after an update: those kept before, and a file on disk at the path of a new layer that the old manifest did not list
        /// is the user's too.</summary>
        public static List<(string Path, string Hash)> KeptAfter(IReadOnlyList<OciLayer> old, IReadOnlyList<OciLayer> updated, IReadOnlyList<(string Path, string Hash)> onDisk, IReadOnlyList<(string Path, string Hash)> kept) =>
            kept.Concat(KeptAtInstall(updated.Where(l => !old.Any(o => o.Path == l.Path) && !kept.Any(k => k.Path == l.Path)).ToList(), onDisk)).ToList();

        /// <summary>What an update does with the files of this PC: the layers to download and write, the paths to delete and the kept files after it.</summary>
        public sealed record OciUpdatePlan(IReadOnlyList<OciLayer> Fetch, IReadOnlyList<string> Remove, IReadOnlyList<(string Path, string Hash)> Kept);

        /// <summary>The update of an installed skill (`record`) to a new manifest for `platform`, with the files on disk (`onDisk`: path, SHA-256 of the
        /// files at the paths of the old and the new layers). Only the changed and new files are fetched; a kept file is untouched.</summary>
        public static OciUpdatePlan PlanUpdate(OciRecord record, OciManifest updated, string platform, IReadOnlyList<(string Path, string Hash)> onDisk)
        {
            var kept = KeptAfter(record.Manifest.Layers, updated.Layers, onDisk, record.Kept);
            var wanted = Wanted(updated.Layers, platform);
            var changed = Changed(wanted, onDisk, kept);
            return new OciUpdatePlan(wanted.Where(l => changed.Contains(l.Path)).ToList(), Removed(record.Manifest.Layers, updated.Layers, onDisk, kept), kept);
        }

        /// <summary>The update note's paths: the files that differ and those that go.</summary>
        public static List<string> UpdatePaths(OciUpdatePlan plan) => plan.Fetch.Select(l => l.Path).Concat(plan.Remove).ToList();

        // ---- `url@sha256:<hex>` ----

        /// <summary>A reference `&lt;url&gt;@sha256:&lt;hex&gt;` split at its last `@sha256:`: the manifest's address and its SHA-256. The address is https or a
        /// local test server (SkillCore.ValidRemoteOrLocal) and the digest 64 lower-case hex digits; null for any other text.</summary>
        public static (string Url, string Hex)? Ref(string text)
        {
            if (text.Length <= 72) return null;
            string hex = text[^64..];
            string head = text[..^64];
            string url = head[..^8];
            return head.EndsWith("@sha256:", StringComparison.Ordinal) && SkillManifest.ValidHash(hex) && url.Length > 0 && SkillCore.ValidRemoteOrLocal(url) ? (url, hex) : null;
        }

        // ---- The install record ----

        /// <summary>A kept file as a member of the record's `kept` object.</summary>
        public static (string Name, JsonNode? Value) KeptMember((string Path, string Hash) kept) => (kept.Path, JsonValue.Create(kept.Hash));

        /// <summary>A member of the record's `kept` object read: the path and its SHA-256; null when the value is no string.</summary>
        public static (string Path, string Hash)? KeptRead(string path, JsonElement value) => StringOf(value) is { } hash ? (path, hash) : null;

        /// <summary>The install record as JSON.</summary>
        public static JsonNode RecordValue(OciRecord record) => new JsonObject
        {
            ["source"] = record.Source,
            ["digest"] = DigestText(record.Digest),
            ["manifest"] = ManifestValue(record.Manifest.ConfigHex, record.Manifest.ConfigSize, record.Manifest.Layers),
            ["kept"] = new JsonObject(record.Kept.Select(KeptMember).Select(member => KeyValuePair.Create(member.Name, member.Value))),
        };

        /// <summary>The install record's text: written into the skill's folder as `.skill-manifest.json`.</summary>
        public static string RecordText(OciRecord record) => Render(RecordValue(record)) + "\n";

        /// <summary>An install record read from its JSON: the source, the manifest's digest, the manifest and the kept files; null when any is wrong. A
        /// record without `kept` (not written by this launcher) keeps none.</summary>
        public static OciRecord? RecordReadValue(JsonElement root)
        {
            if (StringOf(JsonAST.Member(root, "source")) is not { } source) return null;
            if ((StringOf(JsonAST.Member(root, "digest")) is { } digestText ? Digest(digestText) : null) is not { } digest) return null;
            var manifest = JsonAST.Member(root, "manifest");
            if (manifest.ValueKind == JsonValueKind.Undefined) return null;
            if (ParseValue(manifest).Manifest is not { } parsed) return null;
            var kept = JsonAST.Member(root, "kept");
            if (kept.ValueKind == JsonValueKind.Undefined) return new OciRecord(source, digest, parsed, new List<(string, string)>());
            if (kept.ValueKind != JsonValueKind.Object) return null;
            var files = new List<(string Path, string Hash)>();
            foreach (var member in kept.EnumerateObject())
            {
                if (KeptRead(member.Name, member.Value) is not { } file) return null;
                files.Add(file);
            }
            return new OciRecord(source, digest, parsed, files);
        }

        /// <summary>Why an install record, or the record beside a harness copy of a skill, cannot be read (lean4 SkillOciRecordProblem).</summary>
        public enum SkillOciRecordProblem { NotJson, NotRecord }

        /// <summary>The reason in words, after the name of the record's file (lean4 skillOciRecordProblemMessage).</summary>
        public static string RecordProblemMessage(string file, SkillOciRecordProblem problem) => problem switch
        {
            SkillOciRecordProblem.NotJson => $"{file} is not JSON",
            _ => $"{file} is no record this launcher wrote",
        };

        /// <summary>An install record read from its text, or why it cannot be (lean4 skillOciRecordRead).</summary>
        public static (OciRecord? Record, SkillOciRecordProblem? Problem) RecordRead(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                return RecordReadValue(doc.RootElement) is { } record ? (record, null) : (null, SkillOciRecordProblem.NotRecord);
            }
            catch (JsonException)
            {
                return (null, SkillOciRecordProblem.NotJson);
            }
        }

        // ---- Where the blobs are ----

        /// <summary>The folder of a manifest's address, with its trailing `/`.</summary>
        public static string FolderOf(string url) => url[..(url.LastIndexOf('/') + 1)];

        /// <summary>The address of a blob: `blobs/sha256/&lt;hex&gt;` in the manifest's folder (owner 2026-12-14: plain files, no registry API).</summary>
        public static string BlobUrl(string manifestUrl, string hex) => FolderOf(manifestUrl) + "blobs/sha256/" + hex;

        // ---- What the launcher says ----

        /// <summary>What is said of a file the user already had at the path of a layer.</summary>
        public static string KeptText(string tag, string skill, string path) => $"[{tag}] kept your {path} of the {skill} skill: it was there before the install";

        /// <summary>What an install shows before it asks: the skill, its kind, its version, how many files this PC takes and their size.</summary>
        public static string Summary(OciConfig config, IReadOnlyList<OciLayer> wanted) =>
            $"{config.Name} {config.Version}, a {SkillCatalog.KindWord(config.Kind)} skill: {wanted.Count} files, {TotalSize(wanted)} bytes";
    }
}

/// <summary>The files of a manifest that differ on disk, which only the launcher asks (lean4 skillManifestChanged, in SkillOciReadAST.lean; the packer includes
/// SkillManifestRulesAST.cs and has no use for it).</summary>
static partial class SkillManifestAST
{
    internal static partial class SkillManifest
    {
        /// <summary>The files of a manifest that differ on disk: those whose SHA-256 on disk (`onDisk`: path, SHA-256 of the files there) is not the
        /// manifest's, or that are not there, in the manifest's order (lean4 skillManifestChanged: the first entry of a path on disk counts).</summary>
        public static List<string> Changed(IReadOnlyList<(string Path, string Hash)> files, IReadOnlyList<(string Path, string Hash)> onDisk) =>
            files.Where(f => !onDisk.Any(d => d.Path == f.Path) || onDisk.First(d => d.Path == f.Path).Hash != f.Hash).Select(f => f.Path).ToList();
    }
}

/// <summary>
/// ArshuCore.SkillManifest, the csharp side of lean4/ArshuCore/ArshuCore/SkillManifestAST.lean: the rules of a skill's own manifest `skill.json`
/// (PLAN_SKILLS_DOWNLOAD slice 4, owner decisions 2026-12-12): {"kind": "&lt;markdown|node|native|mixed&gt;", "files": {"&lt;path&gt;": "&lt;sha256 hex&gt;", ...}}
/// beside the skill's files at its catalog `source`. What a path may be, how the manifest is read, whether its kind is the catalog's and its files fit
/// the kind, whether the downloaded bytes match their hashes and fit the caps (50 files, 10 MB a skill, 2 MB a file: decision 11), and when the launcher
/// asks before it downloads (decision 4). The rules of paths, hashes, kinds and caps and the manifest's text are SkillManifestRulesAST.cs (the same
/// partial class); the download is SkillDownloadIOAST.cs. A skill is written whole or not at all: every file is downloaded and checked before the
/// first is written, and a file already on disk is the user's and is kept (decision 12).
/// A core file for `#:include ../ArshuCore/SkillManifestAST.cs` (after JsonAST.cs, TextAST.cs, SkillCoreAST.cs, SkillFetchAST.cs, SkillCatalogAST.cs and SkillManifestRulesAST.cs):
/// no Main; a tool says `using static SkillManifestAST;`.
/// </summary>
static partial class SkillManifestAST
{
    internal static partial class SkillManifest
    {
        /// <summary>A skill's manifest, read: its kind and its files (path, SHA-256), in the manifest's order.</summary>
        public sealed record Manifest(SkillCatalog.SkillKind Kind, IReadOnlyList<(string Path, string Hash)> Files);

        /// <summary>A manifest read from its text, or its first problem (a manifest is taken whole or not at all).</summary>
        public static (Manifest? Manifest, Problem? Problem) Parse(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var kindValue = JsonAST.Member(root, "kind");
                var kind = kindValue.ValueKind == JsonValueKind.String ? SkillCatalog.KindOf(kindValue.GetString()!) : SkillCatalog.SkillKind.Unknown;
                if (kind == SkillCatalog.SkillKind.Unknown) return (null, new Problem(ProblemKind.NoKind));
                var members = JsonAST.Member(root, "files");
                if (members.ValueKind != JsonValueKind.Object) return (null, new Problem(ProblemKind.NoFiles));
                // a hash that is no string is that path's bad hash, never "no files": the problem names the entry that caused it
                var files = new List<(string Path, string Hash)>();
                foreach (var member in members.EnumerateObject())
                {
                    if (member.Value.ValueKind != JsonValueKind.String) return (null, new Problem(ProblemKind.BadHash, member.Name));
                    files.Add((member.Name, member.Value.GetString()!));
                }
                return FilesProblem(kind, files) is { } problem ? (null, problem) : (new Manifest(kind, files), null);
            }
            catch (JsonException)
            {
                return (null, new Problem(ProblemKind.NotJson));
            }
        }

        /// <summary>A catalog `source` the AST launchers download from: an https address or a local test server (ValidRemoteOrLocal), never "".</summary>
        public static bool ValidSource(string source) => source.Length > 0 && SkillCore.ValidRemoteOrLocal(source);

        /// <summary>The address of a file of a skill (or of its manifest) at its source, without the source's trailing slashes (SkillFetch.Base); the
        /// path's `/` stay.</summary>
        public static string FileUrl(string source, string path) => SkillFetch.Base(source) + "/" + path;

        /// <summary>Whether the launcher asks for a yes before it downloads (decision 4): not for a skill the catalog marks `default` (owner 2026-12-14:
        /// every default skill is downloaded and updated without a question), nor for a free markdown skill of the default catalog (its owner vouches
        /// for it), always otherwise; `--repo` and `--install-skill` pass defaultCatalog and isDefault false, so they always ask.</summary>
        public static bool Asks(SkillCatalog.SkillKind kind, SkillCatalog.SkillAccess access, bool defaultCatalog, bool isDefault) =>
            !(isDefault || kind == SkillCatalog.SkillKind.Markdown && access == SkillCatalog.SkillAccess.Free && defaultCatalog);

        /// <summary>Whether the catalog marks the skill `name` as a default skill (lean4 skillManifestIsDefault).</summary>
        public static bool IsDefault(IEnumerable<SkillCatalog.CatalogEntry> entries, string name) =>
            entries.Any(entry => entry.Name == name && entry.IsDefault);

        /// <summary>What `--skill &lt;name&gt;` downloads for a skill this PC does not have (slice 4 step 3): its catalog entry when it is a free download
        /// with a source; else null, with why it is not downloaded, or with "" when the catalog lists no skill of that name (the launch then refuses it
        /// as unknown).</summary>
        public static (SkillCatalog.CatalogEntry? Entry, string Why) CatalogPick(IEnumerable<SkillCatalog.CatalogEntry> entries, string name)
        {
            var entry = entries.FirstOrDefault(e => e.Name == name);
            if (entry == null) return (null, "");
            if (entry.Access != SkillCatalog.SkillAccess.Free)
                return (null, $"the catalog has it {SkillCatalog.AccessWord(entry.Access)}, not as a download");
            if (!ValidSource(entry.Source)) return (null, $"its catalog source '{entry.Source}' is no https address or local test server");
            return (entry, "");
        }

        // ---- Updates (slice 5, owner 2026-12-13) ----

        /// <summary>The note of a skill whose source has other files than this PC: null when no file differs.</summary>
        public static SkillCatalog.UpdateNote? UpdateNote(string launch, string name, IReadOnlyList<string> changed) =>
            changed.Count == 0 ? null
            : new SkillCatalog.UpdateNote(name, $"Its source has a newer version: {changed.Count} of its files differ ({string.Join(", ", changed)}).", "",
                $"{launch} --update-skill {name}");

        /// <summary>A download address of a launcher file: an https link or a local test server.</summary>
        public static bool LauncherUrl(string url) => SkillCatalog.HttpsLink(url) || SkillCore.LocalSkillsRemote(url);

        /// <summary>One entry of the "Launcher" object: (file name, SHA-256, download address) when it is an object with a string `sha256` and `url` and a
        /// valid name, hash and address; null otherwise.</summary>
        public static (string, string, string)? LauncherEntry(string name, JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.Object) return null;
            if (!value.TryGetProperty("sha256", out var hash) || hash.ValueKind != JsonValueKind.String) return null;
            if (!value.TryGetProperty("url", out var url) || url.ValueKind != JsonValueKind.String) return null;
            string h = hash.GetString()!, u = url.GetString()!;
            return ValidName(name) && ValidHash(h) && LauncherUrl(u) ? (name, h, u) : null;
        }

        /// <summary>The launcher files a published defaults file lists in its "Launcher" object, `{"&lt;file name&gt;": {"sha256": "&lt;hex&gt;", "url":
        /// "&lt;download&gt;"}}`: (file name, SHA-256, download address), in its order; an entry with a wrong name, hash or address is left out, and a
        /// text without the object lists none.</summary>
        public static List<(string Name, string Hash, string Url)> LauncherListed(string text)
        {
            var listed = new List<(string, string, string)>();
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("Launcher", out var launcher) ||
                    launcher.ValueKind != JsonValueKind.Object) return listed;
                foreach (var member in launcher.EnumerateObject())
                    if (LauncherEntry(member.Name, member.Value) is { } entry) listed.Add(entry);
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException) { return new List<(string, string, string)>(); }
            return listed;
        }

        /// <summary>The note of a launcher whose file (`ownName`, its SHA-256 `ownHash`) is listed with another SHA-256: null when it is not listed or
        /// the same.</summary>
        public static SkillCatalog.UpdateNote? LauncherNote(string ownName, string ownHash, IReadOnlyList<(string Name, string Hash, string Url)> listed)
        {
            foreach (var (name, hash, url) in listed)
                if (name == ownName)
                    return hash == ownHash ? null : new SkillCatalog.UpdateNote(ownName, $"A newer {ownName} is published: its SHA-256 differs from this one's.", url, "");
            return null;
        }

        // ---- Slice 6: email skills, the OCI download, install and remove (owner 2026-12-14) ----

        /// <summary>Why `--skill &lt;name&gt;` does not download a skill obtained by email, with how to ask for it: the request mail's link, or that it cannot
        /// be requested. Null for a name the catalog does not list and for a free skill.</summary>
        public static string? EmailRefusal(IEnumerable<SkillCatalog.CatalogEntry> entries, string name, IReadOnlyList<(string Name, string Value)> facts)
        {
            var entry = entries.FirstOrDefault(e => e.Name == name);
            if (entry == null || entry.Access != SkillCatalog.SkillAccess.Email) return null;
            return entry.Request.Length == 0
                ? $"the {name} skill is obtained by email, but the catalog gives no request address (it cannot be requested)"
                : $"the {name} skill is obtained by email, not downloaded{(entry.Price.Length == 0 ? "" : $" (price: {entry.Price})")}: {SkillCatalog.AskText}: {SkillCatalog.RequestLink(entry, facts)}";
        }

        /// <summary>The catalog skills a launch downloads whenever they are missing, without a question: free entries marked `default` that name a source
        /// the launcher may download from.</summary>
        public static List<SkillCatalog.CatalogEntry> DefaultEntries(IEnumerable<SkillCatalog.CatalogEntry> catalog) =>
            catalog.Where(entry => entry.IsDefault && entry.Access == SkillCatalog.SkillAccess.Free && ValidSource(entry.Source)).ToList();

        /// <summary>Why `--remove-skill &lt;name&gt;` refuses: an embedded skill, a default skill (the next launch downloads it again and nothing remembers a
        /// removal), or a name that is not in the skills folder; null when it may go.</summary>
        public static string? RemoveProblem(string name, IReadOnlyList<string> embedded, IReadOnlyList<string> defaults, IReadOnlyList<string> inFolder) =>
            embedded.Contains(name) ? $"the {name} skill is embedded: the launcher carries it"
            : defaults.Contains(name) ? $"the {name} skill is a default skill: the next launch downloads it again"
            : !inFolder.Contains(name) ? $"the {name} skill is not in the skills folder"
            : null;

        /// <summary>Why `--install-skill` refuses a skill that is installed already: an update is `--update-skill`.</summary>
        public static string? InstallProblem(string name, IReadOnlyList<string> installed) =>
            installed.Contains(name) ? $"the {name} skill is installed already: use --update-skill {name}" : null;

        /// <summary>The question before a download or an install that asks: what it is, where from and into which folder.</summary>
        public static string InstallQuestion(string summary, string warning, string source) => $"{summary}. {warning} Install it from {source}? [y/N] ";

        /// <summary>The note of an installed skill whose manifest at its source differs from the record's: the files that differ or go.</summary>
        public static SkillCatalog.UpdateNote? OciNote(string launch, string name, SkillOci.OciUpdatePlan plan) => UpdateNote(launch, name, SkillOci.UpdatePaths(plan));

        /// <summary>How a question before a download or an install is answered.</summary>
        public enum SkillAnswer { Yes, No, Ask }

        /// <summary>How a question is answered. A download answers yes to `--yes` anywhere; an install (`alwaysAsk`) asks on a console whatever `--yes`
        /// says, and `--yes` answers only a run with no console (`inputRedirected`). With no console and no `--yes` the answer is no.</summary>
        public static SkillAnswer Answer(bool alwaysAsk, bool yes, bool inputRedirected) =>
            alwaysAsk ? (inputRedirected ? (yes ? SkillAnswer.Yes : SkillAnswer.No) : SkillAnswer.Ask)
            : yes ? SkillAnswer.Yes : inputRedirected ? SkillAnswer.No : SkillAnswer.Ask;

        // ---- Install from the page (owner 2026-12-14, skills-sim B1) ----

        /// <summary>The page's question before an install: the console's words without its [y/N].</summary>
        public static string PageQuestion(string summary, string warning, string source) => $"{summary}. {warning} Install it from {source}?";

        /// <summary>What the page says of a skill that is installed: how to use it.</summary>
        public static string PageInstalled(string name) => $"The {name} skill is installed: say load {name} to the harness.";

        /// <summary>What the page says when a skill is not installed, and why.</summary>
        public static string PageRefused(string name, string why) => $"The {name} skill is not installed: {why}.";

        /// <summary>Why the page does not install a skill the catalog does not give as a free download: how to ask for an email skill (its
        /// request mail carries the launcher's `facts`), the pick's reason, or that the catalog lists no such skill.</summary>
        public static string PageWhy(IReadOnlyList<SkillCatalog.CatalogEntry> entries, string name, string why, IReadOnlyList<(string Name, string Value)> facts) =>
            EmailRefusal(entries, name, facts) ?? (why.Length == 0 ? $"the catalog lists no {name} skill" : why);

        /// <summary>The page's question before a removal (owner 2026-12-15): what goes, and that an edited harness copy is kept.</summary>
        public static string PageRemoveQuestion(string name, string folder) =>
            $"Remove the {name} skill from {folder}? The harness copies the launcher wrote go with it; a copy you changed is kept.";

        /// <summary>What the page says of a skill it removed: where to get it again.</summary>
        public static string PageRemoved(string name) => $"The {name} skill is removed: Remote Skills offers it again when the catalog has it.";

        /// <summary>What the page says when a skill is not removed, and why.</summary>
        public static string PageRemoveRefused(string name, string why) => $"The {name} skill is not removed: {why}.";

        /// <summary>What the page says of an Uninstall link whose question is no longer the launcher's.</summary>
        public static string PageRemoveStale(string name) =>
            $"This question about the {name} skill was answered already or is out of date: click Uninstall on its row again.";

        /// <summary>What the page says of an Install link whose question is no longer the launcher's.</summary>
        public static string PageStale(string name) =>
            $"This question about the {name} skill was answered already or is out of date: click Install on its row again.";
    }
}

/// <summary>
/// The SHA-256 of bytes, the csharp twin of lean4/ArshuCore/ArshuCore/Sha256Native.lean (the C is lean4/ArshuCore/native/sha256.c): ArshuBuildAST's
/// `--skill-manifest` writes the hashes of a skill's `skill.json` with it, and the launchers check a download and the update notes by it
/// (SkillDownloadIOAST). The csharp side uses the framework's own hash, so this file declares no P/Invoke. A core file for
/// `#:include ../ArshuCore/Sha256Native.cs`: no Main; a tool says `using static Sha256Native;`.
/// </summary>
static class Sha256Native
{
    /// <summary>SHA256.HashData: the SHA-256 of the bytes, 32 bytes.</summary>
    internal static byte[] Hash(byte[] data) => SHA256.HashData(data);
}

/// <summary>
/// ArshuCore.SkillDownloadIO, the csharp side of lean4/ArshuCore/ArshuCore/SkillDownloadIOAST.lean: the download, update, install and removal of skills
/// packaged as OCI artifacts (PLAN_SKILLS_DOWNLOAD slices 4 to 6) and the update notes of the first page, shared by the Launcher AST and the Launcher Web
/// AST. A catalog skill's `source` is the address of its OCI manifest (SkillOci): the manifest and the config are read and checked, the wanted layers are
/// downloaded into a folder of their own and checked (size, hash, caps) before the first is written into the skill's folder, and the manifest is kept
/// there as the install record (the origin on the Installed row and the base of the update check). A file already at a layer's path is the user's and is
/// kept. Every decision is SkillOciAST.cs's, SkillManifestAST.cs's or SkillCarryAST.cs's; here are the reads, the downloads (curl: it ships with Windows
/// 10+, macOS and Linux), the writes and what is said. `tag` is the tool's name in its console lines. A core file for
/// `#:include ../ArshuCore/SkillDownloadIOAST.cs` (after TextAST.cs, ProcessAST.cs, PathAST.cs, PathDirectoryAST.cs, Sha256Native.cs, SkillCatalogAST.cs,
/// SkillCatalogIOAST.cs, SkillManifestAST.cs, SkillOciAST.cs and SkillCarryAST.cs): no Main; a tool says `using static SkillDownloadIOAST;`.
/// </summary>
static class SkillDownloadIOAST
{
    internal static class SkillDownloadIO
    {
        // ---- What travels together ----

        /// <summary>How a run answers for a download: whether the catalog is the built-in one, `--yes`, and whether there is no console (lean4
        /// RunAnswers).</summary>
        public sealed record RunAnswers(bool DefaultCatalog, bool Yes, bool InputRedirected);

        /// <summary>What a skill is to the question before a download: its kind, its access and whether it is a default skill (lean4
        /// SkillStanding).</summary>
        public sealed record SkillStanding(SkillCatalog.SkillKind Kind, SkillCatalog.SkillAccess Access, bool IsDefault);

        /// <summary>What the page's requests are answered against: the tool's catalog and skills folder, the folder whose harness copies a removal
        /// takes too, the tool's embedded and folder skills (never removed) and the launcher's facts a request mail carries (lean4 PageHost).</summary>
        /// <remarks>`ShareAsk`: the question for a click of a zip request (Export, Import; owner 2026-12-22): the question, or what the page says instead; the zip module
        /// answers it (SkillZipIO.PageAsk), which this module cannot include. `ShareDo`: the zip request a question was answered for (the import): what the page says
        /// afterwards. Null: the page takes no zip requests.</remarks>
        public sealed record PageHost(CatalogPlace Place, string WorkspaceDir, IReadOnlyList<string> Carried, IReadOnlyList<(string Name, string Value)> Facts,
            Func<SkillCatalog.PageRequest, (string? Question, string Text)>? ShareAsk = null, Func<SkillCatalog.PageRequest, string>? ShareDo = null,
            Func<string, string>? Load = null, Func<CatalogPlace>? PlaceNow = null, Func<SkillCatalog.PageRequest, string>? Source = null);

        /// <summary>What a page host that takes no zip requests says of one (the default of lean4 PageHost.shareAsk and shareDo).</summary>
        public const string ZipNotTaken = "This page does not take zip requests.";

        // ---- Reads ----

        /// <summary>Downloads one address into a file (folders made), waiting at most `seconds`; null, or why not.</summary>
        public static string? FetchFile(string url, string dest, int seconds)
        {
            var (output, code) = ProcessAST.RunTool("curl", new[] { "-fsSL", "--max-time", seconds.ToString(), "--create-dirs", "-o", dest, url });
            return ProcessAST.ToolExitProblem(output, code);
        }

        /// <summary>Downloads one blob into a file, at most `size` bytes (what its manifest declares); null, or why not.</summary>
        public static string? FetchBlob(string url, string dest, long size)
        {
            var (output, code) = ProcessAST.RunTool("curl", new[] { "-fsSL", "--max-time", "60", "--max-filesize", size.ToString(), "--create-dirs", "-o", dest, url });
            return ProcessAST.ToolExitProblem(output, code);
        }

        /// <summary>The text at an address, waiting at most `seconds`; or null with why it could not be read.</summary>
        public static (string? Text, string Why) Read(string url, int seconds)
        {
            var (output, code) = ProcessAST.RunTool("curl", new[] { "-fsSL", "--max-time", seconds.ToString(), url });
            return ProcessAST.ToolReadResult(output, code);
        }

        /// <summary>The SHA-256 of bytes as the manifest writes it.</summary>
        public static string Hash(byte[] bytes) => SkillManifest.Hex(Sha256Native.Hash(bytes));

        /// <summary>The SHA-256 of a file as the manifest writes it; null when it is not there.</summary>
        public static string? FileHash(string path) => SkillCatalogIO.FileThere(path) ? Hash(File.ReadAllBytes(path)) : null;

        /// <summary>The files at `paths` under `folder` that are there, each with the SHA-256 of what is there.</summary>
        public static List<(string Path, string Hash)> OnDisk(string folder, IEnumerable<string> paths) =>
            paths.Select(path => (Path: path, Hash: FileHash(PathAST.Combine(folder, path)))).Where(f => f.Hash != null).Select(f => (f.Path, f.Hash!)).ToList();

        /// <summary>The install record of an installed skill, read from its folder: null when it has none, else the record or why it cannot be read (lean4
        /// skillDownloadIOReadRecord).</summary>
        public static (SkillOci.OciRecord? Record, SkillOci.SkillOciRecordProblem? Problem)? ReadRecord(string folder) =>
            SkillCatalogIO.ReadIf(PathAST.Combine(folder, SkillOci.RecordName)) is { } text ? SkillOci.RecordRead(text) : null;

        /// <summary>The platform this PC takes native layers of: the Lean target triple's os and architecture, as SkillOci.PlatformOf reads it.</summary>
        public static string Platform =>
            SkillOci.PlatformOf((RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "aarch64" : "x86_64") + "-" +
                (OperatingSystem.IsWindows() ? "pc-windows-gnu" : OperatingSystem.IsMacOS() ? "apple-darwin" : "unknown-linux-gnu"));

        /// <summary>A manifest fetched and read: the SHA-256 of its text, the manifest and its config.</summary>
        public sealed record Fetched(string ManifestHex, SkillOci.OciManifest Manifest, SkillOci.OciConfig Config);

        /// <summary>What a fetch of a manifest is (lean4 FetchProblemKind): it or the config could not be read at the address, or the Core's rules refuse
        /// what was read.</summary>
        public enum FetchProblemKind { ManifestUnread, ConfigUnread, Refused }

        /// <summary>Why a manifest or its config cannot be used (lean4 FetchProblem).</summary>
        public sealed record FetchProblem(FetchProblemKind Kind, string Url = "", string Why = "", SkillOci.SkillOciProblem? Refusal = null);

        /// <summary>The problem in words (lean4 skillDownloadIOFetchProblemMessage).</summary>
        public static string FetchProblemMessage(FetchProblem problem) => problem.Kind switch
        {
            FetchProblemKind.ManifestUnread => $"could not read {problem.Url} ({problem.Why})",
            FetchProblemKind.ConfigUnread => $"could not read the config {problem.Url} ({problem.Why})",
            _ => SkillOci.ProblemMessage(problem.Refusal!),
        };

        /// <summary>The manifest at `url` (at most `seconds`) and its config, downloaded into `staging`, checked and read. `digestProblem`: what is wrong with
        /// the manifest's SHA-256, checked before the manifest is read. Or why they cannot be used (lean4 skillDownloadIOFetchManifestChecked).</summary>
        public static (Fetched? Fetched, FetchProblem? Problem) FetchManifestChecked(string url, string staging, Func<string, SkillOci.SkillOciProblem?> digestProblem, int seconds)
        {
            (Fetched?, FetchProblem?) Refused(SkillOci.SkillOciProblem refusal) => (null, new FetchProblem(FetchProblemKind.Refused, Refusal: refusal));
            string file = PathAST.Combine(staging, SkillOci.ManifestFile);
            if (FetchFile(url, file, seconds) is { } why) return (null, new FetchProblem(FetchProblemKind.ManifestUnread, url, why));
            byte[] bytes = File.ReadAllBytes(file);
            string hex = Hash(bytes);
            if (digestProblem(hex) is { } wrongDigest) return Refused(wrongDigest);
            string text;
            try
            {
                text = new System.Text.UTF8Encoding(false, true).GetString(bytes);
            }
            catch (System.Text.DecoderFallbackException)
            {
                return Refused(new SkillOci.SkillOciProblem(SkillOci.ProblemKind.NotJson));
            }
            var (manifest, problem) = SkillOci.ParseText(text);
            if (manifest == null) return Refused(problem!);
            string configUrl = SkillOci.BlobUrl(url, manifest.ConfigHex);
            string configFile = PathAST.Combine(staging, $"config-{manifest.ConfigHex}");
            if (FetchBlob(configUrl, configFile, manifest.ConfigSize) is { } configWhy) return (null, new FetchProblem(FetchProblemKind.ConfigUnread, configUrl, configWhy));
            byte[] configBytes = File.ReadAllBytes(configFile);
            if (SkillOci.BlobProblem("config", manifest.ConfigHex, Hash(configBytes), manifest.ConfigSize, configBytes.Length) is { } blobProblem) return Refused(blobProblem);
            string configText;
            try
            {
                configText = new System.Text.UTF8Encoding(false, true).GetString(configBytes);
            }
            catch (System.Text.DecoderFallbackException)
            {
                return Refused(new SkillOci.SkillOciProblem(SkillOci.ProblemKind.ConfigBad));
            }
            var (config, configProblem) = SkillOci.ConfigParse(configText);
            return config == null ? Refused(configProblem!) : (new Fetched(hex, manifest, config), null);
        }

        /// <summary>The manifest at `url` and its config, whatever SHA-256 the manifest has (a catalog source, an installed skill's record) (lean4
        /// skillDownloadIOFetchManifest).</summary>
        public static (Fetched? Fetched, FetchProblem? Problem) FetchManifest(string url, string staging, int seconds) =>
            FetchManifestChecked(url, staging, _ => null, seconds);

        /// <summary>The manifest at `url` and its config, the manifest having the SHA-256 `want` (`--install-skill &lt;url&gt;@sha256:&lt;hex&gt;`) (lean4
        /// skillDownloadIOFetchManifestNamed).</summary>
        public static (Fetched? Fetched, FetchProblem? Problem) FetchManifestNamed(string url, string staging, string want, int seconds) =>
            FetchManifestChecked(url, staging, hex => SkillOci.ManifestDigestProblem(want, hex), seconds);

        /// <summary>Downloads each layer into the staging folder, in order: the layer with the SHA-256 and the size of the bytes, and why the first that
        /// could not be downloaded was not ("" when all were).</summary>
        public static (List<(SkillOci.OciLayer Layer, string Hex, long Size)> Got, string Why) Stage(string manifestUrl, string staging, IReadOnlyList<SkillOci.OciLayer> layers)
        {
            var got = new List<(SkillOci.OciLayer, string, long)>();
            foreach (var layer in layers)
            {
                string url = SkillOci.BlobUrl(manifestUrl, layer.Hex);
                if (FetchBlob(url, PathAST.Combine(staging, layer.Path), layer.Size) is { } why) return (got, $"could not download {url} ({why})");
                byte[] bytes = File.ReadAllBytes(PathAST.Combine(staging, layer.Path));
                got.Add((layer, Hash(bytes), bytes.Length));
            }
            return (got, "");
        }

        // ---- The question ----

        /// <summary>Asks `prompt` (and answers it as SkillManifest.Answer says): `yesLine` is said when `--yes` answers it, and with no console and no
        /// `--yes` the answer is no.</summary>
        public static bool Confirm(string prompt, string yesLine, bool alwaysAsk, bool yes, bool inputRedirected)
        {
            switch (SkillManifest.Answer(alwaysAsk, yes, inputRedirected))
            {
                case SkillManifest.SkillAnswer.Yes:
                    Console.WriteLine(yesLine);
                    return true;
                case SkillManifest.SkillAnswer.No:
                    return false;
                default:
                    Console.Write(prompt);
                    Console.Out.Flush();
                    return TextAST.AsciiLower(TextAST.AsciiTrim(Console.ReadLine() ?? "")) is "y" or "yes";
            }
        }

        /// <summary>The question before a download that needs one (decision 4): what the skill is, its kind's warning and where it comes from.</summary>
        public static bool Allowed(string tag, string source, SkillOci.OciConfig config, IReadOnlyList<SkillOci.OciLayer> wanted, SkillStanding standing,
            RunAnswers answers) =>
            !SkillManifest.Asks(standing.Kind, standing.Access, answers.DefaultCatalog, standing.IsDefault) ||
            Confirm($"[{tag}] " + SkillManifest.InstallQuestion(SkillOci.Summary(config, wanted), SkillCatalog.KindTexts(standing.Kind).Warning, source),
                $"[{tag}] {config.Name} is a {SkillCatalog.KindWord(standing.Kind)} skill: downloaded without a question here (--yes, or the first page's Install).", false,
                answers.Yes, answers.InputRedirected);

        // ---- Install and download ----

        /// <summary>Writes the layers staged in `staging` into the skill's folder, replacing what is there, and says each.</summary>
        public static void WriteLayers(string tag, string name, string folder, string staging, IReadOnlyList<SkillOci.OciLayer> layers)
        {
            foreach (var layer in layers)
            {
                string target = PathAST.Combine(folder, layer.Path);
                Directory.CreateDirectory(PathDirectoryAST.DirectoryName(target));
                File.WriteAllBytes(target, File.ReadAllBytes(PathAST.Combine(staging, layer.Path)));
                Console.WriteLine($"[{tag}] downloaded {name}/{layer.Path}");
            }
        }

        /// <summary>Installs a fetched skill: the layers this PC wants, except a file already at a layer's path (the user's: kept and said), are downloaded
        /// from `fetchFrom` (the manifest's address) and checked, then written, and the install record written with the kept files and `source` as the
        /// origin it names (the address the skill came from, or `zip:&lt;file&gt;` for a zip). Null, or why nothing was written.</summary>
        public static string? Install(string tag, string skillsFolder, string fetchFrom, string source, string staging, Fetched fetched)
        {
            string name = fetched.Config.Name;
            string folder = PathAST.Combine(skillsFolder, name);
            var wanted = SkillOci.Wanted(fetched.Manifest.Layers, Platform);
            var kept = SkillOci.KeptAtInstall(wanted, OnDisk(folder, wanted.Select(l => l.Path)));
            var toWrite = SkillOci.ToWrite(wanted, kept);
            var (got, why) = Stage(fetchFrom, staging, toWrite);
            if (why.Length > 0) return why;
            if (SkillOci.DownloadProblem(got) is { } problem) return SkillOci.ProblemMessage(problem);
            WriteLayers(tag, name, folder, staging, toWrite);
            foreach (var file in kept) Console.WriteLine(SkillOci.KeptText(tag, name, file.Path));
            File.WriteAllText(PathAST.Combine(folder, SkillOci.RecordName), SkillOci.RecordText(new SkillOci.OciRecord(source, fetched.ManifestHex, fetched.Manifest, kept)));
            return null;
        }

        /// <summary>Runs `action` with a folder of its own for the downloads, removed afterwards.</summary>
        public static T WithStaging<T>(Func<string, T> action)
        {
            string staging = Directory.CreateTempSubdirectory().FullName;
            try
            {
                return action(staging);
            }
            finally
            {
                Directory.Delete(staging, true);
            }
        }

        /// <summary>Downloads a free catalog skill that its folder lacks, by the manifest at its `source`: read and checked against the entry's name and
        /// kind first, the question asked (decision 4), then every wanted layer downloaded and checked before the first is written. Null, or why
        /// nothing was written.</summary>
        public static string? FetchSkill(string tag, string skillsFolder, SkillCatalog.CatalogEntry entry, bool defaultCatalog, bool yes, bool inputRedirected) =>
            WithStaging(staging =>
            {
                var (fetched, fetchProblem) = FetchManifest(entry.Source, staging, 20);
                if (fetched == null) return FetchProblemMessage(fetchProblem!);
                if (SkillOci.Check(fetched.Manifest, fetched.Config, entry.Name, entry.Kind) is { } problem) return SkillOci.ProblemMessage(problem);
                var wanted = SkillOci.Wanted(fetched.Manifest.Layers, Platform);
                if (!Allowed(tag, entry.Source, fetched.Config, wanted, new SkillStanding(entry.Kind, entry.Access, entry.IsDefault),
                    new RunAnswers(defaultCatalog, yes, inputRedirected)))
                    return $"a {SkillCatalog.KindWord(entry.Kind)} skill is downloaded only after a yes on the console or --yes";
                return Install(tag, skillsFolder, entry.Source, entry.Source, staging, fetched);
            });

        /// <summary>What --install-skill says when it installs nothing: the skill is not installed, and why; 1 (lean4 skillDownloadIOInstallRefused).</summary>
        public static int InstallRefused(string why)
        {
            Console.WriteLine($"Error: the skill is not installed: {why}.");
            return 1;
        }

        /// <summary>The checks before a skill named by `--install-skill` is installed: its config's own name is the skill's, no skill of that name is installed
        /// already, and the question is answered yes (the console always asks, `--yes` answers only a run with no console). Null, or why not (lean4
        /// skillDownloadIOInstallRefAllowed).</summary>
        public static string? InstallRefAllowed(string tag, string skillsFolder, string url, Fetched fetched, bool yes, bool inputRedirected)
        {
            string name = fetched.Config.Name;
            if (SkillOci.Check(fetched.Manifest, fetched.Config, name, null) is { } problem) return SkillOci.ProblemMessage(problem);
            var installed = SkillCatalogIO.SkillsIn(skillsFolder).Keys.ToList();
            if (SkillManifest.InstallProblem(name, installed) is { } installedWhy) return installedWhy;
            var wanted = SkillOci.Wanted(fetched.Manifest.Layers, Platform);
            var kind = fetched.Config.Kind;
            if (!Confirm($"[{tag}] " + SkillManifest.InstallQuestion(SkillOci.Summary(fetched.Config, wanted), SkillCatalog.KindTexts(kind).Warning, url),
                    $"[{tag}] {name} is a {SkillCatalog.KindWord(kind)} skill: installed without a question (--yes, no console).", true, yes, inputRedirected))
                return $"the {name} skill is installed only after a yes";
            return null;
        }

        /// <summary>The install of a skill that `--install-skill` fetched from `fetchFrom` (named `url` to the user and in the record): the checks
        /// (InstallRefAllowed), then the install. 0 when installed, 1 with why when not (lean4 skillDownloadIOInstallFetched).</summary>
        public static int InstallFetched(string tag, string skillsFolder, string url, string fetchFrom, string staging, Fetched fetched, bool yes, bool inputRedirected)
        {
            if (InstallRefAllowed(tag, skillsFolder, url, fetched, yes, inputRedirected) is { } why) return InstallRefused(why);
            if (Install(tag, skillsFolder, fetchFrom, url, staging, fetched) is { } installWhy) return InstallRefused(installWhy);
            Console.WriteLine($"[{tag}] the {fetched.Config.Name} skill is installed from {url}.");
            return 0;
        }

        /// <summary>The `--install-skill &lt;url&gt;@sha256:&lt;hex&gt;` run: the manifest must have the SHA-256 named; its config's own name is the skill's; a
        /// skill installed already is refused; what it is is shown and the question asked (the console always asks, `--yes` answers only a run with no
        /// console); then as a download. 0 when installed, 1 with why when not.</summary>
        public static int InstallRef(string tag, string skillsFolder, string reference, bool yes, bool inputRedirected)
        {
            if (SkillOci.Ref(reference) is not { } parsed) return InstallRefused($"'{reference}' is no <https address of a manifest>@sha256:<64 hex digits>");
            var (url, hex) = parsed;
            return WithStaging(staging =>
            {
                var (fetched, fetchProblem) = FetchManifestNamed(url, staging, hex, 20);
                if (fetched == null) return InstallRefused(FetchProblemMessage(fetchProblem!));
                return InstallFetched(tag, skillsFolder, url, url, staging, fetched, yes, inputRedirected);
            });
        }

        // ---- Update ----

        /// <summary>The update of an installed skill: its manifest read at the record's source (at most `seconds`) and checked against the skill's name
        /// (and the catalog's kind when there is one), and what it does on this PC (SkillOci.PlanUpdate). Or why it cannot.</summary>
        public static ((Fetched Fetched, SkillOci.OciUpdatePlan Plan)? Planned, FetchProblem? Problem) Plan(string skillsFolder, string name, string staging, SkillCatalog.SkillKind? catalogKind, SkillOci.OciRecord record, int seconds)
        {
            var (fetched, fetchProblem) = FetchManifest(record.Source, staging, seconds);
            if (fetched == null) return (null, fetchProblem);
            if (SkillOci.Check(fetched.Manifest, fetched.Config, name, catalogKind) is { } problem) return (null, new FetchProblem(FetchProblemKind.Refused, Refusal: problem));
            var onDisk = OnDisk(PathAST.Combine(skillsFolder, name), record.Manifest.Layers.Concat(fetched.Manifest.Layers).Select(l => l.Path));
            return ((fetched, SkillOci.PlanUpdate(record, fetched.Manifest, Platform, onDisk)), null);
        }

        /// <summary>What is said when an update does not go on (lean4 skillDownloadIOUpdateRefusedText).</summary>
        public static string UpdateRefusedText(string name, string why) => $"Error: the {name} skill is not updated: {why}.";

        /// <summary>The update of the skill `name` whose install record is `record`: the manifest at the record's source is read; only the changed and new
        /// files are downloaded, checked together and written over the old ones; a file the new manifest no longer lists goes if it is still as the old
        /// manifest wrote it; the user's files (kept) are never touched; the record is rewritten. A default skill is updated without a question.
        /// `sayCurrent` says a skill that is up to date (`--update-skill`; a launch's update of its default skills says nothing then). 0 when the skill
        /// is up to date or updated, 1 with why when it is not (lean4 skillDownloadIOUpdateRecorded).</summary>
        public static int UpdateRecorded(string tag, string skillsFolder, string name, IReadOnlyList<SkillCatalog.CatalogEntry> entries, RunAnswers answers, bool sayCurrent,
            SkillOci.OciRecord record)
        {
            string folder = PathAST.Combine(skillsFolder, name);
            int Refused(string why)
            {
                Console.WriteLine(UpdateRefusedText(name, why));
                return 1;
            }
            return WithStaging(staging =>
            {
                var (planned, planProblem) = Plan(skillsFolder, name, staging, SkillCatalog.EntryKind(entries, name), record, 20);
                if (planned is not { } both) return Refused(FetchProblemMessage(planProblem!));
                var (fetched, plan) = both;
                if (SkillOci.UpdatePaths(plan).Count == 0)
                {
                    if (SkillCatalog.RecordStale(fetched.ManifestHex, record.Digest))
                        File.WriteAllText(PathAST.Combine(folder, SkillOci.RecordName), SkillOci.RecordText(new SkillOci.OciRecord(record.Source, fetched.ManifestHex, fetched.Manifest, plan.Kept)));
                    if (sayCurrent) Console.WriteLine($"[{tag}] the {name} skill is up to date with {record.Source}.");
                    return 0;
                }
                var kind = fetched.Config.Kind;
                if (!Allowed(tag, record.Source, fetched.Config, plan.Fetch, new SkillStanding(kind, SkillCatalog.SkillAccess.Free, SkillManifest.IsDefault(entries, name)), answers))
                    return Refused($"a {SkillCatalog.KindWord(kind)} skill is updated only after a yes on the console or --yes");
                var (got, stageWhy) = Stage(record.Source, staging, plan.Fetch);
                if (stageWhy.Length > 0) return Refused(stageWhy);
                if (SkillOci.DownloadProblem(got) is { } problem) return Refused(SkillOci.ProblemMessage(problem));
                WriteLayers(tag, name, folder, staging, plan.Fetch);
                foreach (string path in plan.Remove)
                {
                    File.Delete(PathAST.Combine(folder, path));
                    Console.WriteLine($"[{tag}] removed {name}/{path}: the new manifest no longer lists it");
                }
                File.WriteAllText(PathAST.Combine(folder, SkillOci.RecordName), SkillOci.RecordText(new SkillOci.OciRecord(record.Source, fetched.ManifestHex, fetched.Manifest, plan.Kept)));
                Console.WriteLine($"[{tag}] the {name} skill is updated: {plan.Fetch.Count} files replaced, {plan.Remove.Count} removed, from {record.Source}.");
                return 0;
            });
        }

        /// <summary>The `--update-skill &lt;name&gt;` run: the skill's install record is read from its folder (a skill that is not there, has no record or has one
        /// that cannot be read is refused with why) and the skill is updated by it (UpdateRecorded). 0 when the skill is up to date or updated, 1 with why when
        /// it is not.</summary>
        public static int Update(string tag, string skillsFolder, string name, IReadOnlyList<SkillCatalog.CatalogEntry> entries, bool defaultCatalog, bool yes, bool inputRedirected)
        {
            string folder = PathAST.Combine(skillsFolder, name);
            int Refused(string why)
            {
                Console.WriteLine(UpdateRefusedText(name, why));
                return 1;
            }
            if (!Directory.Exists(folder)) return Refused($"it is not in {skillsFolder}; start on it with --skill {name} to download it");
            if (ReadRecord(folder) is not { } read)
                return Refused($"it has no {SkillOci.RecordName}: the launcher did not install it (--install-skill <url>@sha256:<hex> installs one)");
            return read.Problem is { } problem
                ? Refused(SkillOci.RecordProblemMessage(SkillOci.RecordName, problem))
                : UpdateRecorded(tag, skillsFolder, name, entries, new RunAnswers(defaultCatalog, yes, inputRedirected), true, read.Record!);
        }

        /// <summary>The update notes of the installed skills: one whose install record's manifest (read for at most 5 s) differs from the record's and lists
        /// files that differ on disk or go. A skill with no record gives no note; one whose record cannot be read is named on the console (`tag`) and gives
        /// none; a manifest that cannot be read gives none (the first page does not wait on a network that is not there).</summary>
        public static List<SkillCatalog.UpdateNote> SkillNotes(string tag, string skillsFolder, string launch, IReadOnlyList<SkillCatalog.CatalogEntry> entries)
        {
            var notes = new List<SkillCatalog.UpdateNote>();
            foreach (string name in SkillCatalogIO.SkillsIn(skillsFolder).Keys)
            {
                if (ReadRecord(PathAST.Combine(skillsFolder, name)) is not { } read) continue;
                if (read.Problem is { } problem)
                {
                    Console.WriteLine($"[{tag}] the {name} skill is not checked for updates: {SkillOci.RecordProblemMessage(SkillOci.RecordName, problem)}.");
                    continue;
                }
                var note = WithStaging(staging =>
                {
                    var (planned, _) = Plan(skillsFolder, name, staging, SkillCatalog.EntryKind(entries, name), read.Record!, 5);
                    return planned is { } both ? SkillManifest.OciNote(launch, name, both.Plan) : null;
                });
                if (note != null) notes.Add(note);
            }
            return notes;
        }

        // ---- Removal ----

        /// <summary>What a removal says of a harness copy it keeps: it was edited or has no record, or its record cannot be read (`record`: null when it has
        /// none) (lean4 skillDownloadIOKeptText).</summary>
        public static string KeptText(string harness, string skill, string dir, (List<(string Path, string Hash)>? Files, SkillOci.SkillOciRecordProblem? Problem)? record) =>
            record is { Problem: { } problem } ? SkillCarryKeptUnreadableByRemoveText(harness, skill, dir, problem) : SkillCarryKeptByRemoveText(harness, skill, dir);

        /// <summary>Removes one harness copy of a skill: deleted when the launcher wrote it and nobody changed it (or with `--yes`), else named and kept (a
        /// copy whose record cannot be read, with the problem).</summary>
        public static void RemoveCopy(string tag, string skill, bool yes, (string Harness, string Dir) copy)
        {
            var (harness, dir) = copy;
            if (!Directory.Exists(dir)) return;
            var record = SkillCarryReadWritten(dir);
            var written = SkillCarryRecordedOnly(record);
            var onDisk = SkillCarryReadHashes(dir, SkillCarryRecordedFiles(written).Select(f => f.Path));
            if (SkillCarryDeleteCopy(SkillCarryRemovable(written, onDisk), yes))
            {
                Directory.Delete(dir, true);
                Console.WriteLine($"[{tag}] removed the {skill} skill's copy of {harness}: {dir}");
            }
            else Console.WriteLine($"[{tag}] {KeptText(harness, skill, dir, record)}");
        }

        /// <summary>The `--remove-skill &lt;name&gt;` run: refused for an embedded or default skill or a name not in the skills folder; asks (or `--yes`);
        /// deletes the skill's folder and the harness copies the launcher wrote and the user did not change (`copies`: harness name and folder of its copy);
        /// an edited copy is named and kept unless `--yes`. 0 when removed, 1 with why when not.</summary>
        public static int Remove(string tag, string skillsFolder, string name, IReadOnlyList<string> embedded, IReadOnlyList<string> defaults,
            IReadOnlyList<(string Harness, string Dir)> copies, bool yes, bool inputRedirected)
        {
            int Refused(string why)
            {
                Console.WriteLine($"Error: {why}.");
                return 1;
            }
            var inFolder = SkillCatalogIO.SkillsIn(skillsFolder).Keys.ToList();
            if (SkillManifest.RemoveProblem(name, embedded, defaults, inFolder) is { } problem) return Refused($"the {name} skill is not removed: {problem}");
            string folder = PathAST.Combine(skillsFolder, name);
            if (!Confirm($"[{tag}] Remove the {name} skill from {folder} and its harness copies? [y/N] ", $"[{tag}] removing the {name} skill without a question (--yes).", false, yes, inputRedirected))
                return Refused($"the {name} skill is removed only after a yes on the console or --yes");
            foreach (var copy in copies) RemoveCopy(tag, name, yes, copy);
            Directory.Delete(folder, true);
            Console.WriteLine($"[{tag}] the {name} skill is removed from {skillsFolder}.");
            return 0;
        }

        // ---- The first page and the launch ----

        /// <summary>The update note of the launcher's own file `ownFile`: the defaults file `defaultsFileName` at `remote` (read for at most 5 s) lists
        /// another SHA-256 for its name. None when `remote` is "", the file cannot be read, or it lists the same or nothing.</summary>
        public static List<SkillCatalog.UpdateNote> LauncherNotes(string remote, string defaultsFileName, string ownFile)
        {
            if (remote.Length == 0) return new();
            var (text, _) = Read(SkillManifest.FileUrl(remote, defaultsFileName), 5);
            if (text == null) return new();
            string ownHash = Hash(File.ReadAllBytes(ownFile));
            return SkillManifest.LauncherNote(Path.GetFileName(ownFile), ownHash, SkillManifest.LauncherListed(text)) is { } note ? new() { note } : new();
        }

        /// <summary>The update notes of a tool's first page: its own file `ownFile` against the defaults file at `launcherRemote`, then the installed skills
        /// whose manifest at their record's source differs (slice 6; lean4 skillDownloadIONotes).</summary>
        public static List<SkillCatalog.UpdateNote> Notes(string tag, string launcherRemote, string defaultsFileName, string ownFile, string skillsFolder, string launch,
            IReadOnlyList<SkillCatalog.CatalogEntry> entries) =>
            LauncherNotes(launcherRemote, defaultsFileName, ownFile).Concat(SkillNotes(tag, skillsFolder, launch, entries)).ToList();

        /// <summary>The `--remove-skill &lt;name&gt;` run of a tool: the catalog of `place` read, whose
        /// default skills and the `carried` ones (the tool's embedded and folder skills) are refused, then the skill and its harness copies in the working
        /// folder are removed (Remove) (lean4 skillDownloadIORemoveFrom).</summary>
        public static int RemoveFrom(CatalogPlace place, string workspaceDir, string name, IReadOnlyList<string> carried, bool yes, bool inputRedirected)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(place.Tag, place.Remote, place.BuiltIn, place.DeskDir);
            return Remove(place.Tag, place.SkillsFolder, name, carried, SkillManifest.DefaultEntries(entries).Select(entry => entry.Name).ToList(),
                SkillCarryCopyFolders(workspaceDir, name), yes, inputRedirected);
        }

        /// <summary>The `--update-skill &lt;name&gt;` run of a tool: the catalog at `remote` read (cached in `deskDir`), then the skill's changed files
        /// replaced. The built-in catalog is `builtIn`: only its free markdown skills are downloaded without a question (lean4 skillDownloadIOUpdateFrom).</summary>
        public static int UpdateFrom(string tag, string remote, string builtIn, string deskDir, string skillsFolder, string name, bool yes, bool inputRedirected)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(tag, remote, builtIn, deskDir);
            return Update(tag, skillsFolder, name, entries, remote == builtIn, yes, inputRedirected);
        }

        /// <summary>The free catalog skill `name` that --skill names and this PC does not have, downloaded into the skills folder before the launch
        /// decides (slice 4): true when it was. One that is not downloaded is said with why (an email skill with the link to ask for it: `facts` the
        /// launcher's facts the request mail carries); the launch then refuses it as unknown (lean4 skillDownloadIOEnsure).</summary>
        public static bool Ensure(string tag, string remote, string builtIn, string deskDir, string skillsFolder, IReadOnlyList<(string Name, string Value)> facts, string name, bool yes, bool inputRedirected)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(tag, remote, builtIn, deskDir);
            var (picked, pickWhy) = SkillManifest.CatalogPick(entries, name);
            if (picked is not { } entry)
            {
                if (SkillManifest.EmailRefusal(entries, name, facts) is { } email) Console.WriteLine($"[{tag}] {email}.");
                else if (pickWhy.Length > 0) Console.WriteLine($"[{tag}] the {name} skill is not downloaded: {pickWhy}.");
                return false;
            }
            Console.WriteLine($"[{tag}] downloading the {name} skill from {entry.Source} into {skillsFolder}");
            if (FetchSkill(tag, skillsFolder, entry, remote == builtIn, yes, inputRedirected) is { } why)
            {
                Console.WriteLine($"[{tag}] the {name} skill is not downloaded: {why}.");
                return false;
            }
            return true;
        }

        /// <summary>The default skills of a launch, without a question (owner 2026-12-14): the catalog's `default: true` free entries whose folder lacks a
        /// SKILL.md are downloaded, and one installed with a record is updated when its manifest changed (silent when it is up to date). The older
        /// `skills` list is gone (owner 2026-12-15: no backward compatibility; lean4 skillDownloadIODefaults).</summary>
        public static void Defaults(string tag, string remote, string builtIn, string deskDir, string skillsFolder, bool yes, bool inputRedirected)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(tag, remote, builtIn, deskDir);
            foreach (var entry in SkillManifest.DefaultEntries(entries))
            {
                string folder = PathAST.Combine(skillsFolder, entry.Name);
                if (SkillCatalogIO.FileThere(PathAST.Combine(folder, "SKILL.md")))
                {
                    if (ReadRecord(folder) is { Record: { } record })
                        _ = UpdateRecorded(tag, skillsFolder, entry.Name, entries, new RunAnswers(remote == builtIn, yes, inputRedirected), false, record);
                    continue;
                }
                Console.WriteLine($"[{tag}] downloading the default {entry.Name} skill from {entry.Source} into {skillsFolder}");
                if (FetchSkill(tag, skillsFolder, entry, remote == builtIn, yes, inputRedirected) is { } why)
                    Console.WriteLine($"[{tag}] the {entry.Name} skill is not downloaded: {why}.");
            }
        }

        // ---- Install from the page (owner 2026-12-14, skills-sim B1) ----
        // While a session runs, the launcher reads the browser's tab list and answers the first page's requests (SkillCatalog: the Install
        // button of a free row opens the page with `?install=<name>`; the Uninstall button of an installed row that can be removed, `?remove=<name>`,
        // owner 2026-12-15). A click gets the console's question with an Install (Uninstall) link that carries a new code; only that link installs,
        // with the same download as `--skill <name>`, or removes, as `--remove-skill <name>` does without `--yes` (a harness copy the user changed
        // is kept) (lean4 SkillDownloadIOAST).

        /// <summary>What the page's requests left: the key of the answer the page shows, and the code of each question asked, by skill.</summary>
        public sealed record PageAsked(string Shown, IReadOnlyList<(string Name, string Code)> Codes);

        /// <summary>Whether `code` is the code of the question asked for `name`: only the Install link of that question installs (lean4 skillDownloadIOCodeAsked).</summary>
        public static bool CodeAsked(PageAsked state, string name, string code) => state.Codes.FirstOrDefault(asked => asked.Name == name).Code == code;

        /// <summary>The name a question's code is kept under: the skill's name for an install, `remove:&lt;name&gt;` for a removal, so the two never answer
        /// each other (lean4 skillDownloadIOCodeName).</summary>
        public static string CodeName(SkillCatalog.PageRequest request) =>
            request.Verb.Length > 0 ? $"{request.Verb}:{request.Name}" : request.Remove ? $"{SkillCatalog.RemoveWord}:{request.Name}" : request.Name;

        /// <summary>The page's requests answered on a thread of their own: the thread, and what tells it to stop.</summary>
        public sealed record PageServing(Thread Worker, CancellationTokenSource Stop);

        /// <summary>A new code for a question: 16 hex digits from the system's random source.</summary>
        public static string Code() => SkillManifest.Hex(RandomNumberGenerator.GetBytes(8));

        /// <summary>The question for a click on the row of `name` (null when there is none), and else what the page says instead: installed
        /// already, not a free download of the catalog, or its manifest not read or not the entry's.</summary>
        public static (string? Question, string Text) PageQuestionOne(IReadOnlyList<SkillCatalog.CatalogEntry> entries, string skillsFolder, string name, IReadOnlyList<(string Name, string Value)> facts)
        {
            if (SkillCatalogIO.FileThere(PathAST.Combine(PathAST.Combine(skillsFolder, name), "SKILL.md"))) return (null, SkillManifest.PageInstalled(name));
            var (picked, why) = SkillManifest.CatalogPick(entries, name);
            if (picked is not { } entry) return (null, SkillManifest.PageRefused(name, SkillManifest.PageWhy(entries, name, why, facts)));
            return WithStaging(staging =>
            {
                var (fetched, fetchProblem) = FetchManifest(entry.Source, staging, 20);
                if (fetched == null) return ((string?)null, SkillManifest.PageRefused(name, FetchProblemMessage(fetchProblem!)));
                if (SkillOci.Check(fetched.Manifest, fetched.Config, entry.Name, entry.Kind) is { } problem) return (null, SkillManifest.PageRefused(name, SkillOci.ProblemMessage(problem)));
                var wanted = SkillOci.Wanted(fetched.Manifest.Layers, Platform);
                return (SkillManifest.PageQuestion(SkillOci.Summary(fetched.Config, wanted), SkillCatalog.KindTexts(entry.Kind).Warning, entry.Source), "");
            });
        }

        /// <summary>Installs the skill a question was answered for, as `--skill &lt;name&gt;` downloads it: what the page says afterwards.</summary>
        public static string PageInstallOne(CatalogPlace place, string name, IReadOnlyList<(string Name, string Value)> facts)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(place.Tag, place.Remote, place.BuiltIn, place.DeskDir);
            var (picked, why) = SkillManifest.CatalogPick(entries, name);
            if (picked is not { } entry) return SkillManifest.PageRefused(name, SkillManifest.PageWhy(entries, name, why, facts));
            Console.WriteLine($"[{place.Tag}] the first page installs the {name} skill from {entry.Source} into {place.SkillsFolder}");
            return FetchSkill(place.Tag, place.SkillsFolder, entry, place.Remote == place.BuiltIn, true, true) is { } failed ? SkillManifest.PageRefused(name, failed) : SkillManifest.PageInstalled(name);
        }

        /// <summary>Why the page may not remove the skill `name` (null when it may): as `--remove-skill`, an embedded or folder skill (`carried`), a
        /// default skill of the catalog, or a name the skills folder does not hold (lean4 skillDownloadIOPageRemoveProblem).</summary>
        public static string? PageRemoveProblem(CatalogPlace place, string name, IReadOnlyList<string> carried)
        {
            var (_, entries) = SkillCatalogIO.RemoteRead(place.Tag, place.Remote, place.BuiltIn, place.DeskDir);
            return SkillManifest.RemoveProblem(name, carried, SkillManifest.DefaultEntries(entries).Select(entry => entry.Name).ToList(), SkillCatalogIO.SkillsIn(place.SkillsFolder).Keys.ToList());
        }

        /// <summary>The question for a click on the Uninstall button of `name` (null when the skill may not be removed), and else what the page says
        /// instead (lean4 skillDownloadIOPageRemoveQuestion).</summary>
        public static (string? Question, string Text) PageRemoveQuestionOne(CatalogPlace place, string name, IReadOnlyList<string> carried) =>
            PageRemoveProblem(place, name, carried) is { } why
                ? (null, SkillManifest.PageRemoveRefused(name, why))
                : (SkillManifest.PageRemoveQuestion(name, PathAST.Combine(place.SkillsFolder, name)), "");

        /// <summary>Removes the skill a question was answered for, as `--remove-skill &lt;name&gt;` does after a yes without `--yes`: the checks again,
        /// the harness copies the launcher wrote and nobody changed (in `workspaceDir`), then the skill's folder; what the page says afterwards
        /// (lean4 skillDownloadIOPageRemove).</summary>
        public static string PageRemoveOne(CatalogPlace place, string workspaceDir, string name, IReadOnlyList<string> carried)
        {
            if (PageRemoveProblem(place, name, carried) is { } why) return SkillManifest.PageRemoveRefused(name, why);
            string folder = PathAST.Combine(place.SkillsFolder, name);
            Console.WriteLine($"[{place.Tag}] the first page removes the {name} skill from {folder} and its harness copies");
            foreach (var copy in SkillCarryCopyFolders(workspaceDir, name)) RemoveCopy(place.Tag, name, false, copy);
            Directory.Delete(folder, true);
            Console.WriteLine($"[{place.Tag}] the {name} skill is removed from {place.SkillsFolder}.");
            return SkillManifest.PageRemoved(name);
        }

        /// <summary>The question of each skill a request names (a skill and its related skills): one question for all, or what the page says instead
        /// of the first that cannot be installed (lean4 skillDownloadIOPageQuestion).</summary>
        public static (string? Question, string Text) PageQuestion(IReadOnlyList<SkillCatalog.CatalogEntry> entries, string skillsFolder, string word, IReadOnlyList<(string Name, string Value)> facts) =>
            EveryQuestion(SkillCatalog.FamilyNames(word).Select(name => PageQuestionOne(entries, skillsFolder, name, facts)).ToList());

        /// <summary>The questions as one; the first refusal when there is one.</summary>
        private static (string? Question, string Text) EveryQuestion(IReadOnlyList<(string? Question, string Text)> asked) =>
            asked.Any(one => one.Question == null) ? asked.First(one => one.Question == null) : (string.Join(" ", asked.Select(one => one.Question)), "");

        /// <summary>Installs each skill a request names: what the page says of them (lean4 skillDownloadIOPageInstall).</summary>
        public static string PageInstall(CatalogPlace place, string word, IReadOnlyList<(string Name, string Value)> facts) =>
            string.Join(" ", SkillCatalog.FamilyNames(word).Select(name => PageInstallOne(place, name, facts)).ToList());

        /// <summary>The removal's question of each skill a request names: one for all, or what the page says instead of the first that may not be
        /// removed (lean4 skillDownloadIOPageRemoveQuestion).</summary>
        public static (string? Question, string Text) PageRemoveQuestion(CatalogPlace place, string word, IReadOnlyList<string> carried) =>
            EveryQuestion(SkillCatalog.FamilyNames(word).Select(name => PageRemoveQuestionOne(place, name, carried)).ToList());

        /// <summary>Removes each skill a request names: what the page says of them (lean4 skillDownloadIOPageRemove).</summary>
        public static string PageRemove(CatalogPlace place, string workspaceDir, string word, IReadOnlyList<string> carried) =>
            string.Join(" ", SkillCatalog.FamilyNames(word).Select(name => PageRemoveOne(place, workspaceDir, name, carried)).ToList());

        /// <summary>The page's question for a request: the removal's or the install's, with the code its link carries (lean4 skillDownloadIOQuestionHtml).</summary>
        internal static string QuestionHtml(SkillCatalog.PageRequest request, string question, string code) =>
            request.Verb == SkillCatalog.ImportWord ? SkillCatalog.ImportQuestionHtml(request, question, code)
            : request.Remove ? SkillCatalog.RemoveQuestionHtml(request.Name, question, code) : SkillCatalog.QuestionHtml(request.Name, question, code);

        /// <summary>What the page says of a request whose code is out of date (lean4 skillDownloadIOStaleText).</summary>
        internal static string StaleText(SkillCatalog.PageRequest request) =>
            request.Verb.Length > 0 ? "This question about the zip was answered already or is out of date: press Import on the form again."
            : request.Remove ? SkillManifest.PageRemoveStale(SkillCatalog.FamilyNames(request.Name)[0]) : SkillManifest.PageStale(SkillCatalog.FamilyNames(request.Name)[0]);

        /// <summary>What the page is told before a request is answered: the wait text for the folder dialog, which waits for the user; null for every
        /// other request (lean4 skillDownloadIOFirstWait).</summary>
        internal static string? FirstWait(SkillCatalog.PageRequest request) =>
            request.Verb == SkillCatalog.ChooseWord ? SkillCatalog.WaitHtml(request) : null;

        /// <summary>Answers one request of the page through `write`, which puts an answer into the page: a click gets the question with a new
        /// code (or what the page says instead), the Install link of the question installs, and any other code is out of date.</summary>
        public static PageAsked PageAnswer(PageHost host, Action<string> write, PageAsked state, SkillCatalog.PageRequest request)
        {
            string key = SkillCatalog.RequestKey(request);
            string codeName = CodeName(request);
            var place = host.PlaceNow?.Invoke() ?? host.Place;
            var others = state.Codes.Where(asked => asked.Name != codeName).ToList();
            switch (SkillCatalog.Click(request, CodeAsked(state, codeName, request.Code)))
            {
            case SkillCatalog.PageClick.Load:
                write(SkillCatalog.AnswerHtml(request, host.Load?.Invoke(request.Name) ?? $"Tell the assistant: load {request.Name}"));
                return state with { Shown = key };
            case SkillCatalog.PageClick.Ask:
            {
                (string? Question, string Text) asked;
                // A folder dialog waits for the user: the page is told so first, or it would give up on an answer.
                if (FirstWait(request) is { } wait) write(wait);
                // A source click drops the cached catalog: one cache file serves every source, and two sources may share an address.
                string cache = PathAST.Combine(place.DeskDir, SkillCatalogIO.CacheName);
                if (SkillCatalog.SourceVerb(request.Verb))
                {
                    asked = (null, host.Source?.Invoke(request) ?? "This page does not take source changes.");
                    if (File.Exists(cache)) File.Delete(cache);
                }
                else if (request.Verb.Length > 0) asked = host.ShareAsk?.Invoke(request) ?? (null, ZipNotTaken);
                else if (request.Remove) asked = PageRemoveQuestion(place, request.Name, host.Carried);
                else
                {
                    var (_, entries) = SkillCatalogIO.RemoteRead(place.Tag, place.Remote, place.BuiltIn, place.DeskDir);
                    asked = PageQuestion(entries, place.SkillsFolder, request.Name, host.Facts);
                }
                var (question, text) = asked;
                if (question == null)
                {
                    write(SkillCatalog.AnswerHtml(request, text));
                    return state with { Shown = key };
                }
                string code = Code();
                write(QuestionHtml(request, question, code));
                return new PageAsked(key, others.Prepend((codeName, code)).ToList());
            }
            case SkillCatalog.PageClick.Confirmed:
                write(SkillCatalog.WaitHtml(request));
                write(SkillCatalog.AnswerHtml(request, request.Verb.Length > 0 ? host.ShareDo?.Invoke(request) ?? ZipNotTaken
                    : request.Remove ? PageRemove(place, host.WorkspaceDir, request.Name, host.Carried)
                    : PageInstall(place, request.Name, host.Facts)));
                return new PageAsked(key, others);
            default:
                write(SkillCatalog.AnswerHtml(request, StaleText(request)));
                return state with { Shown = key };
            }
        }

        /// <summary>Answers the first request of the tab list (`tabs`) that the page does not show the answer to; the state as it was when there
        /// is none.</summary>
        public static PageAsked PageStep(PageHost host, string pageUri, Func<string> tabs, Action<string> write, PageAsked state) =>
            SkillCatalog.PageUrls(tabs()).Select(url => SkillCatalog.RequestOf(pageUri, url)).OfType<SkillCatalog.PageRequest>()
                .FirstOrDefault(request => SkillCatalog.RequestKey(request) != state.Shown) is { } next
                ? PageAnswer(host, write, state, next)
                : state;

        /// <summary>Looks at the page's requests every 700 ms until `stop` is cancelled. What a step prints goes to `note` (the launcher's log),
        /// not to the console the harness has; a step that fails is noted and the state kept.</summary>
        public static void PageLoop(PageHost host, string pageUri, Func<string> tabs, Action<string> write, Action<string> note, CancellationToken stop, PageAsked state)
        {
            while (!stop.WaitHandle.WaitOne(700))
            {
                TextWriter console = Console.Out;
                var captured = new StringWriter();
                Console.SetOut(captured);
                try
                {
                    state = PageStep(host, pageUri, tabs, write, state);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    Console.WriteLine($"[{host.Place.Tag}] a request of the first page failed: {e.Message}");
                }
                finally
                {
                    Console.SetOut(console);
                }
                if (captured.ToString() is { Length: > 0 } text) note(text);
            }
        }

        /// <summary>Answers the first page's requests while the session runs, on a thread of its own: `host` is what they are answered against,
        /// `pageFile` the page, `pageUri` its address in the browser, `tabs` reads the browser's tab list, `refresh` gives the page with its lists
        /// as they are now and `note` keeps what the answers print. PageStop ends it.</summary>
        public static PageServing PageServe(PageHost host, string pageFile, string pageUri, Func<string> tabs, Func<string> refresh, Action<string> note)
        {
            var stop = new CancellationTokenSource();
            // The answer goes into the page file and, as a script the page asks for without reloading, into desk-answer.js beside it (the page file
            // first: a page that sees "done" there reloads at once). Emptied here: an answer of an earlier session is not this one's.
            string answerFile = PathAST.Combine(PathDirectoryAST.DirectoryName(pageFile), "desk-answer.js");
            Action<string, string> put = (file, text) => File.WriteAllText(file, text, new UTF8Encoding(false));
            Action<string> write = prompt =>
            {
                put(pageFile, SkillCatalog.WithPrompt(prompt, refresh()));
                put(answerFile, "window.arshuAnswer = '" + prompt.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n") + "';\n");
            };
            put(answerFile, "window.arshuAnswer = '';\n");
            var worker = new Thread(() => PageLoop(host, pageUri, tabs, write, note, stop.Token, new PageAsked("", new List<(string Name, string Code)>())))
                { IsBackground = true };
            worker.Start();
            return new PageServing(worker, stop);
        }

        /// <summary>Stops answering the page's requests and waits for the thread: an answer it is writing is finished first.</summary>
        public static void PageStop(PageServing serving)
        {
            serving.Stop.Cancel();
            serving.Worker.Join();
            serving.Stop.Dispose();
        }
    }
}

/// <summary>
/// ArshuCore.SkillOci, the text the packer writes: the csharp side of lean4/ArshuCore/ArshuCore/SkillOciPackAST.lean (PLAN_SKILLS_DOWNLOAD slice 6): the
/// part of a file of an author's folder, the config as JSON and as text, the manifest as text, and the layers of a folder's files. Only ArshuBuildAST
/// includes it: the launchers read and install a skill and never pack one. The shared half is SkillOciAST.cs (the same partial class). A core file for
/// `#:include ../ArshuCore/SkillOciPackAST.cs` (after SkillOciAST.cs): no Main; a tool says `using static SkillOciAST;`.
/// </summary>
static partial class SkillOciAST
{
    internal static partial class SkillOci
    {
        // ---- The text the packer writes ----

        /// <summary>The part a file of an author's folder belongs to: a file under `native/&lt;os&gt;-&lt;arch&gt;/` the native part of that platform (the path
        /// is kept), else by its extension a text file `skill`, a script or C# script `code`, a page `pages`; null for any other file.</summary>
        public static string? PartOf(string path)
        {
            string[] names = path.Split('/');
            if (names.Length >= 3 && names[0] == "native")
            {
                string part = "native-" + names[1];
                return IsNative(part) ? part : null;
            }
            return SkillManifest.TextFile(path) ? "skill" : SkillCatalog.ScriptFile(path) || SkillCatalog.CSharpFile(path) ? "code" : PageFile(path) ? "pages" : null;
        }

        /// <summary>A config as JSON.</summary>
        public static JsonNode ConfigValue(OciConfig config) => new JsonObject
        {
            ["name"] = config.Name,
            ["version"] = config.Version,
            ["kind"] = SkillCatalog.KindWord(config.Kind),
            ["description"] = config.Description,
            ["requires"] = new JsonArray(config.Requires.Select(word => (JsonNode?)JsonValue.Create(word)).ToArray()),
            ["platforms"] = new JsonArray(config.Platforms.Select(word => (JsonNode?)JsonValue.Create(word)).ToArray()),
        };

        /// <summary>The config's text as the packer writes it: deterministic, compact, one line end.</summary>
        public static string ConfigText(OciConfig config) => Render(ConfigValue(config)) + "\n";

        /// <summary>The manifest's text as the packer writes it: deterministic, compact, the layers sorted by part and path, one line end.</summary>
        public static string ManifestText(string configHex, long configSize, IReadOnlyList<OciLayer> layers) => Render(ManifestValue(configHex, configSize, layers)) + "\n";

        /// <summary>The layers of a folder's files (path, SHA-256, size), each in its part (PartOf), checked by the manifest's rules; the first problem
        /// otherwise. A file that fits no part is `MisfitPart ""`.</summary>
        public static (List<OciLayer>? Layers, SkillOciProblem? Problem) PackLayers(IReadOnlyList<(string Path, string Hex, long Size)> files)
        {
            var layers = new List<OciLayer>();
            foreach (var (path, hex, size) in files)
            {
                if (PartOf(path) is not { } part) return (null, new SkillOciProblem(ProblemKind.MisfitPart, Other: path));
                layers.Add(new OciLayer(path, part, hex, size));
            }
            return LayersProblem(layers) is { } problem ? (null, problem) : (SortLayers(layers), null);
        }
    }
}

/// <summary>
/// ArshuCore.SkillOciPackIO, a skill's folder as its OCI layout in memory: the csharp side of lean4/ArshuCore/ArshuCore/SkillOciPackIOAST.lean. The files
/// under the folder, the config checked, the layers checked by the rules a download is checked by, and the config, the manifest and each file as the bytes of
/// a blob with its SHA-256. What the build's `--skill-oci` writes to a folder and what a skill's export puts in a zip is this one layout. A core file for
/// `#:include ../ArshuCore/SkillOciPackIOAST.cs` (after SkillOciPackAST.cs): no Main; a tool says `using static SkillOciPackIOAST;`.
/// </summary>
static partial class SkillOciPackIOAST
{
    internal static partial class SkillPack
    {
        /// <summary>Why a folder is not packed: its config (kind, name, version, description), the folder or its layers (lean4 SkillPackProblem).</summary>
        public enum ProblemKind { KindUnknown, NameInvalid, VersionInvalid, DescriptionInvalid, NotFolder, Layout }

        /// <summary>A refusal: its kind, the text it names (a kind word, a name, a version, a folder) and the Core's problem for a layout refusal.</summary>
        public sealed record SkillPackProblem(ProblemKind Kind, string Text = "", SkillOci.SkillOciProblem? Layout = null);

        /// <summary>A skill as its layout: the config's and the manifest's bytes with their SHA-256, the layers, and each file's SHA-256 with its bytes
        /// (lean4 PackedLayout).</summary>
        public sealed record PackedLayout(string ConfigHex, byte[] ConfigBytes, string ManifestHex, byte[] ManifestBytes,
            IReadOnlyList<SkillOci.OciLayer> Layers, IReadOnlyList<(string Hex, byte[] Bytes)> Files);

        /// <summary>A problem of the layers in words; a file that fits no part says what the parts are (lean4 skillPackLayoutLine).</summary>
        public static string LayoutLine(SkillOci.SkillOciProblem problem) =>
            problem is { Kind: SkillOci.ProblemKind.MisfitPart, Text: "" }
                ? $"'{problem.Other}' fits no part of a skill (SKILL.md and other text, a script, a page or image, or a file under native/<os>-<arch>/)"
                : SkillOci.ProblemMessage(problem);

        /// <summary>Why a folder is not packed, in words (the build prints it after `Error: `, an export after its own start; lean4
        /// skillPackProblemReason).</summary>
        public static string ProblemReason(SkillPackProblem problem) => problem.Kind switch
        {
            ProblemKind.KindUnknown => $"--kind '{problem.Text}' is not one of markdown, node, native, mixed.",
            ProblemKind.NameInvalid => $"--name '{problem.Text}' is no skill name (lower-case letters and digits, joined by single hyphens).",
            ProblemKind.VersionInvalid => $"--version '{problem.Text}' is no version (one line of at most 40 characters).",
            ProblemKind.DescriptionInvalid => "--description is no description (one line of at most 300 characters).",
            ProblemKind.NotFolder => $"{problem.Text} is not a folder.",
            _ => $"{LayoutLine(problem.Layout!)}.",
        };

        /// <summary>The SHA-256 of some bytes as lower-case hex (lean4 skillPackHash).</summary>
        public static string Hash(byte[] bytes) => SkillManifest.Hex(Sha256Native.Hash(bytes));

        /// <summary>A file's path as the manifest names it: the path under the folder `root` (its leading separators dropped), `/` between names (lean4
        /// skillPackFileName).</summary>
        public static string FileName(string root, string path) => path[Math.Min(root.Length, path.Length)..].TrimStart('/', '\\').Replace('\\', '/');

        /// <summary>The names the manifest lists: skill.json at the top is left out (lean4 skillPackNamesListed).</summary>
        public static List<string> NamesListed(IEnumerable<string> names) => names.Where(name => name != SkillManifest.Name).ToList();

        /// <summary>The files under a folder as the manifest names them (relative, `/` between names), skill.json at the top left out (lean4
        /// skillPackFolderFiles).</summary>
        public static List<string> FolderFiles(string folder) =>
            NamesListed(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => FileName(folder, path)));

        /// <summary>The config of the skill from the options, or the refusal: the kind one of the four, the name a skill name, the version a short line of
        /// text and the description one line of at most 300 characters (SkillOci.ConfigValid). The packer lists no requirement and no platform (lean4
        /// skillPackConfig).</summary>
        public static (SkillOci.OciConfig? Config, SkillPackProblem? Problem) Config(string name, string kindWord, string version, string description)
        {
            var kind = SkillCatalog.KindOf(TextAST.AsciiTrim(kindWord));
            if (kind == SkillCatalog.SkillKind.Unknown) return (null, new SkillPackProblem(ProblemKind.KindUnknown, kindWord));
            if (!SkillCore.IsSkillName(name)) return (null, new SkillPackProblem(ProblemKind.NameInvalid, name));
            if (!SkillOci.Word(version)) return (null, new SkillPackProblem(ProblemKind.VersionInvalid, version));
            if (!(SkillOci.Plain(description) && description.EnumerateRunes().Count() <= 300)) return (null, new SkillPackProblem(ProblemKind.DescriptionInvalid));
            return (new SkillOci.OciConfig(name, version, kind, description, new List<string>(), new List<string>()), null);
        }

        /// <summary>The layers of the folder's files (path, SHA-256, size): each in its part, sorted, and checked by the rules the launcher checks a download
        /// by (paths, parts, SKILL.md, the caps) and by the config's kind (a part the kind does not allow); the refusal otherwise (lean4 skillPackLayers).</summary>
        public static (List<SkillOci.OciLayer>? Layers, SkillPackProblem? Problem) Layers(SkillOci.OciConfig config, IReadOnlyList<(string Path, string Hex, long Size)> files)
        {
            var (layers, problem) = SkillOci.PackLayers(files);
            if (layers == null) return (null, new SkillPackProblem(ProblemKind.Layout, Layout: problem));
            return SkillOci.Check(new SkillOci.OciManifest("", 0, layers), config, config.Name, null) is { } checkProblem
                ? (null, new SkillPackProblem(ProblemKind.Layout, Layout: checkProblem))
                : (layers, null);
        }

        /// <summary>The folder's files (the install record left out) packed by the config: the layout, or why not. Nothing is written (lean4
        /// skillPackFolder).</summary>
        public static (PackedLayout? Packed, SkillPackProblem? Problem) Folder(string folder, SkillOci.OciConfig config)
        {
            var names = FolderFiles(folder).Where(path => path != SkillOci.RecordName).ToList();
            var blobs = names.Select(path => (Path: path, Bytes: File.ReadAllBytes(Combine(folder, path)))).ToList();
            var files = blobs.Select(blob => (blob.Path, Hash(blob.Bytes), (long)blob.Bytes.Length)).ToList();
            var (layers, problem) = Layers(config, files);
            if (layers == null) return (null, problem);
            byte[] configBytes = new UTF8Encoding(false).GetBytes(SkillOci.ConfigText(config));
            string configHex = Hash(configBytes);
            byte[] manifestBytes = new UTF8Encoding(false).GetBytes(SkillOci.ManifestText(configHex, configBytes.Length, layers));
            return (new PackedLayout(configHex, configBytes, Hash(manifestBytes), manifestBytes, layers,
                blobs.Select(blob => (Hash(blob.Bytes), blob.Bytes)).ToList()), null);
        }
    }
}

/// <summary>
/// ArshuCore.Zip, a skill sent by email as one zip file: the csharp side of lean4/ArshuCore/ArshuCore/ZipAST.lean. The zip holds the skill's OCI layout
/// exactly as `--skill-oci` writes it, so what installs it is the install that reads that layout. This is only the container: a stored (not compressed)
/// zip written from a list of files and read back into one, with the checks a file from outside needs (the paths are the skill rules' paths, no name twice,
/// no encryption, no compression, every size and CRC-32 as the headers state, and the caps of a skill hold). A core file for `#:include
/// ../ArshuCore/ZipAST.cs` (after SkillManifestRulesAST.cs): no Main; a tool says `Zip.Write(...)`.
/// </summary>
static partial class ZipAST
{
    internal static partial class Zip
    {
        /// <summary>A file of the zip: its path and its bytes (lean4 ZipEntry).</summary>
        public sealed record ZipEntry(string Path, byte[] Bytes);

        /// <summary>Why a zip is refused (lean4 ZipProblem).</summary>
        public enum ProblemKind { NotZip, Truncated, Encrypted, Compressed, UnsafePath, Duplicate, BadCrc, BadSize, TooMany, TooBig, TooLarge }

        /// <summary>A refusal: its kind and the path it names.</summary>
        public sealed record ZipProblem(ProblemKind Kind, string Path = "");

        /// <summary>At most this many files: a skill's files, its config and its manifest.</summary>
        public static long MaxEntries => SkillManifest.MaxFiles + 2;

        /// <summary>At most this many bytes in one file.</summary>
        public static long MaxEntry => SkillManifest.MaxFile;

        /// <summary>At most this many bytes in all files together.</summary>
        public static long MaxTotal => SkillManifest.MaxTotal + 65536;

        /// <summary>What is said of a zip that is refused (lean4 zipProblemMessage).</summary>
        public static string ProblemMessage(ZipProblem problem) => problem.Kind switch
        {
            ProblemKind.NotZip => "it is no zip file",
            ProblemKind.Truncated => "the zip file is cut short",
            ProblemKind.Encrypted => $"'{problem.Path}' is encrypted: only the zip the launcher wrote is read",
            ProblemKind.Compressed => $"'{problem.Path}' is compressed: only the zip the launcher wrote (stored files) is read",
            ProblemKind.UnsafePath => $"'{problem.Path}' is not a path of a skill",
            ProblemKind.Duplicate => $"'{problem.Path}' is in the zip twice",
            ProblemKind.BadCrc => $"'{problem.Path}' does not match its CRC-32: the zip is damaged",
            ProblemKind.BadSize => $"'{problem.Path}' has sizes that do not agree: the zip is damaged",
            ProblemKind.TooMany => $"the zip has more than {MaxEntries} files",
            ProblemKind.TooBig => $"'{problem.Path}' is more than {MaxEntry} bytes",
            _ => $"the files of the zip are more than {MaxTotal} bytes",
        };

        // ---- CRC-32 ----

        /// <summary>One bit of the CRC-32 (polynomial 0xEDB88320, reflected; lean4 zipCrcStep).</summary>
        public static uint CrcStep(uint c) => (c & 1) == 1 ? (c >> 1) ^ 0xEDB88320u : c >> 1;

        /// <summary>The eight bits of one byte taken (lean4 zipCrcByte).</summary>
        public static uint CrcByte(uint c)
        {
            for (int i = 0; i < 8; i++) c = CrcStep(c);
            return c;
        }

        /// <summary>The CRC-32 of bytes, as a zip states it (the check value of "123456789" is 0xCBF43926; lean4 zipCrc32).</summary>
        public static uint Crc32(byte[] bytes)
        {
            uint c = 0xFFFFFFFFu;
            foreach (byte b in bytes) c = CrcByte(c ^ b);
            return c ^ 0xFFFFFFFFu;
        }

        // ---- Writing ----

        /// <summary>Two bytes, low first, after `a` (lean4 zipPutU16).</summary>
        public static List<byte> PutU16(long n, List<byte> a) => [.. a, (byte)(n % 256), (byte)(n / 256 % 256)];

        /// <summary>Four bytes, low first, after `a` (lean4 zipPutU32).</summary>
        public static List<byte> PutU32(long n, List<byte> a) => PutU16(n / 65536 % 65536, PutU16(n % 65536, a));

        /// <summary>The date every file has (1980-01-01), so the same files make the same zip (lean4 zipDate).</summary>
        public const long Date = 0x21;

        /// <summary>A file's local header and its bytes (lean4 zipLocal).</summary>
        public static List<byte> Local(ZipEntry e)
        {
            byte[] name = Encoding.UTF8.GetBytes(e.Path);
            var a = new List<byte>();
            a = PutU32(0x04034b50, a);
            a = PutU16(20, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(Date, a);
            a = PutU32(Crc32(e.Bytes), a);
            a = PutU32(e.Bytes.Length, a);
            a = PutU32(e.Bytes.Length, a);
            a = PutU16(name.Length, a);
            a = PutU16(0, a);
            a.AddRange(name);
            a.AddRange(e.Bytes);
            return a;
        }

        /// <summary>A file's entry of the central directory, its local header being at `offset` (lean4 zipCentral).</summary>
        public static List<byte> Central(ZipEntry e, long offset)
        {
            byte[] name = Encoding.UTF8.GetBytes(e.Path);
            var a = new List<byte>();
            a = PutU32(0x02014b50, a);
            a = PutU16(20, a);
            a = PutU16(20, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(Date, a);
            a = PutU32(Crc32(e.Bytes), a);
            a = PutU32(e.Bytes.Length, a);
            a = PutU32(e.Bytes.Length, a);
            a = PutU16(name.Length, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU32(0, a);
            a = PutU32(offset, a);
            a.AddRange(name);
            return a;
        }

        /// <summary>The end record: how many files, and where the central directory is and how long (lean4 zipEnd).</summary>
        public static List<byte> End(long count, long size, long offset)
        {
            var a = new List<byte>();
            a = PutU32(0x06054b50, a);
            a = PutU16(0, a);
            a = PutU16(0, a);
            a = PutU16(count, a);
            a = PutU16(count, a);
            a = PutU32(size, a);
            a = PutU32(offset, a);
            a = PutU16(0, a);
            return a;
        }

        /// <summary>The files as one stored zip: each file's local header and bytes, then the central directory, then the end record (lean4 zipWrite).</summary>
        public static byte[] Write(IReadOnlyList<ZipEntry> entries)
        {
            var body = new List<byte>();
            var central = new List<byte>();
            foreach (var e in entries)
            {
                long offset = body.Count;
                body.AddRange(Local(e));
                central.AddRange(Central(e, offset));
            }
            var all = new List<byte>(body);
            all.AddRange(central);
            all.AddRange(End(entries.Count, central.Count, body.Count));
            return all.ToArray();
        }

        // ---- Reading ----

        /// <summary>Two bytes at `i`, low first (0 past the end; lean4 zipU16).</summary>
        public static long U16(byte[] b, long i) => (i < b.Length ? b[i] : 0) + 256L * (i + 1 < b.Length ? b[i + 1] : 0);

        /// <summary>Four bytes at `i`, low first (lean4 zipU32).</summary>
        public static long U32(byte[] b, long i) => U16(b, i) + 65536L * U16(b, i + 2);

        /// <summary>Where the end record is: the last 22 bytes when the zip has no comment, else searched back at most 65535 bytes for the signature that is
        /// followed by exactly its comment. Null when there is none (lean4 zipFindEnd).</summary>
        public static long? FindEnd(byte[] b)
        {
            if (b.Length < 22) return null;
            long start = b.Length - 22;
            long lowest = start - Math.Min(start, 65535);
            for (long i = start; ; i--)
            {
                if (U32(b, i) == 0x06054b50 && i + 22 + U16(b, i + 20) == b.Length) return i;
                if (i == lowest) return null;
            }
        }

        /// <summary>A file of the central directory: its path, CRC-32, size, how it is stored, its flags and where its local header is (lean4 ZipCentral).</summary>
        public sealed record ZipCentral(string Path, long Crc, long Size, long Stored, long Method, long Flags, long Offset);

        /// <summary>The `count` entries of the central directory from `pos`: or why it cannot be read (lean4 zipReadCentral).</summary>
        public static (List<ZipCentral>? Central, ZipProblem? Problem) ReadCentral(byte[] b, long count, long pos)
        {
            var list = new List<ZipCentral>();
            for (long n = 0; n < count; n++)
            {
                if (pos + 46 > b.Length) return (null, new ZipProblem(ProblemKind.Truncated));
                if (U32(b, pos) != 0x02014b50) return (null, new ZipProblem(ProblemKind.NotZip));
                long nameLen = U16(b, pos + 28);
                long tail = U16(b, pos + 30) + U16(b, pos + 32);
                if (pos + 46 + nameLen + tail > b.Length) return (null, new ZipProblem(ProblemKind.Truncated));
                string? path = Utf8(b, pos + 46, nameLen);
                if (path == null) return (null, new ZipProblem(ProblemKind.UnsafePath, "?"));
                list.Add(new ZipCentral(path, U32(b, pos + 16), U32(b, pos + 24), U32(b, pos + 20), U16(b, pos + 10), U16(b, pos + 8), U32(b, pos + 42)));
                pos += 46 + nameLen + tail;
            }
            return (list, null);
        }

        /// <summary>The bytes as text when they are well-formed UTF-8, else null (lean4 String.fromUTF8?).</summary>
        static string? Utf8(byte[] b, long start, long length)
        {
            var span = new ReadOnlySpan<byte>(b, (int)start, (int)length);
            return System.Text.Unicode.Utf8.IsValid(span) ? new UTF8Encoding(false, true).GetString(span) : null;
        }

        /// <summary>What is wrong with a central entry before its bytes are read: null, or why it is refused (a path of a skill, stored, not encrypted, sizes
        /// that agree, within the cap of a file; lean4 zipCentralProblem).</summary>
        public static ZipProblem? CentralProblem(ZipCentral c)
        {
            if (!SkillManifest.ValidPath(c.Path)) return new ZipProblem(ProblemKind.UnsafePath, c.Path);
            if ((c.Flags & 1) == 1) return new ZipProblem(ProblemKind.Encrypted, c.Path);
            if (c.Method != 0) return new ZipProblem(ProblemKind.Compressed, c.Path);
            if (c.Stored != c.Size) return new ZipProblem(ProblemKind.BadSize, c.Path);
            if (c.Size > MaxEntry) return new ZipProblem(ProblemKind.TooBig, c.Path);
            return null;
        }

        /// <summary>The bytes of a central entry: its local header must be there, state its name, and the bytes must have the CRC-32 stated (lean4
        /// zipReadEntry).</summary>
        public static (ZipEntry? Entry, ZipProblem? Problem) ReadEntry(byte[] b, ZipCentral c)
        {
            if (c.Offset + 30 > b.Length) return (null, new ZipProblem(ProblemKind.Truncated));
            if (U32(b, c.Offset) != 0x04034b50) return (null, new ZipProblem(ProblemKind.NotZip));
            long nameLen = U16(b, c.Offset + 26);
            long start = c.Offset + 30 + nameLen + U16(b, c.Offset + 28);
            if (start + c.Size > b.Length) return (null, new ZipProblem(ProblemKind.Truncated));
            if (!b.AsSpan((int)(c.Offset + 30), (int)Math.Min(nameLen, b.Length - c.Offset - 30)).SequenceEqual(Encoding.UTF8.GetBytes(c.Path)))
                return (null, new ZipProblem(ProblemKind.UnsafePath, c.Path));
            byte[] bytes = b.AsSpan((int)start, (int)c.Size).ToArray();
            return Crc32(bytes) != c.Crc ? (null, new ZipProblem(ProblemKind.BadCrc, c.Path)) : (new ZipEntry(c.Path, bytes), null);
        }

        /// <summary>The central entries read into files, none twice, the whole within its cap: or why not (lean4 zipReadEntries).</summary>
        public static (List<ZipEntry>? Entries, ZipProblem? Problem) ReadEntries(byte[] b, IReadOnlyList<ZipCentral> central)
        {
            var seen = new List<string>();
            long total = 0;
            var entries = new List<ZipEntry>();
            foreach (var c in central)
            {
                if (CentralProblem(c) is { } problem) return (null, problem);
                if (seen.Contains(c.Path)) return (null, new ZipProblem(ProblemKind.Duplicate, c.Path));
                if (total + c.Size > MaxTotal) return (null, new ZipProblem(ProblemKind.TooLarge));
                var (entry, entryProblem) = ReadEntry(b, c);
                if (entry == null) return (null, entryProblem);
                seen.Add(c.Path);
                total += c.Size;
                entries.Add(entry);
            }
            return (entries, null);
        }

        /// <summary>A zip read into its files, or why it is refused (lean4 zipRead).</summary>
        public static (List<ZipEntry>? Entries, ZipProblem? Problem) Read(byte[] b)
        {
            if (FindEnd(b) is not { } e) return (null, new ZipProblem(ProblemKind.NotZip));
            long count = U16(b, e + 10), size = U32(b, e + 12), offset = U32(b, e + 16);
            if (count > MaxEntries) return (null, new ZipProblem(ProblemKind.TooMany));
            if (offset + size > e) return (null, new ZipProblem(ProblemKind.Truncated));
            var (central, problem) = ReadCentral(b, count, offset);
            return central == null ? (null, problem) : ReadEntries(b, central);
        }
    }
}

/// <summary>
/// ArshuCore.SkillZip, a skill sent by email as one zip file: the csharp side of lean4/ArshuCore/ArshuCore/SkillZipAST.lean. What `--export-skill` writes and
/// `--install-skill &lt;file&gt;.zip` reads, the decisions apart from the reads and writes: what names the zip on the command line, where an export is written,
/// the zip's entries and the address the staged layout is read from. A core file for `#:include ../ArshuCore/SkillZipAST.cs` (after ZipAST.cs and
/// SkillOciPackIOAST.cs): no Main; a tool says `SkillZip.Ref(...)`.
/// </summary>
static partial class SkillZipAST
{
    internal static partial class SkillZip
    {
        /// <summary>The version an export gives a skill: a skill's own files name none (lean4 skillZipVersion).</summary>
        public const string Version = "1";

        /// <summary>Whether a path names a zip file: it ends with `.zip`, in any case (lean4 skillZipIsZip).</summary>
        public static bool IsZip(string path) => TextAST.AsciiLower(path).EndsWith(".zip", StringComparison.Ordinal);

        /// <summary>Whether the text holds `://` (lean4 skillZipHasSep).</summary>
        public static bool HasSep(string text) => text.Contains("://", StringComparison.Ordinal);

        /// <summary>Whether a text names an address (`scheme://`), which is not a file on this PC (lean4 skillZipIsAddress).</summary>
        public static bool IsAddress(string text) => HasSep(text);

        /// <summary>The zip an `--install-skill` names: `&lt;file&gt;.zip`, or `&lt;file&gt;.zip@sha256:&lt;hex&gt;` with the SHA-256 of the zip that the sender gave.
        /// Null for any other text (an address of a manifest is read by SkillOci.Ref; lean4 skillZipRef).</summary>
        public static (string Path, string? Pin)? Ref(string text)
        {
            string path = text;
            string? pin = null;
            if (text.Length > 72 && text.Substring(text.Length - 72, 8) == "@sha256:" && SkillManifest.ValidHash(text[^64..]))
            {
                path = text[..^72];
                pin = text[^64..];
            }
            return path.Length > ".zip".Length && IsZip(path) && !IsAddress(path) ? (path, pin) : null;
        }

        /// <summary>The zip's file name for a skill (lean4 skillZipFileName).</summary>
        public static string FileName(string name, string version) => $"{name}-{version}.zip";

        /// <summary>Where an export is written: `out` itself when it names a zip, a file of the skill's name in the folder `out` otherwise, and in the current
        /// folder when `out` is empty (lean4 skillZipOutPath).</summary>
        public static string OutPath(string output, string name, string version) =>
            output.Length == 0 ? FileName(name, version) : IsZip(output) ? output : Combine(output, FileName(name, version));

        /// <summary>The blobs of a layout, each hash once: two files of the same bytes are one blob (lean4 skillZipBlobs).</summary>
        public static List<(string Hex, byte[] Bytes)> Blobs(SkillPack.PackedLayout packed)
        {
            var seen = new List<(string Hex, byte[] Bytes)>();
            foreach (var blob in new[] { (packed.ConfigHex, packed.ConfigBytes) }.Concat(packed.Files))
                if (!seen.Any(s => s.Hex == blob.Item1)) seen.Add(blob);
            return seen;
        }

        /// <summary>The files of the zip: the manifest, then each blob under `blobs/sha256` (lean4 skillZipEntries).</summary>
        public static List<Zip.ZipEntry> Entries(SkillPack.PackedLayout packed)
        {
            var entries = new List<Zip.ZipEntry> { new("manifest.json", packed.ManifestBytes) };
            entries.AddRange(Blobs(packed).Select(blob => new Zip.ZipEntry($"blobs/sha256/{blob.Hex}", blob.Bytes)));
            return entries;
        }

        // ---- A zip of several skills (owner 2027-01-02): a skill and its related skills, each as its own zip inside one ----

        /// <summary>The name the zip of these skills has: the skill's own for one, `&lt;first&gt;-bundle` for several (lean4 skillZipBundleName).</summary>
        public static string BundleName(IReadOnlyList<string> names) => names.Count == 1 ? names[0] : (names.Count > 0 ? names[0] : "") + "-bundle";

        /// <summary>The files of a zip of several skills: `&lt;name&gt;.zip` for each (lean4 skillZipBundleEntries).</summary>
        public static List<Zip.ZipEntry> BundleEntries(IReadOnlyList<(string Name, byte[] Bytes)> zips) =>
            zips.Select(zip => new Zip.ZipEntry(zip.Name + ".zip", zip.Bytes)).ToList();

        /// <summary>The zips a zip holds: its files when every one is a zip, else the zip itself (one skill, or a zip that is refused when it is read)
        /// (lean4 skillZipBundleOf).</summary>
        public static List<byte[]> BundleOf(byte[] bytes)
        {
            var (entries, _) = Zip.Read(bytes);
            return entries != null && entries.Count > 0 && entries.All(entry => entry.Path.EndsWith(".zip", StringComparison.Ordinal))
                ? entries.Select(entry => entry.Bytes).ToList() : new List<byte[]> { bytes };
        }

        /// <summary>What the page says of an export of several skills (lean4 skillZipPageBundleExported).</summary>
        public static string PageBundleExported(IReadOnlyList<string> names, string path, string hex) =>
            $"The {string.Join(", ", names)} skills are exported to {path}. Its SHA-256 is {hex}. Send the zip with this code: the receiver adds it under Share on the first page (an older launcher cannot import a zip of several skills).";

        /// <summary>The origin an installed skill names for a zip: `zip:` and the zip's file name (lean4 skillZipSource).</summary>
        public static string Source(string path) => "zip:" + PathFileNameAST.FileName(path);

        /// <summary>What is wrong with the zip's SHA-256 against the one the sender gave: null when none was given or they are the same (lean4
        /// skillZipPinProblem).</summary>
        public static string? PinProblem(string? pin, string hex) =>
            pin == null || pin == hex ? null : $"the zip has the SHA-256 {hex}, not the {pin} that was named";

        /// <summary>What a zip without a named SHA-256 says: its own, to compare with the one the sender gave (lean4 skillZipDigestText).</summary>
        public static string DigestText(string tag, string path, string hex) =>
            $"[{tag}] {PathFileNameAST.FileName(path)} has the SHA-256 {hex}: install it only if the sender gave you the same";

        /// <summary>A character a file address keeps as it is (lean4 skillZipUrlChar).</summary>
        public static bool UrlChar(char c) => c < 128 && (char.IsLetterOrDigit(c) || c is '/' or ':' or '.' or '_' or '-' or '~');

        /// <summary>The address of a file on this PC as curl reads it: `file:///` and the path with `/` between names, a character that is no address
        /// character as `%` and its two hex digits per UTF-8 byte (a space, a `%`, a `#`, a `?`; lean4 skillZipFileUrl).</summary>
        public static string FileUrl(string path)
        {
            var escaped = new StringBuilder();
            foreach (var rune in path.Replace('\\', '/').EnumerateRunes())
            {
                if (rune.IsBmp && UrlChar((char)rune.Value)) escaped.Append((char)rune.Value);
                else foreach (byte b in Encoding.UTF8.GetBytes(rune.ToString())) escaped.Append('%').Append("0123456789abcdef"[b / 16]).Append("0123456789abcdef"[b % 16]);
            }
            string text = escaped.ToString();
            return "file://" + (text.StartsWith('/') ? text : "/" + text);
        }

        /// <summary>The value of a hex digit; null for a character that is none (lower case only: a request word has no other) (lean4 skillZipHexDigit).</summary>
        public static int? HexDigit(char c) => c is >= '0' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10 : null;

        /// <summary>The bytes of a hex text of pairs of digits; null when it has an odd count or a character that is no digit (lean4 skillZipUnhexBytes).</summary>
        public static List<byte>? UnhexBytes(string hex)
        {
            if (hex.Length % 2 != 0) return null;
            var bytes = new List<byte>();
            for (int i = 0; i < hex.Length; i += 2)
            {
                if (HexDigit(hex[i]) is not { } high || HexDigit(hex[i + 1]) is not { } low) return null;
                bytes.Add((byte)(high * 16 + low));
            }
            return bytes;
        }

        /// <summary>The text whose UTF-8 bytes a hex text holds: the path of a zip that an import request of the page carries; null when it is no hex or no UTF-8
        /// (lean4 skillZipUnhex).</summary>
        public static string? Unhex(string hex)
        {
            if (UnhexBytes(hex) is not { } bytes) return null;
            var array = bytes.ToArray();
            return System.Text.Unicode.Utf8.IsValid(array) ? new UTF8Encoding(false, true).GetString(array) : null;
        }

        /// <summary>What the page says of an export: where the zip is and the line the receiver installs it with (lean4 skillZipPageExported).</summary>
        public static string PageExported(string name, string path, string hex) =>
            $"The {name} skill is exported to {path}. Its SHA-256 is {hex}. Send the zip by mail with this line: --install-skill {PathFileNameAST.FileName(path)}@sha256:{hex}";

        /// <summary>What the page says when an export writes nothing, and why (lean4 skillZipPageExportRefused).</summary>
        public static string PageExportRefused(string why) => $"The skill is not exported: {why}.";

        /// <summary>What the page says when an import installs nothing, and why (lean4 skillZipPageImportRefused).</summary>
        public static string PageImportRefused(string why) => $"The zip is not imported: {why}.";

        /// <summary>What the page says of an imported skill: how to use it (lean4 skillZipPageImported).</summary>
        public static string PageImported(string name) => $"The {name} skill is installed from the zip: say load {name} to the harness.";

        // ---- The page's export folder, export history and zip list (owner 2026-12-22) ----

        /// <summary>A folder the page names, as the launcher reads it: under the workspace when it is not rooted (lean4 skillZipExportFolder).</summary>
        public static string ExportFolder(string workspace, string typed) => Combine(workspace, typed);

        /// <summary>Why an export writes nothing to the folder named (`there`: it is a folder of this PC); null when it may (lean4 skillZipExportFolderProblem).</summary>
        public static string? ExportFolderProblem(string typed, string folder, bool there) =>
            typed.Length == 0 ? "no export folder is selected: press Select folder, or type one"
                : !there ? $"the folder {folder} does not exist"
                : null;

        /// <summary>One export of the history (lean4 ExportEntry).</summary>
        public sealed record ExportEntry(string Name, string Version, string Stamp, string Hex, string Path);

        /// <summary>The history's line of an export: its fields with tabs between (lean4 skillZipLogLine).</summary>
        public static string LogLine(ExportEntry entry) => string.Join("\t", entry.Name, entry.Version, entry.Stamp, entry.Hex, entry.Path) + "\n";

        /// <summary>The export a history line holds; null for any other line (lean4 skillZipLogParse).</summary>
        public static ExportEntry? LogParse(string line) =>
            line.Split('\t') is [var name, var version, var stamp, var hex, var path] ? new ExportEntry(name, version, stamp, hex, path) : null;

        /// <summary>The exports of a history, oldest first (lean4 skillZipLogEntries).</summary>
        public static List<ExportEntry> LogEntries(string text) => text.Split('\n').Select(LogParse).OfType<ExportEntry>().ToList();

        /// <summary>The version of the skill's last export, a text of 1 to 9 ASCII digits; 1 when it has none or its text is anything else (lean4 skillZipLastVersion).</summary>
        public static int LastVersion(IReadOnlyList<ExportEntry> entries, string name) =>
            entries.LastOrDefault(entry => entry.Name == name) is { Version.Length: <= 9 } last && last.Version.All(char.IsAsciiDigit) && int.TryParse(last.Version, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int version) ? version : 1;

        /// <summary>Whether the history holds this version of the skill with other content (lean4 skillZipVersionTaken).</summary>
        public static bool VersionTaken(IReadOnlyList<ExportEntry> entries, string name, string version, string hex) =>
            entries.Any(entry => entry.Name == name && entry.Version == version && entry.Hex != hex);

        /// <summary>Whether the history holds this very export: the skill, the content and the place (lean4 skillZipLogged).</summary>
        public static bool Logged(IReadOnlyList<ExportEntry> entries, ExportEntry made) =>
            entries.Any(entry => entry.Name == made.Name && entry.Hex == made.Hex && entry.Path == made.Path);

        /// <summary>The history's text once an export is recorded: unchanged when it holds that very export, else with its line added (lean4 skillZipRecorded).</summary>
        public static string Recorded(string text, ExportEntry made) => Logged(LogEntries(text), made) ? text : text + LogLine(made);

        /// <summary>The date and minute of a round-trip UTC time (lean4 skillZipStamp).</summary>
        public static string Stamp(string utc) => string.Concat(utc.EnumerateRunes().Take(16)).Replace("T", " ") + " UTC";

        /// <summary>The history's table row of an export (lean4 skillZipHistoryRow).</summary>
        public static string HistoryRow(ExportEntry entry) =>
            $"<tr><td>{WebUtility.HtmlEncode(entry.Name)}</td><td>{WebUtility.HtmlEncode(entry.Version)}</td><td>{WebUtility.HtmlEncode(entry.Stamp)}</td><td><code>{WebUtility.HtmlEncode(entry.Path)}</code><br><code>{WebUtility.HtmlEncode(entry.Hex)}</code></td></tr>";

        /// <summary>The history as the page shows it, newest first; "" when nothing was exported (lean4 skillZipHistoryHtml).</summary>
        public static string HistoryHtml(IReadOnlyList<ExportEntry> entries) =>
            entries.Count == 0 ? ""
                : "<p class=\"sub\">Exported zips</p><table><tr><th>Skill</th><th>Version</th><th>Date</th><th>Zip and SHA-256</th></tr>" +
                  string.Concat(entries.Reverse().Select(HistoryRow)) + "</table>";

        /// <summary>The script the page loads its history from (exports.js, beside the page) (lean4 skillZipHistoryScript).</summary>
        public static string HistoryScript(string html) =>
            "window.arshuExports = '" + html.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n") + "';\n";

        /// <summary>What a zip list says: a heading line, then a line a zip (lean4 skillZipListText).</summary>
        public static string ListText(string folder, IReadOnlyList<string> zips) =>
            zips.Count == 0 ? $"No zip in {folder}." : string.Join("\n", zips.Prepend($"Zips in {folder}. Click one to put it in the Zip file box:"));

        /// <summary>The programs that show a platform's folder dialog and print the folder picked, the first that is there being used: Windows PowerShell's on
        /// Windows, `osascript` on macOS, `zenity` or `kdialog` elsewhere (lean4 skillZipChooseCommands).</summary>
        public static List<(string Program, string[] Arguments)> ChooseCommands(string platform) =>
            platform.StartsWith("native-win-", StringComparison.Ordinal)
                ? new() { ("powershell.exe", new[] { "-NoProfile", "-STA", "-Command",
                    "Add-Type -AssemblyName System.Windows.Forms; $o = New-Object System.Windows.Forms.Form -Property @{TopMost=$true}; $d = New-Object System.Windows.Forms.FolderBrowserDialog; if ($d.ShowDialog($o) -eq 'OK') { [Console]::OutputEncoding = [Text.Encoding]::UTF8; [Console]::Out.Write($d.SelectedPath) }" }) }
                : platform.StartsWith("native-osx-", StringComparison.Ordinal) ? new() { ("osascript", new[] { "-e", "POSIX path of (choose folder)" }) }
                : new() { ("zenity", new[] { "--file-selection", "--directory" }), ("kdialog", new[] { "--getexistingdirectory" }) };

        /// <summary>The folder a dialog printed: its output without the line end (lean4 skillZipChosen).</summary>
        public static string Chosen(string output) => output.TrimEnd('\r', '\n');

        /// <summary>What a folder choice says: the box it is for and the folder picked ("" for none), a line each (lean4 skillZipChooseText).</summary>
        public static string ChooseText(string box, string folder) => box + "\n" + folder;
    }
}

/// <summary>
/// ArshuCore.SkillZipIO, a skill sent by email as one zip file: the csharp side of lean4/ArshuCore/ArshuCore/SkillZipIOAST.lean. `--export-skill` writes the
/// skill's OCI layout as one zip, and `--install-skill &lt;file&gt;.zip` reads one and installs it by the checks of every other install. The decisions are
/// SkillZip's and the zip's Zip's; here are the reads and writes. A core file for `#:include ../ArshuCore/SkillZipIOAST.cs`: no Main.
/// </summary>
static partial class SkillZipIOAST
{
    internal static partial class SkillZipIO
    {
        /// <summary>What an export says when it writes nothing: why; 1 (lean4 skillZipIOExportRefused).</summary>
        public static int ExportRefused(string why)
        {
            Console.WriteLine($"Error: the skill is not exported: {why}");
            return 1;
        }

        /// <summary>The skill an export names: an installed skill of the skills folder by its name, else a folder of this PC whose name is a skill's. As its
        /// name and its folder; null, with why not (lean4 skillZipIOResolve).</summary>
        public static ((string Name, string Folder)? Skill, string Why) Resolve(string skillsFolder, string target)
        {
            string installed = Combine(skillsFolder, target);
            if (SkillCoreAST.SkillCore.IsSkillName(target) && Directory.Exists(installed)) return ((target, installed), "");
            if (Directory.Exists(target))
            {
                string name = FileName(new string(target.Reverse().SkipWhile(IsSep).Reverse().ToArray()));
                return SkillCoreAST.SkillCore.IsSkillName(name)
                    ? ((name, target), "")
                    : (null, $"the folder {target} is not named as a skill (lower-case letters and digits, joined by single hyphens).");
            }
            return (null, $"'{target}' is neither a skill in {skillsFolder} nor a folder.");
        }

        /// <summary>A zip an export wrote: the skill, its kind's word, the count of files and of bytes, where the zip is and its SHA-256 (lean4 ExportedZip).</summary>
        public sealed record ExportedZip(string Name, string KindWord, int Files, int Bytes, string Path, string Hex);

        /// <summary>Packs the skill `name` of `folder` as its OCI layout (the kind and the description read from the skill's files as the first page reads them, the
        /// version `version`) as one zip that is not written yet (its `Path` is ""). The zip and its bytes, or why there is none (lean4 skillZipIOPack).</summary>
        public static ((ExportedZip Zip, byte[] Bytes)? Packed, string Why) Pack(string name, string folder, string version)
        {
            string skillFile = Combine(folder, "SKILL.md");
            if (!File.Exists(skillFile)) return (null, $"{folder} has no SKILL.md.");
            var entry = SkillCatalog.OfFiles(name, File.ReadAllText(skillFile), SkillCatalog.SkillFiles(SkillPack.FolderFiles(folder)));
            var (config, configProblem) = SkillPack.Config(name, SkillCatalog.KindWord(entry.Kind), version, entry.Description);
            if (config == null) return (null, SkillPack.ProblemReason(configProblem!));
            var (packed, packProblem) = SkillPack.Folder(folder, config);
            if (packed == null) return (null, SkillPack.ProblemReason(packProblem!));
            byte[] bytes = Zip.Write(SkillZip.Entries(packed));
            return ((new ExportedZip(name, SkillCatalog.KindWord(entry.Kind), packed.Layers.Count, bytes.Length, "", SkillDownloadIO.Hash(bytes)), bytes), "");
        }

        /// <summary>The zip of several skills (`members`: name and folder, the skill they belong with first): each packed as its own zip, then those as
        /// one. One member is that skill's own zip (lean4 skillZipIOPackFamily).</summary>
        public static ((ExportedZip Zip, byte[] Bytes)? Packed, string Why) PackFamily(IReadOnlyList<(string Name, string Folder)> members, string version)
        {
            if (members.Count == 1) return Pack(members[0].Name, members[0].Folder, version);
            var packed = members.Select(member => Pack(member.Name, member.Folder, version)).ToList();
            if (packed.Any(one => one.Packed == null)) return (null, packed.First(one => one.Packed == null).Why);
            var made = packed.Select(one => one.Packed!.Value).ToList();
            byte[] bytes = Zip.Write(SkillZip.BundleEntries(made.Select(one => (one.Zip.Name, one.Bytes)).ToList()));
            string name = SkillZip.BundleName(members.Select(member => member.Name).ToList());
            var kinds = made.Select(one => one.Zip.KindWord).Distinct();
            return ((new ExportedZip(name, string.Join(", ", kinds), made.Sum(one => one.Zip.Files), bytes.Length, "", SkillDownloadIO.Hash(bytes)), bytes), "");
        }

        /// <summary>The members of a zip: the skill, then its related skills.</summary>
        private static List<(string Name, string Folder)> Members(string name, string folder, IReadOnlyList<(string Name, string Folder)>? related) =>
            new[] { (name, folder) }.Concat(related ?? Array.Empty<(string, string)>()).ToList();

        /// <summary>Writes a zip's bytes to `path`, folders made (lean4 skillZipIOWrite).</summary>
        public static void Write(string path, byte[] bytes)
        {
            Directory.CreateDirectory(DirectoryName(path) is { Length: > 0 } parent ? parent : ".");
            File.WriteAllBytes(path, bytes);
        }

        /// <summary>The zip of the skill `name` of `folder` at version SkillZip.Version, written where `output` says (SkillZip.OutPath). The zip, or why none was
        /// written (lean4 skillZipIOMake).</summary>
        public static (ExportedZip? Zip, string Why) Make(string name, string folder, string output, IReadOnlyList<(string Name, string Folder)>? related = null)
        {
            var (made, why) = PackFamily(Members(name, folder, related), SkillZip.Version);
            if (made == null) return (null, why);
            string path = SkillZip.OutPath(output, made.Value.Zip.Name, SkillZip.Version);
            Write(path, made.Value.Bytes);
            return (made.Value.Zip with { Path = path }, "");
        }

        /// <summary>The `--export-skill &lt;name or folder&gt; [--export-to &lt;zip or folder&gt;]` run: the skill packed and written as one zip (Make). Says where, how many
        /// files, and the zip's SHA-256 for the mail that carries it. 0, or 1 with why (lean4 skillZipIOExport).</summary>
        public static int Export(string tag, string skillsFolder, string target, string output)
        {
            // `a--b` packs the skills a and b; a folder's path is taken whole.
            var targets = Directory.Exists(target) ? new List<string> { target } : SkillCatalog.FamilyNames(target);
            var resolved = targets.Select(one => Resolve(skillsFolder, one)).ToList();
            if (resolved.Any(one => one.Skill == null)) return ExportRefused(resolved.First(one => one.Skill == null).Why);
            var members = resolved.Select(one => one.Skill!.Value).ToList();
            var (name, folder) = members[0];
            var (zip, makeWhy) = Make(name, folder, output, members.Skip(1).ToList());
            if (zip == null) return ExportRefused(makeWhy);
            Console.WriteLine($"[{tag}] exported {zip.Name} {SkillZip.Version}, a {zip.KindWord} skill: {zip.Files} files, {zip.Bytes} bytes, to {zip.Path}");
            Console.WriteLine($"[{tag}] SHA-256 of the zip: {zip.Hex}");
            Console.WriteLine($"[{tag}] send it by mail with that line; the receiver installs it with: --install-skill {FileName(zip.Path)}@sha256:{zip.Hex}");
            return 0;
        }

        /// <summary>Writes the files of a zip under a folder (lean4 skillZipIOExtract).</summary>
        public static void Extract(string folder, IEnumerable<Zip.ZipEntry> entries)
        {
            foreach (var entry in entries)
            {
                string target = Combine(folder, entry.Path);
                Directory.CreateDirectory(DirectoryName(target));
                File.WriteAllBytes(target, entry.Bytes);
            }
        }

        /// <summary>The zip file at `path`: its bytes and its SHA-256, or why it is refused (it is no file, or its SHA-256 is not the one named) (lean4 skillZipIORead).</summary>
        public static ((byte[] Bytes, string Hex)? Zip, string Why) Read(string path, string? pin)
        {
            if (!File.Exists(path)) return (null, $"'{path}' is not a file");
            byte[] bytes = File.ReadAllBytes(path);
            string hex = SkillDownloadIO.Hash(bytes);
            return SkillZip.PinProblem(pin, hex) is { } why ? (null, why) : ((bytes, hex), "");
        }

        /// <summary>A zip read and laid out under a staging folder: what was fetched, its manifest as curl reads it, and the folder the blobs are fetched into (lean4 ZipReady).</summary>
        public sealed record ZipReady(SkillDownloadIO.Fetched Fetched, string Manifest, string Work);

        /// <summary>Reads the zip's entries (the zip's own checks), writes them under `staging` and reads the manifest of that layout as an address of a file. The
        /// layout, or why not (lean4 skillZipIOFetch).</summary>
        public static (ZipReady? Ready, string Why) Fetch(byte[] bytes, string staging)
        {
            var (entries, problem) = Zip.Read(bytes);
            if (entries == null) return (null, Zip.ProblemMessage(problem!));
            string layout = Combine(staging, "zip"), work = Combine(staging, "work");
            Extract(layout, entries);
            string manifest = SkillZip.FileUrl(Combine(layout, SkillOci.ManifestFile));
            var (fetched, fetchProblem) = SkillDownloadIO.FetchManifest(manifest, work, 20);
            return fetched == null ? (null, SkillDownloadIO.FetchProblemMessage(fetchProblem!)) : (new ZipReady(fetched, manifest, work), "");
        }

        /// <summary>The `--install-skill &lt;file&gt;.zip[@sha256:&lt;hex&gt;]` run: the zip read (and its SHA-256 compared with the one named), its files written to
        /// a folder of their own, and the skill installed from that layout as an install from an address is (SkillDownloadIO.InstallFetched), with
        /// `zip:&lt;file&gt;` as its origin. The SHA-256 of the zip is the trust anchor: a zip's own hashes are the sender's. 0 when installed, 1 with why when
        /// not (lean4 skillZipIOInstall).</summary>
        public static int Install(string tag, string skillsFolder, string path, string? pin, bool yes, bool inputRedirected)
        {
            var (zip, why) = Read(path, pin);
            if (zip == null) return SkillDownloadIO.InstallRefused(why);
            var (bytes, hex) = zip.Value;
            if (pin == null) Console.WriteLine(SkillZip.DigestText(tag, path, hex));
            var blobs = SkillZip.BundleOf(bytes);
            // A zip of several skills: each is read and checked before the first is installed.
            if (blobs.Count > 1)
            {
                var installed = SkillCatalogIO.SkillsIn(skillsFolder).Select(skill => skill.Key).ToList();
                foreach (var blob in blobs)
                {
                    string refused = SkillDownloadIO.WithStaging(staging =>
                    {
                        var (ready, fetchWhy) = Fetch(blob, staging);
                        return ready == null ? fetchWhy : SkillManifest.InstallProblem(ready.Fetched.Config.Name, installed) ?? "";
                    });
                    if (refused.Length != 0) return SkillDownloadIO.InstallRefused(refused);
                }
            }
            int code = 0;
            foreach (var blob in blobs)
            {
                code = SkillDownloadIO.WithStaging(staging =>
                {
                    var (ready, fetchWhy) = Fetch(blob, staging);
                    return ready == null ? SkillDownloadIO.InstallRefused(fetchWhy)
                        : SkillDownloadIO.InstallFetched(tag, skillsFolder, SkillZip.Source(path), ready.Manifest, ready.Work, ready.Fetched, yes, inputRedirected);
                });
                if (code != 0) break;
            }
            return code;
        }

        // ---- The page's zip requests (owner 2026-12-22) ----

        /// <summary>Runs `action` on the zip a page request names, ready under a staging folder: the skill's own name checked, and no skill of that name installed
        /// already; else the page's refusal (lean4 skillZipIOPageReady).</summary>
        public static (string? Answer, string Text) PageReady(SkillDownloadIO.PageHost host, SkillCatalog.PageRequest request,
            Func<string, string, ZipReady, string, (string? Answer, string Text)> action)
        {
            if (SkillZip.Unhex(request.Name) is not { } path) return (null, SkillZip.PageImportRefused("the path of the zip is not text"));
            var (zip, why) = Read(path, request.Pin.Length == 0 ? null : request.Pin);
            if (zip == null) return (null, SkillZip.PageImportRefused(why));
            var (bytes, hex) = zip.Value;
            var answers = new List<string>();
            foreach (var blob in SkillZip.BundleOf(bytes))
            {
                var (answer, refusal) = SkillDownloadIO.WithStaging(staging =>
                {
                    var (ready, fetchWhy) = Fetch(blob, staging);
                    if (ready == null) return ((string?)null, SkillZip.PageImportRefused(fetchWhy));
                    string name = ready.Fetched.Config.Name;
                    if (SkillOci.Check(ready.Fetched.Manifest, ready.Fetched.Config, name, null) is { } problem)
                        return (null, SkillZip.PageImportRefused(SkillOci.ProblemMessage(problem)));
                    var installed = SkillCatalogIO.SkillsIn(host.Place.SkillsFolder).Select(skill => skill.Key).ToList();
                    if (SkillManifest.InstallProblem(name, installed) is { } installedWhy) return (null, SkillZip.PageImportRefused(installedWhy));
                    return action(path, hex, ready, staging);
                });
                if (answer == null) return (null, refusal);
                answers.Add(answer);
            }
            return (string.Join(" ", answers), "");
        }

        /// <summary>Whether the file at `path` holds other bytes than those of the SHA-256 `hex` (lean4 skillZipIOOtherFile).</summary>
        public static bool OtherFile(string path, string hex) => File.Exists(path) && SkillDownloadIO.Hash(File.ReadAllBytes(path)) != hex;

        /// <summary>The zip of the skill at the first version from `version` on that neither the history nor a file of the export folder holds with other content: an
        /// unchanged skill keeps its last version, a changed one gets the next, and no zip is overwritten by another content (lean4 skillZipIOVersioned).</summary>
        public static ((ExportedZip Zip, byte[] Bytes, string Version)? Made, string Why) Versioned(string name, string folder, string exportFolder,
            IReadOnlyList<SkillZip.ExportEntry> entries, int fuel, int version, IReadOnlyList<(string Name, string Folder)>? related = null)
        {
            for (; fuel > 0; fuel--, version++)
            {
                string word = version.ToString(CultureInfo.InvariantCulture);
                var (made, why) = PackFamily(Members(name, folder, related), word);
                if (made == null) return (null, why);
                var (zip, bytes) = made.Value;
                string path = Combine(exportFolder, SkillZip.FileName(zip.Name, word));
                if (!SkillZip.VersionTaken(entries, zip.Name, word, zip.Hex) && !OtherFile(path, zip.Hex)) return ((zip with { Path = path }, bytes, word), "");
            }
            return (null, $"{exportFolder} holds too many versions of the {name} skill");
        }

        /// <summary>The history of the exports the page made (exports.tsv of the desk folder); none yet reads as "" (lean4 skillZipIOHistory).</summary>
        public static string History(string deskDir)
        {
            string file = Combine(deskDir, "exports.tsv");
            return File.Exists(file) ? File.ReadAllText(file) : "";
        }

        /// <summary>Adds an export to the history and to what the page shows of it (exports.js) (lean4 skillZipIORecord).</summary>
        public static void Record(string deskDir, SkillZip.ExportEntry made)
        {
            string text = History(deskDir);
            string next = SkillZip.Recorded(text, made);
            File.WriteAllText(Combine(deskDir, "exports.tsv"), next);
            File.WriteAllText(Combine(deskDir, "exports.js"), SkillZip.HistoryScript(SkillZip.HistoryHtml(SkillZip.LogEntries(next))));
        }

        /// <summary>The page's export of the skill `name` of the skills folder into the export folder `typed` names, recorded in the history: what the page says
        /// (lean4 skillZipIOPageExport).</summary>
        public static string PageExport(SkillDownloadIO.PageHost host, string word, string typed)
        {
            var names = SkillCatalog.FamilyNames(word);
            string name = names[0];
            foreach (string one in names)
                if (!Directory.Exists(Combine(host.Place.SkillsFolder, one))) return SkillZip.PageExportRefused($"the {one} skill is not in {host.Place.SkillsFolder}");
            string folder = Combine(host.Place.SkillsFolder, name);
            var related = names.Skip(1).Select(one => (one, Combine(host.Place.SkillsFolder, one))).ToList();
            string madeName = SkillZip.BundleName(names);
            string exportFolder = SkillZip.ExportFolder(host.WorkspaceDir, typed);
            if (SkillZip.ExportFolderProblem(typed, exportFolder, Directory.Exists(exportFolder)) is { } folderWhy) return SkillZip.PageExportRefused(folderWhy);
            var entries = SkillZip.LogEntries(History(host.Place.DeskDir));
            var (made, why) = Versioned(name, folder, exportFolder, entries, 1000, SkillZip.LastVersion(entries, madeName), related);
            if (made == null) return SkillZip.PageExportRefused(why);
            var (zip, bytes, version) = made.Value;
            Write(zip.Path, bytes);
            string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            Record(host.Place.DeskDir, new SkillZip.ExportEntry(madeName, version, SkillZip.Stamp(utc), zip.Hex, zip.Path));
            Console.WriteLine($"[{host.Place.Tag}] the first page exported {madeName} {version} to {zip.Path}, SHA-256 {zip.Hex}");
            return names.Count > 1 ? SkillZip.PageBundleExported(names, zip.Path, zip.Hex) : SkillZip.PageExported(name, zip.Path, zip.Hex);
        }

        /// <summary>The zips of a folder of this PC, by name (lean4 skillZipIOPageList).</summary>
        public static string PageList(SkillDownloadIO.PageHost host, string typed)
        {
            string folder = SkillZip.ExportFolder(host.WorkspaceDir, typed);
            if (!Directory.Exists(folder)) return $"{folder} is not a folder.";
            var files = Directory.GetFiles(folder).Select(file => FileName(file)).Where(SkillZip.IsZip).Select(file => Combine(folder, file)).ToList();
            // By code point, as lean4 orders text: the UTF-8 bytes sort that way, UTF-16 units do not.
            files.Sort((a, b) => Encoding.UTF8.GetBytes(a).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(b)));
            return SkillZip.ListText(folder, files);
        }

        /// <summary>Runs the first of the folder dialog programs that is there and waits for the choice: the folder picked, "" when the dialog was closed without
        /// one; null when no program could be started (lean4 skillZipIOChooseRun).</summary>
        public static string? ChooseRun(string tag, IReadOnlyList<(string Program, string[] Arguments)> commands)
        {
            foreach (var (program, arguments) in commands)
            {
                try
                {
                    var start = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
                    foreach (string argument in arguments) start.ArgumentList.Add(argument);
                    using var process = Process.Start(start)!;
                    var errors = process.StandardError.ReadToEndAsync();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode == 0) return SkillZip.Chosen(output);
                    Console.WriteLine($"[{tag}] {program} ended with {process.ExitCode} and no folder: {SkillZip.Chosen(errors.Result)}");
                    return "";
                }
                catch (Win32Exception e)
                {
                    Console.WriteLine($"[{tag}] {program} could not be started: {e.Message}");
                }
            }
            return null;
        }

        /// <summary>Shows the folder dialog for the box `box` of the page: what the page says (SkillZip.ChooseText) (lean4 skillZipIOPageChoose).</summary>
        public static string PageChoose(SkillDownloadIO.PageHost host, string box) =>
            ChooseRun(host.Place.Tag, SkillZip.ChooseCommands(SkillDownloadIO.Platform)) is { } folder ? SkillZip.ChooseText(box, folder)
                : SkillZip.ChooseText("", "No folder dialog program is on this PC: type the folder.");

        /// <summary>What a zip request of the page asks for: an export, a folder dialog, a zip list, or (any other verb) an import (lean4 SkillZipPageAsk).</summary>
        internal enum ZipPageAsk { ExportZip, ChooseFolder, ListZips, ImportZip }

        /// <summary>The kind of zip request the request's verb names (lean4 skillZipIOPageAskKind).</summary>
        internal static ZipPageAsk PageAskKind(string verb) => verb == SkillCatalog.ExportWord ? ZipPageAsk.ExportZip
            : verb == SkillCatalog.ChooseWord ? ZipPageAsk.ChooseFolder
            : verb == SkillCatalog.ListWord ? ZipPageAsk.ListZips
            : ZipPageAsk.ImportZip;

        /// <summary>The question for a click of a zip request: an export is written and answered; an import is read and checked, and asked (what the zip holds, its
        /// SHA-256 and where it is from); a zip list and a folder choice are answered. Null with what the page says instead when there is no question (lean4 skillZipIOPageAsk).</summary>
        public static (string? Question, string Text) PageAsk(SkillDownloadIO.PageHost host, SkillCatalog.PageRequest request)
        {
            switch (PageAskKind(request.Verb))
            {
                case ZipPageAsk.ExportZip:
                    return SkillZip.Unhex(request.Folder) is { } exportTo ? (null, PageExport(host, request.Name, exportTo))
                        : (null, SkillZip.PageExportRefused("the export folder is not text"));
                case ZipPageAsk.ChooseFolder:
                    return (null, PageChoose(host, request.Name));
                case ZipPageAsk.ListZips:
                    return SkillZip.Unhex(request.Name) is { } typed ? (null, PageList(host, typed)) : (null, "The folder is not text.");
                default:
                    return PageReady(host, request, (path, hex, ready, _) =>
                    {
                        var wanted = SkillOci.Wanted(ready.Fetched.Manifest.Layers, SkillDownloadIO.Platform);
                        var kind = ready.Fetched.Config.Kind;
                        return (SkillManifest.PageQuestion(SkillOci.Summary(ready.Fetched.Config, wanted), SkillCatalog.KindTexts(kind).Item2,
                            $"{SkillZip.Source(path)} (SHA-256 {hex})"), "");
                    });
            }
        }

        /// <summary>The import a question was answered for: the checks again, then the install as `--install-skill &lt;file&gt;.zip` does it (the origin
        /// `zip:&lt;file&gt;`); what the page says afterwards (lean4 skillZipIOPageDo).</summary>
        public static string PageDo(SkillDownloadIO.PageHost host, SkillCatalog.PageRequest request)
        {
            var (answer, why) = PageReady(host, request, (path, _, ready, staging) =>
            {
                Console.WriteLine($"[{host.Place.Tag}] the first page installs the {ready.Fetched.Config.Name} skill from {SkillZip.Source(path)} into {host.Place.SkillsFolder}");
                return SkillDownloadIO.Install(host.Place.Tag, host.Place.SkillsFolder, ready.Manifest, SkillZip.Source(path), ready.Work, ready.Fetched) is { } problem
                    ? (null, SkillZip.PageImportRefused(problem))
                    : (SkillZip.PageImported(ready.Fetched.Config.Name), "");
            });
            return answer ?? why;
        }
    }
}

/// <summary>
/// ArshuCore.ConversationCore, the csharp side of lean4/ArshuCore/ArshuCore/ConversationCoreAST.lean: the pure part of where a harness keeps
/// its transcripts and of the context of a restart (the claude project folder name, the pi session folder name and the codex cwd needle of a workspace folder), as a nested
/// class of its own (ConversationCore.ClaudeFolder = conversationCoreClaudeFolder). A core file for `#:include ../ArshuCore/ConversationCoreAST.cs`:
/// static members, no Main. HasUserMessage and LastConversation read the harness's transcript files.
/// </summary>
static class ConversationCoreAST
{
    /// <summary>The transcript folder rules: functions of the workspace folder text only (no file is read), so a lean4 port can prove them.</summary>
    internal static class ConversationCore
    {
        /// <summary>The claude project folder name of a workspace folder: every character that is not an ASCII letter or digit becomes '-'.</summary>
        public static string ClaudeFolder(string workspaceDir) => new string(workspaceDir.EnumerateRunes().SelectMany(ClaudeFolderChar).ToArray());

        /// <summary>What one character becomes in the claude project folder name: itself when it is an ASCII letter or digit, else '-' once for each UTF-16 unit it takes (a code point above U+FFFF, two units, gives "--"), as Claude Code's JavaScript replace does.</summary>
        public static char[] ClaudeFolderChar(Rune c) => c.IsAscii && char.IsAsciiLetterOrDigit((char)c.Value) ? new[] { (char)c.Value } : c.Value > 0xFFFF ? new[] { '-', '-' } : new[] { '-' };

        public static bool PiSeparator(char c) => c is '/' or '\\';

        /// <summary>The pi session folder name: "--", the folder without its leading '/' and '\', its '/' '\' ':' as '-', and "--".</summary>
        public static string PiFolder(string workspaceDir) =>
            "--" + new string(workspaceDir.TrimStart('/', '\\').Select(c => PiSeparator(c) || c == ':' ? '-' : c).ToArray()) + "--";

        /// <summary>What the first line of a codex transcript holds for a workspace folder: "cwd":"&lt;folder with '\' doubled&gt;".</summary>
        public static string CodexNeedle(string workspaceDir) => "\"cwd\":\"" + workspaceDir.Replace("\\", "\\\\") + "\"";

        /// <summary>The context a launch really starts with: full resumes the last conversation of the folder, which only the harness that ran it can continue, so after a switch to another harness (FromHarness names the old one) full becomes summary; every other case is as asked.</summary>
        public static string? EffectiveContext(string? context, string? fromHarness, string startName) =>
            context == "full" && fromHarness != null && fromHarness != startName ? "summary" : context;

        /// <summary>Why a --context value cannot start the restarted harness: only new, summary and full are values; null for them (new carries nothing over, summary starts on a summary of the last conversation, full continues it).</summary>
        public static string? ContextProblem(string name) => name switch
        {
            "new" or "summary" or "full" => null,
            _ => $"Error: --context '{name}' is not new, summary or full.",
        };

        public const string HandoffFile = ".arshu/panel/handoff.md";
        public const string HandoffPrompt = "read .arshu/panel/handoff.md and continue";

        /// <summary>The words of a one-shot call that resumes the last conversation of the folder and prints the reply: claude --resume (the id of that conversation) -p, pi -c -p, codex exec resume --last --skip-git-repo-check (the folder is often no trusted git repository).</summary>
        public static string[] SummaryArgs(string agent, string conversationId)
        {
            string question = "Summarize this conversation for a colleague who takes over in a new session: the goal, the decisions made, the paths changed, the unfinished work and the last request. Answer with the summary only.";
            return agent == "codex" ? new[] { "exec", "resume", "--last", "--skip-git-repo-check", question } : agent == "claude" ? new[] { "--resume", conversationId, "-p", question } : new[] { "-c", "-p", question };
        }

        /// <summary>The text a transcript's bytes are read as: a transcript the harness is still writing can end inside a character, and the needles are ASCII, so every byte from 128 up is read as '?'.</summary>
        public static string TranscriptText(byte[] bytes) => new string(bytes.Select(b => b < 128 ? (char)b : '?').ToArray());

        /// <summary>Whether the text holds the needle.</summary>
        public static bool Mentions(string needle, string contents) => needle.Length > 0 && contents.Contains(needle, StringComparison.Ordinal);

        /// <summary>Whether the transcript text holds a message of the user (claude: "type":"user"; codex and pi: "role":"user"); an empty or just-created session does not.</summary>
        public static bool HasUserText(string contents) => Mentions("\"type\":\"user\"", contents) || Mentions("\"role\":\"user\"", contents);

        /// <summary>Whether the transcript holds a message of the user: the file's bytes read as TranscriptText.</summary>
        public static bool HasUserMessage(FileInfo file)
        {
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            return HasUserText(TranscriptText(bytes.ToArray()));
        }

        /// <summary>Where the transcripts of a harness's last conversation are looked for: the folders whose own files are transcripts (Flat: claude and pi), the folders whose whole tree is searched (Tree: codex's dated folders), and what the first line of a tree transcript must hold (Needle: the codex cwd, empty for the others, so any first line holds it).</summary>
        public sealed record ConversationPlan(string[] Flat, string[] Tree, string Needle);

        /// <summary>
        /// The places to look for the transcripts of a harness in a workspace folder. Claude keeps them in .claude/projects/&lt;path, every character but a letter or digit as -&gt;, pi in
        /// .pi/agent/sessions/--&lt;path with / \ : as -&gt;--, codex in dated folders under .codex/sessions whose first line names the folder.
        /// </summary>
        public static ConversationPlan Plan(string home, string workspaceDir, string agent) =>
            agent == "codex" ? new ConversationPlan(Array.Empty<string>(), new[] { CombineAll(home, ".codex", "sessions") }, CodexNeedle(workspaceDir))
            : agent == "claude" ? new ConversationPlan(new[] { CombineAll(home, ".claude", "projects", ClaudeFolder(workspaceDir)) }, Array.Empty<string>(), "")
            : new ConversationPlan(new[] { CombineAll(home, ".pi", "agent", "sessions", PiFolder(workspaceDir)) }, Array.Empty<string>(), "");

        /// <summary>The files a harness keeps its conversations in: those with the extension jsonl.</summary>
        public static IEnumerable<FileInfo> Transcripts(IEnumerable<FileInfo> files) => files.Where(f => f.Extension == ".jsonl" && f.Name.Length > ".jsonl".Length);

        /// <summary>Whether the first line of a transcript holds the needle; an empty needle is held by every line.</summary>
        public static bool FirstLineNames(string needle, string line) => needle.Length == 0 || Mentions(needle, line);

        /// <summary>The transcripts of the plan's folders (the files of a flat folder, the files of a tree whose first line holds the needle); a folder that does not exist has none.</summary>
        public static List<FileInfo> Candidates(ConversationPlan plan)
        {
            var flat = plan.Flat.Where(Directory.Exists).SelectMany(d => new DirectoryInfo(d).EnumerateFiles());
            var tree = plan.Tree.Where(Directory.Exists).SelectMany(d => new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories));
            var named = Transcripts(tree).Where(f =>
            {
                using var reader = new StreamReader(new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                return FirstLineNames(plan.Needle, reader.ReadLine() ?? "");
            });
            return Transcripts(flat).Concat(named).ToList();
        }

        /// <summary>The newest so far after one more item: the item replaces it only when strictly newer, so of equal times the first stays.</summary>
        public static (T Item, TTime Time)? Newer<T, TTime>((T Item, TTime Time)? best, (T Item, TTime Time) item) where TTime : IComparable<TTime> =>
            best is null || best.Value.Time.CompareTo(item.Time) < 0 ? item : best;

        /// <summary>The item with the newest time; of equal times the first.</summary>
        public static T? Newest<T, TTime>(IEnumerable<(T Item, TTime Time)> items) where T : class where TTime : IComparable<TTime> =>
            items.Aggregate(((T Item, TTime Time)?)null, Newer).GetValueOrDefault().Item;

        /// <summary>
        /// The transcript of the folder's last conversation of the harness under the user's home (its newest transcript that holds a user message), or
        /// null when the folder has none.
        /// </summary>
        public static FileInfo? LastConversation(string home, string workspaceDir, string agent) =>
            Newest(Candidates(Plan(home, workspaceDir, agent)).Where(HasUserMessage).Select(f => (f, f.LastWriteTimeUtc)));
    }
}

/// <summary>
/// ArshuCore.HarnessCore, the csharp side of lean4/ArshuCore/ArshuCore/HarnessCoreAST.lean: the harnesses a terminal can start (claude, codex, pi) and
/// what the Launcher, Session and Editor and their Web tools say about them (the one named, the names, the resumed command, the skill file in the
/// launch folder, the bootstrap prompt and the harness that summarizes). What a tool owns (its install skill) comes in as a parameter. A core file for
/// `#:include ../ArshuCore/HarnessCoreAST.cs`: no Main; a tool says `using static HarnessCoreAST;`.
/// </summary>
static class HarnessCoreAST
{
    /// <summary>
    /// A harness the terminal can start: its command, the folder it reads a project's skills from (under the folder
    /// the launcher runs from), how a prompt starts one of them, and how to install it.
    /// </summary>
    internal sealed record Harness(string Name, string Command, string SkillsDir, string SkillPrefix, string InstallWindows, string InstallUnix);

    private static readonly Harness[] Table =
    {
        new("claude", "claude", ".claude/skills", "/",
            "irm https://claude.ai/install.ps1 | iex   (PowerShell)", "curl -fsSL https://claude.ai/install.sh | bash"),
        new("codex", "codex", ".agents/skills", "$",
            "npm install -g @openai/codex   (Node.js first: winget install --id OpenJS.NodeJS.LTS -e)",
            "npm install -g @openai/codex   (Node.js first), or on macOS brew install --cask codex"),
        new("pi", "pi", ".agents/skills", "/skill:",
            "npm install -g @earendil-works/pi-coding-agent   (Node.js first: winget install --id OpenJS.NodeJS.LTS -e)",
            "npm install -g @earendil-works/pi-coding-agent   (Node.js first)"),
    };

    /// <summary>The harnesses a terminal can start, in the order the errors name them.</summary>
    internal static Harness[] Harnesses() => Table;

    internal static Harness? FindHarness(string name) => Array.Find(Table, h => h.Name == name);

    /// <summary>The harness a <c>--harness</c> value names: the desktop apps <c>claudeapp</c> and <c>codexapp</c> (Claude Desktop, Codex Desktop) run the commands of <c>claude</c> and <c>codex</c> inside the app, so they are those harnesses.</summary>
    internal static string AppHarnessBase(string name) => name == "claudeapp" ? "claude" : name == "codexapp" ? "codex" : name;

    internal static string HarnessNames() => string.Join(", ", Table.Select(h => h.Name));

    /// <summary>Where the harness finds the named skill in the launch folder: &lt;SkillsDir&gt;/&lt;name&gt;/SKILL.md.</summary>
    internal static string HarnessSkillFile(string workspaceDir, Harness harness, string name) =>
        FullPathFrom(CombineAll(workspaceDir, harness.SkillsDir, name, "SKILL.md"), workspaceDir);

    /// <summary>The harness a launch starts: for --context full its command carries the resume flags; any other context leaves it as it is. The resume words: claude -c, codex resume --last, pi -c.</summary>
    internal static Harness ResumedHarness(Harness harness, string? context) =>
        context == "full" ? harness with { Command = harness.Command + (harness.Name == "codex" ? " resume --last" : " -c") } : harness;

    /// <summary>The first message of a bootstrap: the tool's install skill, told what is missing.</summary>
    internal static string BootstrapPrompt(string installSkill, Harness harness, IReadOnlyList<(string Token, string Why)> missing) =>
        $"{harness.SkillPrefix}{installSkill} missing {string.Join(" ", missing.Select(m => m.Token))}";

    /// <summary>The harness that summarizes the folder's last conversation: the one that ran it (FromHarness) when the restart switched harness, else the one that starts.</summary>
    internal static Harness SummarizingHarness(Harness starting, string? fromHarness) =>
        (fromHarness != null && fromHarness != starting.Name ? FindHarness(fromHarness) : null) ?? starting;

    /// <summary>A launch hands the last conversation of the folder to a summarizing harness exactly when the context asked for is "summary".</summary>
    internal static bool SummarizesContext(string? context) => context == "summary";

    /// <summary>The line a launcher (tool) says after it saved the defaults; no default skill reads as the chooser skill asking.</summary>
    internal static string DefaultsSavedLine(string tool, string chooser, string file, string defaultSkill, string position, string ratio) =>
        $"[{tool}] defaults saved to {file}: skill {(defaultSkill.Length == 0 ? "(none: " + chooser + " asks)" : defaultSkill)}, position {position}, ratio {ratio}";

    /// <summary>The files a harness's command may be on PATH as: .exe then .cmd on Windows, the command itself elsewhere.</summary>
    internal static List<string> HarnessExecutables(bool windows, string command) => windows ? new List<string> { command + ".exe", command + ".cmd" } : new List<string> { command };

    /// <summary>A folder skill is lost when neither the harness's skills folder nor the skills folder holds it.</summary>
    internal static bool SkillLost(bool installed, bool holds) => !installed && !holds;

    /// <summary>The launcher's command as the help names it: the binary, in quotes when its path holds a space, then the arguments.</summary>
    internal static string LaunchCommandText(string binary, string args)
    {
        string launcher = binary.Contains(' ') ? $"\"{binary}\"" : binary;
        return args.Length == 0 ? launcher : $"{launcher} {args}";
    }

    /// <summary>The per-session markers a launcher started from inside a Claude session (its ! prefix or Bash tool) inherits.</summary>
    internal static readonly string[] ParentClaudeSessionMarkers = { "CLAUDECODE", "CLAUDE_CODE_CHILD_SESSION", "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_EXECPATH",
        "CLAUDE_CODE_MESSAGING_SOCKET", "CLAUDE_CODE_MESSAGING_TOKEN", "CLAUDE_CODE_SESSION_ATTENDED", "CLAUDE_CODE_SESSION_ID", "CLAUDE_PID", "CLAUDE_EFFORT" };

    /// <summary>Why the folder has no conversation to summarize.</summary>
    internal static string HandoffNone(string name) =>
        $"Error: --context summary: {name} has no earlier conversation in this folder to summarize; --context new starts without it.";

    /// <summary>Why the summary failed: the harness exited with an error or said nothing; null when it answered. The exit code is shown unsigned, as lean4's UInt32.</summary>
    internal static string? HandoffProblem(string name, int exit, string stderr, string summary) =>
        exit != 0 || summary.Length == 0
            ? $"Error: --context summary: {name} could not summarize the last conversation of this folder (exit {unchecked((uint)exit)}: {stderr}); --context new starts without it." : null;

    /// <summary>The program that runs the harness: cmd on Windows, which resolves the harness's .exe or .cmd, else the harness itself.</summary>
    internal static string HandoffProgram(bool windows, string harnessPath) => windows ? "cmd.exe" : harnessPath;

    /// <summary>The words before the harness's own arguments: cmd's /c and the harness's command on Windows.</summary>
    internal static List<string> HandoffLead(bool windows, string command) => windows ? new List<string> { "/c", command } : new List<string>();

    /// <summary>Writes the summary to the handoff file of the workspace.</summary>
    internal static string? WriteHandoffFile(string workspaceDir, string summary)
    {
        string file = Path.Combine(workspaceDir, ConversationCoreAST.ConversationCore.HandoffFile);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, summary + "\n", new UTF8Encoding(false));
        return null;
    }

    /// <summary>Characters the terminal's command line (cmd, wt, sh) treats specially; a first message holds none of them.</summary>
    internal static readonly char[] SpecialChars = { '"', '\'', '`', ';', '&', '|', '<', '>', '^', '%', '!', '\r', '\n' };
}

/// <summary>
/// ArshuCore.SkillCarry, the csharp side of lean4/ArshuCore/ArshuCore/SkillCarryAST.lean: the text of the skills a tool carries (the embedded ones and
/// the ones read from the skills folder, and the launch commands written into them), shared by the Launcher, Session and Editor and their Web tools. What a tool owns (its embedded and folder
/// skills, its install skill, its defaults file name) comes in as a parameter. A core file for `#:include ../ArshuCore/SkillCarryAST.cs`: no Main;
/// a tool says `using static SkillCarryAST;`. A harness copy of a skill carries a record of what the launcher wrote (`.arshu-written.json`): an update
/// refreshes an unchanged copy and never an edited one (after JsonAST.cs, Sha256Native.cs, SkillManifestRulesAST.cs, SkillOciAST.cs and SkillOciReadAST.cs).
/// </summary>
static class SkillCarryAST
{
    /// <summary>Whether the tool carries the skill: it is embedded or read from the skills folder.</summary>
    internal static bool IsCarriedSkill(string name, ArshuSkill[] embedded, FolderSkill[] folder) =>
        Array.Exists(embedded, s => s.Name == name) || Array.Exists(folder, s => s.Name == name);

    /// <summary>
    /// The skills a launch can start besides the carried ones: those named in Skills, then those found in the skills folder
    /// (name -> SKILL.md path) that the tool does not carry and Skills does not name. A name is listed once: an entry in
    /// Skills wins over the folder.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> KnownSkills(IReadOnlyDictionary<string, string> configured, IReadOnlyDictionary<string, string>? found, ArshuSkill[] embedded, FolderSkill[] folder)
    {
        var known = new Dictionary<string, string>(configured);
        if (found != null) AddFoundSkills(embedded, folder, known, found);
        return known;
    }

    /// <summary>Adds each found skill the tool does not carry and the list does not name yet, in found order.</summary>
    internal static void AddFoundSkills(ArshuSkill[] embedded, FolderSkill[] folder, Dictionary<string, string> known, IReadOnlyDictionary<string, string> found)
    {
        foreach (var (name, path) in found)
            if (!known.ContainsKey(name) && !IsCarriedSkill(name, embedded, folder)) known[name] = path;
    }

    /// <summary>The names of the skills the tool carries, the embedded ones first, as the errors list them.</summary>
    internal static string CarriedSkillNames(ArshuSkill[] embedded, FolderSkill[] folder) =>
        string.Join(", ", embedded.Select(s => s.Name).Concat(folder.Select(s => s.Name)));

    /// <summary>Where a tool's skills come from and which are lost (lean4 SkillSetup): the skills folder, the address skills are downloaded from, the
    /// skill that installs what a session needs, the defaults file's name and each harness's lost skills.</summary>
    internal sealed record SkillSetup(string SkillsFolder, string Remote, string InstallSkill, string DefaultsFileName,
        IReadOnlyDictionary<string, IReadOnlyList<string>> LostSkills);

    /// <summary>What is lost and where it comes from, for the doctor and a launch.</summary>
    internal static string LostSkillsWhy(IReadOnlyList<string> lost, string skillsFolder, string remote, string installSkill, string defaultsFileName) =>
        $"{string.Join(", ", lost)} not in {skillsFolder}: " + (remote.Length == 0
            ? "copy the skills folder that ships with the tool there"
            : $"{installSkill} downloads them from {remote} (SkillsRemote in {defaultsFileName})");

    /// <summary>The embedded skills name the published tool's defaults file and stay byte-identical with it; what lands on disk names this tool's own.</summary>
    internal static string OwnDefaultsName(string text, string publishedName, string ownName) => text.Replace(publishedName, ownName);

    /// <summary>The embedded skills write {{launch}}, {{launch --doctor}} and {{launch --harness claude}} for the command that runs the launcher.</summary>
    internal static string LaunchText(string launch, string launchDoctor, string launchClaude, string text) =>
        text.Replace("{{launch --doctor}}", launchDoctor).Replace("{{launch --harness claude}}", launchClaude).Replace("{{launch}}", launch);

    /// <summary>What a removal looks at, for each harness other than this one (its skills folder differs) and each skill: the harness, the skill and its files with the text this
    /// launch writes (lean4 skillCarryTargets).</summary>
    internal static List<(Harness Other, string Skill, IEnumerable<(string Name, string Written)> Files)> SkillCarryTargets(Harness harness, IEnumerable<(string Skill, IEnumerable<(string Name, string Written)> Files)> skills) =>
        Harnesses().Where(h => h.SkillsDir != harness.SkillsDir).SelectMany(other => skills.Select(s => (other, s.Skill, s.Files))).ToList();

    /// <summary>The path when the condition holds, null otherwise: a place to act on only when something is so (lean4 skillCarryPathIf).</summary>
    internal static string? SkillCarryPathIf(bool holds, string path) => holds ? path : null;

    /// <summary>Whether a file's content (null: the file is not there) is what this launch writes, so the file may go: a copy the user edited stays (lean4 skillCarryIsWritten).</summary>
    internal static bool SkillCarryIsWritten(string? content, string written) => content == written;

    /// <summary>Whether a folder is empty, from the count of its entries (null: it is not a folder) (lean4 skillCarryDirEmptied).</summary>
    internal static bool SkillCarryDirEmptied(int? entries) => entries == 0;

    /// <summary>What is said of a removed file (lean4 skillCarryRemovedText).</summary>
    internal static string SkillCarryRemovedText(string tag, string skill, string name, string otherName, string file) => $"[{tag}] removed the {skill} skill's {name} of {otherName}: {file}";

    /// <summary>What is said of a file that could not be removed (lean4 skillCarryRemoveError).</summary>
    internal static string SkillCarryRemoveError(string skill, string otherName, string dir, string cause) => $"Error: could not remove the {skill} skill of {otherName} from {dir} ({cause}).";

    /// <summary>Removes a file of a skill when it holds what this launch writes (lean4 skillCarryRemoveFile).</summary>
    internal static void SkillCarryRemoveFile(string tag, string skill, string otherName, string dir, (string Name, string Written) entry)
    {
        string file = Combine(dir, entry.Name);
        string? content = SkillCarryPathIf(File.Exists(file), file) is { } there ? File.ReadAllText(there) : null;
        if (SkillCarryPathIf(SkillCarryIsWritten(content, entry.Written), file) is not { } path) return;
        File.Delete(path);
        Console.WriteLine(SkillCarryRemovedText(tag, skill, entry.Name, otherName, path));
    }

    /// <summary>Removes a skill's folder when it is empty (lean4 skillCarryRemoveEmpty).</summary>
    internal static void SkillCarryRemoveEmpty(string dir)
    {
        int? entries = SkillCarryPathIf(Directory.Exists(dir), dir) is { } path ? Directory.EnumerateFileSystemEntries(path).Count() : null;
        if (SkillCarryPathIf(SkillCarryDirEmptied(entries), dir) is { } empty) Directory.Delete(empty);
    }

    /// <summary>Removes the files of a skill from a folder, and the folder when that empties it (lean4 skillCarryClear).</summary>
    internal static void SkillCarryClear(string tag, string skill, string otherName, string dir, IEnumerable<(string Name, string Written)> files)
    {
        foreach (var entry in files) SkillCarryRemoveFile(tag, skill, otherName, dir, entry);
        SkillCarryRemoveEmpty(dir);
    }

    /// <summary>Removes one skill of one other harness: null, or why a file could not be removed (lean4 skillCarryRemoveTarget).</summary>
    internal static string? SkillCarryRemoveTarget(string tag, string workspaceDir, (Harness Other, string Skill, IEnumerable<(string Name, string Written)> Files) target)
    {
        string dir = DirectoryName(HarnessSkillFile(workspaceDir, target.Other, target.Skill));
        try
        {
            SkillCarryClear(tag, target.Skill, target.Other.Name, dir, target.Files);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return SkillCarryRemoveError(target.Skill, target.Other.Name, dir, e.Message);
        }
    }

    /// <summary>
    /// Removes the skills a tool writes from the skills folders of the other harnesses (a harness change leaves the earlier one's behind): `skills` are
    /// the skill names with each file's name and the text this launch writes (launch commands substituted, line breaks as written); only a file identical
    /// to that text goes, so a copy edited by the user is kept, and the folder it empties. `tag` is the tool's console tag. Null, or why a file could not
    /// be removed (lean4 removeOtherHarnessSkills).
    /// </summary>
    internal static string? RemoveOtherHarnessSkills(string tag, string workspaceDir, Harness harness, IEnumerable<(string Skill, IEnumerable<(string Name, string Written)> Files)> skills) =>
        SkillCarryTargets(harness, skills).Select(target => SkillCarryRemoveTarget(tag, workspaceDir, target)).FirstOrDefault(error => error != null);

    // ---- Harness copies follow updates (PLAN_SKILLS_DOWNLOAD slice 6, A4) ----

    /// <summary>The record the launcher writes beside a harness copy of a skill: the SHA-256 of every file it wrote (lean4 skillCarryWrittenName).</summary>
    internal const string SkillCarryWrittenName = ".arshu-written.json";

    /// <summary>The record as JSON: `{"files": {"&lt;path&gt;": "&lt;sha256&gt;"}}` (lean4 skillCarryWrittenValue).</summary>
    internal static JsonNode SkillCarryWrittenValue(IReadOnlyList<(string Path, string Hash)> files) => new JsonObject { ["files"] = new JsonObject(files.Select(SkillOciAST.SkillOci.KeptMember).Select(member => KeyValuePair.Create(member.Name, member.Value))) };

    /// <summary>The record's text, as the launcher writes it (lean4 skillCarryWrittenText).</summary>
    internal static string SkillCarryWrittenText(IReadOnlyList<(string Path, string Hash)> files) => SkillOciAST.SkillOci.Render(SkillCarryWrittenValue(files)) + "\n";

    /// <summary>The files a record names, from its JSON; null when it is no record (lean4 skillCarryWrittenReadValue).</summary>
    internal static List<(string Path, string Hash)>? SkillCarryWrittenReadValue(JsonElement root)
    {
        var members = JsonAST.Member(root, "files");
        if (members.ValueKind != JsonValueKind.Object) return null;
        var files = new List<(string Path, string Hash)>();
        foreach (var member in members.EnumerateObject())
        {
            if (SkillOciAST.SkillOci.KeptRead(member.Name, member.Value) is not { } file) return null;
            files.Add(file);
        }
        return files;
    }

    /// <summary>The files a record's text names, or why it cannot be read (lean4 skillCarryWrittenRead).</summary>
    internal static (List<(string Path, string Hash)>? Files, SkillOciAST.SkillOci.SkillOciRecordProblem? Problem) SkillCarryWrittenRead(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return SkillCarryWrittenReadValue(doc.RootElement) is { } files ? (files, null) : (null, SkillOciAST.SkillOci.SkillOciRecordProblem.NotRecord);
        }
        catch (JsonException)
        {
            return (null, SkillOciAST.SkillOci.SkillOciRecordProblem.NotJson);
        }
    }

    /// <summary>The files a record names when there is one; none: the launcher wrote no file there that a refresh may delete (lean4 skillCarryRecordedFiles).</summary>
    internal static IReadOnlyList<(string Path, string Hash)> SkillCarryRecordedFiles(IReadOnlyList<(string Path, string Hash)>? written) =>
        written switch
        {
            null => Array.Empty<(string Path, string Hash)>(),
            { } files => files,
        };

    /// <summary>Whether every file the launcher wrote still has the SHA-256 it wrote (`onDisk`: path, SHA-256 of the files there): the copy is unchanged
    /// (lean4 skillCarryUnchanged).</summary>
    internal static bool SkillCarryUnchanged(IReadOnlyList<(string Path, string Hash)> written, IReadOnlyList<(string Path, string Hash)> onDisk) =>
        written.All(w => SkillOciAST.SkillOci.Lookup(onDisk, w.Path) == w.Hash);

    /// <summary>Whether two file lists (path, SHA-256) name the same files with the same hashes (lean4 skillCarrySame).</summary>
    internal static bool SkillCarrySame(IReadOnlyList<(string Path, string Hash)> a, IReadOnlyList<(string Path, string Hash)> b) =>
        a.All(f => SkillOciAST.SkillOci.Lookup(b, f.Path) == f.Hash) && b.All(f => SkillOciAST.SkillOci.Lookup(a, f.Path) == f.Hash);

    /// <summary>Whether a copy without a record is byte-equal to what the launcher writes now: it has every file of the source, with the same SHA-256
    /// (lean4 skillCarryAdopt).</summary>
    internal static bool SkillCarryAdopt(IReadOnlyList<(string Path, string Hash)> source, IReadOnlyList<(string Path, string Hash)> onDisk) =>
        source.Count > 0 && source.All(f => SkillOciAST.SkillOci.Lookup(onDisk, f.Path) == f.Hash);

    /// <summary>What a launch does with a harness copy of a skill (lean4 CopyAction).</summary>
    internal enum CopyAction { Write, Refresh, Adopt, Current, Keep }

    /// <summary>What to do with a harness copy: `source` the files the launcher would write (path, SHA-256), `written` the record beside the copy (null: no
    /// record), `onDisk` the files of the copy with their SHA-256 (null: the copy is not there). A copy that is not there is written. One with a record is
    /// refreshed when it is unchanged and the source differs, left as it is when it is unchanged and the same, and kept when a file of it changed. One
    /// without a record is adopted (its record written, nothing else) when it is byte-equal to the source, and else kept: it cannot be told from an edit
    /// (lean4 skillCarryAction).</summary>
    internal static CopyAction SkillCarryAction(IReadOnlyList<(string Path, string Hash)> source, IReadOnlyList<(string Path, string Hash)>? written, IReadOnlyList<(string Path, string Hash)>? onDisk) =>
        onDisk == null ? CopyAction.Write
        : written != null ? (SkillCarryUnchanged(written, onDisk) ? (SkillCarrySame(source, written) ? CopyAction.Current : CopyAction.Refresh) : CopyAction.Keep)
        : SkillCarryAdopt(source, onDisk) ? CopyAction.Adopt : CopyAction.Keep;

    /// <summary>The paths a refresh deletes: files the launcher wrote that the source no longer has (lean4 skillCarryStale).</summary>
    internal static List<string> SkillCarryStale(IReadOnlyList<(string Path, string Hash)> source, IReadOnlyList<(string Path, string Hash)> written) =>
        written.Where(w => SkillOciAST.SkillOci.Lookup(source, w.Path) == null).Select(w => w.Path).ToList();

    /// <summary>What is said of an edited copy that is kept (lean4 skillCarryKeptText).</summary>
    internal static string SkillCarryKeptText(string harness, string skill, string folder) => $"{harness} keeps its edited copy of {skill}; delete {folder} to take the new one";

    /// <summary>The SHA-256 of bytes as the manifests write it (lean4 skillCarryHash).</summary>
    internal static string SkillCarryHash(byte[] bytes) => SkillManifestAST.SkillManifest.Hex(Sha256Native.Hash(bytes));

    /// <summary>The SHA-256 of each of the files at `paths` under `dir` that is there (lean4 skillCarryReadHashes).</summary>
    internal static List<(string Path, string Hash)> SkillCarryReadHashes(string dir, IEnumerable<string> paths)
    {
        var hashes = new List<(string Path, string Hash)>();
        foreach (string path in paths)
        {
            string file = Combine(dir, path);
            if (File.Exists(file) && !Directory.Exists(file)) hashes.Add((path, SkillCarryHash(File.ReadAllBytes(file))));
        }
        return hashes;
    }

    /// <summary>The record beside the harness copy in `dir`: null when it has none, else the files it names or why it cannot be read (lean4
    /// skillCarryReadWritten). Files and Problem are both null only when there is no record.</summary>
    internal static (List<(string Path, string Hash)>? Files, SkillOciAST.SkillOci.SkillOciRecordProblem? Problem)? SkillCarryReadWritten(string dir)
    {
        string file = Combine(dir, SkillCarryWrittenName);
        return File.Exists(file) && !Directory.Exists(file) ? SkillCarryWrittenRead(File.ReadAllText(file)) : null;
    }

    /// <summary>What is said of a harness copy whose record cannot be read: it is kept, as an edited one is, for it cannot be told from an edit (lean4
    /// skillCarryUnreadableText).</summary>
    internal static string SkillCarryUnreadableText(string harness, string skill, string folder, SkillOciAST.SkillOci.SkillOciRecordProblem problem) =>
        $"{harness} keeps its copy of {skill}: {SkillOciAST.SkillOci.RecordProblemMessage(SkillCarryWrittenName, problem)}; delete {folder} to take the new one";

    /// <summary>Does what SkillCarryAction decides for the harness copy of a skill in `dir`, whose record names `written` (null: it has none): the files of
    /// `source` (path, bytes) are written or refreshed and the record written, or only the record, or nothing; null, or what is said when an edited copy is
    /// kept (lean4 skillCarryApplyRecorded).</summary>
    internal static string? SkillCarryApplyRecorded(string harnessName, string skill, string dir, IReadOnlyList<(string Path, byte[] Bytes)> source,
        IReadOnlyList<(string Path, string Hash)>? written)
    {
        var sourceHashes = source.Select(f => (f.Path, Hash: SkillCarryHash(f.Bytes))).ToList();
        string recordFile = Combine(dir, SkillCarryWrittenName);
        var copy = Directory.Exists(dir) ? SkillCarryReadHashes(dir, source.Select(f => f.Path).Concat(SkillCarryRecordedFiles(written).Select(f => f.Path))) : null;
        switch (SkillCarryAction(sourceHashes, written, copy))
        {
            case CopyAction.Keep:
                return SkillCarryKeptText(harnessName, skill, dir);
            case CopyAction.Current:
                return null;
            case CopyAction.Adopt:
                File.WriteAllText(recordFile, SkillCarryWrittenText(sourceHashes));
                return null;
            default:
                foreach (string path in SkillCarryStale(sourceHashes, SkillCarryRecordedFiles(written))) File.Delete(Combine(dir, path));
                foreach (var (path, bytes) in source)
                {
                    Directory.CreateDirectory(DirectoryName(Combine(dir, path)));
                    File.WriteAllBytes(Combine(dir, path), bytes);
                }
                File.WriteAllText(recordFile, SkillCarryWrittenText(sourceHashes));
                return null;
        }
    }

    /// <summary>Does what SkillCarryAction decides for the harness copy of a skill in `dir` (SkillCarryApplyRecorded), after reading the record beside it: a
    /// copy whose record cannot be read is kept and the problem said. Null, or what is said when a copy is kept (lean4 skillCarryApply).</summary>
    internal static string? SkillCarryApply(string harnessName, string skill, string dir, IReadOnlyList<(string Path, byte[] Bytes)> source)
    {
        var record = SkillCarryReadWritten(dir);
        if (record is not { } read) return SkillCarryApplyRecorded(harnessName, skill, dir, source, null);
        return read.Problem is { } problem ? SkillCarryUnreadableText(harnessName, skill, dir, problem) : SkillCarryApplyRecorded(harnessName, skill, dir, source, read.Files);
    }

    /// <summary>Writes the harness copy of one carried skill (SkillCarryApply) from its source files and says so, each line after `[tag]`; a copy written
    /// for the first time names each of its files. Null, or why a file could not be written (lean4 skillCarryCopy).</summary>
    internal static string? SkillCarryCopy(string tag, string workspaceDir, Harness harness, string skill, IReadOnlyList<(string Path, byte[] Bytes)> source)
    {
        string dir = DirectoryName(HarnessSkillFile(workspaceDir, harness, skill));
        bool fresh = !Directory.Exists(dir);
        try
        {
            if (SkillCarryApply(harness.Name, skill, dir, source) is { } line) Console.WriteLine($"[{tag}] {line}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Error: could not write the {skill} skill to {dir} ({e.Message}); run the launcher from a folder you can write to.";
        }
        if (fresh)
            foreach (var (name, _) in source) Console.WriteLine($"[{tag}] installed the {skill} skill's {name} for {harness.Name}: {Combine(dir, name)}");
        return null;
    }

    /// <summary>The files of a harness copy a removal may delete: those of the record when the copy is unchanged (every file still as written), none and
    /// why when it is edited or has no record. `onDisk` the files of the copy (path, SHA-256) (lean4 skillCarryRemovable).</summary>
    internal static bool SkillCarryRemovable(IReadOnlyList<(string Path, string Hash)>? written, IReadOnlyList<(string Path, string Hash)> onDisk) =>
        written != null && SkillCarryUnchanged(written, onDisk);

    /// <summary>Whether a removal of the skill deletes a harness copy: an unchanged one always, an edited one or one with no record only with `--yes`
    /// (lean4 skillCarryDeleteCopy).</summary>
    internal static bool SkillCarryDeleteCopy(bool removable, bool yes) => removable || yes;

    /// <summary>What is said of a harness copy a removal keeps (lean4 skillCarryKeptByRemoveText).</summary>
    internal static string SkillCarryKeptByRemoveText(string harness, string skill, string folder) =>
        $"{harness} keeps its copy of {skill} in {folder}: it was edited or has no record (--yes removes it too)";

    /// <summary>What is said of a harness copy a removal keeps, whose record cannot be read (lean4 skillCarryKeptUnreadableByRemoveText).</summary>
    internal static string SkillCarryKeptUnreadableByRemoveText(string harness, string skill, string folder, SkillOciAST.SkillOci.SkillOciRecordProblem problem) =>
        $"{harness} keeps its copy of {skill} in {folder}: {SkillOciAST.SkillOci.RecordProblemMessage(SkillCarryWrittenName, problem)} (--yes removes it too)";

    /// <summary>The files of the record when it can be read; null when the copy has no record or its record cannot be read (a removal then keeps the copy
    /// unless `--yes`, and says why) (lean4 skillCarryRecordedOnly).</summary>
    internal static IReadOnlyList<(string Path, string Hash)>? SkillCarryRecordedOnly((List<(string Path, string Hash)>? Files, SkillOciAST.SkillOci.SkillOciRecordProblem? Problem)? record) =>
        record switch
        {
            null => null,
            { Problem: not null } => null,
            { } read => read.Files,
        };

    /// <summary>The names of the skills the tool carries, the embedded ones first (the names `--remove-skill` refuses) (lean4 skillCarryNames).</summary>
    internal static List<string> SkillCarryNames(IEnumerable<ArshuSkill> embedded, IEnumerable<FolderSkill> folder) =>
        embedded.Select(skill => skill.Name).Concat(folder.Select(skill => skill.Name)).ToList();

    /// <summary>One more harness's copy folder in the list of (harness names, folder): a folder already there gains the harness's name ("codex/pi") (lean4
    /// skillCarryAddCopyFolder).</summary>
    internal static List<(string Harness, string Dir)> SkillCarryAddCopyFolder(List<(string Harness, string Dir)> copies, string harness, string dir) =>
        copies.Any(copy => copy.Dir == dir)
            ? copies.Select(copy => copy.Dir == dir ? (copy.Harness + "/" + harness, dir) : copy).ToList()
            : copies.Append((harness, dir)).ToList();

    /// <summary>The folders of a skill's harness copies in the working folder, with the names of the harnesses that share each (codex and pi share one)
    /// (lean4 skillCarryCopyFolders).</summary>
    internal static List<(string Harness, string Dir)> SkillCarryCopyFolders(string workspaceDir, string name) =>
        Harnesses().Aggregate(new List<(string Harness, string Dir)>(), (copies, h) => SkillCarryAddCopyFolder(copies, h.Name, DirectoryName(HarnessSkillFile(workspaceDir, h, name))));
}

/// <summary>
/// ArshuCore.Feedback, the csharp side of lean4/ArshuCore/ArshuCore/FeedbackAST.lean: what the arshu-feedback skill and a launcher's `--feedback`
/// and `--feedback-send` compute (PLAN_SKILLS_DOWNLOAD.md, section "arshu-feedback"): the mail link (`mailto:` with the subject and the body
/// percent-encoded, cut to the length Windows hands to a mail program), the redaction of a log (the home folder, the user's name between two
/// separators, the value after a secret's marker), the feedback file's text and the mail's body (the first page's "Send feedback" link is on the arshu-feedback row,
/// SkillCatalogAST.cs). The
/// tool sends nothing: it writes a file and opens a link. A core file for `#:include ../ArshuCore/FeedbackAST.cs` (after TextAST.cs): no Main; a
/// tool says `using static FeedbackAST;`. lean4's `htmlEncode` is WebUtility.HtmlEncode and `replaceLineEndings` is ReplaceLineEndings("\n")
/// here (csharp/ToolsStructure/bclSubstitutes.json); lean4's characters are code points, so the body is cut by runes.
/// </summary>
static class FeedbackAST
{
    internal static class Feedback
    {
        // ---- the mail link ----

        /// <summary>Where feedback goes when nothing names another address (owner decision 13, 2026-12-10).</summary>
        public const string Address = "srid68@gmail.com";

        /// <summary>The longest mail link: Windows hands a link of about 2000 characters to the mail program.</summary>
        public const int LinkMax = 2000;

        /// <summary>A character a mail link carries as it is: the unreserved characters of RFC 3986.</summary>
        public static bool Unreserved(int c) =>
            (65 <= c && c <= 90) || (97 <= c && c <= 122) || (48 <= c && c <= 57) || c == '-' || c == '.' || c == '_' || c == '~';

        /// <summary>A hexadecimal digit in upper case, of a number below 16.</summary>
        public static char HexUpper(int n) => n < 10 ? (char)(48 + n) : (char)(55 + n);

        /// <summary>One byte in a mail link: an unreserved ASCII character as it is, any other byte as %XX.</summary>
        public static string PercentByte(byte b) =>
            b < 128 && Unreserved(b) ? ((char)b).ToString() : new string(new[] { '%', HexUpper(b / 16), HexUpper(b % 16) });

        /// <summary>A text as a mail link carries it: its UTF-8 bytes, an unreserved one as it is and every other one as %XX.</summary>
        public static string Percent(string text) => string.Concat(Encoding.UTF8.GetBytes(text).Select(PercentByte));

        /// <summary>The start of a mail link: the address and the subject percent-encoded, up to the body.</summary>
        public static string MailHead(string address, string subject) =>
            "mailto:" + address + "?subject=" + Percent(subject) + "&body=";

        /// <summary>The mail link: its head, then the body percent-encoded.</summary>
        public static string MailLink(string address, string subject, string body) =>
            MailHead(address, subject) + Percent(body);

        /// <summary>How many characters of a link one character (a rune) of the body takes.</summary>
        public static int Width(Rune c) => Percent(c.ToString()).Length;

        /// <summary>The longest start of a body, in whole characters, that takes at most `room` characters of the link.</summary>
        public static List<Rune> FitChars(int room, List<Rune> body)
        {
            var kept = new List<Rune>();
            foreach (Rune c in body)
            {
                int width = Width(c);
                if (width > room) break;
                kept.Add(c);
                room -= width;
            }
            return kept;
        }

        /// <summary>The mail link with the body cut, at a whole character, so the link stays within LinkMax (the subject and the address are
        /// never cut).</summary>
        public static string MailLinkFit(string address, string subject, string body)
        {
            int head = MailHead(address, subject).EnumerateRunes().Count();
            return MailLink(address, subject, string.Concat(FitChars(Math.Max(0, LinkMax - head), body.EnumerateRunes().ToList())));
        }

        // ---- redaction ----

        /// <summary>What a hidden value reads.</summary>
        public const string Removed = "[removed]";

        /// <summary>The characters that end a secret's value.</summary>
        public const string StopChars = " \t\r\n\"'&,;<>";

        /// <summary>Where a secret's value ends: a space, a tab, a line end, a quote, or a separator of a query, a list or markup.</summary>
        public static bool Stop(char c) => StopChars.Contains(c);

        /// <summary>The text after a secret's marker with its value hidden: the spaces and one opening quote stay, the value up to the next stop
        /// character becomes [removed], the rest stays; unchanged when there is no value.</summary>
        public static string HideValue(string after)
        {
            int i = 0;
            while (i < after.Length && after[i] == ' ') i++;
            int valueStart = i < after.Length && after[i] == '"' ? i + 1 : i;
            int valueEnd = valueStart;
            while (valueEnd < after.Length && !Stop(after[valueEnd])) valueEnd++;
            if (valueEnd == valueStart) return after;
            return after[..valueStart] + Removed + after[valueEnd..];
        }

        /// <summary>The markers a secret follows in a log or a settings file, in the order they are applied.</summary>
        public static readonly string[] SecretMarkers = { "Bearer ", "token=", "key=", "Authorization: ", "\"token\":" };

        /// <summary>A text with the value after every occurrence of one marker hidden.</summary>
        public static string HideAfter(string text, string marker)
        {
            string[] parts = text.Split(marker);
            return parts[0] + string.Concat(parts.Skip(1).Select(part => marker + HideValue(part)));
        }

        /// <summary>A text with every occurrence of a pattern replaced; an empty pattern changes nothing.</summary>
        public static string Replace(string text, string pattern, string replacement) =>
            pattern.Length == 0 ? text : string.Join(replacement, text.Split(pattern));

        /// <summary>A path with each backslash a slash and each slash a backslash.</summary>
        public static string SwapSeparators(string path) =>
            new string(path.Select(c => c == '\\' ? '/' : c == '/' ? '\\' : c).ToArray());

        /// <summary>A text as it may leave the PC: the home folder, written with either separator or with its backslashes doubled as JSON writes
        /// them, is ~; the user's name between two separators is &lt;user&gt;; the value after every secret's marker is [removed]. An empty home or
        /// user name hides nothing of its own.</summary>
        public static string Redact(string home, string user, string text)
        {
            string t = Replace(Replace(text, home, "~"), SwapSeparators(home), "~");
            if (home.Contains('\\')) t = Replace(t, Replace(home, "\\", "\\\\"), "~");
            if (user.Length != 0) t = Replace(Replace(t, "\\" + user + "\\", "\\<user>\\"), "/" + user + "/", "/<user>/");
            return SecretMarkers.Aggregate(t, HideAfter);
        }

        // ---- the feedback file and the mail ----

        /// <summary>The last `count` lines of a text (all of them when it has fewer), each line end made LF.</summary>
        public static string Tail(int count, string text)
        {
            string[] lines = text.ReplaceLineEndings("\n").Split("\n");
            return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - count)));
        }

        /// <summary>The first `count` lines of a text, each line end made LF.</summary>
        public static string Head(int count, string text) => string.Join("\n", text.ReplaceLineEndings("\n").Split("\n").Take(count));

        /// <summary>What `--feedback-send` prints, so a PC with no mail program can send the mail from webmail: the address, the subject and the
        /// file.</summary>
        public static string SentLine(string tag, string address, string subject, string file) =>
            $"[{tag}] a mail to {address} is open in your mail program" +
            (file.Length == 0 ? "" : $"; attach {file} (its folder is open)") +
            $". Read it and send it. With no mail program, send it to {address} with the subject \"{subject}\"" +
            (file.Length == 0 ? "." : " and the file attached.");

        /// <summary>A text that ends with one line end: unchanged when it has one or is empty.</summary>
        public static string EndLine(string text) => text.Length == 0 || text.EndsWith('\n') ? text : text + "\n";

        /// <summary>The feedback file: its title, one "name: value" line per fact, then each section under its "== title ==" line.</summary>
        public static string FileText(string tool, IReadOnlyList<(string Name, string Value)> facts, IReadOnlyList<(string Title, string Text)> sections) =>
            $"{tool} feedback\n" + string.Concat(facts.Select(fact => $"{fact.Name}: {fact.Value}\n")) +
            string.Concat(sections.Select(part => $"\n== {part.Title} ==\n" + EndLine(part.Text.Length == 0 ? "(none)" : part.Text)));

        /// <summary>The mail's subject.</summary>
        public static string Subject(string tool) => $"Feedback: {tool}";

        /// <summary>The mail's body: the file to attach first (when there is one), then the facts, then what the user said or the question to
        /// answer; a link that is too long cuts the end, so the user's words go last.</summary>
        public static string MailBody(string file, IReadOnlyList<(string Name, string Value)> facts, string note) =>
            (file.Length == 0 ? "" : $"Please attach this file to the mail: {file}\n\n") +
            string.Concat(facts.Select(fact => $"{fact.Name}: {fact.Value}\n")) +
            "\nWhat happened, and what did you expect?\n" + TextAST.AsciiTrim(note);

        /// <summary>The words that mark a line of the feedback file as one that reports a problem.</summary>
        public static readonly string[] ProblemMarkers = { "Error", "error", "FAIL", "missing", "not found", "refused", "did not", "cannot" };

        /// <summary>Whether a line of the feedback file reports a problem: it holds one of ProblemMarkers.</summary>
        public static bool ProblemLine(string line) => ProblemMarkers.Any(marker => line.Contains(marker, StringComparison.Ordinal));

        /// <summary>The title of the feedback file's section that holds the user's own words.</summary>
        public const string NoteTitle = "note";

        /// <summary>The lines of the feedback file outside the section titled `skip` (its "== skip ==" line up to the next "== " line), in the
        /// file's order; `inSkip` says whether the lines start inside it.</summary>
        public static List<string> Outside(string skip, bool inSkip, IEnumerable<string> lines)
        {
            var kept = new List<string>();
            foreach (string line in lines)
            {
                if (line.StartsWith("== ", StringComparison.Ordinal)) inSkip = line == $"== {skip} ==";
                if (!inSkip) kept.Add(line);
            }
            return kept;
        }

        /// <summary>The lines of the feedback file that report a problem, in the file's order; the user's note is not among them (its words are
        /// already in the mail).</summary>
        public static List<string> KeyLines(string text) => Outside(NoteTitle, false, text.Split('\n')).Where(ProblemLine).ToList();

        /// <summary>The end of the mail's body: the lines of the attached file that report a problem, so a mail sent without the file still says what
        /// went wrong ("" when there are none). It goes after the user's words: a link that is too long cuts these lines first.</summary>
        public static string ProblemSection(IReadOnlyList<string> keys) =>
            keys.Count == 0 ? "" : "\n\nLines of the attached file that report a problem:\n" + string.Concat(keys.Select(key => key + "\n"));

        /// <summary>The facts a feedback mail and file carry: the command that runs the launcher, the OS, the runtime, the harness it runs under
        /// (null: a launcher that has none leaves the line out) and the browser it found.</summary>
        public static List<(string Name, string Value)> FactsOf(string launch, string os, string runtime, string? harness, string browser)
        {
            var facts = new List<(string Name, string Value)> { ("launcher", launch), ("os", os), ("runtime", runtime) };
            if (harness != null) facts.Add(("harness", harness));
            facts.Add(("browser", browser.Length == 0 ? "none" : browser));
            return facts;
        }

        /// <summary>The facts with the home folder and the user's name hidden.</summary>
        public static List<(string Name, string Value)> FactsRedacted(string home, string user, IReadOnlyList<(string Name, string Value)> facts) =>
            facts.Select(fact => (fact.Name, Redact(home, user, fact.Value))).ToList();

        /// <summary>The mail link of the first page's "Send feedback": the facts, no file, no note.</summary>
        public static string PageLink(string tag, string home, string user, IReadOnlyList<(string Name, string Value)> facts) =>
            Feedback.MailLinkFit(Feedback.Address, Feedback.Subject(tag), Feedback.MailBody("", Feedback.FactsRedacted(home, user, facts), ""));

        /// <summary>The arguments that open Explorer on the folder of `file` with the file selected (Windows).</summary>
        public static string[] RevealArgs(string file) => new[] { "/select," + file };

        // ---- the launcher log ----

        /// <summary>The log every launcher keeps of the lines it prints, in its session folder (.arshu/&lt;tool&gt;/).</summary>
        public const string LauncherLogName = "launcher.log";

        /// <summary>The most lines the log holds before it is cut.</summary>
        public const int LauncherLogLimit = 4000;

        /// <summary>The lines a cut log keeps: the newest.</summary>
        public const int LauncherLogKeep = 2000;

        /// <summary>How many lines of the log the feedback file carries: the newest.</summary>
        public const int LauncherLogTailCount = 100;

        /// <summary>One printed line as the log keeps it: its UTC time to the millisecond (ticks of 100 ns since 1970-01-01), a space, the line,
        /// a line end.</summary>
        public static string LauncherLogLine(long ticks, string line) =>
            new DateTime(DateTime.UnixEpoch.Ticks + ticks, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture) +
            " " + line + "\n";

        /// <summary>A line without the carriage return a CRLF line end leaves on it.</summary>
        public static string LauncherLogDropCr(string line) => line.EndsWith('\r') ? line[..^1] : line;

        /// <summary>What printing `chunk` after the unended `pending` gives: the lines it ends (without their line ends) and the start of the next
        /// line.</summary>
        public static (List<string> Lines, string Next) LauncherLogSplit(string pending, string chunk)
        {
            string[] parts = (pending + chunk).Split('\n');
            return (parts.Take(parts.Length - 1).Select(LauncherLogDropCr).ToList(), parts[^1]);
        }

        /// <summary>The lines a log keeps: all of them up to LauncherLogLimit, else the newest LauncherLogKeep.</summary>
        public static List<string> LauncherLogCut(IReadOnlyList<string> lines) =>
            lines.Count <= LauncherLogLimit ? lines.ToList() : lines.Skip(lines.Count - LauncherLogKeep).ToList();

        /// <summary>The log's lines: each line end made LF, the empty lines left out.</summary>
        public static List<string> LauncherLogLines(string text) => text.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length != 0).ToList();

        /// <summary>Whether the log has grown past LauncherLogLimit lines and is written again, cut.</summary>
        public static bool LauncherLogCutNeeded(string text) => LauncherLogLines(text).Count > LauncherLogLimit;

        /// <summary>The log's text after the cut: its kept lines, each ended with LF.</summary>
        public static string LauncherLogCutText(string text) => string.Concat(LauncherLogCut(LauncherLogLines(text)).Select(line => line + "\n"));

        /// <summary>What a launcher prints when its log cannot be written: the launch goes on, the log stops.</summary>
        public static string LauncherLogFailedLine(string tag, string file, string why) =>
            $"[{tag}] the launcher log {file} cannot be written ({why}); the launch goes on without it.";

        /// <summary>The environment variable that names the user: USERNAME on Windows, USER elsewhere (lean4 feedbackUserVariable).</summary>
        public static string UserVariable(bool windows) => windows ? "USERNAME" : "USER";

        /// <summary>The program that opens a link or a folder where there is no shell execute: `open` on macOS, `xdg-open` elsewhere (lean4 feedbackOpenProgram).</summary>
        public static string OpenProgram(bool osx) => osx ? "open" : "xdg-open";

        /// <summary>The exit code of --feedback-send: 1 when the mail program did not open (it has a problem), else 0 (lean4 feedbackSendExit).</summary>
        public static int SendExit(string? mailProblem) => mailProblem != null ? 1 : 0;

        /// <summary>Whether opening the log's folder is skipped: the log has stopped, or it already has its folder (the folder is opened once) (lean4 launcherLogOpenSkipped).</summary>
        public static bool LauncherLogOpenSkipped(bool stopped, string? file) => stopped || file != null;

        /// <summary>Whether the log still waits for its folder: it has not stopped and no folder was given (lean4 launcherLogWaits).</summary>
        public static bool LauncherLogWaits(bool stopped, string? file) => !stopped && file == null;

        /// <summary>The lines held before the folder is known after a text: unchanged when the text ended no line, else with the text's kept lines added (lean4 launcherLogHeldAfter).</summary>
        public static List<string> LauncherLogHeldAfter(List<string> held, IReadOnlyList<string> lines, string kept) =>
            lines.Count == 0 ? held : held.Append(kept).ToList();
    }
}

/// <summary>
/// ArshuCore.LauncherLog, the csharp side of lean4/ArshuCore/ArshuCore/LauncherLogAST.lean: the log every launcher keeps of the lines it prints
/// (PLAN_SKILLS_DOWNLOAD.md, slice 3). The launcher's Console.Out is passed through a writer that prints each text and keeps each line it ends,
/// with its UTC time, in `.arshu/&lt;tool&gt;/launcher.log`. Lines printed before the session folder is known are held and written once it is;
/// a log grown past its limit is cut when it is opened. The log redacts Web URL credentials. Every decision
/// (the line, the split, the cut) is FeedbackAST's; here are only the writer, the reads and the writes. The state sits behind a lock (lean4's
/// mutex): a launcher prints from more than one thread. A core file for `#:include ../ArshuCore/LauncherLogAST.cs` (after FeedbackAST.cs): no
/// Main; a tool says `using static LauncherLogAST;`.
/// </summary>
static class LauncherLogAST
{
    internal static class LauncherLog
    {
        /// <summary>What the log holds while the launcher runs: the file once the folder is known, the lines printed before it (each with its
        /// time and line end), the start of a line not ended yet, and whether the log has stopped (it could not be written).</summary>
        internal sealed class LauncherLogState
        {
            public string? File;
            public List<string> Held = new();
            public string Pending = "";
            public bool Stopped;
        }

        /// <summary>The log of one launcher run: the real Console.Out (it prints every text and says why the log stopped) and the state, one
        /// thread at a time.</summary>
        internal sealed class LauncherLogHandle
        {
            public required TextWriter Out;
            public required LauncherLogState State;
        }

        /// <summary>What a printed text makes of the log: the lines it ends, those lines as the log keeps them (each with its time and line end)
        /// and the start of the line it leaves open.</summary>
        internal sealed record LauncherLogTaken(List<string> Lines, string Kept, string Rest);

        /// <summary>Appends a text to a file, creating it when it is not there.</summary>
        public static void AppendFile(string file, string text) => System.IO.File.AppendAllText(file, text);

        /// <summary>Appends lines to the log: null, or why they could not be written.</summary>
        public static string? WriteLines(string file, string text)
        {
            try
            {
                AppendFile(file, text);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
        }

        /// <summary>Readies the log in its folder: cuts it when it has grown past its limit, then appends the lines held until now. null, or why
        /// it could not.</summary>
        public static string? Prepare(string file, string heldText)
        {
            try
            {
                if (System.IO.File.Exists(file))
                {
                    string text = System.IO.File.ReadAllText(file);
                    if (FeedbackAST.Feedback.LauncherLogCutNeeded(text)) System.IO.File.WriteAllText(file, FeedbackAST.Feedback.LauncherLogCutText(text));
                }
                if (heldText.Length != 0) AppendFile(file, heldText);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
        }

        /// <summary>What a text printed at `ticks` makes of the log, when `pending` is the start of a line not ended yet (lean4 launcherLogTaken).</summary>
        internal static LauncherLogTaken Taken(long ticks, string pending, string text)
        {
            var (ended, rest) = FeedbackAST.Feedback.LauncherLogSplit(pending, text);
            var lines = ended.Select(Redact).ToList();
            return new LauncherLogTaken(lines, string.Concat(lines.Select(line => FeedbackAST.Feedback.LauncherLogLine(ticks, line))), rest);
        }

        internal static string Redact(string line)
        {
            const string marker = "/?token=";
            int index = line.IndexOf(marker, StringComparison.Ordinal);
            return index < 0 ? line : line[..(index + marker.Length)] + "[redacted]";
        }

        /// <summary>The state once the lines a text ended went to the log's file: written (`why` null), the rest of the text waits for its end;
        /// not written (`why` the reason), the log stops, holds nothing more, and the line that says why is to be printed once (lean4
        /// launcherLogAfterWrite).</summary>
        internal static (LauncherLogState Next, string? Line) AfterWrite(string tag, string file, LauncherLogState s, string rest, string? why) =>
            why is not string reason
                ? (new LauncherLogState { File = s.File, Held = s.Held, Pending = rest, Stopped = s.Stopped }, null)
                : (new LauncherLogState { File = null, Held = new(), Pending = "", Stopped = true }, FeedbackAST.Feedback.LauncherLogFailedLine(tag, file, reason));

        /// <summary>Takes a printed text: the lines it ends are written to the log (held while the folder is not known); the rest waits for its
        /// end. A log that cannot be written stops, and the real Console.Out says why, once.</summary>
        public static void TakeText(string tag, LauncherLogHandle log, string text)
        {
            long ticks = (DateTime.UtcNow - DateTime.UnixEpoch).Ticks;
            string? failure = null;
            lock (log)
            {
                LauncherLogState s = log.State;
                if (s.Stopped) return;
                var taken = Taken(ticks, s.Pending, text);
                if (s.File is not string file)
                {
                    s.Pending = taken.Rest;
                    s.Held = FeedbackAST.Feedback.LauncherLogHeldAfter(s.Held, taken.Lines, taken.Kept);
                }
                else
                {
                    (log.State, failure) = AfterWrite(tag, file, s, taken.Rest, taken.Lines.Count == 0 ? null : WriteLines(file, taken.Kept));
                }
            }
            if (failure != null) log.Out.Write(failure + "\n");
        }

        /// <summary>The Console.Out that also keeps each line: the real Console.Out prints the text as before.</summary>
        internal sealed class LauncherLogStream : TextWriter
        {
            private readonly string tag;
            private readonly LauncherLogHandle log;

            public LauncherLogStream(string tag, LauncherLogHandle log)
            {
                this.tag = tag;
                this.log = log;
            }

            public override Encoding Encoding => log.Out.Encoding;

            public override void Write(char value) => Write(value.ToString());

            public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

            public override void Write(string? value)
            {
                if (string.IsNullOrEmpty(value)) return;
                log.Out.Write(value);
                TakeText(tag, log, value);
            }

            public override void Flush() => log.Out.Flush();
        }

        /// <summary>The Console.Out that also keeps each line: the real Console.Out prints the text as before (lean4 launcherLogStream).</summary>
        public static TextWriter Stream(string tag, LauncherLogHandle log) => new LauncherLogStream(tag, log);

        /// <summary>Starts the log at the start of Main: Console.Out keeps each line from here on; nothing is written until the folder is
        /// known.</summary>
        public static LauncherLogHandle Start(string tag)
        {
            var log = new LauncherLogHandle { Out = Console.Out, State = new LauncherLogState() };
            Console.SetOut(Stream(tag, log));
            return log;
        }

        /// <summary>The session folder is known: the log there is cut when it has grown past its limit, then the held lines are written to it
        /// and every line after them. A log already open stays where it is.</summary>
        public static void OpenFolder(string tag, LauncherLogHandle log, string dir)
        {
            string file = Path.Combine(dir, FeedbackAST.Feedback.LauncherLogName);
            string? failure = null;
            lock (log)
            {
                LauncherLogState s = log.State;
                if (FeedbackAST.Feedback.LauncherLogOpenSkipped(s.Stopped, s.File)) return;
                if (Prepare(file, string.Concat(s.Held)) is string reason)
                {
                    s.Held = new();
                    s.Stopped = true;
                    failure = FeedbackAST.Feedback.LauncherLogFailedLine(tag, file, reason);
                }
                else
                {
                    s.File = file;
                    s.Held = new();
                }
            }
            if (failure != null) log.Out.Write(failure + "\n");
        }

        /// <summary>Whether the log still waits for its folder: it has not stopped and no folder was given.</summary>
        public static bool Waiting(LauncherLogHandle log)
        {
            lock (log) return FeedbackAST.Feedback.LauncherLogWaits(log.State.Stopped, log.State.File);
        }

        /// <summary>Whether the last text printed did not end its line.</summary>
        public static bool Unended(LauncherLogHandle log)
        {
            lock (log) return log.State.Pending.Length != 0;
        }

        /// <summary>The launcher ends: a line not ended yet is kept as a line, and a log that never learned its folder is opened in `dir` (a
        /// launch refused before it knew its folder still leaves its error in the log).</summary>
        public static void Finish(string tag, LauncherLogHandle log, Func<string> dir)
        {
            if (Unended(log)) TakeText(tag, log, "\n");
            if (Waiting(log)) OpenFolder(tag, log, dir());
        }
    }
}

/// <summary>
/// ArshuCore.HostLayout, the csharp side of lean4/ArshuCore/ArshuCore/HostLayoutAST.lean: the part of the session host (SessionHostAST) that the
/// Launcher, the Session and the Editor all use: the rectangle of a window, the split of the work area between the terminal and the
/// browser, why a host cannot lay the windows out (HostError), the terminal this launch runs in (CallerTerminal) and the ratio rules.
/// A core file for `#:include ../ArshuCore/HostLayoutAST.cs`: pure static members, no Main; a tool says `using static HostLayoutAST;`. The command line
/// session.json holds is CommandLineTextAST.cs (the same partial class).
/// </summary>
static partial class HostLayoutAST
{
    /// <summary>How long a window may take to appear.</summary>
    internal static readonly TimeSpan WindowWait = TimeSpan.FromSeconds(30);

    /// <summary>The narrowest ratio a side-by-side layout gives the terminal.</summary>
    internal const string NarrowestRatio = "1:2";

    internal static string NeverAppeared(string what) => $"Error: {what} did not appear within {WindowWait.TotalSeconds:0}s.";

    /// <summary>What opening the session's terminal came to (lean4 TerminalOutcome): a window the session knows, a terminal opened whose window is not known, or why it did not open.</summary>
    internal abstract record TerminalOutcome
    {
        internal sealed record Opened(TerminalWindow Terminal) : TerminalOutcome;
        internal sealed record Untracked : TerminalOutcome;
        internal sealed record Failed(string Message) : TerminalOutcome;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int Left, Top, Right, Bottom; }

    internal enum HostKind { WorkAreaSpi, WorkAreaOsascript, NoWorkArea, NoDisplay, WindowNeverAppeared, HandleNotNumber, TabStays, NoTerminalWindow, NotTerminalApp, NoTerminalWindowFromOsascript, Wayland, NoWindowId, NoTtyInChain, NoWindowHoldsTty, TtyInSeveralWindows }

    /// <summary>Why the host cannot lay the windows out (lean4 HostError): the work area is unknown, a window never appears, or the terminal cannot be moved.</summary>
    internal sealed class HostError
    {
        internal HostKind Kind { get; }
        private readonly string _text;
        private HostError(HostKind kind, string text = "") { Kind = kind; _text = text; }
        internal static HostError WorkAreaSpi(string detail) => new(HostKind.WorkAreaSpi, detail);
        internal static HostError WorkAreaOsascript(string output) => new(HostKind.WorkAreaOsascript, output);
        internal static HostError NoWorkArea() => new(HostKind.NoWorkArea);
        internal static HostError NoDisplay(string display) => new(HostKind.NoDisplay, display);
        internal static HostError WindowNeverAppeared(string what) => new(HostKind.WindowNeverAppeared, what);
        internal static HostError HandleNotNumber(string handle) => new(HostKind.HandleNotNumber, handle);
        internal static HostError TabStays(string answer) => new(HostKind.TabStays, answer);
        internal static HostError NoTerminalWindow() => new(HostKind.NoTerminalWindow);
        internal static HostError NotTerminalApp() => new(HostKind.NotTerminalApp);
        internal static HostError NoTerminalWindowFromOsascript(string id) => new(HostKind.NoTerminalWindowFromOsascript, id);
        internal static HostError Wayland() => new(HostKind.Wayland);
        internal static HostError NoWindowId() => new(HostKind.NoWindowId);
        internal static HostError NoTtyInChain() => new(HostKind.NoTtyInChain);
        internal static HostError NoWindowHoldsTty(string ttys) => new(HostKind.NoWindowHoldsTty, ttys);
        internal static HostError TtyInSeveralWindows(string tty) => new(HostKind.TtyInSeveralWindows, tty);

        internal string Message() => Kind switch
        {
            HostKind.WorkAreaSpi => $"Error: SystemParametersInfo(SPI_GETWORKAREA) failed ({_text}).",
            HostKind.WorkAreaOsascript => $"Error: could not read the screen's visible area through osascript: {_text}",
            HostKind.NoWorkArea => "Error: the window manager publishes no work area (_NET_WORKAREA); use an EWMH desktop (GNOME, KDE, Xfce, ...).",
            HostKind.NoDisplay => $"Error: cannot open the X11 display '{_text}'.",
            HostKind.WindowNeverAppeared => NeverAppeared(_text),
            HostKind.HandleNotNumber => $"the window handle '{_text}' is no number",
            HostKind.TabStays => _text,
            HostKind.NoTerminalWindow => "this runs in no terminal window it can move (an IDE's or an app's)",
            HostKind.NotTerminalApp => "only Terminal.app can be moved",
            HostKind.NoTerminalWindowFromOsascript => $"Terminal.app gave no window through osascript: {_text}",
            HostKind.Wayland => "Wayland lets no app place windows",
            HostKind.NoTtyInChain => "no process this runs under holds a terminal (tty): it was detached from its terminal",
            HostKind.NoWindowHoldsTty => $"no Terminal.app window holds the tty of this launch ({_text}): another terminal, or a session reattached on another tty",
            HostKind.TtyInSeveralWindows => $"several Terminal.app windows claim the tty {_text}",
            _ => "this terminal sets no WINDOWID and is not the active window",
        };
    }

    /// <summary>The terminal this launch runs in: Move places it in an area; null, or why it could not.</summary>
    internal sealed record CallerTerminal(Func<Rect, string?> Move);

    /// <summary>
    /// The ratio a side-by-side layout takes instead of one that leaves the terminal narrower than 1:2, which falls short
    /// of the width it can take (Windows Terminal stopped at 691 px of 2560); null when this one stands. Stacked, any holds.
    /// </summary>
    internal static string? CappedRatio(string position, string ratio) =>
        position is "left:right" or "right:left" && ParseRatio(ratio) is (int terminalPart, int browserPart) && browserPart > 2 * terminalPart
            ? NarrowestRatio : null;

    /// <summary>
    /// Splits the work area between the terminal and the browser: side by side for left:right / right:left, stacked
    /// for top:bottom / bottom:top, the terminal taking terminalPart/(terminalPart+browserPart) of the split axis.
    /// </summary>
    internal static void Layout(Rect work, string position, int terminalPart, int browserPart, out Rect terminal, out Rect browser)
    {
        bool sideBySide = position is "left:right" or "right:left";
        bool terminalFirst = position is "left:right" or "top:bottom";
        int start = sideBySide ? work.Left : work.Top;
        int end = sideBySide ? work.Right : work.Bottom;
        int terminalSize = (int)(((long)end - start) * terminalPart / (terminalPart + browserPart));   // in 64 bits: a wide work area times the part overflows an int
        int split = terminalFirst ? start + terminalSize : end - terminalSize;
        (int tStart, int tEnd, int bStart, int bEnd) = terminalFirst ? (start, split, split, end) : (split, end, start, split);
        terminal = sideBySide
            ? new Rect { Left = tStart, Right = tEnd, Top = work.Top, Bottom = work.Bottom }
            : new Rect { Left = work.Left, Right = work.Right, Top = tStart, Bottom = tEnd };
        browser = sideBySide
            ? new Rect { Left = bStart, Right = bEnd, Top = work.Top, Bottom = work.Bottom }
            : new Rect { Left = work.Left, Right = work.Right, Top = bStart, Bottom = bEnd };
    }

    /// <summary>What MacWorkAreaScript prints, ^(-?\d+),(-?\d+),(\d+),(\d+)\s*$: the rectangle.</summary>
    internal static Rect? ParseMacWorkArea(string output)
    {
        // ECMAScript: \d is 0-9 and \s the ASCII spaces only (not NBSP or other Unicode digits and spaces), as lean4 asciiInt/asciiNumber read it.
        var m = Regex.Match(output, @"^(-?\d+),(-?\d+),(\d+),(\d+)\s*$", RegexOptions.ECMAScript);
        if (!m.Success) return null;
        // lean4 asciiNumber: at most nine digits (so the sums below cannot overflow); more is none.
        if (Enumerable.Range(1, 4).Any(g => m.Groups[g].Value.TrimStart('-').Length > 9)) return null;
        if (!int.TryParse(m.Groups[1].Value, out int x) || !int.TryParse(m.Groups[2].Value, out int y) ||
            !int.TryParse(m.Groups[3].Value, out int w) || !int.TryParse(m.Groups[4].Value, out int h)) return null;
        return new Rect { Left = x, Top = y, Right = x + w, Bottom = y + h };
    }

    internal const string ChromeWindowClass = "Chrome_WidgetWin_1";

    internal const string MacWorkAreaScript = "ObjC.import('AppKit'); var s = $.NSScreen.mainScreen; var f = s.frame; var v = s.visibleFrame; " +
                                     "[v.origin.x, f.size.height - v.origin.y - v.size.height, v.size.width, v.size.height].map(Math.round).join(',')";

    /// <summary>Where a session reads the screen's work area from: Windows' own, else, when it places windows, macOS's or X11's; one that places none has none (lean4 WorkAreaKind).</summary>
    internal enum WorkAreaKind { Windows, Mac, X11, Unplaced }

    /// <summary>Which work area a session reads: Windows' always, else the one of the OS it places windows on, else none (lean4 workAreaSource).</summary>
    internal static WorkAreaKind WorkAreaSource(bool isWindows, bool isMac, bool placeWindows) =>
        isWindows ? WorkAreaKind.Windows : placeWindows ? (isMac ? WorkAreaKind.Mac : WorkAreaKind.X11) : WorkAreaKind.Unplaced;
}

/// <summary>
/// ArshuCore.SessionHost, its part that writes a command line as session.json holds it (`commandLine`) and the terminal window a session records: the
/// Launcher, the Launcher Web and the Host write them. It also reads a ratio text, which the defaults file's parser (LaunchDefaultsAST) needs. The csharp side of lean4/ArshuCore/ArshuCore/CommandLineTextAST.lean. A core file for `#:include ../ArshuCore/CommandLineTextAST.cs`
/// (the same partial class as HostLayoutAST.cs): no Main; a tool says `using static HostLayoutAST;`.
/// </summary>
static partial class HostLayoutAST
{
    /// <summary>The terminal window the session opened, so ending the session can close it.</summary>
    internal abstract record TerminalWindow
    {
        internal sealed record Windows(IntPtr Handle) : TerminalWindow;
        internal sealed record X11(IntPtr Window) : TerminalWindow;
        internal sealed record Mac(string Window, string Tty) : TerminalWindow;
    }

    /// <summary>A command line as session.json holds it: a JSON array of texts written on one line.</summary>
    internal static string CommandLineText(string[] commandLine)
    {
        var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartArray();
            foreach (string argument in commandLine) json.WriteStringValue(argument);
            json.WriteEndArray();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>One side of a ratio: 1-99, spaces or tabs allowed around it.</summary>
    internal static int? ParseRatioPart(string text)
    {
        int value = 0;
        string digits = text.Trim(' ', '\t');
        if (digits.Length is 0 or > 2) return null;
        foreach (char c in digits)
        {
            if (c is < '0' or > '9') return null;
            value = value * 10 + (c - '0');
        }
        return value > 0 ? value : null;
    }

    /// <summary>A ratio "t:b" of whole numbers 1-99, spaces or tabs allowed around each; ASCII digits only.</summary>
    internal static (int TerminalPart, int BrowserPart)? ParseRatio(string text)
    {
        string[] parts = text.Split(':');
        return parts.Length == 2 && ParseRatioPart(parts[0]) is int terminalPart && ParseRatioPart(parts[1]) is int browserPart
            ? (terminalPart, browserPart) : null;
    }
}

/// <summary>
/// ArshuCore.CommandLine, the csharp side of lean4/ArshuCore/ArshuCore/CommandLineAST.lean: a text as one sh word. A core file is plain code
/// for `#:include ../ArshuCore/CommandLineAST.cs`: pure static members, no Main, no top-level statements. (lean4 also models .NET's
/// PasteArguments and the Windows command line; the csharp tools leave those to ProcessStartInfo.ArgumentList.)
/// </summary>
static class CommandLineAST
{
    /// <summary>The text as one sh word: in single quotes, each ' written as '\''.</summary>
    public static string ShQuoteChar(char c) => c == '\'' ? "'\\''" : c.ToString();

    /// <summary>A text as one sh word.</summary>
    public static string ShQuote(string text) => "'" + string.Concat(text.Select(ShQuoteChar)) + "'";
}

/// <summary>
/// ArshuCore.HostRouteCore, the csharp side of lean4/ArshuCore/ArshuCore/HostRouteCoreAST.lean: the window positions of a terminal:browser
/// session. A core file is plain code for
/// `#:include ../ArshuCore/HostRouteCoreAST.cs` (HostRouteRequestAST.cs adds the capture endpoint's routing and its 404, so a tool compiles only what it uses): pure static members, no Main, no top-level statements.
/// </summary>
static partial class HostRouteCoreAST
{
    /// <summary>terminal:browser placement; the first named side is the terminal's.</summary>
    public static readonly string[] Positions = { "left:right", "right:left", "top:bottom", "bottom:top" };
}

/// <summary>
/// A free TCP port on 127.0.0.1 chosen by the system, the csharp twin of lean4/ArshuCore/ArshuCore/FreePortNative.lean (the C is lean4/ArshuCore/native/free_port.c):
/// `CdpPortCoreAST` takes the DevTools port from here when neither `--cdpport` nor ARSHU_CDP_PORT names one. The csharp side uses the framework's own
/// listener, so this file declares no P/Invoke. A core file for `#:include ../ArshuCore/FreePortNative.cs`: no Main; a tool says `using static FreePortNative;`.
/// </summary>
static class FreePortNative
{
    /// <summary>A free port on 127.0.0.1 the system chose (a listener bound to port 0 and closed), or why none could be found (the port is then 0; lean4 `pick` answers 0).</summary>
    internal static (int Port, string? Error) FreePort()
    {
        try
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return (port, null);
        }
        catch (SocketException e) { return (0, e.Message); }
    }
}

/// <summary>
/// ArshuCore.CdpPortCore, the csharp side of lean4/ArshuCore/ArshuCore/CdpPortCoreAST.lean: the DevTools port of an AST tool (Launcher, Host, Editor and
/// their Web siblings): the one the command line's `--cdpport <port>` or, without it, the environment variable ARSHU_CDP_PORT names, because several Arshu sessions can run side by side, each on a port of its
/// own. A value that is no port is an error (<see cref="CdpPortProblem"/>, which each tool's main prints before it exits with 1). A variable or option that is not
/// given (or empty) names no port: the tool then takes a free one on 127.0.0.1 (<see cref="FreePortNative.FreePort"/>), so a double-clicked script needs none, and never
/// falls back to a fixed 9222. A core file for `#:include ../ArshuCore/CdpPortCoreAST.cs`: no Main; a tool says `using static CdpPortCoreAST;` and includes FreePortNative.cs beside it.
/// </summary>
static class CdpPortCoreAST
{
    /// <summary>The error when ARSHU_CDP_PORT is not set and no free port was found.</summary>
    internal const string CdpPortMissingError =
        "Error: ARSHU_CDP_PORT is not set and no free port was found on 127.0.0.1: name the DevTools port this Arshu session's browser listens on " +
        "(a free whole number from 1024 to 65535) with --cdpport <port> or ARSHU_CDP_PORT=<port>.";


    /// <summary>The error when ARSHU_CDP_PORT names no port.</summary>
    internal static string CdpPortBadError(string text) => $"Error: the DevTools port '{text}' (--cdpport or ARSHU_CDP_PORT) is not a port: a whole number from 1024 to 65535.";

    /// <summary>The port a text names: ASCII digits only (no sign, no space), a whole number from 1024 to 65535.</summary>
    internal static int? CdpPortParse(string text)
    {
        if (text.Length == 0) return null;
        foreach (char c in text) if (c < '0' || c > '9') return null;
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port is >= 1024 and <= 65535 ? port : null;
    }

    /// <summary>Why the variable names no port.</summary>
    internal abstract record CdpPortError
    {
        /// <summary>The variable is not set.</summary>
        internal sealed record Missing() : CdpPortError;

        /// <summary>The variable names no port.</summary>
        internal sealed record Bad(string Text) : CdpPortError;
    }

    /// <summary>The text main prints for an error.</summary>
    internal static string CdpPortErrorMessage(CdpPortError error) => error switch
    {
        CdpPortError.Bad bad => CdpPortBadError(bad.Text),
        _ => CdpPortMissingError,
    };

    /// <summary>The port the variable's value names, or why it names none.</summary>
    internal static (int Port, CdpPortError? Error) CdpPortOfEnv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return (0, new CdpPortError.Missing());
        return CdpPortParse(value) is int port ? (port, null) : (0, new CdpPortError.Bad(value));
    }

    /// <summary>The value of `--cdpport` in a command line (the program excluded), the first one; null when the option is absent or is the last argument (the tool's own parser refuses that).</summary>
    internal static string? CdpPortArg(IReadOnlyList<string> args)
    {
        for (int i = 0; i + 1 < args.Count; i++)
            if (args[i] == "--cdpport") return args[i + 1];
        return null;
    }

    /// <summary>The port the command line and the environment name: `--cdpport` wins over ARSHU_CDP_PORT.</summary>
    internal static (int Port, CdpPortError? Error) CdpPortOfSources(IReadOnlyList<string> args, string? value) => CdpPortOfEnv(CdpPortArg(args) ?? value);

    /// <summary>The arguments of this process after the program.</summary>
    internal static string[] ProcessArguments() => Environment.GetCommandLineArgs().Skip(1).ToArray();

    /// <summary>The port the tool runs on when the variable is wrong: only so the program still has a number to hold; main stops before using it.</summary>
    internal const int CdpPortStandby = 0;

    /// <summary>The port this process runs on when ARSHU_CDP_PORT is read: the one it names, else a free one, else <see cref="CdpPortStandby"/> (a wrong value or no free port: main prints the error and stops).</summary>
    internal static int CdpPortReadEnv()
    {
        return CdpPortNamed(CdpPortOfSources(ProcessArguments(), Environment.GetEnvironmentVariable("ARSHU_CDP_PORT"))) ?? CdpPortOfFree(FreePort().Port);
    }

    /// <summary>The port the sources settle without looking for a free one: the one they name, the standby for a wrong value; null when they name no port.</summary>
    internal static int? CdpPortNamed((int Port, CdpPortError? Error) sources) => sources.Error switch
    {
        null => sources.Port,
        CdpPortError.Missing => null,
        _ => CdpPortStandby,
    };

    /// <summary>The port a free-port search gave: the standby when it found none (0).</summary>
    internal static int CdpPortOfFree(int free) => free == 0 ? CdpPortStandby : free;

    private static readonly int Port = CdpPortReadEnv();

    /// <summary>The DevTools port of this process.</summary>
    internal static int CdpPort() => Port;

    /// <summary>The error main prints, from what the sources name and the port the process holds: null when a port is named; the wrong value's error for a value that is
    /// no port; the missing error for a variable that is not set while the process holds the standby (lean4 cdpPortProblemOf).</summary>
    internal static string? CdpPortProblemOf((int Port, CdpPortError? Error) sources, int port) => sources.Error switch
    {
        null => null,
        CdpPortError.Missing => port == CdpPortStandby ? CdpPortErrorMessage(sources.Error) : null,
        { } error => CdpPortErrorMessage(error),
    };

    /// <summary>The error main prints before it exits with 1, null when the port is named or a free one was taken. The missing-variable error also says why no free port was found.</summary>
    internal static string? CdpPortProblem()
    {
        string? problem = CdpPortProblemOf(CdpPortOfSources(ProcessArguments(), Environment.GetEnvironmentVariable("ARSHU_CDP_PORT")), Port);
        return problem == CdpPortMissingError ? $"{CdpPortMissingError} ({FreePort().Error ?? "the system gave port 0"})" : problem;
    }
}

/// <summary>
/// The body of a GET to 127.0.0.1, the csharp twin of lean4/ArshuCore/ArshuCore/HttpGetNative.lean (the C is lean4/ArshuCore/native/http_get.c):
/// the launchers read the browser's tab list with it (DevTools /json/list) and close tabs (/json/close/&lt;id&gt;); the PUT is HttpPutNative.cs. The csharp side uses the framework's
/// own HttpClient, so this file declares no P/Invoke. A core file for `#:include ../ArshuCore/HttpGetNative.cs`: no Main; a tool says `using static HttpGetNative;`.
/// </summary>
static class HttpGetNative
{
    /// <summary>The body of a GET of 127.0.0.1:`port``path`; "" when it does not answer within `timeoutMs` (lean4 `getText`).</summary>
    internal static string GetText(int port, string path, int timeoutMs)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(timeoutMs) };
            return http.GetStringAsync($"http://127.0.0.1:{port}{path}").Result;
        }
        catch (AggregateException) { return ""; }
        catch (HttpRequestException) { return ""; }
    }
}

/// <summary>
/// The body of a PUT with no body to 127.0.0.1, the csharp twin of lean4/ArshuCore/ArshuCore/HttpPutNative.lean (the C is lean4/ArshuCore/native/http_get.c):
/// the Launcher Web opens a tab of its headless browser with it (DevTools /json/new?&lt;url&gt;: a GET is refused there, and a second browser on the
/// profile does not hand the address over). The csharp side uses the framework's own HttpClient, so this file declares no P/Invoke. A core file for
/// `#:include ../ArshuCore/HttpPutNative.cs`: no Main; a tool says `using static HttpPutNative;`.
/// </summary>
static class HttpPutNative
{
    /// <summary>The body of a PUT with no body to 127.0.0.1:`port``path`; "" when it does not answer within `timeoutMs` (lean4 `putText`).</summary>
    internal static string PutText(int port, string path, int timeoutMs)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(timeoutMs) };
            using var reply = http.PutAsync($"http://127.0.0.1:{port}{path}", new ByteArrayContent(Array.Empty<byte>())).Result;
            return reply.Content.ReadAsStringAsync().Result;
        }
        catch (AggregateException) { return ""; }
        catch (HttpRequestException) { return ""; }
    }
}

/// <summary>
/// ArshuCore.StatusPage, the csharp side of lean4/ArshuCore/ArshuCore/StatusPageAST.lean: a launcher's --status-page writes the first page of the open
/// session again and opens it in a new tab of the session's browser through its DevTools port (`PUT /json/new?&lt;url&gt;`: a headless browser takes no
/// second command line, and DevTools refuses /json/new on a GET), then closes the page's older tabs. Shared by the Launcher and the Launcher Web
/// (owner 2026-12-15: one way for both). A core file for `#:include ../ArshuCore/StatusPageAST.cs`: no Main; a tool says `using static StatusPageAST;`.
/// </summary>
static class StatusPageAST
{
    /// <summary>The two upper-case hex digits of a byte (lean4 hex2Upper).</summary>
    internal static string Hex2Upper(int n) => (n % 256).ToString("X2");

    /// <summary>new Uri(path).AbsoluteUri for a rooted file path: file:/// and the path with / for \ on Windows; a control character, space, " # % &lt; &gt; ? \ ^ ` { | } and every non-ASCII character as its UTF-8 bytes in %XX (a %XX in the path is escaped, never decoded) (lean4 fileUri).</summary>
    internal static string FileUri(string path)
    {
        string slashed = OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;
        var encoded = new StringBuilder();
        foreach (var rune in slashed.EnumerateRunes())
        {
            if (rune.Value <= 0x20 || rune.Value >= 0x7F || "\"#%<>?\\^`{|}".Contains((char)rune.Value))
                foreach (byte b in Encoding.UTF8.GetBytes(rune.ToString())) encoded.Append('%').Append(Hex2Upper(b));
            else encoded.Append((char)rune.Value);
        }
        return (OperatingSystem.IsWindows() ? "file:///" : "file://") + encoded;
    }

    /// <summary>The DevTools port of a session.json (its `cdp`, http://127.0.0.1:&lt;port&gt;); null when it names none (lean4 statusPageCdpPort).</summary>
    internal static int? StatusPageCdpPort(string text)
    {
        // The text is JSON here: ShowStatusPage has asked the tool's unreadable check first, which reports a text that is not.
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = int.MaxValue });
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("cdp", out var cdp) || cdp.ValueKind != JsonValueKind.String) return null;
        return CdpPortParse(cdp.GetString()!.Split(':')[^1]);
    }

    /// <summary>The harness a session.json names; "" when it names none (lean4 statusPageHarness).</summary>
    internal static string StatusPageHarness(string text)
    {
        // The text is JSON here, as in StatusPageCdpPort.
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = int.MaxValue });
        return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("harness", out var harness) && harness.ValueKind == JsonValueKind.String
            ? harness.GetString()! : "";
    }

    /// <summary>A string member of a DevTools target: null when it is not an object or has none of that kind (lean4 statusPageMember).</summary>
    internal static string? StatusPageMember(JsonElement target, string name) =>
        target.ValueKind == JsonValueKind.Object && target.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>The id of a DevTools target when it is a page showing `uri` (lean4 statusPageTabId).</summary>
    internal static string? StatusPageTabId(JsonElement target, string uri) =>
        StatusPageMember(target, "type") == "page" && StatusPageMember(target, "url") == uri ? StatusPageMember(target, "id") : null;

    /// <summary>The ids of the tabs of a DevTools target list (/json/list) that show the page at `uri`: the first page's older tabs (lean4
    /// statusPageTabs).</summary>
    internal static List<string> StatusPageTabs(string targets, string uri)
    {
        // "" is the answer of a browser that did not answer (HttpGetNative.GetText); DevTools answers JSON otherwise.
        if (targets.Length == 0) return new();
        using var doc = JsonDocument.Parse(targets, new JsonDocumentOptions { MaxDepth = int.MaxValue });
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new();
        return doc.RootElement.EnumerateArray().Select(t => StatusPageTabId(t, uri)).OfType<string>().ToList();
    }

    /// <summary>The tabs of the session's browser that show the page at `uri` now; none when the port does not answer (lean4 statusPageTabsNow).</summary>
    internal static List<string> StatusPageTabsNow(int port, string uri) => StatusPageTabs(GetText(port, "/json/list", 2000), uri);

    /// <summary>Whether a tab other than `old` shows the page, asked `tries` times 200 ms apart (lean4 statusPageNewTab).</summary>
    internal static bool StatusPageNewTab(int port, string uri, List<string> old, int tries)
    {
        if (tries == 0) return false;
        if (StatusPageTabsNow(port, uri).Any(id => !old.Contains(id))) return true;
        Thread.Sleep(200);
        return StatusPageNewTab(port, uri, old, tries - 1);
    }

    /// <summary>Waits (at most 3 s) until a tab other than `old` shows the page, then closes the old ones, so the page has one tab: the new one.
    /// The old tabs stay when no new tab shows up (closing the last tab would close the window). Whether they were closed (lean4
    /// statusPageCloseOld).</summary>
    internal static bool StatusPageCloseOld(int port, string uri, List<string> old)
    {
        if (old.Count == 0) return false;
        if (!StatusPageNewTab(port, uri, old, 15)) return false;
        old.ForEach(id => GetText(port, $"/json/close/{id}", 2000));
        return true;
    }

    /// <summary>The DevTools request that opens `uri` in a new tab, a PUT: the headless browser takes no second command line (its profile is in use,
    /// so a second browser started on it exits), and DevTools refuses /json/new on a GET (lean4 statusPageNewPath).</summary>
    internal static string StatusPageNewPath(string uri) => $"/json/new?{uri}";

    /// <summary>The name a launcher's messages give its own session ("&lt;name&gt; session"): the tool behind `tag`. A tag that is no launcher's is said
    /// as it is (lean4 statusPageToolName).</summary>
    internal static string StatusPageToolName(string tag) =>
        tag == "arshu-launcher" ? "Arshu Launcher" : tag == "arshu-launcher-web" ? "Arshu Launcher Web" : tag;

    /// <summary>What --status-page says once the page is open: the file, and that its older tab is closed when it was. `tag` is the tool's
    /// (arshu-launcher, arshu-launcher-web) (lean4 statusPageOpenedLine).</summary>
    internal static string StatusPageOpenedLine(string tag, bool closed, string pageFile) =>
        $"[{tag}] the first page is open in a new tab{(closed ? " (its older tab is closed)" : "")}: {pageFile}";

    /// <summary>
    /// --status-page: writes the first page of the open session again, with the skills as they are now, and opens it in a new tab of the session's
    /// browser through its DevTools port; the page shows the new tab. Opens no session. The tool gives its tag, the session.json it found (null when no
    /// session is open in this folder), why that file cannot be read (from its path and text; null when it can), the first page for a session whose
    /// desk.html is gone (from the session's text) and how it adds the skills to a page (the page and the session's folder) (lean4 showStatusPage).
    /// </summary>
    internal static int ShowStatusPage(string tag, string? sessionFile, Func<string, string, string?> unreadable, Func<string, string> freshPage,
        Func<string, string, string> withSkills)
    {
        if (sessionFile == null)
        {
            Console.WriteLine($"Error: --status-page: no {StatusPageToolName(tag)} session is open in this folder (no .arshu/{tag}/session.json); open one first.");
            return 1;
        }
        string sessionText = File.ReadAllText(sessionFile);
        // A session file that is no JSON is said as such (the parses below then read JSON).
        if (unreadable(sessionFile, sessionText) is { } problem)
        {
            Console.WriteLine($"Error: --status-page: {problem}; open the session again.");
            return 1;
        }
        if (StatusPageCdpPort(sessionText) is not int port)
        {
            Console.WriteLine($"Error: --status-page: the session in {sessionFile} has no browser (--no-browser), so there is no first page to show.");
            return 1;
        }
        if (GetText(port, "/json/version", 2000).Length == 0)
        {
            Console.WriteLine($"Error: --status-page: the browser of the session in {sessionFile} is not running; open the session again.");
            return 1;
        }
        string dir = DirectoryName(sessionFile);
        string pageFile = Combine(dir, "desk.html");
        string page = File.Exists(pageFile) ? File.ReadAllText(pageFile) : freshPage(sessionText);
        File.WriteAllText(pageFile, withSkills(page, dir), new UTF8Encoding(false));
        string uri = FileUri(pageFile);
        List<string> old = StatusPageTabsNow(port, uri);
        if (PutText(port, StatusPageNewPath(uri), 2000).Length == 0)
        {
            Console.WriteLine($"Error: --status-page: the browser on 127.0.0.1:{port} did not open a new tab.");
            return 1;
        }
        bool closed = StatusPageCloseOld(port, uri, old);
        Console.WriteLine(StatusPageOpenedLine(tag, closed, pageFile));
        return 0;
    }
}

/// <summary>
/// ArshuCore.LaunchWatch, the csharp side of lean4/ArshuCore/ArshuCore/LaunchWatchAST.lean: a launcher's --watch-page (PLAN_SKILLS_DOWNLOAD slice 7,
/// owner 2026-12-15). The launcher only launches and exits, so the first page's Install and Uninstall are answered by this mode, which the session's
/// skill (arshu-launcher, arshu-launcher-web) starts as a background task of the harness. It reads the session of the working folder (its
/// session.json: the DevTools port), answers the page's requests with SkillDownloadIO's loop in the foreground, prints what the answers print, and
/// ends when the session's browser no longer answers on its DevTools port. One design for every launcher, desktop and web, published and AST
/// (owner 2026-12-15). A core file for `#:include ../ArshuCore/LaunchWatchAST.cs`: no Main; a tool says `using static LaunchWatchAST;`.
/// </summary>
static class LaunchWatchAST
{
    // Page commands inherit the session file. Use only its numbered directory name in this workspace.
    internal static string WebFolderName(string name) => NumberedFolderName(name, Environment.GetEnvironmentVariable("ARSHU_WEB_SESSION") ?? "");

    /// <summary>The folder a page command keeps its session files in, from the session file it inherited ("" when unset): the web launcher's tag takes
    /// that file's folder name when it is the tag with a number, else the name itself (lean4 numberedFolderName).</summary>
    internal static string NumberedFolderName(string name, string file)
    {
        if (name != "arshu-launcher-web" || file.Length == 0) return name;
        var dir = Path.GetFileName(Path.GetDirectoryName(file));
        return dir != null && dir.StartsWith(name + "-", StringComparison.Ordinal) && dir.Length > name.Length + 1
            && dir.AsSpan(name.Length + 1).IndexOfAnyExceptInRange('0', '9') < 0 ? dir : name;
    }

    /// <summary>The session folder of the web launcher's slot `index` (from 0): the tag for the first, the tag with its number from 2 on (lean4 webSessionName).</summary>
    internal static string WebSessionName(int index) => index == 0 ? "arshu-launcher-web" : $"arshu-launcher-web-{index + 1}";

    // Protect startup before session.json exists. A record also protects older launchers without a lease.
    internal static FileStream ReserveWebSession(string root)
    {
        for (int index = 0; index < 65535; index++)
        {
            string dir = Path.Combine(root, ".arshu", WebSessionName(index));
            string file = Path.Combine(dir, "session.json");
            Directory.CreateDirectory(dir);
            FileStream? lease = null;
            try
            {
                lease = File.Open(Path.Combine(dir, "launcher.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    OperatingSystem.IsWindows() ? FileShare.ReadWrite : FileShare.None);
                if (OperatingSystem.IsWindows()) lease.Lock(0, 1);
            }
            catch (IOException e) when (OperatingSystem.IsWindows() ? (e.HResult & 0xffff) is 32 or 33 : (e.HResult & 0xffff) is 11 or 35)
            {
                lease?.Dispose();
                continue;
            }
            if (File.Exists(file))
            {
                lease.Dispose();
                continue;
            }
            Environment.SetEnvironmentVariable("ARSHU_WEB_SESSION", file);
            return lease;
        }
        throw new IOException("No available web session folder");
    }

    /// <summary>Why the watch cannot start in a folder with no session: the session file it looked for (lean4 watchPageNoSession).</summary>
    internal static string WatchPageNoSession(string tag) =>
        $"Error: --watch-page: no {StatusPageToolName(tag)} session is open in this folder (no .arshu/{tag}/session.json); open one first.";

    /// <summary>Why the watch cannot start for a session that has no browser, or whose browser does not answer: there is no page to watch (lean4 watchPageNoBrowser).</summary>
    internal static string WatchPageNoBrowser(string sessionFile, bool hasPort) =>
        hasPort ? $"Error: --watch-page: the browser of the session in {sessionFile} is not running; open the session again."
        : $"Error: --watch-page: the session in {sessionFile} has no browser (--no-browser), so there is no first page to watch.";

    /// <summary>The one line the watch prints when it starts: the harness's background task reads it once (lean4 watchPageReady).</summary>
    internal static string WatchPageReady(string tag, string pageFile, int port) =>
        $"[{tag}] watching the first page {pageFile} (DevTools 127.0.0.1:{port}); it ends when the session's browser closes.";

    /// <summary>The line the watch prints when another watcher already holds the session folder (lean4 watchPageTaken).</summary>
    internal static string WatchPageTaken(string tag) => $"[{tag}] the first page is already watched.";

    /// <summary>The line the watch prints when the session's browser has closed (lean4 watchPageEnded).</summary>
    internal static string WatchPageEnded(string tag) => $"[{tag}] the session's browser closed: the first page is no longer watched.";

    /// <summary>Whether the browser answers on its DevTools port (lean4 watchPageAlive).</summary>
    internal static bool WatchPageAlive(int port) => GetText(port, "/json/version", 2000).Length != 0;

    /// <summary>Waits while the browser answers, looking once a second (at most `fuel` times) (lean4 watchPageWhileAlive).</summary>
    internal static void WatchPageWhileAlive(int port, long fuel)
    {
        for (long left = fuel; left > 0; left--)
        {
            if (!WatchPageAlive(port)) return;
            Thread.Sleep(1000);
        }
    }

    /// <summary>--watch-page: answers the first page of the session in `sessionFile` until its browser closes. `remote` and `builtIn` are the catalog
    /// addresses, `carried` the tool's embedded and folder skills (never removed), `facts` what a request mail carries and `withSkills` how the
    /// tool puts its skills on a page (the page and the session's folder). What the answers print goes to this console: the harness's task (lean4 watchPage).</summary>
    internal static int WatchPage(string tag, string remote, string builtIn, string skillsFolder, string workspaceDir, string? sessionFile,
        IReadOnlyList<string> carried, IReadOnlyList<(string Name, string Value)> facts, Func<string, string, string> withSkills,
        Func<(string Remote, SkillCatalogAST.SkillCatalog.PageSources Sources)>? placeNow = null, Func<SkillCatalogAST.SkillCatalog.PageRequest, string>? source = null)
    {
        if (sessionFile == null)
        {
            Console.WriteLine(WatchPageNoSession(tag));
            return 1;
        }
        if (StatusPageCdpPort(File.ReadAllText(sessionFile)) is not int port)
        {
            Console.WriteLine(WatchPageNoBrowser(sessionFile, false));
            return 1;
        }
        if (!WatchPageAlive(port))
        {
            Console.WriteLine(WatchPageNoBrowser(sessionFile, true));
            return 1;
        }
        string deskDir = DirectoryName(sessionFile);
        // One watcher a session folder: the launcher starts one, and the session's skill may start another.
        FileStream only;
        try { only = new FileStream(Combine(deskDir, "watch.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException)
        {
            Console.WriteLine(WatchPageTaken(tag));
            return 0;
        }
        using var held = only;
        // Started by the launcher it has a console of its own, which Load leaves: what it prints goes to a log.
        if (!Console.IsOutputRedirected) Console.SetOut(new StreamWriter(Combine(deskDir, "watch.log")) { AutoFlush = true });
        string pageFile = Combine(deskDir, "desk.html");
        Console.WriteLine(WatchPageReady(tag, pageFile, port));
        Console.Out.Flush();
        Action<string> print = text =>
        {
            Console.Write(text);
            Console.Out.Flush();
        };
        var baseHost = new SkillDownloadIO.PageHost(new SkillCatalogIO.CatalogPlace(tag, remote, builtIn, deskDir, skillsFolder), workspaceDir, carried, facts);
        var host = baseHost with { ShareAsk = request => SkillZipIO.PageAsk(baseHost, request), ShareDo = request => SkillZipIO.PageDo(baseHost, request),
            Load = name => LaunchLoadAST.LoadSkill(workspaceDir, skillsFolder, deskDir, sessionFile, name), Source = source,
            PlaceNow = placeNow == null ? null : () =>
            {
                var (current, sources) = placeNow();
                return new SkillCatalogIO.CatalogPlace(tag, current, builtIn, deskDir, skillsFolder, sources);
            } };
        var serving = SkillDownloadIO.PageServe(host, pageFile, FileUri(pageFile),
            () => GetText(port, "/json/list", 2000), () => withSkills(File.ReadAllText(pageFile), deskDir), print);
        // 100000000 looks, a second apart: more than three years.
        try { WatchPageWhileAlive(port, 100000000); }
        finally { SkillDownloadIO.PageStop(serving); }
        Console.WriteLine(WatchPageEnded(tag));
        return 0;
    }
}

/// <summary>
/// The Load button of the first page (owner 2026-12-29). The launcher notes a process of the session's terminal in `console.pid` beside
/// session.json and starts the page's watcher; a click types the harness's load command into that console without Enter, so the user sends it.
/// Windows only; anywhere else, and without the note, the page says what to tell the assistant (lean4 ArshuCore.LaunchLoad).
/// </summary>
static class LaunchLoadAST
{
    internal static string LoadConsoleFile(string deskDir) => Combine(deskDir, "console.pid");

    internal static string? LoadSkillPrefix(string harness) => harness == "claude" ? "/" : harness == "codex" ? "$" : harness == "pi" ? "/skill:" : null;

    internal static string LoadHarnessFolder(string harness) => harness == "claude" ? ".claude" : ".agents";

    /// <summary>What is typed: the harness's command for a skill in its skills folder, else the instruction to read the SKILL.md of the launcher's
    /// skills folder, else the words that ask the assistant (lean4 loadPrompt).</summary>
    internal static string LoadPrompt(string harness, string name, bool inHarness, string? skillFile) =>
        LoadSkillPrefix(harness) is { } command && inHarness ? command + name
        : skillFile != null ? $"Read the Arshu skill {skillFile} and follow it."
        : $"load {name}";

    internal static string LoadTellText(string name) => $"Tell the assistant: load {name}";

    internal static string LoadTypedText(string prompt) => $"Typed into your terminal: {prompt} - press Enter there to load it.";

    /// <summary>The SKILL.md of the launcher's skills folder, when it is there (lean4 loadFoundFile).</summary>
    internal static string? LoadFoundFile(string file, bool found) => found ? file : null;

    /// <summary>What the page says after the typing: the typed command, or the system's error with what to tell the assistant (lean4 loadOutcomeText).</summary>
    internal static string LoadOutcomeText(string name, string prompt, uint error) =>
        error == 0 ? LoadTypedText(prompt) : $"Could not type into the terminal (error {error}). {LoadTellText(name)}";

    /// <summary>A click of Load: types the skill's load command into the noted console and says what happened (lean4 loadSkill).</summary>
    internal static string LoadSkill(string workspaceDir, string skillsFolder, string deskDir, string sessionFile, string name)
    {
        if (!OperatingSystem.IsWindows()) return LoadTellText(name);
        string note = LoadConsoleFile(deskDir);
        if (!File.Exists(note) || !uint.TryParse(File.ReadAllText(note).Trim(), out uint pid)) return LoadTellText(name);
        string harness = StatusPageHarness(File.ReadAllText(sessionFile));
        bool inHarness = File.Exists(CombineAll(new[] { workspaceDir, LoadHarnessFolder(harness), "skills", name, "SKILL.md" }));
        string file = CombineAll(new[] { skillsFolder, name, "SKILL.md" });
        string prompt = LoadPrompt(harness, name, inHarness, LoadFoundFile(file, File.Exists(file)));
        uint error = TypeIntoConsole(pid, prompt);
        return LoadOutcomeText(name, prompt, error);
    }

    /// <summary>The process of the harness this launcher runs inside: the nearest in the chain that carries a harness's name (node: pi).</summary>
    internal static int? LoadHarnessProcess(IReadOnlyList<(int Pid, string Name)> chain)
    {
        foreach (var (pid, name) in chain)
            if (name is "claude" or "codex" or "pi" or "node") return pid;
        return null;
    }

    /// <summary>Notes the terminal's process for the Load button; none: the note of an earlier session is removed (lean4 loadNoteConsole).</summary>
    internal static void LoadNoteConsole(string deskDir, int? pid)
    {
        string note = LoadConsoleFile(deskDir);
        if (pid is int process) File.WriteAllText(note, process.ToString(System.Globalization.CultureInfo.InvariantCulture));
        else File.Delete(note);
    }

    /// <summary>Whether this program has --watch-page: only a launcher does, so a test host that opens a session starts nothing (lean4 loadHasWatcher).</summary>
    internal static bool LoadHasWatcher(string appName) => appName.StartsWith("runArshuLauncher", StringComparison.Ordinal);

    /// <summary>Starts this program's --watch-page on its own, hidden, so the first page's buttons are answered while the browser is open. It
    /// inherits no handle of this console. Windows only (lean4 loadStartWatcher).</summary>
    internal static void LoadStartWatcher(string workspaceDir)
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not string program) return;
        if (!LoadHasWatcher(Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]))) return;
        var start = new ProcessStartInfo(program) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = workspaceDir };
        if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        start.ArgumentList.Add("--watch-page");
        try { Process.Start(start)?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { Console.WriteLine($"[arshu-launcher] the first page's watcher did not start: {e.Message}"); }
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct KeyRecord
    {
        [FieldOffset(0)] internal ushort EventType;
        [FieldOffset(4)] internal int KeyDown;
        [FieldOffset(8)] internal ushort RepeatCount;
        [FieldOffset(10)] internal ushort VirtualKey;
        [FieldOffset(12)] internal ushort ScanCode;
        [FieldOffset(14)] internal ushort UnicodeChar;
        [FieldOffset(16)] internal uint ControlKeys;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteConsoleInputW(IntPtr input, KeyRecord[] records, uint count, out uint written);

    /// <summary>WriteConsoleInputW.</summary>
    internal delegate bool ConsoleInput(IntPtr input, KeyRecord[] records, uint count, out uint written);

    /// <summary>The kernel32 calls TypeIntoConsole makes, so that the tests drive it with answers of their own on every system.</summary>
    internal sealed record ConsoleCalls
    {
        public required Func<bool> Free { get; init; }
        public required Func<uint, bool> AttachTo { get; init; }
        public required Func<string, uint, uint, IntPtr, uint, uint, IntPtr, IntPtr> Open { get; init; }
        public required ConsoleInput Write { get; init; }
        public required Func<IntPtr, bool> Close { get; init; }
    }

    /// <summary>Types the text, without Enter, into the input of the console the process is attached to; this process leaves its own console for
    /// the moment and no window is focused or moved. 0, else the system's error code (lean4 typeIntoConsole).</summary>
    private static uint TypeIntoConsole(uint pid, string text) => TypeIntoConsoleOn(new ConsoleCalls
    {
        Free = FreeConsole, AttachTo = AttachConsole, Open = CreateFileW, Write = WriteConsoleInputW, Close = CloseHandle,
    }, pid, text);

    /// <summary>TypeIntoConsole through the given calls.</summary>
    internal static uint TypeIntoConsoleOn(ConsoleCalls calls, uint pid, string text)
    {
        calls.Free();
        if (!calls.AttachTo(pid)) return (uint)Marshal.GetLastWin32Error();
        uint error = 0;
        IntPtr input = calls.Open("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (input == -1) error = (uint)Marshal.GetLastWin32Error();
        else
        {
            var records = new KeyRecord[text.Length * 2];
            for (int i = 0; i < records.Length; i++)
                records[i] = new KeyRecord { EventType = 1, KeyDown = i % 2 == 0 ? 1 : 0, RepeatCount = 1, UnicodeChar = text[i / 2] };
            if (!calls.Write(input, records, (uint)records.Length, out _)) error = (uint)Marshal.GetLastWin32Error();
            calls.Close(input);
        }
        calls.Free();
        return error;
    }
}

/// <summary>
/// ArshuCostAST: ArshuCostAST.cs (tested and published, left unchanged) restructured as the shape a lean4 port proves:
/// the parsing of the command line, of the transcripts, the store and the ledger, the pricing, the merge, the grouping
/// and every rendering are functions of their input alone (a transcript arrives as its lines, a folder test as a
/// predicate), and the effects (reading the files, the store write, the ccusage process, the watcher, the console) sit
/// around them in Run, CollectAndMerge, ReadLive and Watch. The same command line, output and files as ArshuCostAST.cs.
///
/// The cost reader of the Arshu tools. It lists every harness session (Claude Code, codex, pi) whose working folder is
/// the given folder, whoever started it, one row per (session, model), newest first, with a TOTAL row, as a markdown
/// table (or --json). The history lives in the folder itself, in &lt;folder&gt;/.arshu-cost/: launches.jsonl (written by
/// the launcher and session tools) and usage.jsonl (written by this reader). Every run snapshots: it reads the live
/// transcripts, merges them into usage.jsonl and prints the table from the merged data, so a trimmed or lost transcript
/// never lowers a number already stored (a session cut by an Attach window is the one exception: the other folder's share
/// is taken out on purpose). --no-snapshot merges in memory and writes nothing.
///
/// Repository-independent single file; needs .NET 10+ only. Claude and codex costs come from the built-in price table; --updatecost
/// runs ccusage (pinned, needs Node) to price them with its numbers instead.
/// pi records its own cost. See ArshuCostAST.md.
///
/// A codex token_count whose cumulative counters went down is skipped, named on stderr (file:line and why) and counted in a line
/// (or "skippedRecords" with --json) under the report; its tokens are not counted and the exit status is 2 instead of 0.
/// --strict refuses instead: the first such record ends the run with exit 1 and no report.
///
/// Usage: dotnet run csharp/ArshuCost/ArshuCostAST.cs -- [--folder &lt;path&gt;] [--harness claude,codex,pi] [--json] [--no-snapshot]
///        [--updatecost] [--groups] [--strict] | --watch --harness &lt;one&gt; [--interval-minutes 5] [--idle-minutes 10]
/// </summary>
class ArshuCostAST
{
    private const string CcusagePinned = "20.0.17";
    private const string StoreFolder = ".arshu-cost";
    private const string UsageFile = "usage.jsonl";
    private const string LaunchesFile = "launches.jsonl";
    internal const string DefaultGroup = "Default";
    private const string NoModel = "-";
    private const string UsageLine = "--folder <path> --harness claude,codex,pi --json --no-snapshot --updatecost --groups --strict | --watch --harness <one> --interval-minutes 5 --idle-minutes 10";
    internal static readonly string[] Harnesses = { "claude", "codex", "pi" };
    internal static readonly TimeSpan MatchWindow = TimeSpan.FromSeconds(120);
    /// <summary>The ledger kind of a line written by a tool run inside a harness that was already running: it names the group of that harness's session.</summary>
    internal const string AttachKind = "Attach";

    /// <summary>Why the reader refuses (lean4 CostError): one record per constructor, in the order of the lean4 inductive. Message is
    /// the text the tool prints for it; ToException is the refusal as the exception the reader's shell (Launch) and its callers see.</summary>
    internal abstract record CostError
    {
        internal sealed record Minutes(string Name, string Setting) : CostError;

        internal sealed record NeedsValue(string Option) : CostError;

        internal sealed record WatchHarness : CostError;

        internal sealed record WatchTable : CostError;

        internal sealed record UnknownArgument(string Argument) : CostError;

        internal sealed record UnknownHarness(string Name) : CostError;

        internal sealed record MalformedRecord(string Path, int Line, string Why) : CostError;

        internal sealed record NotObject(string Path, int Line) : CostError;

        internal sealed record NoTimestamps(string File, string Id) : CostError;

        internal sealed record CcusageNoJson(string Tool) : CostError;

        internal sealed record NotTimestamp(string File, int Line, string Stamp) : CostError;

        internal sealed record RolloutName(string File) : CostError;

        internal sealed record NotInteger(string File, int Line, string[] Path) : CostError;

        internal sealed record MissingString(string File, int Line, string[] Path) : CostError;

        internal sealed record MissingNumber(string File, int Line, string[] Path) : CostError;

        internal sealed record CcusageNotJson(string Why) : CostError;

        internal sealed record CcusageNoSessions : CostError;

        internal sealed record ClaudeNoId : CostError;

        internal sealed record ClaudeNoBreakdowns(string Id) : CostError;

        internal sealed record BreakdownNoModel(string Id) : CostError;

        internal sealed record BreakdownNoCost(string Id) : CostError;

        internal sealed record ClaudeNoCost(string Id, string Model) : CostError;

        internal sealed record CodexNoFile : CostError;

        internal sealed record CodexNoCostUSD(string File) : CostError;

        internal sealed record CodexNoCost(string Id) : CostError;

        internal sealed record FirstNotMeta(string File, int Line) : CostError;

        internal sealed record TokenBeforeModel(string File, int Line) : CostError;

        internal sealed record CountersDown(string File, int Line) : CostError;

        internal sealed record FirstNotHeader(string File, int Line) : CostError;

        internal sealed record NoUsage(string File, int Line) : CostError;

        internal sealed record NoCostTotal(string File, int Line) : CostError;

        internal sealed record StoreFolderMismatch(string Path, int Line, string RecordFolder, string Folder) : CostError;

        internal sealed record StoreUnknownHarness(string Path, int Line, string Harness) : CostError;

        internal sealed record StoreNoCost(string Path, int Line) : CostError;

        internal sealed record LaunchKind(string Path, int Line, string Kind) : CostError;
    }

    /// <summary>The text the tool prints for the refusal (lean4 CostError.message, a match over the constructors).</summary>
    internal static string Message(CostError error) => error switch
    {
        CostError.Minutes(var name, var setting) => $"{name} needs a positive number of minutes, not {setting}",
        CostError.NeedsValue(var option) => $"{option} needs a value",
        CostError.WatchHarness => "--watch needs exactly one --harness",
        CostError.WatchTable => "--watch snapshots and prints no table: it takes none of --no-snapshot, --json and --updatecost",
        CostError.UnknownArgument(var argument) => $"unknown argument {argument}; usage: {UsageLine}",
        CostError.UnknownHarness(var name) => $"unknown harness {name}; use claude, codex or pi",
        CostError.MalformedRecord(var path, var line, var why) => $"{path}:{line}: malformed JSON record ({why})",
        CostError.NotObject(var path, var line) => $"{path}:{line}: record is not a JSON object",
        CostError.NoTimestamps(var file, var id) => $"{file}: session {id} has no timestamps",
        CostError.CcusageNoJson(var tool) => $"ccusage {tool} session printed no JSON",
        CostError.NotTimestamp(var file, var line, var stamp) => $"{file}:{line}: \"{stamp}\" is not a timestamp",
        CostError.RolloutName(var file) => $"{file}: the file name does not end in the rollout uuid",
        CostError.NotInteger(var file, var line, var path) => $"{file}:{line}: \"{string.Join('.', path)}\" is not an integer",
        CostError.MissingString(var file, var line, var path) => $"{file}:{line}: missing string \"{string.Join('.', path)}\"",
        CostError.MissingNumber(var file, var line, var path) => $"{file}:{line}: missing number \"{string.Join('.', path)}\"",
        CostError.CcusageNotJson(var why) => $"ccusage output is not JSON: {why}",
        CostError.CcusageNoSessions => "ccusage output has no \"sessions\" array",
        CostError.ClaudeNoId => "ccusage claude session without sessionId",
        CostError.ClaudeNoBreakdowns(var id) => $"ccusage claude session {id} has no modelBreakdowns",
        CostError.BreakdownNoModel(var id) => $"ccusage session {id}: breakdown without modelName",
        CostError.BreakdownNoCost(var id) => $"ccusage session {id}: breakdown without cost",
        CostError.ClaudeNoCost(var id, var model) => $"ccusage reports no cost for claude session {id}, model {model}",
        CostError.CodexNoFile => "ccusage codex session without sessionFile",
        CostError.CodexNoCostUSD(var file) => $"ccusage codex session {file} has no costUSD",
        CostError.CodexNoCost(var id) => $"ccusage reports no cost for codex session {id}",
        CostError.FirstNotMeta(var file, var line) => $"{file}:{line}: the first record is not session_meta",
        CostError.TokenBeforeModel(var file, var line) => $"{file}:{line}: token_count before any turn_context model",
        CostError.CountersDown(var file, var line) => $"{file}:{line}: the cumulative token counters went down",
        CostError.FirstNotHeader(var file, var line) => $"{file}:{line}: the first record is not the session header",
        CostError.NoUsage(var file, var line) => $"{file}:{line}: assistant message without usage",
        CostError.NoCostTotal(var file, var line) => $"{file}:{line}: usage without cost.total",
        CostError.StoreFolderMismatch(var path, var line, var recordFolder, var folder) => $"{path}:{line}: record is for folder {recordFolder}, not {folder}",
        CostError.StoreUnknownHarness(var path, var line, var harness) => $"{path}:{line}: unknown harness {harness}",
        CostError.StoreNoCost(var path, var line) => $"{path}:{line}: missing number \"costUsd\"",
        CostError.LaunchKind(var path, var line, var kind) => $"{path}:{line}: kind must be Launcher, Session, Editor or Attach, not {kind}",
        _ => throw new InvalidOperationException("a CostError of no known constructor"),
    };

    /// <summary>The refusal as the exception of its kind: a bad option is an ArgumentException, a malformed record or ccusage answer an
    /// InvalidDataException.</summary>
    internal static Exception ToException(CostError error) =>
        error is CostError.Minutes or CostError.NeedsValue or CostError.WatchHarness or CostError.WatchTable or CostError.UnknownArgument or CostError.UnknownHarness
            ? new ArgumentException(Message(error))
            : new InvalidDataException(Message(error));

    /// <summary>One (harness, session, model) with every token field, its cost and where the cost came from. ParentSessionId is the
    /// session this one was spawned by (a codex session_meta payload's parent_thread_id: the approval reviewer's own rollout); null otherwise.</summary>
    internal sealed record Usage(string Harness, string SessionId, string Model, long Input, long Output, long CacheRead,
        long CacheWrite, long? Thinking, double Cost, string CostSource, DateTimeOffset First, DateTimeOffset Last,
        string Folder, DateTimeOffset Snapshot, string? ParentSessionId = null)
    {
        public long Tokens => ArshuCostAST.Tokens(this);
    }

    /// <summary>A launch ledger line: the launcher or session tool that started a harness in a folder, when, and the session
    /// group it was launched in (--group; DefaultGroup when none was given, also for a line written before groups existed).
    /// Folder is the normalized folder (ReadLaunches). SourceFolder is set on an Attach line written by a tool run with --folder inside a
    /// harness that was already running: the folder that harness started in (its transcripts stay filed there); null on every other line,
    /// also on a line written before the member existed.</summary>
    internal sealed record LaunchEntry(DateTimeOffset StartUtc, string Kind, string Tool, string Harness, string Folder, string? Skill, string Group = DefaultGroup, string? SourceFolder = null);

    /// <summary>A merged row: the usage and whether the live transcript supplied it.</summary>
    internal sealed record Row(Usage Usage, bool Live);

    /// <summary>The command line of the reader (ParseArgs): what to read, what to print and whether to watch.</summary>
    internal sealed record CostArgs(string Folder, List<string> Harnesses, bool Json, bool Snapshot, bool Watch, bool Groups,
        bool UpdateCost, double IntervalMinutes, double IdleMinutes, bool Strict = false);

    /// <summary>The totals of one model within a session: every token field and the cost recorded so far.</summary>
    internal sealed record Acc(long Input, long Output, long CacheRead, long CacheWrite, long? Thinking, double Cost)
    {
        public Acc Add(long input, long output, long cacheRead, long cacheWrite, long? thinking) =>
            ArshuCostAST.Add(this, input, output, cacheRead, cacheWrite, thinking);
    }

    /// <summary>The token total of a row: input, output, cache read and cache write (lean4 Usage.tokens).</summary>
    internal static long Tokens(Usage usage) => usage.Input + usage.Output + usage.CacheRead + usage.CacheWrite;

    /// <summary>The totals with one message's counts added; thinking stays unset until a message reports it (lean4 Acc.add).</summary>
    internal static Acc Add(Acc acc, long input, long output, long cacheRead, long cacheWrite, long? thinking) =>
        new(acc.Input + input, acc.Output + output, acc.CacheRead + cacheRead, acc.CacheWrite + cacheWrite,
            thinking == null ? acc.Thinking : (acc.Thinking ?? 0) + thinking, acc.Cost);

    /// <summary>The totals of a model nothing was counted for yet.</summary>
    internal static readonly Acc NoAcc = new(0, 0, 0, 0, null, 0);

    /// <summary>What Utf8JsonWriter puts between lines when it writes indented (the platform's, its default).</summary>
    private static readonly string NewLine = Environment.NewLine;

    /// <summary>US dollars per million tokens (input, output, cache read, cache write) of the models that have no price in
    /// ccusage <see cref="CcusagePinned"/> (it reports 0 for them) or in pi, from LiteLLM's model_prices_and_context_window.json.
    /// Thinking tokens are part of output. Drop an entry when the pinned ccusage prices that model, or its cost is counted twice.</summary>
    private static readonly Dictionary<string, (double In, double Out, double CacheRead, double CacheWrite)> ListPrices = new()
    {
        ["claude-haiku-5-5"] = (0.1, 0.5, 0.01, 0.125),
        ["claude-sonnet-5-5"] = (2, 10, 0.10, 2.50),
        ["claude-opus-5-5"] = (4, 20, 0.20, 5),
        ["claude-fable-5-1"] = (10, 50, 0.25, 12.50),
        ["gpt-6-luna"] = (0.1, 0.5, 0.01, 0.125),
        ["gpt-6.1-terra"] = (1, 5, 0.05, 1.25),
        ["gpt-6-sol"] = (2, 10, 0.20, 2.50),
        ["gpt-6.1-sol"] = (2, 10, 0.10, 2.50),
        ["deepseek-v4-pro"] = (1.32, 3.96, 0.044, 0),
        ["deepseek-v4-flash"] = (0.3, 1.2, 0.006, 0),
        ["deepseek-flash"] = (0.3, 1.2, 0.006, 0),
        ["glm-5.3"] = (1.4, 4.4, 0.26, 0),
        ["glm-5.3-flash"] = (0.15, 0.5, 0.03, 0),
        ["glm-5.2"] = (1.4, 4.4, 0.26, 0),
        ["glm-5.1"] = (1.4, 4.4, 0.26, 0),
        ["glm-5"] = (1.0, 3.2, 0.2, 0),
        ["glm-4.7"] = (0.6, 2.2, 0.11, 0),
    };

    /// <summary>The model whose list price stands in for a model with no price anywhere, per harness.</summary>
    private static readonly Dictionary<string, string> DefaultPriceModel = new()
    {
        ["claude"] = "claude-haiku-5-5",
        ["codex"] = "gpt-6-luna",
        ["pi"] = "deepseek-flash",
    };

    // ---- utilities: they call no other method of the tool ------------------------------------------------------------

    private static (double? Minutes, CostError? Error) Minutes(string setting, string name) =>
        double.TryParse(setting, NumberStyles.Float, CultureInfo.InvariantCulture, out double m) && m > 0
            ? (m, null)
            : (null, new CostError.Minutes(name, setting));

    /// <summary>The value of the option at <paramref name="index"/>: the argument after it.</summary>
    private static (string? Value, CostError? Error) ArgValue(string[] args, int index) =>
        index + 1 < args.Length ? (args[index + 1], null) : (null, new CostError.NeedsValue(index < args.Length ? args[index] : ""));

    /// <summary>The positive number of minutes the option at <paramref name="index"/> is given.</summary>
    private static (double? Minutes, CostError? Error) MinutesArg(string[] args, int index)
    {
        var (v, e) = ArgValue(args, index);
        return e != null ? (null, e) : Minutes(v!, args[index]);
    }

    /// <summary>The watcher's options are legal together: one harness, and none of the options that print a table.</summary>
    internal static CostError? CheckWatch(CostArgs a)
    {
        if (!a.Watch) return null;
        if (a.Harnesses.Count != 1) return new CostError.WatchHarness();
        if (!a.Snapshot || a.Json || a.UpdateCost) return new CostError.WatchTable();
        return null;
    }

    private static JsonElement? MemberAt(JsonElement e, params string[] path)
    {
        JsonElement cur = e;
        foreach (string name in path)
        {
            cur = JsonAST.Member(cur, name);
            if (cur.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        }
        return cur;
    }

    /// <summary>The records of a file's lines, numbered from 1: a blank line, and a line of NUL bytes (the padding a crashed
    /// write leaves in a transcript, which holds no record), are skipped; NULs next to anything else are a malformed
    /// record (the refusal is the line's value). Lazy: a reader that stops early never parses the lines after it.</summary>
    internal static IEnumerable<(int Line, (JsonElement? Record, CostError? Error) Parsed)> JsonLines(string path, IEnumerable<string> lines)
    {
        int n = 0;
        foreach (string text in lines)
        {
            n++;
            if (text.Trim().Trim('\0').Length == 0) continue;
            JsonElement record = default;
            string? why = null;
            try
            {
                using var doc = JsonDocument.Parse(text);
                record = doc.RootElement.Clone();
            }
            catch (JsonException e)
            {
                why = e.Message;
            }
            yield return (n, why != null ? (null, new CostError.MalformedRecord(path, n, why))
                : record.ValueKind != JsonValueKind.Object ? (null, new CostError.NotObject(path, n)) : (record, null));
        }
    }

    /// <summary>Dictionary's indexer set: the key's value replaced where it stands, else added.</summary>
    internal static void SetEntry<K, V>(Dictionary<K, V> entries, K key, V value) where K : notnull => entries[key] = value;

    /// <summary>Dictionary's indexer get: the value of a key that is there.</summary>
    internal static V GetEntry<K, V>(Dictionary<K, V> entries, K key) where K : notnull => entries[key];

    private static Acc ModelAcc(Dictionary<string, Acc> models, string model) =>
        models.TryGetValue(model, out Acc? acc) ? acc : NoAcc;

    private static string ClaudeDir(string projectsRoot, string folder) => Combine(projectsRoot, Regex.Replace(folder, "[^A-Za-z0-9]", "-"));

    private static string PiDir(string sessionsRoot, string folder) =>
        Combine(sessionsRoot, "--" + Regex.Replace(folder.TrimStart('/', '\\'), @"[/\\:]", "-") + "--");

    private static double ListCost(Usage u, string model)
    {
        var p = ListPrices[model];
        return (u.Input * p.In + u.Output * p.Out + u.CacheRead * p.CacheRead + u.CacheWrite * p.CacheWrite) / 1e6;
    }

    /// its transcript is gone or has less. Stored costs are never re-priced.</summary>
    internal static List<Row> Merge(List<Usage> live, List<Usage> stored)
    {
        var merged = new Dictionary<(string, string, string), Row>();
        foreach (Usage s in stored) SetEntry(merged, (s.Harness, s.SessionId, s.Model), new Row(s, false));
        foreach (Usage l in live)
        {
            var key = (l.Harness, l.SessionId, l.Model);
            if (!merged.TryGetValue(key, out Row? old) || l.Tokens >= old.Usage.Tokens) SetEntry(merged, key, new Row(l, true));
        }
        return merged.Values.OrderByDescending(r => r.Usage.First).ThenBy(r => r.Usage.SessionId, StringComparer.Ordinal)
            .ThenBy(r => r.Usage.Model, StringComparer.Ordinal).ToList();
    }

    /// <summary>The rows of one session, one per model in model order (a session with no usage is one row of NoModel).</summary>
    /// <summary>Strings by Unicode scalar value, as lean4 orders them (UTF-16 ordinal order puts a surrogate pair before U+E000..U+FFFF).</summary>
    private static readonly IComparer<string> CodePointOrder = Comparer<string>.Create((a, b) =>
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            Rune x = Rune.GetRuneAt(a, i), y = Rune.GetRuneAt(b, j);
            if (x.Value != y.Value) return x.Value < y.Value ? -1 : 1;
            i += x.Utf16SequenceLength;
            j += y.Utf16SequenceLength;
        }
        return (a.Length - i).CompareTo(b.Length - j);
    });

    private static (List<Usage>? Rows, CostError? Error) SessionRows(string harness, string id, string folder, Dictionary<string, Acc> models, DateTimeOffset? first,
        DateTimeOffset? last, string costSource, string file, DateTimeOffset now, string? parentId = null)
    {
        if (first == null || last == null) return (null, new CostError.NoTimestamps(file, id));
        var byModel = models.Count == 0 ? new Dictionary<string, Acc> { [NoModel] = NoAcc } : models;
        return (byModel.OrderBy(m => m.Key, CodePointOrder).Select(m => new Usage(harness, id, m.Key, m.Value.Input,
            m.Value.Output, m.Value.CacheRead, m.Value.CacheWrite, m.Value.Thinking, m.Value.Cost, costSource, first.Value,
            last.Value, folder, now, parentId)).ToList(), null);
    }

    /// <summary>The arguments of the pinned ccusage run that lists a tool's sessions with their model breakdown.</summary>
    private static string[] CcusageArgs(string tool) => new[] { $"ccusage@{CcusagePinned}", tool, "session", "--json", "--breakdown", "--offline" };

    /// <summary>ccusage's JSON: its standard output from the first brace (a runner may print a banner before it).</summary>
    private static (string? Json, CostError? Error) CcusageJson(string tool, string stdout)
    {
        int brace = stdout.IndexOf('{');
        return brace >= 0 ? (stdout[brace..], null) : (null, new CostError.CcusageNoJson(tool));
    }

    private static string StartedBy(Usage u, Dictionary<(string, string), LaunchEntry> launched) =>
        launched.TryGetValue((u.Harness, u.SessionId), out LaunchEntry? l) ? $"{l.Kind} ({l.Tool})" : "manual";

    /// <summary>The folder without its trailing separators, a root left as it is.</summary>
    internal static string TrimFolder(string full)
    {
        if (full.Length <= PathRootLength(full)) return full;
        int end = full.Length;
        while (end > 0 && IsSep(full[end - 1])) end--;
        return full.Substring(0, end);
    }

    /// <summary>The newest session (by first message) with its group (<paramref name="of"/>, from SessionGroups) and cost, or null when there is none.</summary>
    private static (Usage Newest, string Group, double Cost, DateTimeOffset First)? NewestSession(List<Row> rows, Dictionary<(string, string), string> of)
    {
        if (rows.Count == 0) return null;
        Usage newest = rows.OrderByDescending(r => r.Usage.First).First().Usage;
        var mine = rows.Where(r => r.Usage.SessionId == newest.SessionId && r.Usage.Harness == newest.Harness).ToList();
        return (newest, GetEntry(of, (newest.Harness, newest.SessionId)), mine.Sum(r => r.Usage.Cost), mine.Min(r => r.Usage.First));
    }

    /// <summary>Every group with a session, in name order.</summary>
    private static List<(string Name, int Sessions, double Cost)> GroupTotals(List<Row> rows, Dictionary<(string, string), string> of) =>
        of.Values.Distinct().Order(StringComparer.Ordinal)
            .Select(n => (n, of.Count(kv => kv.Value == n), rows.Where(r => GetEntry(of, (r.Usage.Harness, r.Usage.SessionId)) == n).Sum(r => r.Usage.Cost))).ToList();

    // ---- the effects at the edge: files, processes ---------------------------------------------------------------------

    /// <summary>The lines of a file. Opened shareable for reading and writing: a harness that is running holds its transcript open for writing, and the default read-only share would refuse
    /// the read on Windows ("the process cannot access the file") while the session is live, which is when the cost is wanted.</summary>
    internal static IEnumerable<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        string? text;
        while ((text = reader.ReadLine()) != null) yield return text;
    }

    /// <summary>The lines of a text, split at LF, CR LF or CR as StreamReader.ReadLine does: a terminator at the end opens no further line.</summary>
    internal static List<string> TextLines(string body)
    {
        var lines = new List<string>();
        using var reader = new StringReader(body);
        string? text;
        while ((text = reader.ReadLine()) != null) lines.Add(text);
        return lines;
    }

    /// <summary>The lines of a file's bytes, split at LF, CR LF or CR as StreamReader.ReadLine does, a leading byte order mark dropped.</summary>
    internal static List<string> LinesOfBytes(string path, byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes));
        return TextLines(reader.ReadToEnd());
    }

    /// <summary>What the head of a file has told so far: its bytes, whether a byte with content has come, and whether the first
    /// record has ended (the bytes after that are not wanted).</summary>
    internal sealed class HeadScan
    {
        internal readonly List<byte> Bytes = new();
        internal bool SeenContent;
        internal bool Done;

        /// <summary>The scan as it is now, apart from this one (the steps that thread a scan leave the one they are given as it was).</summary>
        internal HeadScan Copy()
        {
            var copy = new HeadScan { SeenContent = SeenContent, Done = Done };
            copy.Bytes.AddRange(Bytes);
            return copy;
        }

        /// <summary>One byte of the head: kept until the first record's terminator; a byte that is not blank (or part of a byte
        /// order mark) is content. The scan is threaded through the bytes of one head, so it is updated in place and returned.</summary>
        internal HeadScan Push(byte b)
        {
            if (Done) return this;
            Bytes.Add(b);
            if (b == 10 || b == 13) Done = SeenContent;
            else if (!((ReadOnlySpan<byte>)[0, 9, 11, 12, 32, 0xEF, 0xBB, 0xBF]).Contains(b)) SeenContent = true;
            return this;
        }
    }

    /// <summary>Reads chunks until the first record has ended or the file does (the fuel is the number of chunks the file can have).</summary>
    internal static HeadScan ReadHeadChunks(Stream handle, HeadScan scan, int fuel)
    {
        for (; fuel > 0; fuel--)
        {
            var step = HeadStep(scan, NextChunk(handle, scan));
            scan = step.State;
            if (step.Done) break;
        }
        return scan;
    }

    /// <summary>One step of a read loop (lean4 ForInStep): whether the loop ends here, and the state it goes on with or ends in.</summary>
    internal readonly record struct Step<TState>(bool Done, TState State);

    /// <summary>What a chunk does to the scan: no chunk (the scan was over) or an empty one ends it, a chunk is scanned byte by byte.</summary>
    internal static Step<HeadScan> HeadStep(HeadScan scan, byte[]? chunk)
    {
        if (chunk == null || chunk.Length == 0) return new Step<HeadScan>(true, scan);
        var next = scan.Copy();
        foreach (byte b in chunk) next.Push(b);
        return new Step<HeadScan>(false, next);
    }

    /// <summary>The next chunk of the head, read unless the scan is over.</summary>
    internal static byte[]? NextChunk(Stream handle, HeadScan scan)
    {
        if (scan.Done) return null;
        var chunk = new byte[65536];
        int read = handle.Read(chunk, 0, chunk.Length);
        return chunk[..read];
    }

    /// <summary>The lines of a file up to and including its first record (the first line with content), read in chunks so that a
    /// large transcript is not read whole. Opened shareable like ReadLines.</summary>
    internal static List<string> ReadHeadLines(string path)
    {
        byte[] head = ReadHeadBytes(path);
        return LinesOfBytes(path, head);
    }

    /// <summary>The bytes of a file up to and including its first record, read in chunks. Opened shareable like ReadLines.</summary>
    internal static byte[] ReadHeadBytes(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        HeadScan scan = ReadHeadChunks(stream, new HeadScan(), (int)(stream.Length / 65536) + 2);
        return scan.Bytes.ToArray();
    }

    private static string[] Jsonl(string dir) => Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jsonl") : Array.Empty<string>();

    /// <summary>File.Exists: the path is there and is not a directory.</summary>
    internal static bool FileExists(string path) => File.Exists(path);

    /// <summary>Directory.Exists.</summary>
    internal static bool DirExists(string path) => Directory.Exists(path);

    /// <summary>Whether a file name is a rollout transcript's.</summary>
    internal static bool IsRolloutName(string name) => name.StartsWith("rollout-", StringComparison.Ordinal) && name.EndsWith(".jsonl", StringComparison.Ordinal);

    /// <summary>The rollout transcripts under a folder, all depths, in no order.</summary>
    internal static IEnumerable<string> RolloutFiles(string root) =>
        Directory.EnumerateFiles(root, "rollout-*.jsonl", SearchOption.AllDirectories).Where(f => IsRolloutName(Path.GetFileName(f).ToLowerInvariant()));

    /// <summary>The last write time of a file, UTC.</summary>
    internal static DateTimeOffset LastWrite(string file) => File.GetLastWriteTimeUtc(file);

    /// <summary>Creates a folder and the folders above it.</summary>
    internal static void MakeDir(string path) => Directory.CreateDirectory(path);

    /// <summary>Deletes a file.</summary>
    internal static void RemoveFile(string path) => File.Delete(path);

    /// <summary>The text a lock file holds, trimmed.</summary>
    internal static string ReadLockText(string path) => File.ReadAllText(path).Trim();

    /// <summary>Takes the lock file for this pid when it does not exist (true); false when it exists already; any other failure is thrown.</summary>
    internal static bool TryCreateLock(string path, int pid)
    {
        try
        {
            WriteLockFile(path, pid);
            return true;
        }
        catch (IOException) when (LockHeld(File.Exists(path)) is not null)
        {
            return false;
        }
    }

    /// <summary>Writes this pid into a new lock file (it fails when the file exists).</summary>
    internal static void WriteLockFile(string path, int pid)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        stream.Write(Encoding.ASCII.GetBytes(pid.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>What a failure to create the lock file means: the file is there already (someone else holds it: false), or the failure is real (null:
    /// it is thrown).</summary>
    internal static bool? LockHeld(bool existsNow) => existsNow ? false : null;

    /// <summary>Appends text to a log file.</summary>
    internal static void AppendLog(string path, string text) => File.AppendAllText(path, text);

    /// <summary>One line on standard output.</summary>
    internal static void WriteOut(string text) => Console.WriteLine(text);

    /// <summary>One line on standard error.</summary>
    internal static void WriteErr(string text) => Console.Error.WriteLine(text);

    /// <summary>The standard output.</summary>
    internal static TextWriter StdOut() => Console.Out;

    /// <summary>The id of this process.</summary>
    internal static int ProcessId() => Environment.ProcessId;

    /// <summary>The current folder.</summary>
    internal static string CurrentDir() => Directory.GetCurrentDirectory();

    /// <summary>The user's home folder.</summary>
    internal static string HomeDir() => Environment.GetEnvironmentVariable(HomeVariable(OperatingSystem.IsWindows())) ?? "";

    /// <summary>The environment variable that names the user's home folder.</summary>
    internal static string HomeVariable(bool windows) => windows ? "USERPROFILE" : "HOME";

    /// <summary>The termination registration, held for the life of the process (a registration that is collected unregisters itself).</summary>
    private static PosixSignalRegistration? termination, hangUp;
    private static readonly ManualResetEventSlim WatchEnded = new();
    private static readonly TimeSpan HangUpWait = TimeSpan.FromSeconds(4);

    /// <summary>Ctrl-C, termination and a hang-up (on Windows the console window being closed) cancel the source instead of ending the process, so the watcher logs its final snapshot and removes its lock.</summary>
    internal static void InstallCancel(CancellationTokenSource cancel)
    {
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
        termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; cancel.Cancel(); });
        // Windows ends the process as soon as the handler of a closing console returns: the handler waits for the watch to end (final snapshot, lock removed).
        hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, c => { c.Cancel = true; cancel.Cancel(); WatchEnded.Wait(HangUpWait); });
    }

    private static bool PidAlive(int pid)
    {
        foreach (Process p in Process.GetProcesses())
            using (p)
                if (p.Id == pid) return !p.HasExited;
        return false;
    }

    /// <summary>Whether the text a lock file holds is this pid's: the lock is ours to remove.</summary>
    internal static bool HoldsLock(string text, int pid) => text.Trim() == pid.ToString(CultureInfo.InvariantCulture);

    internal static void ReleaseLock(string path, int pid)
    {
        if (File.Exists(path) && HoldsLock(File.ReadAllText(path), pid)) File.Delete(path);
    }

    /// <summary>The files that would be the program: the program in each folder of the PATH text, an empty entry naming no folder.</summary>
    internal static List<string> PathCandidates(bool windows, string path, string program) =>
        path.Split(windows ? ';' : ':').Where(dir => dir.Length > 0).Select(dir => Combine(dir, program)).ToList();

    private static bool OnPath(string program) =>
        Environment.GetEnvironmentVariable("PATH") is { } path && PathCandidates(OperatingSystem.IsWindows(), path, program).Any(File.Exists);

    /// <summary>The failure of a process that ran: null when it succeeded, otherwise its exit code and what it wrote on standard error.</summary>
    internal static string? ProcessFailure(string what, int exitCode, string stderr) =>
        exitCode != 0 ? $"{what} failed with exit code {exitCode}: {stderr.Trim()}" : null;

    private static string RunProcess(ProcessStartInfo start, string what)
    {
        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new InvalidOperationException($"cannot run {what}: {start.FileName} is not available (Node.js is required for Claude and codex costs): {e.Message}");
        }
        using (process)
        {
            Task<string> err = process.StandardError.ReadToEndAsync();
            string stdout = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (ProcessFailure(what, process.ExitCode, err.Result) is { } failure) throw new InvalidOperationException(failure);
            return stdout;
        }
    }

    /// <summary>The session id a rollout's file name ends in (a uuid).</summary>
    internal static (string? Id, CostError? Error) CodexRolloutId(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        string id = name.Length >= 36 ? name[^36..] : "";
        return Guid.TryParse(id, out _) ? (id, null) : (null, new CostError.RolloutName(file));
    }

    // ---- helpers: they call the utilities ------------------------------------------------------------------------------

    /// <summary>A field of count digits at the head of a timestamp: its value and what follows (lean4 timestampDigits).</summary>
    internal static (int Value, string After)? TimestampDigits(int count, string cs)
    {
        if (cs.Length < count) return null;
        int value = 0;
        for (int i = 0; i < count; i++)
        {
            if (!char.IsAsciiDigit(cs[i])) return null;
            value = value * 10 + (cs[i] - '0');
        }
        return (value, cs[count..]);
    }

    /// <summary>What follows the character at the head of a timestamp; null when another one, or nothing, is there (lean4 timestampLiteral).</summary>
    internal static string? TimestampLiteral(char c, string cs) => cs.Length > 0 && cs[0] == c ? cs[1..] : null;

    /// <summary>The fraction of a second at the head, in ticks (digits beyond a tick are cut), and what follows; no point is no fraction, a
    /// point with no digit is null (lean4 timestampFraction).</summary>
    internal static (long Fraction, string After)? TimestampFraction(string cs)
    {
        if (!cs.StartsWith('.')) return (0, cs);
        string r = cs[1..];
        int count = r.TakeWhile(char.IsAsciiDigit).Count();
        if (count == 0) return null;
        long fraction = r[..count].PadRight(7, '0').Take(7).Aggregate(0L, (n, c) => n * 10 + (c - '0'));
        return (fraction, r[count..]);
    }

    /// <summary>What ends a timestamp after its time: nothing, Z, or +HH[:mm] / -HH[:mm], as the seconds east of UTC (lean4 timestampOffset).</summary>
    internal static long? TimestampOffset(string cs)
    {
        if (((string[])["", "Z"]).Contains(cs)) return 0;
        char sign = cs[0];
        if (!"+-".Contains(sign) || TimestampDigits(2, cs[1..]) is not { } hour) return null;
        (int Value, string After)? minute = TimestampLiteral(':', hour.After) is { } afterColon ? TimestampDigits(2, afterColon) : (0, hour.After);
        if (minute is not { } m || m.After.Length > 0 || hour.Value >= 24 || m.Value >= 60) return null;
        return (sign == '-' ? -1 : 1) * (hour.Value * 3600 + m.Value * 60);
    }

    /// <summary>The time of day at the head, HH:mm[:ss][.digits], as the second of the day, the fraction in ticks and what follows (lean4
    /// timestampClock).</summary>
    internal static (long SecondOfDay, long Fraction, string After)? TimestampClock(string cs)
    {
        if (TimestampDigits(2, cs) is not { } hour || TimestampLiteral(':', hour.After) is not { } afterColon || TimestampDigits(2, afterColon) is not { } minute) return null;
        (int Value, string After)? second = TimestampLiteral(':', minute.After) is { } afterSecond ? TimestampDigits(2, afterSecond) : (0, minute.After);
        if (second is not { } s || TimestampFraction(s.After) is not { } fraction) return null;
        if (hour.Value >= 24 || minute.Value >= 60 || s.Value >= 60) return null;
        return (hour.Value * 3600 + minute.Value * 60 + s.Value, fraction.Fraction, fraction.After);
    }

    /// <summary>A timestamp (ISO 8601, a UTC time unless it carries an offset) as ticks since 1970; null when it is not one. The lean4
    /// parseTimestamp: no hour 24, and digits of a fraction beyond a tick are cut, not rounded (DateTimeOffset.TryParse does neither).</summary>
    internal static long? ParseTimestamp(string stamp)
    {
        if (TimestampDigits(4, stamp.Trim()) is not { } year || TimestampLiteral('-', year.After) is not { } afterYear) return null;
        if (TimestampDigits(2, afterYear) is not { } month || TimestampLiteral('-', month.After) is not { } afterMonth) return null;
        if (TimestampDigits(2, afterMonth) is not { } day) return null;
        if (year.Value < 1 || month.Value < 1 || month.Value > 12 || day.Value < 1 || day.Value > MonthLength(year.Value, month.Value)) return null;
        (long SecondOfDay, long Fraction, string After)? time = day.After.Length == 0 ? (0, 0, "")
            : day.After[0] == 'T' || day.After[0] == ' ' ? TimestampClock(day.After[1..])
            : null;
        if (time is not { } t || TimestampOffset(t.After) is not { } offset) return null;
        return (DaysFromCivil(year.Value, month.Value, day.Value) * 86400 + t.SecondOfDay - offset) * 10000000 + t.Fraction;
    }

    private static (Instant? Value, CostError? Error) Time(string stamp, string file, int line)
    {
        const long unixEpochTicks = 621355968000000000L;
        // A time outside the years DateTimeOffset holds (an offset that leaves year 1 or 9999) is no time here.
        if (ParseTimestamp(stamp) is not { } t || t < -unixEpochTicks || t > DateTimeOffset.MaxValue.Ticks - unixEpochTicks)
            return (null, new CostError.NotTimestamp(file, line, stamp));
        return (new DateTimeOffset(unixEpochTicks + t, TimeSpan.Zero), null);
    }

    /// <summary>A row whose tokens are those the store already has keeps the store's cost (ccusage's, after --updatecost, or an
    /// earlier price): nothing changed, so there is nothing to price again.</summary>
    internal static Usage KeepStoredCost(Usage live, List<Usage> stored)
    {
        Usage? old = stored.FirstOrDefault(s => s.Harness == live.Harness && s.SessionId == live.SessionId && s.Model == live.Model);
        return old != null && old.Tokens == live.Tokens && old.Cost > 0 ? live with { Cost = old.Cost, CostSource = old.CostSource } : live;
    }


    private static bool Unpriced(Usage u) => u.CostSource == "ccusage" && u.Cost == 0 && u.Tokens > 0;

    /// <summary>Reads the options from <paramref name="index"/> on, one step per argument (the fuel is the number of arguments): each
    /// option sets its field, a value option takes the argument after it, anything else is refused.</summary>
    internal static (CostArgs? Args, CostError? Error) ReadOptions(string[] args, CostArgs a, int fuel, int index)
    {
        while (fuel > 0 && index < args.Length)
        {
            fuel--;
            switch (args[index])
            {
                case "--folder": { var (v, e) = ArgValue(args, index); if (e != null) return (null, e); a = a with { Folder = v! }; index += 2; break; }
                case "--harness": { var (v, e) = ArgValue(args, index); if (e != null) return (null, e); a = a with { Harnesses = v!.Split(',').Select(h => h.Trim()).ToList() }; index += 2; break; }
                case "--json": a = a with { Json = true }; index++; break;
                case "--no-snapshot": a = a with { Snapshot = false }; index++; break;
                case "--updatecost": a = a with { UpdateCost = true }; index++; break;
                case "--watch": a = a with { Watch = true }; index++; break;
                case "--groups": a = a with { Groups = true }; index++; break;
                case "--strict": a = a with { Strict = true }; index++; break;
                case "--interval-minutes":
                {
                    var (m, me) = MinutesArg(args, index); if (me != null) return (null, me);
                    a = a with { IntervalMinutes = m!.Value }; index += 2; break;
                }
                case "--idle-minutes":
                {
                    var (m, me) = MinutesArg(args, index); if (me != null) return (null, me);
                    a = a with { IdleMinutes = m!.Value }; index += 2; break;
                }
                default: return (null, new CostError.UnknownArgument(args[index]));
            }
        }
        return (a, null);
    }

    private static (CostArgs? Args, CostError? Error) ParseArgs(string[] args, string cwd)
    {
        var (a, error) = ReadOptions(args, new CostArgs(cwd, Harnesses.ToList(), false, true, false, false, false, 5, 10), args.Length, 0);
        if (error != null) return (null, error);
        string? bad = a!.Harnesses.Find(h => !Harnesses.Contains(h));
        return bad != null ? (null, new CostError.UnknownHarness(bad)) : (a, null);
    }

    private static string LogLine(DateTimeOffset now, string text) => $"{Iso(now)} {text}\n";


    private static string? Text(JsonElement e, params string[] path) =>
        MemberAt(e, path) is { ValueKind: JsonValueKind.String } s ? s.GetString() : null;

    /// <summary>A whole number of a record: null when the member is absent, the refusal when it is not an integer.</summary>
    private static (long? Value, CostError? Error) Number(JsonElement e, string file, int line, params string[] path)
    {
        if (MemberAt(e, path) is not { } v) return (null, null);
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt64(out long n)) return (null, new CostError.NotInteger(file, line, path));
        return (n, null);
    }

    /// <summary>Two folders are the same folder: equal without their trailing separators (case-blind on Windows). Both are
    /// expected normalized (NormalizeFolder).</summary>
    internal static bool SameFolder(string a, string b) =>
        string.Equals(TrimFolder(a), TrimFolder(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>Whether folder <paramref name="a"/> is folder <paramref name="b"/> or lies under it, component-wise: /a/b/c is under /a/b,
    /// /a/bc is not. Trailing separators and (on Windows) case do not matter, as in SameFolder. A transcript whose cwd is a subfolder of
    /// the folder (a harness that did cd folder/skills) belongs to the folder.</summary>
    internal static bool UnderFolder(string a, string b)
    {
        string x = TrimFolder(a), y = TrimFolder(b);
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(x, y, comparison)) return true;
        if (y.Length == 0 || x.Length <= y.Length || !x.StartsWith(y, comparison)) return false;
        return IsSep(y[^1]) || IsSep(x[y.Length]);
    }

    /// <summary>Prices a row nothing else priced. A model in ListPrices is added to a ccusage row (ccusage reports 0 for it)
    /// or set on a pi row that recorded no cost. A model with no price at all is charged the harness's default model
    /// (<see cref="DefaultPriceModel"/>) when <paramref name="defaultPrice"/> is set, and its CostSource records "+default:<model>": the cost is an estimate, the model has no price in this config.
    /// Any other row is unchanged.</summary>
    internal static Usage AddListPrice(Usage u, bool defaultPrice = true)
    {
        bool listed = ListPrices.ContainsKey(u.Model);
        if (u.CostSource == "ccusage" && listed) return u with { Cost = u.Cost + ListCost(u, u.Model) };
        if (u.CostSource == "pi-recorded" && listed && u.Cost == 0 && u.Tokens > 0) return u with { Cost = ListCost(u, u.Model) };
        if (defaultPrice && !listed && u.Model != NoModel && u.Cost == 0 && u.Tokens > 0 && DefaultPriceModel.TryGetValue(u.Harness, out string? fallback))
            return u with { Cost = ListCost(u, fallback), CostSource = $"{u.CostSource}+default:{fallback}" };
        return u;
    }

    private static (List<JsonElement>? Sessions, CostError? Error) CcusageSessions(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (MemberAt(doc.RootElement, "sessions") is not { ValueKind: JsonValueKind.Array } sessions)
                return (null, new CostError.CcusageNoSessions());
            return (sessions.EnumerateArray().Select(s => s.Clone()).ToList(), null);
        }
        catch (JsonException e)
        {
            return (null, new CostError.CcusageNotJson(e.Message));
        }
    }

    /// <summary>The members of a usage record, as the store keeps them (the store line and the --json rows).</summary>
    private static Action<Utf8JsonWriter> UsageFields(Usage u) => w =>
    {
        w.WriteString("harness", u.Harness);
        w.WriteString("sessionId", u.SessionId);
        w.WriteString("model", u.Model);
        w.WriteNumber("input", u.Input);
        w.WriteNumber("output", u.Output);
        w.WriteNumber("cacheRead", u.CacheRead);
        w.WriteNumber("cacheWrite", u.CacheWrite);
        if (u.Thinking is { } t) w.WriteNumber("thinking", t); else w.WriteNull("thinking");
        w.WriteNumber("costUsd", u.Cost);
        w.WriteString("costSource", u.CostSource);
        w.WriteString("first", Iso(u.First));
        w.WriteString("last", Iso(u.Last));
        w.WriteString("folder", u.Folder);
        w.WriteString("snapshotUtc", Iso(u.Snapshot));
        if (u.ParentSessionId is { } parent) w.WriteString("parentSessionId", parent);
    };

    private static string NormalizeFolder(string folder) => TrimFolder(FullPath(Directory.GetCurrentDirectory(), folder));

    private static (string? Value, CostError? Error) RequiredText(JsonElement e, string file, int line, params string[] path) =>
        Text(e, path) is { } value ? (value, null) : (null, new CostError.MissingString(file, line, path));

    private static (long? Value, CostError? Error) RequiredNumber(JsonElement e, string file, int line, params string[] path)
    {
        var (value, error) = Number(e, file, line, path);
        return error != null ? (null, error) : value is { } n ? (n, null) : (null, new CostError.MissingNumber(file, line, path));
    }

    /// <summary>Widens the session span by the record's own "timestamp" (absent on bookkeeping records).</summary>
    private static ((DateTimeOffset? First, DateTimeOffset? Last) Span, CostError? Error) WidenSpan(JsonElement record, string file, int line, DateTimeOffset? first, DateTimeOffset? last)
    {
        if (Text(record, "timestamp") is not { } text) return ((first, last), null);
        var (stamp, error) = Time(text, file, line);
        if (error != null) return (default, error);
        DateTimeOffset t = stamp!.Value;
        return ((first == null || t < first ? t : first, last == null || t > last ? t : last), null);
    }

    /// <summary>Prices a Claude or codex row from its tokens with the built-in table: a model in it at its price, any other
    /// model at the harness's default model (CostSource "list-price+default:&lt;model&gt;", an estimate); no tokens, no cost.
    /// <c>--updatecost</c> replaces these numbers with ccusage's.</summary>
    internal static Usage PlainPrice(Usage u)
    {
        var priced = u with { Cost = 0, CostSource = "list-price" };
        return ListPrices.ContainsKey(u.Model) ? priced with { Cost = ListCost(u, u.Model) } : AddListPrice(priced);
    }

    /// <summary>Fills each Claude row's cost from ccusage's per-model breakdown of the same session.</summary>
    internal static (List<Usage>? Rows, CostError? Error) ApplyClaudeCost(List<Usage> rows, string ccusageJson)
    {
        var (sessions, sessionsError) = CcusageSessions(ccusageJson);
        if (sessionsError != null) return (null, sessionsError);
        var costs = new Dictionary<(string, string), double>();
        foreach (JsonElement s in sessions!)
        {
            if (Text(s, "sessionId") is not { } id) return (null, new CostError.ClaudeNoId());
            if (MemberAt(s, "modelBreakdowns") is not { ValueKind: JsonValueKind.Array } breakdowns) return (null, new CostError.ClaudeNoBreakdowns(id));
            foreach (JsonElement b in breakdowns.EnumerateArray())
            {
                if (Text(b, "modelName") is not { } modelName) return (null, new CostError.BreakdownNoModel(id));
                if (MemberAt(b, "cost") is not { } cm || JsonDoubleAST.JsonReadDouble(cm) is not { } c) return (null, new CostError.BreakdownNoCost(id));
                SetEntry(costs, (id, modelName), c);
            }
        }
        var priced = new List<Usage>();
        foreach (Usage r in rows)
        {
            if (r.Model == NoModel) { priced.Add(r); continue; }
            if (!costs.TryGetValue((r.SessionId, r.Model), out double cost)) return (null, new CostError.ClaudeNoCost(r.SessionId, r.Model));
            priced.Add(r with { Cost = cost });
        }
        return (priced.Select(r => AddListPrice(r)).ToList(), null);
    }

    /// <summary>ccusage prices a codex session as a whole; the cost goes on the session's largest model row (the others
    /// stay 0), so the session total is right without inventing a per-model split.</summary>
    internal static (List<Usage>? Rows, CostError? Error) ApplyCodexCost(List<Usage> rows, string ccusageJson)
    {
        var (sessions, sessionsError) = CcusageSessions(ccusageJson);
        if (sessionsError != null) return (null, sessionsError);
        var costs = new Dictionary<string, double>();
        foreach (JsonElement s in sessions!)
        {
            if (Text(s, "sessionFile") is not { } file) return (null, new CostError.CodexNoFile());
            if (MemberAt(s, "costUSD") is not { } cm || JsonDoubleAST.JsonReadDouble(cm) is not { } c) return (null, new CostError.CodexNoCostUSD(file));
            SetEntry(costs, file[Math.Max(0, file.Length - 36)..], c);
        }
        var result = new List<Usage>();
        foreach (var session in rows.GroupBy(r => r.SessionId))
        {
            var sessionRows = session.ToList();
            if (sessionRows.All(r => r.Tokens == 0)) { result.AddRange(sessionRows); continue; }  // no usage recorded: ccusage lists no such session
            if (!costs.TryGetValue(session.Key, out double cost)) return (null, new CostError.CodexNoCost(session.Key));
            Usage largest = sessionRows.OrderByDescending(r => r.Tokens).First();
            result.AddRange(sessionRows.Select(r => AddListPrice(r == largest ? r with { Cost = cost } : r, defaultPrice: cost == 0)));
        }
        return (result, null);
    }

    /// <summary>What a Claude transcript has told so far: its messages by message and request id (the last record of an API
    /// response is final), and the span of its timestamps. The message table is threaded through the records of one transcript
    /// and updated in place.</summary>
    internal sealed record ClaudeScan(Dictionary<string, (string Model, long In, long Out, long CR, long CW, long? Think)> Messages, DateTimeOffset? First, DateTimeOffset? Last);

    /// <summary>One record of a Claude transcript: no scan and no refusal when it is of another folder, else the scan with the
    /// record's message and span; the refusal when the record is malformed.</summary>
    internal static (ClaudeScan? Scan, CostError? Error) ClaudeRecord(string file, Func<string, bool> inFolder, ClaudeScan scan, int line, (JsonElement? Record, CostError? Error) parsed)
    {
        if (parsed.Error != null) return (null, parsed.Error);
        JsonElement record = parsed.Record!.Value;
        if (Text(record, "cwd") is { } cwd && !inFolder(cwd)) return (null, null);
        var (span, spanError) = WidenSpan(record, file, line, scan.First, scan.Last);
        if (spanError != null) return (null, spanError);
        scan = scan with { First = span.First, Last = span.Last };
        if (Text(record, "type") != "assistant" || MemberAt(record, "message", "usage") is null) return (scan, null);
        var (model, modelError) = RequiredText(record, file, line, "message", "model");
        if (modelError != null) return (null, modelError);
        if (model == "<synthetic>") return (scan, null);
        string? messageId = Text(record, "message", "id");
        if (messageId == null)
        {
            var (uuid, uuidError) = RequiredText(record, file, line, "uuid");
            if (uuidError != null) return (null, uuidError);
            messageId = uuid;
        }
        string key = messageId + "|" + Text(record, "requestId");
        var (inputTokens, inputError) = RequiredNumber(record, file, line, "message", "usage", "input_tokens");
        if (inputError != null) return (null, inputError);
        var (outputTokens, outputError) = RequiredNumber(record, file, line, "message", "usage", "output_tokens");
        if (outputError != null) return (null, outputError);
        var (cacheReadTokens, cacheReadError) = Number(record, file, line, "message", "usage", "cache_read_input_tokens");
        if (cacheReadError != null) return (null, cacheReadError);
        var (cacheWriteTokens, cacheWriteError) = Number(record, file, line, "message", "usage", "cache_creation_input_tokens");
        if (cacheWriteError != null) return (null, cacheWriteError);
        var (thinkingTokens, thinkingError) = Number(record, file, line, "message", "usage", "output_tokens_details", "thinking_tokens");
        if (thinkingError != null) return (null, thinkingError);
        SetEntry(scan.Messages, key, (model!, inputTokens!.Value, outputTokens!.Value, cacheReadTokens ?? 0, cacheWriteTokens ?? 0, thinkingTokens));
        return (scan, null);
    }

    /// <summary>The totals per model of a list of messages.</summary>
    internal static Dictionary<string, Acc> MessageModels(IEnumerable<(string Model, long In, long Out, long CR, long CW, long? Think)> messages)
    {
        var models = new Dictionary<string, Acc>();
        foreach (var m in messages) models[m.Model] = ModelAcc(models, m.Model).Add(m.In, m.Out, m.CR, m.CW, m.Think);
        return models;
    }

    /// <summary>The Claude Code session of one transcript (its lines): the usage per model, or no rows when the transcript is
    /// of another folder. One API response is streamed as several records sharing message id and request id; the last one
    /// is final. Costs are filled in by PlainPrice or ApplyClaudeCost.</summary>
    internal static (List<Usage>? Rows, CostError? Error) ClaudeSession(string file, IEnumerable<string> lines, string folder, Func<string, bool> inFolder, DateTimeOffset now)
    {
        string id = Path.GetFileNameWithoutExtension(file);
        var scan = new ClaudeScan(new Dictionary<string, (string Model, long In, long Out, long CR, long CW, long? Think)>(), null, null);
        foreach (var (line, parsed) in JsonLines(file, lines))
        {
            var (next, error) = ClaudeRecord(file, inFolder, scan, line, parsed);
            if (error != null) return (null, error);
            if (next == null) return (new List<Usage>(), null);
            scan = next;
        }
        return SessionRows("claude", id, folder, MessageModels(scan.Messages.Values), scan.First, scan.Last, "ccusage", file, now);
    }

    /// <summary>Whether a rollout is of the folder, from the first lines of its file (at least up to the first record): its file name,
    /// its first record being session_meta and that record's cwd. The same errors as CodexSession, which reads the rest only for a
    /// rollout of the folder.</summary>
    internal static (bool? InFolder, CostError? Error) CodexInFolder(string file, IEnumerable<string> head, Func<string, bool> inFolder)
    {
        var (_, nameError) = CodexRolloutId(file);
        if (nameError != null) return (null, nameError);
        foreach (var (line, parsed) in JsonLines(file, head))
        {
            if (parsed.Error != null) return (null, parsed.Error);
            JsonElement record = parsed.Record!.Value;
            if (Text(record, "type") != "session_meta") return (null, new CostError.FirstNotMeta(file, line));
            var (cwd, cwdError) = RequiredText(record, file, line, "payload", "cwd");
            return cwdError != null ? (null, cwdError) : (inFolder(cwd!), null);
        }
        return (false, null);
    }

    /// <summary>The cumulative token counters of a codex rollout: input, cached input, cache write, output and reasoning output.</summary>
    internal sealed record Counters(long Input, long Cached, long Write, long Output, long Reason);

    /// <summary>What a codex rollout has told so far: the models' totals (updated in place), the span, the model of the turn, the
    /// counters of the last token_count, whether the session_meta record has been seen and the records skipped so far (file:line and
    /// why: a token_count whose cumulative counters went down is skipped, it is not counted and the run goes on).</summary>
    internal sealed record CodexScan(Dictionary<string, Acc> Models, DateTimeOffset? First, DateTimeOffset? Last, string? Model, Counters Prev, bool SeenMeta, string[] Skips, string? ParentId = null);

    /// <summary>Whether a token_count's cumulative counters are below those of the last one (a record to skip).</summary>
    internal static bool CountersDown(Counters prev, long tIn, long tCached, long tWrite, long tOut, long tReason) =>
        tIn < prev.Input || tCached < prev.Cached || tWrite < prev.Write || tOut < prev.Output || tReason < prev.Reason;

    /// <summary>One record of a codex rollout: no scan and no refusal when the rollout is of another folder, else the scan with the
    /// record's growth; the refusal when the record is malformed.</summary>
    internal static (CodexScan? Scan, CostError? Error) CodexRecord(string file, Func<string, bool> inFolder, CodexScan scan, int line, (JsonElement? Record, CostError? Error) parsed)
    {
        if (parsed.Error != null) return (null, parsed.Error);
        JsonElement record = parsed.Record!.Value;
        string? type = Text(record, "type");
        if (!scan.SeenMeta)
        {
            if (type != "session_meta") return (null, new CostError.FirstNotMeta(file, line));
            var (cwd, cwdError) = RequiredText(record, file, line, "payload", "cwd");
            if (cwdError != null) return (null, cwdError);
            if (!inFolder(cwd!)) return (null, null);
            scan = scan with { ParentId = Text(record, "payload", "parent_thread_id") };
        }
        var (span, spanError) = WidenSpan(record, file, line, scan.First, scan.Last);
        if (spanError != null) return (null, spanError);
        string? model = scan.Model;
        if (type == "turn_context")
        {
            var (turnModel, modelError) = RequiredText(record, file, line, "payload", "model");
            if (modelError != null) return (null, modelError);
            model = turnModel;
        }
        scan = scan with { SeenMeta = true, First = span.First, Last = span.Last, Model = model };
        if (type != "event_msg" || Text(record, "payload", "type") != "token_count" || MemberAt(record, "payload", "info") is null) return (scan, null);
        if (model == null) return (null, new CostError.TokenBeforeModel(file, line));
        var (tIn, inError) = RequiredNumber(record, file, line, "payload", "info", "total_token_usage", "input_tokens");
        if (inError != null) return (null, inError);
        var (tCached, cachedError) = Number(record, file, line, "payload", "info", "total_token_usage", "cached_input_tokens");
        if (cachedError != null) return (null, cachedError);
        var (tWrite, writeError) = Number(record, file, line, "payload", "info", "total_token_usage", "cache_write_input_tokens");
        if (writeError != null) return (null, writeError);
        var (tOut, outError) = RequiredNumber(record, file, line, "payload", "info", "total_token_usage", "output_tokens");
        if (outError != null) return (null, outError);
        var (tReason, reasonError) = Number(record, file, line, "payload", "info", "total_token_usage", "reasoning_output_tokens");
        if (reasonError != null) return (null, reasonError);
        long cached = tCached ?? 0, write = tWrite ?? 0, reason = tReason ?? 0;
        Counters prev = scan.Prev;
        if (CountersDown(prev, tIn!.Value, cached, write, tOut!.Value, reason))
            return (scan with { Skips = [.. scan.Skips, Message(new CostError.CountersDown(file, line))] }, null);
        // codex counts cached input inside input; ccusage and the table show the uncached part as Input.
        scan.Models[model] = ModelAcc(scan.Models, model).Add((tIn.Value - prev.Input) - (cached - prev.Cached), tOut.Value - prev.Output, cached - prev.Cached, write - prev.Write, reason - prev.Reason);
        return (scan with { Prev = new Counters(tIn.Value, cached, write, tOut.Value, reason) }, null);
    }

    /// <summary>The codex session of one rollout (its lines), or no rows when it is of another folder or empty; tokens are the
    /// growth of the cumulative counter between token_count events, charged to the model of the turn they fall in. Costs
    /// are filled in by PlainPrice or ApplyCodexCost. Also the records skipped (a token_count whose counters went down), as file:line and why.</summary>
    internal static ((List<Usage> Rows, List<string> Skipped)? Session, CostError? Error) CodexSession(string file, IEnumerable<string> lines, string folder, Func<string, bool> inFolder, DateTimeOffset now)
    {
        var (id, idError) = CodexRolloutId(file);
        if (idError != null) return (null, idError);
        var scan = new CodexScan(new Dictionary<string, Acc>(), null, null, null, new Counters(0, 0, 0, 0, 0), false, []);
        foreach (var (line, parsed) in JsonLines(file, lines))
        {
            var (next, error) = CodexRecord(file, inFolder, scan, line, parsed);
            if (error != null) return (null, error);
            if (next == null) return ((new List<Usage>(), new List<string>()), null);
            scan = next;
        }
        // A rollout with no record at all (codex made the file and never wrote to it) holds nothing to count or to misread; one with records still needs its meta and timestamps.
        if (!scan.SeenMeta) return ((new List<Usage>(), scan.Skips.ToList()), null);
        var (rows, rowsError) = SessionRows("codex", id!, folder, scan.Models, scan.First, scan.Last, "ccusage", file, now, scan.ParentId);
        return rowsError != null ? (null, rowsError) : ((rows!, scan.Skips.ToList()), null);
    }

    /// <summary>What a pi transcript has told so far: the models' totals (updated in place), the span and whether the session
    /// header has been seen.</summary>
    internal sealed record PiScan(Dictionary<string, Acc> Models, DateTimeOffset? First, DateTimeOffset? Last, bool SeenSession);

    /// <summary>One record of a pi transcript: no scan and no refusal when the transcript is of another folder, else the scan with
    /// the record's message; the refusal when the record is malformed.</summary>
    internal static (PiScan? Scan, CostError? Error) PiRecord(string file, Func<string, bool> inFolder, PiScan scan, int line, (JsonElement? Record, CostError? Error) parsed)
    {
        if (parsed.Error != null) return (null, parsed.Error);
        JsonElement record = parsed.Record!.Value;
        if (!scan.SeenSession)
        {
            if (Text(record, "type") != "session") return (null, new CostError.FirstNotHeader(file, line));
            var (cwd, cwdError) = RequiredText(record, file, line, "cwd");
            if (cwdError != null) return (null, cwdError);
            if (!inFolder(cwd!)) return (null, null);
        }
        var (span, spanError) = WidenSpan(record, file, line, scan.First, scan.Last);
        if (spanError != null) return (null, spanError);
        scan = scan with { SeenSession = true, First = span.First, Last = span.Last };
        if (Text(record, "type") != "message" || Text(record, "message", "role") != "assistant") return (scan, null);
        if (MemberAt(record, "message", "usage") is null) return (null, new CostError.NoUsage(file, line));
        var (model, modelError) = RequiredText(record, file, line, "message", "model");
        if (modelError != null) return (null, modelError);
        var (input, inputError) = RequiredNumber(record, file, line, "message", "usage", "input");
        if (inputError != null) return (null, inputError);
        var (output, outputError) = RequiredNumber(record, file, line, "message", "usage", "output");
        if (outputError != null) return (null, outputError);
        var (cacheRead, cacheReadError) = Number(record, file, line, "message", "usage", "cacheRead");
        if (cacheReadError != null) return (null, cacheReadError);
        var (cacheWrite, cacheWriteError) = Number(record, file, line, "message", "usage", "cacheWrite");
        if (cacheWriteError != null) return (null, cacheWriteError);
        var (reasoning, reasoningError) = Number(record, file, line, "message", "usage", "reasoning");
        if (reasoningError != null) return (null, reasoningError);
        Acc acc = ModelAcc(scan.Models, model!).Add(input!.Value, output!.Value, cacheRead ?? 0, cacheWrite ?? 0, reasoning);
        if (MemberAt(record, "message", "usage", "cost", "total") is not { } cm || JsonDoubleAST.JsonReadDouble(cm) is not { } c) return (null, new CostError.NoCostTotal(file, line));
        scan.Models[model!] = acc with { Cost = acc.Cost + c };
        return (scan, null);
    }

    /// <summary>The pi session of one transcript (its lines), or no rows when it is of another folder; pi records the cost of
    /// every message itself.</summary>
    internal static (List<Usage>? Rows, CostError? Error) PiSession(string file, IEnumerable<string> lines, string folder, Func<string, bool> inFolder, DateTimeOffset now)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        string id = name[(name.LastIndexOf('_') + 1)..];
        var scan = new PiScan(new Dictionary<string, Acc>(), null, null, false);
        foreach (var (line, parsed) in JsonLines(file, lines))
        {
            var (next, error) = PiRecord(file, inFolder, scan, line, parsed);
            if (error != null) return (null, error);
            if (next == null) return (new List<Usage>(), null);
            scan = next;
        }
        var (rows, rowsError) = SessionRows("pi", id, folder, scan.Models, scan.First, scan.Last, "pi-recorded", file, now);
        return rowsError != null ? (null, rowsError) : (rows!.Select(r => AddListPrice(r)).ToList(), null);
    }

    /// <summary>The store's usage records (its lines); every record is of the folder (<paramref name="inFolder"/>).</summary>
    internal static (List<Usage>? Rows, CostError? Error) ParseStore(string path, IEnumerable<string> lines, Func<string, bool> inFolder, string folder)
    {
        var result = new List<Usage>();
        foreach (var (line, parsed) in JsonLines(path, lines))
        {
            if (parsed.Error != null) return (null, parsed.Error);
            JsonElement r = parsed.Record!.Value;
            var (recordFolder, folderError) = RequiredText(r, path, line, "folder");
            if (folderError != null) return (null, folderError);
            if (!inFolder(recordFolder!)) return (null, new CostError.StoreFolderMismatch(path, line, recordFolder!, folder));
            var (harness, harnessError) = RequiredText(r, path, line, "harness");
            if (harnessError != null) return (null, harnessError);
            if (!Harnesses.Contains(harness!)) return (null, new CostError.StoreUnknownHarness(path, line, harness!));
            var (sessionId, sessionError) = RequiredText(r, path, line, "sessionId");
            if (sessionError != null) return (null, sessionError);
            var (model, modelError) = RequiredText(r, path, line, "model");
            if (modelError != null) return (null, modelError);
            var (input, inputError) = RequiredNumber(r, path, line, "input");
            if (inputError != null) return (null, inputError);
            var (output, outputError) = RequiredNumber(r, path, line, "output");
            if (outputError != null) return (null, outputError);
            var (cacheRead, cacheReadError) = RequiredNumber(r, path, line, "cacheRead");
            if (cacheReadError != null) return (null, cacheReadError);
            var (cacheWrite, cacheWriteError) = RequiredNumber(r, path, line, "cacheWrite");
            if (cacheWriteError != null) return (null, cacheWriteError);
            var (thinking, thinkingError) = Number(r, path, line, "thinking");
            if (thinkingError != null) return (null, thinkingError);
            if (MemberAt(r, "costUsd") is not { } costMember || JsonDoubleAST.JsonReadDouble(costMember) is not { } cost) return (null, new CostError.StoreNoCost(path, line));
            var (costSource, sourceError) = RequiredText(r, path, line, "costSource");
            if (sourceError != null) return (null, sourceError);
            var (first, firstError) = StampTime(r, path, line, "first");
            if (firstError != null) return (null, firstError);
            var (last, lastError) = StampTime(r, path, line, "last");
            if (lastError != null) return (null, lastError);
            var (snapshot, snapshotError) = StampTime(r, path, line, "snapshotUtc");
            if (snapshotError != null) return (null, snapshotError);
            result.Add(new Usage(harness!, sessionId!, model!, input!.Value, output!.Value, cacheRead!.Value, cacheWrite!.Value, thinking,
                cost, costSource!, first!.Value, last!.Value, recordFolder!, snapshot!.Value, Text(r, "parentSessionId")));
        }
        return (result, null);
    }

    /// <summary>The launch ledger's entries (its lines).</summary>
    internal static (List<LaunchEntry>? Entries, CostError? Error) ParseLaunches(string path, IEnumerable<string> lines)
    {
        var result = new List<LaunchEntry>();
        foreach (var (line, parsed) in JsonLines(path, lines))
        {
            if (parsed.Error != null) return (null, parsed.Error);
            JsonElement r = parsed.Record!.Value;
            var (kind, kindError) = RequiredText(r, path, line, "kind");
            if (kindError != null) return (null, kindError);
            if (!((string[])["Launcher", "Session", "Editor", AttachKind]).Contains(kind)) return (null, new CostError.LaunchKind(path, line, kind!));
            var (startUtc, startError) = StampTime(r, path, line, "startUtc");
            if (startError != null) return (null, startError);
            var (tool, toolError) = RequiredText(r, path, line, "tool");
            if (toolError != null) return (null, toolError);
            var (harness, harnessError) = RequiredText(r, path, line, "harness");
            if (harnessError != null) return (null, harnessError);
            var (folder, folderError) = RequiredText(r, path, line, "folder");
            if (folderError != null) return (null, folderError);
            result.Add(new LaunchEntry(startUtc!.Value, kind!, tool!, harness!, folder!, Text(r, "skill"), Text(r, "group") ?? DefaultGroup, Text(r, "sourceFolder")));
        }
        return (result, null);
    }

    /// <summary>The time of a required text member of a record (lean4: time of requiredText).</summary>
    private static (Instant? Value, CostError? Error) StampTime(JsonElement r, string path, int line, string member)
    {
        var (stamp, error) = RequiredText(r, path, line, member);
        return error != null ? (null, error) : Time(stamp!, path, line);
    }

    private static string StoreLine(Usage u) => JsonTextAST.JsonText(UsageFields(u));

    /// <summary>The store file's text: one line per usage record, in harness, session, model order.</summary>
    internal static string StoreText(List<Usage> rows)
    {
        var text = new StringBuilder();
        foreach (Usage u in rows.OrderBy(u => u.Harness, StringComparer.Ordinal).ThenBy(u => u.SessionId, StringComparer.Ordinal).ThenBy(u => u.Model, StringComparer.Ordinal))
            text.Append(StoreLine(u)).Append('\n');
        return text.ToString();
    }

    /// <summary>Session key (harness, id) to its ledger entry: same harness and folder, the session's first message within
    /// MatchWindow after startUtc, the closest pair first, one entry per session and one session per entry. An Attach entry
    /// (written by a tool run inside a harness that is already running) takes the session that began closest before it,
    /// with no window: the harness it was run from.</summary>
    internal static Dictionary<(string, string), LaunchEntry> MatchLaunches(List<Row> rows, List<LaunchEntry> launches)
    {
        var sessions = rows.GroupBy(r => (r.Usage.Harness, r.Usage.SessionId))
            .Select(g => (Key: g.Key, First: g.Min(r => r.Usage.First), Folder: g.First().Usage.Folder)).ToList();
        var pairs = sessions.SelectMany(s => launches
            .Select(l => (Gap: s.First - l.StartUtc, s.Key, s.Folder, LaunchEntry: l))
            .Where(p => p.LaunchEntry.Harness == p.Key.Harness && SameFolder(p.LaunchEntry.Folder, p.Folder)
                && (p.LaunchEntry.Kind == AttachKind ? p.Gap <= TimeSpan.Zero : p.Gap >= TimeSpan.Zero && p.Gap <= MatchWindow))
            .Select(p => (Gap: p.LaunchEntry.Kind == AttachKind ? -p.Gap : p.Gap, p.Key, p.LaunchEntry)));
        var matched = new Dictionary<(string, string), LaunchEntry>();
        foreach (var p in pairs.OrderBy(p => p.Gap))
        {
            if (matched.ContainsKey(p.Key) || matched.ContainsValue(p.LaunchEntry)) continue;
            matched[p.Key] = p.LaunchEntry;
        }
        return matched;
    }

    /// <summary>Session key (harness, id) to its session group: the group of the ledger entry the session matches, else
    /// DefaultGroup (a session started by hand, or by a launch that named no group). A session that names a parent session
    /// (ParentSessionId, same harness) that is among the rows takes the parent's group instead (the parent's own match or
    /// DefaultGroup; one step, not a chain): codex's approval reviewer writes a second rollout a few seconds after the real one.</summary>
    internal static Dictionary<(string, string), string> SessionGroups(List<Row> rows, List<LaunchEntry> launches)
    {
        var launched = MatchLaunches(rows, launches);
        var own = rows.Select(r => (r.Usage.Harness, r.Usage.SessionId)).Distinct()
            .ToDictionary(k => k, k => launched.TryGetValue(k, out LaunchEntry? l) ? l.Group : DefaultGroup);
        return own.ToDictionary(kv => kv.Key, kv => ParentGroup(rows, own, kv));
    }

    /// <summary>A session's group once its parent is looked at: a session that names a parent session (the first row of it that does; same harness)
    /// that is among the sessions takes the parent's own group (one step, not a chain); else its own group.</summary>
    internal static string ParentGroup(List<Row> rows, Dictionary<(string, string), string> own, KeyValuePair<(string, string), string> kg)
    {
        var parent = rows.FirstOrDefault(r => r.Usage.Harness == kg.Key.Item1 && r.Usage.SessionId == kg.Key.Item2 && r.Usage.ParentSessionId != null)?.Usage.ParentSessionId;
        return parent != null && parent != kg.Key.Item2 && own.TryGetValue((kg.Key.Item1, parent), out string? g) ? g : kg.Value;
    }

    /// <summary>The note a report ends with when transcript records were skipped; nothing when none were.</summary>
    internal static string SkippedNote(int skipped) =>
        skipped == 0 ? "" : $"\n{skipped} transcript records were skipped (a codex token_count whose cumulative counters went down); their tokens are not counted. The records are listed on stderr.\n";

    internal static string RenderGroups(List<Row> rows, List<LaunchEntry> launches, int skipped = 0)
    {
        var of = SessionGroups(rows, launches);
        var sb = new StringBuilder();
        sb.Append("| Group | Sessions | Approx cost (USD) |\n|---|---:|---:|\n");
        foreach (var g in GroupTotals(rows, of))
            sb.Append($"| {g.Name} | {g.Sessions} | {Fixed4(g.Cost)} |\n");
        return sb.Append(SkippedNote(skipped)).ToString();
    }

    internal static string RenderGroupsJson(List<Row> rows, List<LaunchEntry> launches, int skipped = 0)
    {
        var of = SessionGroups(rows, launches);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = NewLine }))
        {
            w.WriteStartObject();
            w.WriteStartArray("groups");
            foreach (var g in GroupTotals(rows, of))
            {
                w.WriteStartObject();
                w.WriteString("name", g.Name);
                w.WriteNumber("sessions", g.Sessions);
                w.WriteNumber("costUsd", g.Cost);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            if (skipped > 0) w.WriteNumber("skippedRecords", skipped);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    internal static string RenderTable(List<Row> rows, List<LaunchEntry> launches, int skipped = 0)
    {
        var launched = MatchLaunches(rows, launches);
        var groups = SessionGroups(rows, launches);
        var sb = new StringBuilder();
        sb.Append("| Session id | Harness | Model | Input | Output | Cache read | Cache write | Thinking | Approx cost (USD) | Start | End | Started by | Group | Source |\n");
        sb.Append("|---|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|\n");
        foreach (Row r in rows)
        {
            Usage u = r.Usage;
            sb.Append($"| {u.SessionId} | {u.Harness} | {u.Model} | {u.Input} | {u.Output} | {u.CacheRead} | {u.CacheWrite} | {u.Thinking} | ")
              .Append(Unpriced(u) ? "unpriced" : Fixed4(u.Cost))
              .Append($" | {Iso(u.First)} | {Iso(u.Last)} | {StartedBy(u, launched)} | {groups[(u.Harness, u.SessionId)]} | {(r.Live ? "live" : "snapshot only")} |\n");
        }
        var all = rows.Select(r => r.Usage).ToList();
        long? thinking = all.Any(u => u.Thinking != null) ? all.Sum(u => u.Thinking ?? 0) : null;
        sb.Append($"| **TOTAL** | | | {all.Sum(u => u.Input)} | {all.Sum(u => u.Output)} | {all.Sum(u => u.CacheRead)} | {all.Sum(u => u.CacheWrite)} | {thinking} | {Fixed4(all.Sum(u => u.Cost))} | | | | | |\n");
        var unpriced = all.Where(Unpriced).Select(u => $"{u.Harness} {u.Model}").Distinct().Order(StringComparer.Ordinal).ToList();
        if (unpriced.Count > 0)
            sb.Append($"\n{all.Count(Unpriced)} rows are unpriced: ccusage {CcusagePinned} has no price for {string.Join(", ", unpriced)}; their cost is not in TOTAL.\n");
        var defaulted = all.Where(u => u.CostSource.Contains("+default:")).Select(u => $"{u.Harness} {u.Model} (priced as {u.CostSource[(u.CostSource.IndexOf("+default:", StringComparison.Ordinal) + 9)..]})").Distinct().Order(StringComparer.Ordinal).ToList();
        if (defaulted.Count > 0)
            sb.Append($"\n{defaulted.Count} kinds of rows use a default price, so their cost may not be accurate: {string.Join(", ", defaulted)}.\n");
        return sb.Append(SkippedNote(skipped)).ToString();
    }

    internal static string RenderJson(List<Row> rows, List<LaunchEntry> launches, int skipped = 0)
    {
        var launched = MatchLaunches(rows, launches);
        var groups = SessionGroups(rows, launches);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = NewLine }))
        {
            w.WriteStartObject();
            w.WriteStartArray("rows");
            foreach (Row r in rows)
            {
                w.WriteStartObject();
                UsageFields(r.Usage)(w);
                w.WriteString("startedBy", StartedBy(r.Usage, launched));
                w.WriteString("group", groups[(r.Usage.Harness, r.Usage.SessionId)]);
                w.WriteString("source", r.Live ? "live" : "snapshot only");
                w.WriteBoolean("unpriced", Unpriced(r.Usage));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            var all = rows.Select(r => r.Usage).ToList();
            w.WriteStartObject("total");
            w.WriteNumber("input", all.Sum(u => u.Input));
            w.WriteNumber("output", all.Sum(u => u.Output));
            w.WriteNumber("cacheRead", all.Sum(u => u.CacheRead));
            w.WriteNumber("cacheWrite", all.Sum(u => u.CacheWrite));
            if (all.Any(u => u.Thinking != null)) w.WriteNumber("thinking", all.Sum(u => u.Thinking ?? 0)); else w.WriteNull("thinking");
            w.WriteNumber("costUsd", all.Sum(u => u.Cost));
            w.WriteEndObject();
            // the newest session (the one running now), and the session group it belongs to with that group's total: what the
            // Arshu bar shows. No session yet: the default group, empty.
            var current = NewestSession(rows, groups);
            string group = current?.Group ?? DefaultGroup;
            w.WriteStartObject("group");
            w.WriteString("name", group);
            w.WriteNumber("sessions", groups.Count(kv => kv.Value == group));
            w.WriteNumber("costUsd", rows.Where(r => groups[(r.Usage.Harness, r.Usage.SessionId)] == group).Sum(r => r.Usage.Cost));
            w.WriteEndObject();
            if (current is not { } c) w.WriteNull("session");
            else
            {
                w.WriteStartObject("session");
                w.WriteString("harness", c.Newest.Harness);
                w.WriteString("sessionId", c.Newest.SessionId);
                w.WriteString("group", c.Group);
                w.WriteString("first", Iso(c.First));
                w.WriteNumber("costUsd", c.Cost);
                w.WriteEndObject();
            }
            if (skipped > 0) w.WriteNumber("skippedRecords", skipped);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>What a run prints: the groups (--groups) or the rows, as JSON (--json) or a table.</summary>
    internal static string RenderReport(bool groups, bool json, List<Row> rows, List<LaunchEntry> launches, int skipped = 0) =>
        groups ? (json ? RenderGroupsJson(rows, launches, skipped) : RenderGroups(rows, launches, skipped))
            : json ? RenderJson(rows, launches, skipped) : RenderTable(rows, launches, skipped);

    /// <summary>Merges the live rows into the stored ones. Unless ccusage priced them (<paramref name="updateCost"/>), a live row
    /// whose tokens did not change since the store keeps the store's cost.</summary>
    internal static List<Row> MergeLive(List<Usage> live, List<Usage> stored, bool updateCost) =>
        Merge(updateCost ? live : live.Select(l => KeepStoredCost(l, stored)).ToList(), stored);

    // ---- attached sessions: a harness that keeps running in folder S while its cost is attributed to folder X ---------

    /// <summary>A span of an attached session's time that a folder owns: records timestamped From (inclusive) up to Until (exclusive; null: no end).</summary>
    internal sealed record Window(DateTimeOffset From, DateTimeOffset? Until);

    /// <summary>An Attach line that moves a running harness's cost to the folder of the ledger it is in (written by --folder inside a harness).</summary>
    internal static bool IsFolderAttach(LaunchEntry l) => l.Kind == AttachKind && l.SourceFolder != null;

    /// <summary>The folder Attach entries that name <paramref name="source"/> as the folder their harness started in, from the given ledgers'
    /// entries (the attach target's ledger and the source folder's own, which holds a copy of every such line), each once, oldest first.</summary>
    internal static List<LaunchEntry> AttachPool(IEnumerable<LaunchEntry> entries, string source) =>
        entries.Where(l => IsFolderAttach(l) && SameFolder(l.SourceFolder!, source)).Distinct().OrderBy(l => l.StartUtc).ToList();

    /// <summary>The session of an Attach entry: the one that began closest before it (no window; a tie goes to the smaller id).</summary>
    internal static string? AttachOwner(List<(string Id, DateTimeOffset First)> sessions, LaunchEntry e)
    {
        string? owner = null;
        DateTimeOffset ownerFirst = default;
        foreach (var s in sessions)
        {
            if (s.First > e.StartUtc) continue;
            if (owner == null || s.First > ownerFirst || (s.First == ownerFirst && string.CompareOrdinal(s.Id, owner) < 0)) { owner = s.Id; ownerFirst = s.First; }
        }
        return owner;
    }

    /// <summary>The folders whose harnesses were attached to <paramref name="folder"/>: the SourceFolder of each folder Attach entry that names it as
    /// target, each once, in ledger order; never the folder itself.</summary>
    internal static List<string> AttachSources(List<LaunchEntry> launches, string folder)
    {
        var sources = new List<string>();
        foreach (LaunchEntry l in launches)
            if (IsFolderAttach(l) && SameFolder(l.Folder, folder) && !SameFolder(l.SourceFolder!, folder) && !sources.Exists(x => SameFolder(x, l.SourceFolder!))) sources.Add(l.SourceFolder!);
        return sources;
    }

    /// <summary>Session id to its Attach entries, oldest first: each entry of the pool of the harness belongs to the session that began closest
    /// before it (the Attach rule of MatchLaunches, without the one-entry-per-session limit: a session can be attached again; a tie goes to the
    /// smaller id). Only sessions with an entry are listed.</summary>
    internal static Dictionary<string, List<LaunchEntry>> OwnedEntries(List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> pool, string harness)
    {
        var owned = new Dictionary<string, List<LaunchEntry>>();
        foreach (LaunchEntry e in pool.Where(e => e.Harness == harness))
        {
            string? owner = AttachOwner(sessions, e);
            if (owner == null) continue;
            if (!owned.TryGetValue(owner, out var list)) owned[owner] = list = new List<LaunchEntry>();
            list.Add(e);
        }
        return owned;
    }

    /// <summary>Session id to the windows of <paramref name="target"/>: a session's entries (OwnedEntries) cut each other: an entry to the
    /// target opens a window that the next entry of the session, to any folder, closes. Only sessions with a window of the target are listed.</summary>
    internal static Dictionary<string, List<Window>> AttachWindows(List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> pool, string harness, string target)
    {
        var result = new Dictionary<string, List<Window>>();
        foreach (var (id, list) in OwnedEntries(sessions, pool, harness))
        {
            var windows = new List<Window>();
            for (int i = 0; i < list.Count; i++)
                if (SameFolder(list[i].Folder, target)) windows.Add(new Window(list[i].StartUtc, i + 1 < list.Count ? list[i + 1].StartUtc : null));
            if (windows.Count > 0) result[id] = windows;
        }
        return result;
    }

    /// <summary>Session id to the windows the source folder keeps of a session that was attached away: from the start of the transcript to its first
    /// entry, then each entry that names the source folder itself up to the next entry. What another folder's entries own is not in them. Only sessions
    /// with an entry are listed (a session never attached keeps all of it).</summary>
    internal static Dictionary<string, List<Window>> OwnWindows(List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> pool, string harness, string source)
    {
        var result = new Dictionary<string, List<Window>>();
        foreach (var (id, list) in OwnedEntries(sessions, pool, harness))
        {
            var windows = new List<Window> { new Window(DateTimeOffset.UnixEpoch, list[0].StartUtc) };
            for (int i = 0; i < list.Count; i++)
                if (SameFolder(list[i].Folder, source)) windows.Add(new Window(list[i].StartUtc, i + 1 < list.Count ? list[i + 1].StartUtc : null));
            result[id] = windows;
        }
        return result;
    }

    /// <summary>The sessions whose window of <paramref name="target"/> is still open (no later entry closed it): the harness is working for the target now.</summary>
    internal static List<string> OpenAttached(List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> pool, string harness, string target) =>
        AttachWindows(sessions, pool, harness, target).Where(w => w.Value.Exists(x => x.Until == null)).Select(w => w.Key).ToList();

    /// <summary>The time of a transcript line's own "timestamp"; null for a line with none or one that is no record (the scan of the line says why).</summary>
    private static DateTimeOffset? LineTime(string line)
    {
        foreach (var (_, parsed) in JsonLines("", new[] { line }))
            if (parsed.Record is { } record && Text(record, "timestamp") is { } stamp) return Time(stamp, "", 0).Value;
        return null;
    }

    /// <summary>The lines whose record is timestamped before <paramref name="t"/>, in file order, and the lines with no timestamp: chosen by each
    /// record's own time, not by a prefix of the file, so a transcript written out of time order is cut right (a record of a later time that
    /// stands early in the file is left out, an earlier one that stands late is kept). A codex transcript carries cumulative counters: its kept
    /// records are read in file order, so what a record adds is its growth over the last kept one.</summary>
    internal static List<string> LinesBefore(IEnumerable<string> lines, DateTimeOffset t) =>
        lines.Where(line => LineTime(line) is not { } stamp || stamp < t).ToList();

    /// <summary>What the session grew by between two prefixes of its transcript: the rows of <paramref name="after"/> less those of the same model in <paramref name="before"/>.</summary>
    internal static List<Usage> DiffRows(List<Usage> after, List<Usage> before) =>
        after.Select(a =>
        {
            Usage? b = before.Find(x => x.Model == a.Model);
            return b == null ? a : a with
            {
                Input = a.Input - b.Input, Output = a.Output - b.Output, CacheRead = a.CacheRead - b.CacheRead, CacheWrite = a.CacheWrite - b.CacheWrite,
                Thinking = a.Thinking == null ? null : a.Thinking - (b.Thinking ?? 0), Cost = a.Cost - b.Cost
            };
        }).ToList();

    /// <summary>One row per model: the rows of a model added up.</summary>
    internal static List<Usage> SumRows(List<Usage> rows) =>
        rows.GroupBy(r => r.Model).Select(g => g.Skip(1).Aggregate(g.First(), (s, r) => s with
        {
            Input = s.Input + r.Input, Output = s.Output + r.Output, CacheRead = s.CacheRead + r.CacheRead, CacheWrite = s.CacheWrite + r.CacheWrite,
            Thinking = s.Thinking == null && r.Thinking == null ? null : (s.Thinking ?? 0) + (r.Thinking ?? 0), Cost = s.Cost + r.Cost
        })).ToList();

    /// <summary>The price of a window of a session that ccusage priced whole (--updatecost): the window at the built-in list price, times what
    /// ccusage charged the session over the list price of the whole session (per model for claude; for codex per session, ccusage prices a
    /// codex session as a whole). A window that is the whole session costs what ccusage says. The share is taken as the same for every kind of token,
    /// so a window whose mix of tokens differs much from the session's is an estimate; CostSource "ccusage-scaled" says so. A session the list
    /// prices at nothing keeps the list price.</summary>
    internal static Func<Usage, Usage> ScaledPrice(List<Usage> full, List<Usage> ccusageFull)
    {
        var plain = full.Select(u => PlainPrice(u)).ToList();
        return u =>
        {
            Func<Usage, bool> same = x => x.Harness == "codex" || x.Model == u.Model;
            double listed = plain.Where(same).Sum(x => x.Cost);
            double charged = ccusageFull.Where(same).Sum(x => x.Cost);
            Usage p = PlainPrice(u);
            return p with { Cost = p.Cost * (listed > 0 ? charged / listed : 1), CostSource = "ccusage-scaled" };
        };
    }

    /// <summary>The rows less every session that <paramref name="replacements"/> holds a row of (same harness and session id): a session that the
    /// attach windows cut is counted as its windows say, whatever the rows it had before.</summary>
    internal static List<Usage> WithoutSessions(List<Usage> rows, List<Usage> replacements) =>
        rows.Where(r => !replacements.Exists(x => x.Harness == r.Harness && x.SessionId == r.SessionId)).ToList();

    /// <summary>The rows of an attached session that fall in the windows: for each window what the session grew by from its start to its end
    /// (<paramref name="rowsBefore"/> gives the rows of the transcript's records before a time, none when there are none; an open window ends
    /// with the whole session, <paramref name="full"/>), priced by <paramref name="price"/>. Records outside the windows are not counted, and
    /// are not an error. The span stays that of the whole session, so the session still matches its Attach entry; a session with nothing
    /// in its windows is one row of NoModel.</summary>
    internal static List<Usage> WindowedRows(List<Usage> full, List<Window> windows, Func<DateTimeOffset, List<Usage>> rowsBefore, Func<Usage, Usage> price)
    {
        var parts = new List<Usage>();
        foreach (Window w in windows)
            parts.AddRange(DiffRows(w.Until is { } until ? rowsBefore(until) : full, rowsBefore(w.From)));
        if (full.Count == 0) return new List<Usage>();
        Usage whole = full[0];
        var counted = SumRows(parts).Where(r => r.Model != NoModel && (r.Tokens != 0 || r.Cost != 0))
            .Select(r => price(r with { First = whole.First, Last = whole.Last })).ToList();
        return counted.Count > 0 ? counted
            : new List<Usage> { whole with { Model = NoModel, Input = 0, Output = 0, CacheRead = 0, CacheWrite = 0, Thinking = null, Cost = 0 } };
    }

    // ---- the effects: files, ccusage, the lock, the console -----------------------------------------------------------

    /// <summary>The test "this record's folder is <paramref name="folder"/> or under it": both sides normalized (NormalizeFolder), so a
    /// transcript's path spelled with the other separator, or with a trailing one, still launched (UnderFolder).</summary>
    private static Func<string, bool> InFolder(string folder)
    {
        string wanted = NormalizeFolder(folder);
        return cwd => UnderFolder(NormalizeFolder(cwd), wanted);
    }

    /// <summary>The pid a lock file's text names: digits only and no more than Int32 holds; null otherwise.</summary>
    internal static int? LockPid(string held) => int.TryParse(held, NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ? pid : null;

    /// <summary>One attempt per unit of fuel to take the lock file.</summary>
    internal static (bool Acquired, int OwnerPid) AcquireLockWith(string path, int pid, int fuel) =>
        Enumerable.Range(0, Math.Max(fuel, 0)).Select(_ => LockAttempt(path, pid)).FirstOrDefault(attempt => attempt != null) ?? throw new IOException(StaleText(path));

    /// <summary>The end of an attempt that created the lock file: this pid holds it.</summary>
    internal static (bool Acquired, int OwnerPid)? LockTaken(int pid, bool created) => created ? (true, pid) : null;

    /// <summary>The pid a lock file's text names, or why it names none.</summary>
    internal static (int? Pid, string? Error) LockOwner(string path, string held) =>
        LockPid(held) is { } pid ? (pid, null) : (null, $"{path}: the lock does not hold a pid (\"{held}\")");

    /// <summary>The end of an attempt that found a live owner: the lock stays with it.</summary>
    internal static (bool Acquired, int OwnerPid)? LockAlive(int owner, bool alive) => alive ? (false, owner) : null;

    /// <summary>Why the attempts ended with no lock: every stale lock they removed was taken again.</summary>
    internal static string StaleText(string path) => $"{path}: the stale lock could not be replaced";

    /// <summary>Tries to create the lock file: it ends the attempt when it is created.</summary>
    static (bool Acquired, int OwnerPid)? TakeStage(string path, int pid) => LockTaken(pid, TryCreateLock(path, pid));

    /// <summary>Reads the pid the lock file names: a live owner ends the attempt.</summary>
    static (bool Acquired, int OwnerPid)? OwnerStage(string path)
    {
        var (owner, error) = LockOwner(path, ReadLockText(path));
        if (owner is not { } pid) throw new InvalidDataException(error);
        return LockAlive(pid, PidAlive(pid));
    }

    /// <summary>Removes the stale lock file; the attempt goes on.</summary>
    static (bool Acquired, int OwnerPid)? StaleStage(string path)
    {
        RemoveFile(path);
        return null;
    }

    /// <summary>One attempt to take the lock file: the first stage that ends it decides.</summary>
    static (bool Acquired, int OwnerPid)? LockAttempt(string path, int pid)
    {
        var stages = new List<Func<(bool Acquired, int OwnerPid)?>> { () => TakeStage(path, pid), () => OwnerStage(path), () => StaleStage(path) };
        return stages.Select(stage => stage()).FirstOrDefault(result => result != null);
    }

    /// <summary>Takes the lock file (the pid inside). A lock whose pid is not alive is stale and replaced; a live one is
    /// left alone and its pid returned.</summary>
    internal static (bool Acquired, int OwnerPid) AcquireLock(string path, int pid)
    {
        MakeDir(Path.GetDirectoryName(path)!);
        return AcquireLockWith(path, pid, 2);
    }

    /// <summary>The transcript files of one source folder's attached sessions whose window of the folder is open (AttachedFiles).</summary>
    internal static List<string> AttachedFrom(string home, string folder, string harness, List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> launches, string source)
    {
        var theirs = ReadLaunches(Combine(Combine(source, StoreFolder), LaunchesFile));
        var opened = OpenAttached(sessions, LivePool(source, AttachPool(launches.Concat(theirs), source)), harness, folder);
        var files = SourceFiles(harness, home, source, InFolder(source));
        return files.Where(f => opened.Exists(id => f.EndsWith(id + ".jsonl", StringComparison.Ordinal))).ToList();
    }

    /// <summary>The transcript files of the harness sessions attached to the folder whose window is still open (the harness works for the folder
    /// now, though its transcript is filed under another folder): the watcher counts their writes as the folder's own activity.</summary>
    internal static List<string> AttachedFiles(string home, string folder, string harness, List<Row> rows)
    {
        var launches = ReadLaunches(Combine(Combine(folder, StoreFolder), LaunchesFile));
        var sessions = rows.Where(r => r.Usage.Harness == harness).GroupBy(r => r.Usage.SessionId).Select(g => (g.Key, g.Min(r => r.Usage.First))).ToList();
        return AttachSources(launches, folder).SelectMany(source => AttachedFrom(home, folder, harness, sessions, launches, source)).ToList();
    }

    /// <summary>The transcripts among the files that belong to one of the sessions: the file name ends in the session id.</summary>
    internal static List<string> RolloutsOf(List<string> ids, List<string> files) =>
        files.Where(f => ids.Exists(id => Path.GetFileName(f).EndsWith(id + ".jsonl", StringComparison.Ordinal))).ToList();

    /// <summary>The newest of the times; null for none.</summary>
    internal static DateTimeOffset? NewestInstant(List<DateTimeOffset> times)
    {
        DateTimeOffset? newest = null;
        foreach (DateTimeOffset t in times)
            if (newest == null || t > newest) newest = t;
        return newest;
    }

    /// <summary>The newest write time of the transcripts of the rows' sessions (and of the folder's Claude and pi files).</summary>
    internal static DateTimeOffset? LatestChange(string home, string folder, string harness, List<Row> rows)
    {
        var ids = rows.Where(r => r.Usage.Harness == harness).Select(r => r.Usage.SessionId).Distinct().ToList();
        var plain = TranscriptDirs(harness, home, folder).SelectMany(Jsonl).ToList();
        var rollouts = RolloutRoots(harness, home).Where(DirExists).SelectMany(root => RolloutsOf(ids, RolloutFiles(root).ToList())).ToList();
        var attached = AttachedFiles(home, folder, harness, rows);
        return NewestInstant(plain.Concat(rollouts).Concat(attached).Select(LastWrite).ToList());
    }

    /// <summary>Sleeps a quarter of a second at a time, as many times as the fuel, and not once more after a cancellation.</summary>
    internal static void WaitFor(Func<bool> isCancelled, int fuel)
    {
        for (; fuel > 0; fuel--)
        {
            if (isCancelled()) return;
            Thread.Sleep(250);
        }
    }

    /// <summary>The log text of one snapshot of a watched harness: its sessions and total cost, marked when it is the final one.</summary>
    internal static string SnapshotText(string harness, bool cancelled, List<Row> rows) =>
        $"snapshot {harness}{(cancelled ? " final" : "")} sessions={rows.Select(r => r.Usage.SessionId).Distinct().Count()} totalCostUsd={Fixed4(rows.Sum(r => r.Usage.Cost))}";

    /// <summary>Whether the watcher is idle: the last change (the start of the watch when there is none later) is not after the snapshot and
    /// the idle time has passed since it.</summary>
    internal static bool IdleOver(DateTimeOffset started, DateTimeOffset? latest, DateTimeOffset snapshotAt, DateTimeOffset now, TimeSpan idle)
    {
        DateTimeOffset change = latest is { } t && t > started ? t : started;
        return change <= snapshotAt && now - change >= idle;
    }

    /// <summary>The lock file and the log of a watch: under the store folder, one lock per harness.</summary>
    internal static (string Lock, string Log) WatchPaths(string folder, string harness) =>
        (Combine(Combine(folder, StoreFolder), $"watch-{harness}.lock"), Combine(Combine(folder, StoreFolder), "watch.log"));

    /// <summary>What a watch that did not get the lock says: another watcher holds it.</summary>
    internal static string? AlreadyWatching(bool acquired, int owner) => acquired ? null : $"already watching, pid {owner}";

    /// <summary>The folder of the store that holds the watcher's copies of its program, one folder per build.</summary>
    internal const string WatcherFolder = "watcher";

    /// <summary>Where the watch of a folder keeps the copies of its program: &lt;folder&gt;/.arshu-cost/watcher.</summary>
    internal static string WatcherRoot(string folder) => Combine(Combine(folder, StoreFolder), WatcherFolder);

    /// <summary>The name of a build's copy: the size of the program (of its assembly here) and the ticks of its last write.</summary>
    internal static string WatcherKey(long size, Instant written) => $"{size}-{(written - DateTimeOffset.UnixEpoch).Ticks}";

    /// <summary>The mark of a copy being made: &lt;build&gt;.staging&lt;pid&gt;.</summary>
    internal const string StagingMark = ".staging";

    /// <summary>How old a copy in the making may be before it is taken as abandoned: ten minutes.</summary>
    internal static readonly TimeSpan StagingAge = TimeSpan.FromMinutes(10);

    /// <summary>Whether a copy folder of another build is removed: any but a copy in the making younger than StagingAge (another launch's).</summary>
    internal static bool Prunable(string name, Instant written, Instant now) =>
        name.Split(StagingMark).Length == 1 || now - written >= StagingAge;

    /// <summary>The watch log line of a watch that moved to its copy.</summary>
    internal static string MovedText(string copy) => $"watch moved to {copy}";

    /// <summary>The mark of a copy folder set aside to be removed: &lt;build&gt;.removed&lt;pid&gt;.</summary>
    internal const string RemovedMark = ".removed";

    /// <summary>Where a copy folder is set aside before it is removed: &lt;folder&gt;.removed&lt;pid&gt;, or the folder itself when it was set
    /// aside already (a copy a watcher still ran from when it was moved, which only now can go), so its name never grows.</summary>
    internal static string AsideOf(string folder, int pid) =>
        folder.Split(RemovedMark).Length == 1 ? $"{folder}{RemovedMark}{pid}" : folder;

    /// <summary>The watch log line of a copy of another build that could not be removed (a watcher still runs from it): a later watch
    /// removes it.</summary>
    internal static string KeptText(string folder, string reason) => $"watch copy kept: {folder} ({reason})";

    /// <summary>The end of a round of a cancelled watch: the exit code 0 after its final snapshot.</summary>
    internal static int? CancelExit(bool cancelled) => cancelled ? 0 : null;

    /// <summary>The log line of a watch that ended idle, none while it is not idle.</summary>
    internal static string? IdleEnd(string harness, bool idle) => idle ? $"watch {harness} ended: idle" : null;

    /// <summary>How many quarter seconds a watch sleeps between its snapshots.</summary>
    internal static int SleepFuel(TimeSpan interval) => (int)((interval.Ticks / 10000 + 249) / 250);

    /// <summary>Whether the loop goes on: while no round ended the watch.</summary>
    internal static bool LoopStep(int? round) => round == null;

    /// <summary>What a watch runs on: its log, its harness, its intervals, when it started and the three effects it calls (the snapshot, the newest
    /// change and the cancellation).</summary>
    private sealed record WatchRun(string Log, string Harness, TimeSpan Interval, TimeSpan Idle, DateTimeOffset Started, Func<List<Row>> Snapshot,
        Func<List<Row>, DateTimeOffset?> LatestChange, Func<bool> IsCancelled);

    /// <summary>Appends one line to the watch log.</summary>
    private static void WatchAppend(WatchRun w, string text) => AppendLog(w.Log, LogLine(DateTimeOffset.UtcNow, text));

    /// <summary>Takes one snapshot of the harness's rows and logs it.</summary>
    private static (bool Cancelled, DateTimeOffset SnapshotAt, List<Row> Rows) SnapshotStage(WatchRun w)
    {
        bool cancelled = w.IsCancelled();
        DateTimeOffset snapshotAt = DateTimeOffset.UtcNow;
        var rows = w.Snapshot().Where(r => r.Usage.Harness == w.Harness).ToList();
        WatchAppend(w, SnapshotText(w.Harness, cancelled, rows));
        return (cancelled, snapshotAt, rows);
    }

    /// <summary>Ends the watch when nothing changed since the snapshot for the idle time.</summary>
    private static int? IdleStage(WatchRun w, DateTimeOffset snapshotAt, List<Row> rows)
    {
        bool idle = IdleOver(w.Started, w.LatestChange(rows), snapshotAt, DateTimeOffset.UtcNow, w.Idle);
        string? ending = IdleEnd(w.Harness, idle);
        if (ending != null) WatchAppend(w, ending);
        return ending == null ? null : 0;
    }

    /// <summary>Sleeps until the next snapshot; the watch goes on.</summary>
    private static int? WaitStage(WatchRun w)
    {
        WaitFor(w.IsCancelled, SleepFuel(w.Interval));
        return null;
    }

    /// <summary>One round of the watch: a snapshot, then the first of the cancellation, the idle end and the sleep that decides.</summary>
    private static int? WatchRound(WatchRun w)
    {
        var (cancelled, snapshotAt, rows) = SnapshotStage(w);
        var stages = new List<Func<int?>> { () => CancelExit(cancelled), () => IdleStage(w, snapshotAt, rows), () => WaitStage(w) };
        return stages.Select(stage => stage()).FirstOrDefault(round => round != null);
    }

    /// <summary>Rounds until one ends the watch; its exit code.</summary>
    private static int WatchLoop(WatchRun w)
    {
        int? ended;
        do ended = WatchRound(w);
        while (LoopStep(ended));
        return ended ?? 0;
    }

    /// <summary>A failing snapshot is logged with its cause and ends the watcher with exit 1.</summary>
    private static int WatchFailed(WatchRun w, Exception e)
    {
        WatchAppend(w, $"ERROR {w.Harness}: {e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}");
        WriteErr("ArshuCostAST: " + e.Message);
        return 1;
    }

    /// <summary>The watch that holds the lock: logs its start, loops, and gives the lock back however it ends.</summary>
    private static int Watching(WatchRun w, string lockPath, int pid)
    {
        try
        {
            WatchAppend(w, $"watch {w.Harness} started pid={pid} interval={w.Interval} idle={w.Idle}");
            return WatchLoop(w);
        }
        catch (Exception e)
        {
            return WatchFailed(w, e);
        }
        finally
        {
            ReleaseLock(lockPath, pid);
        }
    }

    /// <summary>Says another watcher holds the lock; the exit code is 0.</summary>
    private static int ReportWatching(string text)
    {
        WriteOut(text);
        return 0;
    }

    /// <summary>Ctrl-C and termination cancel the token (InstallCancel); the loop looks at it wherever it waits (lean4 cancelSeen, which folds the native flag into the token).</summary>
    internal static bool CancelSeen(CancellationToken cancel) => cancel.IsCancellationRequested;

    /// <summary>Starts the watch that holds the lock.</summary>
    private static int WatchSession(string lockPath, string log, string harness, TimeSpan interval, TimeSpan idle, Func<List<Row>> snapshot,
        Func<List<Row>, DateTimeOffset?> latestChange, CancellationToken cancel, int pid) =>
        Watching(new WatchRun(log, harness, interval, idle, DateTimeOffset.UtcNow, snapshot, latestChange, () => CancelSeen(cancel)), lockPath, pid);

    /// <summary>The watcher: one per folder and harness (lock file), snapshots every interval, ends (exit 0) once nothing
    /// changed for the idle time and a snapshot was taken after the last change, or on cancellation after a final snapshot.
    /// A failing snapshot is logged with its cause and ends the watcher with exit 1.</summary>
    internal static int Watch(string folder, string harness, TimeSpan interval, TimeSpan idle, Func<List<Row>> snapshot,
        Func<List<Row>, DateTimeOffset?> latestChange, CancellationToken cancel)
    {
        var (lockPath, log) = WatchPaths(folder, harness);
        int pid = ProcessId();
        var (acquired, owner) = AcquireLock(lockPath, pid);
        return AlreadyWatching(acquired, owner) is { } text ? ReportWatching(text) : WatchSession(lockPath, log, harness, interval, idle, snapshot, latestChange, cancel, pid);
    }

    /// <summary>The programs that must be on the PATH before bunx is probed: none on Windows, where the shell finds it.</summary>
    internal static List<string> BunxLookups(bool windows) => windows ? new List<string>() : new List<string> { "bunx" };

    /// <summary>bunx where it is installed and runs, otherwise npx, which every machine with Node has.</summary>
    private static bool BunxAvailable() => BunxLookups(OperatingSystem.IsWindows()).All(OnPath) && BunxProbe();

    /// <summary>How a command is started: through cmd.exe on Windows (a script such as npx.cmd is no program of its own), directly elsewhere.</summary>
    internal static (string Command, string[] Args) ShellCommand(bool windows, string command, IEnumerable<string> args) =>
        windows ? ("cmd.exe", new[] { "/c", command }.Concat(args).ToArray()) : (command, args.ToArray());

    /// <summary>Whether `bunx --version` runs and succeeds.</summary>
    internal static bool BunxProbe()
    {
        try
        {
            var (file, args) = ShellCommand(OperatingSystem.IsWindows(), "bunx", new[] { "--version" });
            using var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true })!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new InvalidOperationException($"cannot run bunx, which is on the PATH: {e.Message}");
        }
    }

    /// <summary>The runner of ccusage and the arguments it takes before the package.</summary>
    internal static (string Command, string[] Prefix) RunnerOf(bool bunx) =>
        bunx ? ("bunx", Array.Empty<string>()) : ("npx", new[] { "-y" });

    private static (string Command, string[] Prefix) Runner() => RunnerOf(BunxAvailable());

    private static string Ccusage(string tool)
    {
        var (command, runnerArgs) = Runner();
        var (file, args) = ShellCommand(OperatingSystem.IsWindows(), command, runnerArgs.Concat(CcusageArgs(tool)));
        var start = new ProcessStartInfo(file, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        var (json, error) = CcusageJson(tool, RunProcess(start, $"ccusage {tool} session"));
        Raise(error);
        return json!;
    }

    /// <summary>The shell's end of a refusal: the exception of its kind (lean4 IO.ofExcept).</summary>
    private static void Raise(CostError? error)
    {
        if (error != null) throw ToException(error);
    }

    /// <summary>The rows of the transcripts, in file-name order: each file is read whole and turned into its session's rows.</summary>
    internal static List<Usage> ReadSessions(IEnumerable<string> files, Func<string, IEnumerable<string>, (List<Usage>? Rows, CostError? Error)> session)
    {
        var result = new List<Usage>();
        foreach (string file in files)
        {
            var (rows, error) = session(file, ReadLines(file));
            Raise(error);
            result.AddRange(rows!);
        }
        return result;
    }

    /// <summary>The folders whose rollout transcripts a harness files: codex's sessions folder; none for the others.</summary>
    internal static List<string> RolloutRoots(string harness, string home) =>
        harness == "codex" ? new List<string> { Combine(Combine(home, ".codex"), "sessions") } : new List<string>();

    /// <summary>The folders whose transcripts are listed for a harness and the folder it works in: Claude's and pi's folder for it; none for
    /// codex, which files by date (RolloutRoots).</summary>
    internal static List<string> TranscriptDirs(string harness, string home, string folder) =>
        harness == "codex" ? new List<string>()
        : new List<string> { harness == "claude" ? ClaudeDir(Combine(Combine(home, ".claude"), "projects"), folder) : PiDir(Combine(Combine(Combine(home, ".pi"), "agent"), "sessions"), folder) };

    internal static List<Usage> ReadClaude(string projectsRoot, string folder, DateTimeOffset now)
    {
        string dir = ClaudeDir(projectsRoot, folder);
        if (!DirExists(dir)) return new List<Usage>();
        Func<string, bool> inFolder = InFolder(folder);
        return ReadSessions(Jsonl(dir).OrderBy(f => f, StringComparer.Ordinal), (file, lines) => ClaudeSession(file, lines, folder, inFolder, now));
    }

    /// <summary>The file itself when it is a rollout of the folder, decided from its first lines alone; nothing for a directory or a rollout
    /// of another folder.</summary>
    internal static List<string> RolloutsInside(Func<string, bool> inside, string file)
    {
        if (DirExists(file)) return new List<string>();
        var (member, error) = CodexInFolder(file, ReadHeadLines(file), inside);
        Raise(error);
        return member!.Value ? new List<string> { file } : new List<string>();
    }

    /// <summary>The rows and the skipped records of several reads, each in the order of the reads.</summary>
    internal static (List<Usage> Rows, List<string> Skipped) JoinShares(IEnumerable<(List<Usage> Rows, List<string> Skipped)> shares)
    {
        var all = shares.ToList();
        return (all.SelectMany(s => s.Rows).ToList(), all.SelectMany(s => s.Skipped).ToList());
    }

    /// <summary>The rows and skipped records of one rollout file: none for one that is not the folder's (RolloutsInside).</summary>
    internal static (List<Usage> Rows, List<string> Skipped) ReadRollout(string folder, Func<string, bool> inside, DateTimeOffset now, string file)
    {
        return JoinShares(RolloutsInside(inside, file).Select(wanted =>
        {
            var (session, error) = CodexSession(wanted, ReadLines(wanted), folder, inside, now);
            Raise(error);
            return session!.Value;
        }));
    }

    internal static (List<Usage> Rows, List<string> Skipped) ReadCodex(string sessionsRoot, string folder, DateTimeOffset now)
    {
        var result = new List<Usage>();
        var skipped = new List<string>();
        if (!DirExists(sessionsRoot)) return (result, skipped);
        Func<string, bool> inFolder = InFolder(folder);
        foreach (string file in RolloutFiles(sessionsRoot).OrderBy(f => f, StringComparer.Ordinal))
        {
            var (rows, skips) = ReadRollout(folder, inFolder, now, file);
            result.AddRange(rows);
            skipped.AddRange(skips);
        }
        return (result, skipped);
    }

    internal static List<Usage> ReadPi(string sessionsRoot, string folder, DateTimeOffset now)
    {
        string dir = PiDir(sessionsRoot, folder);
        if (!DirExists(dir)) return new List<Usage>();
        Func<string, bool> inFolder = InFolder(folder);
        return ReadSessions(Jsonl(dir).OrderBy(f => f, StringComparer.Ordinal), (file, lines) => PiSession(file, lines, folder, inFolder, now));
    }

    /// <summary>The ccusage tool that prices the rows: the harness's, when ccusage is asked for and there is a row to price.</summary>
    internal static string? PricingTool(List<Usage> rows, bool updateCost, string tool) => updateCost && rows.Count > 0 ? tool : null;

    /// <summary>The rows of one harness, priced: from their tokens with the built-in table, or with the pinned ccusage's numbers
    /// (<paramref name="updateCost"/>); none when there are none.</summary>
    internal static List<Usage> PriceLive(List<Usage> rows, bool updateCost, string tool, Func<List<Usage>, string, (List<Usage>? Rows, CostError? Error)> applyCost)
    {
        if (PricingTool(rows, updateCost, tool) is not { } name) return rows.Select(r => PlainPrice(r)).ToList();
        var (priced, error) = applyCost(rows, Ccusage(name));
        Raise(error);
        return priced!;
    }

    /// <summary>The transcript root of a harness as a list: itself when the harness is asked for, nothing otherwise.</summary>
    internal static List<string> HarnessRoots(List<string> harnesses, string name, string root) =>
        harnesses.Contains(name) ? new List<string> { root } : new List<string>();

    /// <summary>Claude's live rows under its projects root, priced.</summary>
    internal static List<Usage> ClaudeLive(string folder, DateTimeOffset now, bool updateCost, string root) =>
        PriceLive(ReadClaude(root, folder, now), updateCost, "claude", ApplyClaudeCost);

    /// <summary>codex's live rows under its sessions root, priced, and the records skipped.</summary>
    internal static (List<Usage> Rows, List<string> Skipped) CodexLive(string folder, DateTimeOffset now, bool updateCost, string root)
    {
        var (read, skips) = ReadCodex(root, folder, now);
        return (PriceLive(read, updateCost, "codex", ApplyCodexCost), skips);
    }

    /// <summary>The live rows of the harnesses' transcripts, priced: Claude and codex from their tokens with the built-in table
    /// (<see cref="ListPrices"/>), or with the pinned ccusage's numbers (<paramref name="updateCost"/>); pi's own cost.</summary>
    private static (List<Usage> Rows, List<string> Skipped) ReadLive(string folder, List<string> harnesses, string home, DateTimeOffset now, bool updateCost)
    {
        var claude = HarnessRoots(harnesses, "claude", Combine(Combine(home, ".claude"), "projects")).SelectMany(root => ClaudeLive(folder, now, updateCost, root)).ToList();
        var codex = HarnessRoots(harnesses, "codex", Combine(Combine(home, ".codex"), "sessions")).Select(root => CodexLive(folder, now, updateCost, root)).ToList();
        var pi = HarnessRoots(harnesses, "pi", Combine(Combine(Combine(home, ".pi"), "agent"), "sessions")).SelectMany(root => ReadPi(root, folder, now)).ToList();
        return (claude.Concat(codex.SelectMany(c => c.Rows)).Concat(pi).ToList(), codex.SelectMany(c => c.Skipped).ToList());
    }

    internal static List<Usage> ReadStore(string path, string folder)
    {
        if (!FileExists(path)) return new List<Usage>();
        var (rows, error) = ParseStore(path, ReadLines(path), InFolder(folder), folder);
        Raise(error);
        return rows!;
    }

    internal static List<LaunchEntry> ReadLaunches(string path)
    {
        if (!FileExists(path)) return new List<LaunchEntry>();
        var (entries, error) = ParseLaunches(path, ReadLines(path));
        Raise(error);
        return entries!.Select(l => l with { Folder = NormalizeFolder(l.Folder), SourceFolder = l.SourceFolder == null ? null : NormalizeFolder(l.SourceFolder) }).ToList();
    }

    /// <summary>The temp file a store is written to, beside it: its name carries the random bytes in hex.</summary>
    internal static string TempName(string path, byte[] random) => path + "." + string.Concat(random.Select(b => b.ToString("x2", CultureInfo.InvariantCulture))) + ".tmp";

    /// <summary>Writes the text to the temp file and renames it over the path; a failure removes the temp file and is thrown.</summary>
    internal static void ReplaceFile(string path, string temp, string text)
    {
        try
        {
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            throw;
        }
    }

    /// <summary>Writes a temp file beside the store, then renames it over it: the store is never half written.</summary>
    internal static void WriteStore(string path, List<Usage> rows)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ReplaceFile(path, TempName(path, Guid.NewGuid().ToByteArray()), StoreText(rows));
    }

    /// <summary>One transcript scan of an attached session: the session's rows and skipped records for the lines it is given, or the refusal
    /// (the rows carry <paramref name="folder"/>, the attach target).</summary>
    private static ((List<Usage> Rows, List<string> Skipped)? Result, CostError? Error) AttachScan(string harness, string file, string folder, Func<string, bool> inside, DateTimeOffset now, IEnumerable<string> lines)
    {
        if (harness == "codex") return CodexSession(file, lines, folder, inside, now);
        var (rows, error) = harness == "claude" ? ClaudeSession(file, lines, folder, inside, now) : PiSession(file, lines, folder, inside, now);
        return (rows == null ? null : (rows, new List<string>()), error);
    }

    /// <summary>A scan of a transcript's earlier records, an empty prefix (it has no timestamps to make a session of) being none.</summary>
    internal static ((List<Usage> Rows, List<string> Skipped)? Result, CostError? Error) EmptyBefore(((List<Usage> Rows, List<string> Skipped)? Result, CostError? Error) scanned) =>
        scanned.Error is CostError.NoTimestamps ? ((new List<Usage>(), new List<string>()), null) : scanned;

    /// <summary>The transcript files of <paramref name="harness"/> that belong to the source folder, in file-name order.</summary>
    private static List<string> SourceFiles(string harness, string home, string source, Func<string, bool> inside)
    {
        var rollouts = RolloutRoots(harness, home).Where(DirExists).SelectMany(root => RolloutFiles(root).OrderBy(f => f, StringComparer.Ordinal).SelectMany(f => RolloutsInside(inside, f))).ToList();
        var plain = TranscriptDirs(harness, home, source).Where(DirExists).SelectMany(dir => Jsonl(dir).OrderBy(f => f, StringComparer.Ordinal)).ToList();
        return rollouts.Concat(plain).ToList();
    }

    /// <summary>The ccusage that prices a harness's windows: the one given, and none for pi, whose rows keep the cost they recorded.</summary>
    internal static T? CcusageFor<T>(string harness, T? ccusageOf) where T : class => harness == "pi" ? null : ccusageOf;

    /// <summary>A row's price when no ccusage prices the windows: pi keeps the cost it recorded, the others are priced from their tokens.</summary>
    internal static Usage UnwindowedPrice(string harness, Usage u) => harness == "pi" ? u : PlainPrice(u);

    /// <summary>The ccusage tool of a priced harness.</summary>
    internal static string CcusageName(string harness) => harness == "claude" ? "claude" : "codex";

    /// <summary>The rows of a priced harness with ccusage's cost, read from its output.</summary>
    internal static (List<Usage>? Rows, CostError? Error) ApplyWindowCost(string harness, List<Usage> rows, string json) =>
        harness == "claude" ? ApplyClaudeCost(rows, json) : ApplyCodexCost(rows, json);

    /// <summary>How to price the rows of a session's windows: pi rows keep the cost they recorded; Claude and codex rows are priced from their
    /// tokens with the built-in table, or, when <paramref name="ccusageOf"/> is given (--updatecost), at the share of the session's whole-session
    /// ccusage price over its list price (ScaledPrice), since ccusage prices a whole session.</summary>
    private static Func<Usage, Usage> WindowPrice(string harness, List<Usage> full, Func<string, string>? ccusageOf)
    {
        if (CcusageFor(harness, ccusageOf) is not { } run) return u => UnwindowedPrice(harness, u);
        var (priced, error) = ApplyWindowCost(harness, full, run(CcusageName(harness)));
        Raise(error);
        return ScaledPrice(full, priced!);
    }

    /// <summary>The windows of each session of a harness, from the sessions (id and first time) and the Attach entries.</summary>
    private delegate Dictionary<string, List<Window>> WindowsOf(List<(string Id, DateTimeOffset First)> sessions, List<LaunchEntry> pool, string harness);

    /// <summary>A session cut to its windows from its scans before each time of them (<paramref name="table"/>): the rows of the windows,
    /// priced, and the records skipped after the first window starts.</summary>
    internal static (List<Usage> Rows, List<string> Skipped) WindowRead(List<Usage> full, List<string> fullSkipped, List<Window> own,
        List<(DateTimeOffset At, (List<Usage> Rows, List<string> Skipped) Read)> table, Func<Usage, Usage> price)
    {
        (List<Usage> Rows, List<string> Skipped) Before(DateTimeOffset t)
        {
            int found = table.FindIndex(e => e.At == t);
            return found < 0 ? (new List<Usage>(), new List<string>()) : table[found].Read;
        }
        DateTimeOffset minFrom = own.Select(w => w.From).DefaultIfEmpty(DateTimeOffset.UnixEpoch).Min();
        var rows = WindowedRows(full, own, t => Before(t).Rows, price);
        return (rows, fullSkipped.Skip(Before(minFrom).Skipped.Count).ToList());
    }

    /// <summary>One session of the source folder cut to its windows: its rows (priced), and the records its scan skipped inside the windows.</summary>
    private static (List<Usage> Rows, List<string> Skipped) ReadWindow(string harness, string file, string folder, Func<string, bool> inside, DateTimeOffset now,
        List<Usage> full, List<string> fullSkipped, List<Window> own, Func<string, string>? ccusageOf)
    {
        var lines = ReadLines(file).ToList();
        Func<IEnumerable<string>, ((List<Usage> Rows, List<string> Skipped)? Result, CostError? Error)> scan = part => AttachScan(harness, file, folder, inside, now, part);
        var table = own.SelectMany(w => w.Until is { } until ? new[] { w.From, until } : new[] { w.From }).Select(t =>
        {
            // the rows and skipped records of the records before the time: none for an empty prefix (EmptyBefore)
            var (result, error) = EmptyBefore(scan(LinesBefore(lines, t)));
            Raise(error);
            return (t, result!.Value);
        }).ToList();
        return WindowRead(full, fullSkipped, own, table, WindowPrice(harness, full, ccusageOf));
    }

    /// <summary>One session of a source folder as its whole transcript tells it: its id, its first time, its file, its rows and skipped records.</summary>
    internal sealed record ScannedSession(string SessionId, DateTimeOffset First, string File, List<Usage> Rows, List<string> Skipped);

    /// <summary>The session of a transcript's scan; null for a transcript with no rows.</summary>
    internal static ScannedSession? SessionOfScan(string file, (List<Usage> Rows, List<string> Skipped) scan) =>
        scan.Rows.Count > 0 ? new ScannedSession(scan.Rows[0].SessionId, scan.Rows.Min(r => r.First), file, scan.Rows, scan.Skipped) : null;

    /// <summary>The sessions that have windows, each with them, in their order.</summary>
    internal static List<(ScannedSession Session, List<Window> Own)> OwnedSessions(List<ScannedSession> sessions, Dictionary<string, List<Window>> windows) =>
        sessions.Where(s => windows.ContainsKey(s.SessionId)).Select(s => (s, windows[s.SessionId])).ToList();

    /// <summary>The whole-transcript scan of one file as a session (rows carry <paramref name="folder"/>).</summary>
    internal static ScannedSession? ScanSession(string harness, string folder, Func<string, bool> inside, DateTimeOffset now, string file)
    {
        var (full, error) = AttachScan(harness, file, folder, inside, now, ReadLines(file));
        Raise(error);
        return SessionOfScan(file, full!.Value);
    }

    /// <summary>The sessions of <paramref name="harness"/> in the source folder cut to the windows <paramref name="windowsOf"/> gives them (rows carry
    /// <paramref name="folder"/>): only the sessions that have windows are read again.</summary>
    private static (List<Usage> Rows, List<string> Skipped) ReadWindowedHarness(string harness, string folder, string source, List<LaunchEntry> pool, string home,
        DateTimeOffset now, WindowsOf windowsOf, Func<string, string>? ccusageOf)
    {
        Func<string, bool> inside = InFolder(source);
        var sessions = SourceFiles(harness, home, source, inside).Select(file => ScanSession(harness, folder, inside, now, file)).OfType<ScannedSession>().ToList();
        var windows = windowsOf(sessions.Select(s => (s.SessionId, s.First)).ToList(), pool, harness);
        return JoinShares(OwnedSessions(sessions, windows).Select(o => ReadWindow(harness, o.Session.File, folder, inside, now, o.Session.Rows, o.Session.Skipped, o.Own, ccusageOf)));
    }

    /// <summary>An Attach line is live while its target's ledger holds it (<paramref name="held"/>). A line no ledger of the target holds (the
    /// folder was deleted, or deleted and made again) is handed back to the source: it keeps its time, so it still closes the window before it,
    /// and its window is the source's.</summary>
    internal static LaunchEntry HandBack(string source, bool held, LaunchEntry e) => held ? e : e with { Folder = source };

    /// <summary>The pool of <paramref name="source"/> with each line its target no longer holds handed back to the source (HandBack).</summary>
    internal static List<LaunchEntry> LivePool(string source, List<LaunchEntry> pool) =>
        pool.Select(e => HandBack(source, ReadLaunches(Combine(Combine(e.Folder, StoreFolder), LaunchesFile)).Contains(e), e)).ToList();

    /// <summary>What one source folder's attached sessions give <paramref name="folder"/> (ReadAttached).</summary>
    internal static (List<Usage> Rows, List<string> Skipped) ReadSourceAttached(string folder, List<string> harnesses, string home, DateTimeOffset now, List<LaunchEntry> launches, Func<string, string>? ccusageOf, string source)
    {
        var theirs = ReadLaunches(Combine(Combine(source, StoreFolder), LaunchesFile));
        var pool = LivePool(source, AttachPool(launches.Concat(theirs), source));
        return JoinShares(harnesses.Where(h => pool.Exists(e => e.Harness == h))
            .Select(harness => ReadWindowedHarness(harness, folder, source, pool, home, now, (sessions, p, h) => AttachWindows(sessions, p, h, folder), ccusageOf)));
    }

    /// <summary>The rows of the harnesses' sessions that run in another folder and were attached to <paramref name="folder"/> (an Attach entry of
    /// its ledger with a SourceFolder): only what each session spent inside the windows its entries open (AttachWindows), as the folder's
    /// own rows. Claude and codex rows are priced from their tokens with the built-in table, or with --updatecost (<paramref name="ccusageOf"/> given)
    /// at the ccusage share of their whole session (ScaledPrice). Also the codex records skipped inside the windows.</summary>
    internal static (List<Usage> Rows, List<string> Skipped) ReadAttached(string folder, List<string> harnesses, string home, DateTimeOffset now, List<LaunchEntry> launches, Func<string, string>? ccusageOf = null)
    {
        return JoinShares(AttachSources(launches, folder).Select(source => ReadSourceAttached(folder, harnesses, home, now, launches, ccusageOf, source)));
    }

    /// <summary>The folder's own attach entries, when one of them moved a session to another folder; none otherwise: nothing was attached away.</summary>
    internal static List<LaunchEntry> DetachPool(List<LaunchEntry> launches, string folder)
    {
        var pool = AttachPool(launches, folder);
        return pool.Exists(e => !SameFolder(e.Folder, folder)) ? pool : new List<LaunchEntry>();
    }

    /// <summary>The rows of the folder's own sessions that were attached away (an Attach entry in the folder's ledger that names it as the source
    /// and another folder as the target): only what the session spent outside the windows of the other folders (OwnWindows), priced as
    /// ReadAttached does. They replace the whole-session rows of those sessions (CollectAndMerge); a folder with no such entry has none.</summary>
    internal static List<Usage> ReadDetached(string folder, List<string> harnesses, string home, DateTimeOffset now, List<LaunchEntry> launches, Func<string, string>? ccusageOf = null)
    {
        var pool = DetachPool(LivePool(folder, AttachPool(launches, folder)), folder);
        return harnesses.Where(h => pool.Exists(e => e.Harness == h))
            .SelectMany(harness => ReadWindowedHarness(harness, folder, folder, pool, home, now, (sessions, p, h) => OwnWindows(sessions, p, h, folder), ccusageOf).Rows).ToList();
    }

    /// <summary>ccusage's output per tool, run once each however often it is asked for.</summary>
    private static Func<string, string> CachedCcusage()
    {
        var cache = new StrongBox<List<(string Tool, string Json)>>(new List<(string Tool, string Json)>());
        return tool =>
        {
            string? hit = cache.Value!.Where(entry => entry.Tool == tool).Select(entry => entry.Json).FirstOrDefault();
            if (hit != null) return hit;
            string json = Ccusage(tool);
            cache.Value = CacheWith(cache.Value!, tool, json);
            return json;
        };
    }

    /// <summary>The cache with one more tool's output, after the others.</summary>
    internal static List<(string Tool, string Json)> CacheWith(List<(string Tool, string Json)> cache, string tool, string json) => cache.Append((tool, json)).ToList();

    /// <summary>Whether ccusage prices this run, as a list: the one given, or null (the real one is then cached); empty when it does not.</summary>
    internal static List<T?> Pricers<T>(bool updateCost, T? ccusageOf) where T : class => updateCost ? new List<T?> { ccusageOf } : new List<T?>();

    /// <summary>The folder's merged rows: the sessions the attach windows cut (<paramref name="detached"/>, <paramref name="attached"/>) replace
    /// their live and stored rows.</summary>
    internal static List<Row> MergeFolder(List<Usage> live, List<Usage> attached, List<Usage> detached, List<Usage> stored, bool updateCost)
    {
        var replaced = detached.Concat(attached).ToList();
        return MergeLive(WithoutSessions(live, replaced).Concat(replaced).ToList(), WithoutSessions(stored, replaced), updateCost);
    }

    /// <summary>What a run writes to the store: the merged rows when it snapshots and there are any; nothing otherwise.</summary>
    internal static List<List<Usage>> StoreWrites(bool snapshot, List<Row> merged) =>
        snapshot && merged.Count > 0 ? new List<List<Usage>> { merged.Select(r => r.Usage).ToList() } : new List<List<Usage>>();

    /// <summary>The shares the attach windows cut: the rows (and skipped records) attached to the folder, and the folder's own rows attached away.</summary>
    internal static ((List<Usage> Rows, List<string> Skipped) Attached, List<Usage> Detached) ReadShares(string folder, List<string> harnesses, string home, DateTimeOffset now, List<LaunchEntry> launches, bool updateCost, Func<string, string>? ccusageOf)
    {
        var priceBy = Pricers(updateCost, ccusageOf).Select(given => given ?? CachedCcusage()).ToList();
        var attached = ReadAttached(folder, harnesses, home, now, launches, priceBy.FirstOrDefault());
        return (attached, ReadDetached(folder, harnesses, home, now, launches, priceBy.FirstOrDefault()));
    }

    /// <summary>Merges the rows into the folder's usage.jsonl (MergeFolder) and, when the run snapshots, writes it back.</summary>
    internal static List<Row> MergeStore(string folder, List<Usage> live, List<Usage> attached, List<Usage> detached, bool snapshot, bool updateCost)
    {
        string usage = Combine(Combine(folder, StoreFolder), UsageFile);
        List<Row> merged = MergeFolder(live, attached, detached, ReadStore(usage, folder), updateCost);
        foreach (var rows in StoreWrites(snapshot, merged)) WriteStore(usage, rows);
        return merged;
    }

    /// <summary>Reads the live transcripts of the harnesses, merges them into the folder's usage.jsonl and (unless read-only)
    /// writes it back. Returns every merged row, of all harnesses, and the transcript records skipped (file:line and why).
    /// A session that the attach windows cut (rows of ReadAttached for another folder's session, of ReadDetached for the folder's own, attached away)
    /// is counted as its windows say: its whole-session rows and its stored rows are dropped, so a stored number of such a session is
    /// lowered on purpose, to what the folder owns; a session whose transcript is gone keeps its stored rows. <paramref name="ccusageOf"/> is
    /// ccusage's output per tool (the real ccusage when none is given), used with <paramref name="updateCost"/> to price the windows.</summary>
    internal static (List<Row> Rows, List<string> Skipped) CollectAndMerge(string folder, List<string> harnesses, string home, bool snapshot, DateTimeOffset now, bool updateCost = false, Func<string, string>? ccusageOf = null)
    {
        var (live, skipped) = ReadLive(folder, harnesses, home, now, updateCost);
        var launches = ReadLaunches(Combine(Combine(folder, StoreFolder), LaunchesFile));
        var ((attached, attachedSkipped), detached) = ReadShares(folder, harnesses, home, now, launches, updateCost, ccusageOf);
        List<Row> merged = MergeStore(folder, live, attached, detached, snapshot, updateCost);
        return (merged, skipped.Concat(attachedSkipped).ToList());
    }

    /// <summary>The skipped records on stderr, one line each (file:line and why).</summary>
    private static void ReportSkipped(List<string> skipped)
    {
        foreach (string s in skipped) Console.Error.WriteLine("ArshuCostAST: skipped " + s);
    }

    /// <summary>What a run does once its command line is read: watch one harness, or print the report of the folder's usage.</summary>
    internal abstract record Command;

    internal sealed record WatchCommand(string Harness, TimeSpan Interval, TimeSpan Idle) : Command;

    internal sealed record ReportCommand(CostArgs A) : Command;

    /// <summary>Minutes as ticks of 100 ns.</summary>
    internal static long Ticks(double minutes) => (long)Math.Round(minutes * 600000000.0, MidpointRounding.AwayFromZero);

    /// <summary>The command a command line asks for; the refusal when its options are not legal together.</summary>
    internal static (Command? Command, CostError? Error) Decide(CostArgs a) =>
        CheckWatch(a) is { } refused ? (null, refused)
        : a.Watch && a.Harnesses.Count == 1 ? (new WatchCommand(a.Harnesses[0], new TimeSpan(Ticks(a.IntervalMinutes)), new TimeSpan(Ticks(a.IdleMinutes))), null)
        : (new ReportCommand(a), null);

    /// <summary>Why --strict refuses a report: the number of transcript records it would skip and the first; null without --strict or with none
    /// skipped.</summary>
    internal static string? StrictRefusal(bool strict, List<string> skipped) =>
        strict && skipped.Count > 0 ? $"--strict: {skipped.Count} transcript records would be skipped, the first is {skipped[0]}" : null;

    /// <summary>The exit status of a report: 0 when every record was counted, 2 when records were skipped (the report is complete for the rest).</summary>
    internal static int SkipExit(int skipped) => skipped == 0 ? 0 : 2;

    /// <summary>The watch a command asks for: its harness and its two intervals; none for a report.</summary>
    internal static (string Harness, TimeSpan Interval, TimeSpan Idle)? WatchTarget(Command command) =>
        command is WatchCommand w ? (w.Harness, w.Interval, w.Idle) : null;

    /// <summary>The rows of one run of a report: those of the harnesses asked for, and the records skipped.</summary>
    private static (List<Row> Rows, List<string> Skipped) ReportRows(CostArgs a, string folder, string home)
    {
        var (collected, skipped) = CollectAndMerge(folder, a.Harnesses, home, a.Snapshot, DateTimeOffset.UtcNow, a.UpdateCost);
        return (collected.Where(r => a.Harnesses.Contains(r.Usage.Harness)).ToList(), skipped);
    }

    /// <summary>The report: its text on the output, and the exit status (--strict refuses when records were skipped).</summary>
    private static int RunReport(TextWriter output, CostArgs a, string folder, string home)
    {
        var (merged, skipped) = ReportRows(a, folder, home);
        var launches = ReadLaunches(Combine(Combine(folder, StoreFolder), LaunchesFile));
        ReportSkipped(skipped);
        if (StrictRefusal(a.Strict, skipped) is { } why) throw new InvalidDataException(why);
        output.Write(RenderReport(a.Groups, a.Json, merged, launches, skipped.Count));
        return SkipExit(skipped.Count);
    }

    /// <summary>The rows a watch snapshots: every harness of the folder, the skipped records reported.</summary>
    private static List<Row> WatchSnapshot(CostArgs a, string folder, string home)
    {
        var (rows, skipped) = CollectAndMerge(folder, a.Harnesses, home, true, DateTimeOffset.UtcNow);
        ReportSkipped(skipped);
        return rows;
    }

    /// <summary>Copies the program's files into a build folder: staged in &lt;build&gt;.staging&lt;pid&gt;, then moved into place, so a build
    /// folder that exists is complete. When another watch made the same copy first, this one's staging is removed.</summary>
    private static void StageCopy(string build, List<string> files, int pid)
    {
        string staging = $"{build}{StagingMark}{pid}";
        MakeDir(staging);
        foreach (var file in files) File.Copy(file, Combine(staging, Path.GetFileName(file)), true);
        try { Directory.Move(staging, build); }
        catch (IOException) when (DirExists(build)) { Directory.Delete(staging, true); }
    }

    /// <summary>Removes one copy folder, set aside first (AsideOf), so a build folder is either whole or gone. A copy a watcher still
    /// runs from cannot be removed (its program is in use; Windows may also refuse to move it): the line that says so is returned for
    /// the watch log, and a later watch removes the rest.</summary>
    private static string? RemoveCopy(string folder, int pid)
    {
        try
        {
            string aside = AsideOf(folder, pid);
            if (aside != folder) Directory.Move(folder, aside);
            Directory.Delete(aside, true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return KeptText(folder, e.Message); }
    }

    /// <summary>Removes the copies of other builds from the copies' folder (Prunable: a copy in the making is left to its watch); the
    /// lines of the copies kept.</summary>
    private static List<string> PruneCopies(string root, string key, int pid)
    {
        Instant now = DateTimeOffset.UtcNow;
        return Directory.GetDirectories(root)
            .Where(folder => Path.GetFileName(folder) != key && Prunable(Path.GetFileName(folder), LastWrite(folder), now))
            .Select(folder => RemoveCopy(folder, pid)).OfType<string>().ToList();
    }

    /// <summary>The program the watch copies: what names its build, the file the copy runs, the files copied, and whether the copy starts
    /// through the dotnet host. A managed build (dotnet run's output) is its own files (its assembly, the apphost unless the dotnet host
    /// started it, runtimeconfig, deps) named by the assembly; a NativeAOT binary, which has no assembly beside it, is all four alone.
    /// (RuntimeFeature cannot tell them apart: dotnet run builds a file-based program with the AOT feature switches on.)</summary>
    private static (string Identity, string Run, List<string> Files, bool Host) ProgramFiles()
    {
        string program = Environment.ProcessPath ?? throw new IOException("the path of this program is unknown");
        string dir = AppContext.BaseDirectory, name = AppDomain.CurrentDomain.FriendlyName;
        string assembly = Path.Combine(dir, name + ".dll");
        if (!File.Exists(assembly)) return (program, program, new List<string> { program }, false);
        bool host = Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        var files = new List<string> { assembly };
        if (!host) files.Add(program);
        files.AddRange(new[] { Path.Combine(dir, name + ".runtimeconfig.json"), Path.Combine(dir, name + ".deps.json") }.Where(File.Exists));
        return (assembly, host ? assembly : program, files, host);
    }

    /// <summary>Starts the copy with the watch's arguments (through the dotnet host when that started this one); it outlives this
    /// process, which does not wait for it. Hidden on Windows; elsewhere it keeps this process's streams, which the launcher detached.</summary>
    private static void StartCopy(string copy, bool host, string[] args)
    {
        var start = new ProcessStartInfo(host ? "dotnet" : copy);
        if (host) start.ArgumentList.Add(copy);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        if (OperatingSystem.IsWindows()) { start.UseShellExecute = true; start.WindowStyle = ProcessWindowStyle.Hidden; }
        try { Process.Start(start)?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { throw new IOException($"cannot start {copy} ({e.Message})", e); }
    }

    /// <summary>Whether the program's folder lies under the copies' folder, as spelled or with the links of both resolved: the system names the
    /// running program by its real path, while the folder keeps the path --folder gave (macOS: /var is a link to /private/var). A copies'
    /// folder that is not there holds no copy.</summary>
    private static bool IsWatcherCopy(string programDir, string root)
    {
        if (UnderFolder(programDir, root)) return true;
        if (!DirExists(root)) return false;
        return UnderFolder(RealFolder(programDir), RealFolder(root));
    }

    /// <summary>The folder with every link among its parts followed (lean4 IO.FS.realPath).</summary>
    private static string RealFolder(string path)
    {
        string full = Path.GetFullPath(path);
        string real = Path.GetPathRoot(full)!;
        foreach (string part in full[real.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            string next = Combine(real, part);
            var target = Directory.ResolveLinkTarget(next, returnFinalTarget: true);
            real = target == null ? next : RealFolder(target.FullName);
        }
        return real;
    }

    /// <summary>The watch runs from a copy of its program in the folder's .arshu-cost/watcher, made once per build, never from the
    /// program's own build: it outlives the session by up to its idle time, and a rebuild or an update of the program meanwhile must not
    /// find it in use (skills-sim 2026-12-14). A watch started elsewhere copies the program, starts the copy with the same arguments
    /// (this process's own: a launcher that carries the reader passes --cost too), logs the move and ends with 0; null when this
    /// process is the copy (its program lies under the copies' folder), which watches.</summary>
    private static int? MoveWatch(string folder, string harness)
    {
        var (identity, run, files, host) = ProgramFiles();
        string root = WatcherRoot(folder);
        if (IsWatcherCopy(Path.GetDirectoryName(identity)!, root)) return null;
        string key = WatcherKey(new FileInfo(identity).Length, LastWrite(identity));
        string build = Combine(root, key);
        int pid = ProcessId();
        if (!DirExists(build))
        {
            MakeDir(root);
            File.WriteAllText(Combine(root, ".gitignore"), "*\n");
            StageCopy(build, files, pid);
        }
        var kept = PruneCopies(root, key, pid);
        string copy = Combine(build, Path.GetFileName(run));
        StartCopy(copy, host, Environment.GetCommandLineArgs()[1..]);
        string log = WatchPaths(folder, harness).Log;
        Instant now = DateTimeOffset.UtcNow;
        foreach (var line in kept.Append(MovedText(copy))) AppendLog(log, LogLine(now, line));
        return 0;
    }

    /// <summary>The watcher of one harness until it ends; a watch not yet running from its copy moves there first.</summary>
    private static int RunWatch(CostArgs a, string folder, string home, (string Harness, TimeSpan Interval, TimeSpan Idle) target)
    {
        if (MoveWatch(folder, target.Harness) is int moved) return moved;
        using var cancel = new CancellationTokenSource();
        InstallCancel(cancel);
        try { return Watch(folder, target.Harness, target.Interval, target.Idle, () => WatchSnapshot(a, folder, home), rows => LatestChange(home, folder, target.Harness, rows), cancel.Token); }
        finally { WatchEnded.Set(); }
    }

    private static int Run(string[] args, TextWriter output)
    {
        var (parsed, refusedArgs) = ParseArgs(args, CurrentDir());
        if (refusedArgs != null) throw ToException(refusedArgs);
        CostArgs a = parsed!;
        string folder = NormalizeFolder(a.Folder);
        string home = HomeDir();
        var (command, refusedCommand) = Decide(a);
        if (refusedCommand != null) throw ToException(refusedCommand);
        return WatchTarget(command!) is { } target ? RunWatch(a, folder, home, target) : RunReport(output, a, folder, home);
    }

    /// <summary>The command line of the reader: the script's Main.</summary>
    internal static int Launch(string[] args)
    {
        try
        {
            return Run(args, StdOut());
        }
        catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException or ArgumentException)
        {
            WriteErr("ArshuCostAST: " + e.Message);
            return 1;
        }
    }

    static int Main(string[] args) => Launch(args);
}

/// <summary>
/// ArshuCore.Json's `jsonReadDouble`, the csharp side of lean4/ArshuCore/ArshuCore/JsonDoubleAST.lean: a JSON number read as a double. Its own core file for
/// `#:include ../ArshuCore/JsonDoubleAST.cs` (only the cost reader reads numbers this way); a tool says `JsonDoubleAST.JsonReadDouble(e)`.
/// </summary>
static class JsonDoubleAST
{
    /// <summary>A number read as a double (the csharp side of `jsonReadDouble`); null for any other value, or a number a double cannot hold.</summary>
    internal static double? JsonReadDouble(JsonElement value) => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double d) ? d : null;
}

/// <summary>
/// ArshuCore.Json's compact object writer, the csharp side of `jsonText` in lean4/ArshuCore/ArshuCore/JsonTextAST.lean: a JSON object written compactly by
/// Utf8JsonWriter (its default encoder's escapes), the members written by the callback in order. lean4 has no .NET writer, so its `jsonText` takes the
/// members as (name, value text) pairs already written; the pair is declared in csharp/ToolsStructure/bclSubstitutes.json. A core file for
/// `#:include ../ArshuCore/JsonTextAST.cs`: a pure static member, no Main; a tool says `using static JsonTextAST;`.
/// </summary>
static class JsonTextAST
{
    /// <summary>The compact JSON object whose members the callback writes.</summary>
    public static string JsonText(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            write(w);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}

/// <summary>
/// ArshuCore.Calendar, the csharp side of lean4/ArshuCore/ArshuCore/CalendarAST.lean: the proleptic Gregorian calendar of the cost reader, the
/// floor division the day arithmetic needs, the day count of a civil date and back (Hinnant's algorithms), the month lengths and the time text
/// yyyy-MM-dd'T'HH:mm:ss.fff'Z'. lean4's `roundTripUtc` is .NET's own "o" format here (csharp/ToolsStructure/bclSubstitutes.json). A core file
/// for `#:include ../ArshuCore/CalendarAST.cs`: pure static members, no Main; a tool says `using static CalendarAST;`.
/// </summary>
static class CalendarAST
{
    /// <summary>The quotient of a division that rounds toward negative infinity (Lean's Int.ediv for a positive divisor).</summary>
    internal static long FloorDiv(long a, long b)
    {
        long q = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? q - 1 : q;
    }

    /// <summary>The remainder that goes with FloorDiv: never negative for a positive divisor.</summary>
    internal static long FloorMod(long a, long b) => (a % b + b) % b;

    /// <summary>The day count since 1970-01-01 of a civil date (Hinnant's days_from_civil); the year is at least 1.</summary>
    internal static long DaysFromCivil(long year, int month, int day)
    {
        long y = month <= 2 ? year - 1 : year;
        long era = y / 400;
        long yoe = y - era * 400;
        long doy = (153 * ((month + 9) % 12) + 2) / 5 + day - 1;
        long doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    /// <summary>Whether the year is a leap year of the Gregorian calendar.</summary>
    internal static bool IsLeapYear(long year) => (year % 4 == 0 && year % 100 != 0) || year % 400 == 0;

    /// <summary>The civil date (year, month, day) of a day count since 1970-01-01, proleptic Gregorian (Hinnant's civil_from_days).</summary>
    internal static (long Year, int Month, int Day) CivilFromDays(long days)
    {
        long z = days + 719468;
        long era = FloorDiv(z, 146097);
        long doe = z - era * 146097;
        long yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        long doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        long mp = (5 * doy + 2) / 153;
        int day = (int)(doy - (153 * mp + 2) / 5 + 1);
        int month = (int)(mp < 10 ? mp + 3 : mp - 9);
        long year = yoe + era * 400 + (month <= 2 ? 1 : 0);
        return (year, month, day);
    }

    /// <summary>The days of a month of a year.</summary>
    internal static int MonthLength(long year, int month) =>
        month == 2 ? (IsLeapYear(year) ? 29 : 28) : (month == 4 || month == 6 || month == 9 || month == 11) ? 30 : 31;

    /// <summary>t in UTC as yyyy-MM-dd'T'HH:mm:ss.fff'Z': the time cut to milliseconds, the date from CivilFromDays.</summary>
    internal static string Iso(DateTimeOffset t)
    {
        const long unixEpochTicks = 621355968000000000L;
        long milliseconds = FloorDiv(t.UtcTicks - unixEpochTicks, 10000);
        long seconds = FloorDiv(milliseconds, 1000);
        long days = FloorDiv(seconds, 86400);
        int secondOfDay = (int)FloorMod(seconds, 86400);
        var (year, month, day) = CivilFromDays(days);
        return string.Create(CultureInfo.InvariantCulture,
            $"{year:D4}-{month:D2}-{day:D2}T{secondOfDay / 3600:D2}:{secondOfDay % 3600 / 60:D2}:{secondOfDay % 60:D2}.{FloorMod(milliseconds, 1000):D3}Z");
    }
}

/// <summary>
/// ArshuCore.Fixed4, the csharp side of lean4/ArshuCore/ArshuCore/Fixed4AST.lean: the four-decimal text of a double, exactly, from its sign,
/// mantissa and exponent by whole-number arithmetic, so the text does not depend on the platform's floating-point printing. lean4's
/// `shortestDigits` and its helpers are the runtime's "R" round trip here (csharp/ToolsStructure/bclSubstitutes.json). A core file for
/// `#:include ../ArshuCore/Fixed4AST.cs`: pure static members, no Main; a tool says `using static Fixed4AST;`.
/// </summary>
static class Fixed4AST
{
    /// <summary>The four-decimal text of a whole number of ten-thousandths.</summary>
    internal static string Fixed4Text(bool negative, System.Numerics.BigInteger scaled)
    {
        string shown = string.Create(CultureInfo.InvariantCulture, $"{scaled / 10000}.{(int)(scaled % 10000):D4}");
        return negative ? "-" + shown : shown;
    }

    /// <summary>Whether 10^k is at most the positive number num / den.</summary>
    internal static bool PowerOfTenWithin(int k, System.Numerics.BigInteger num, System.Numerics.BigInteger den) =>
        k >= 0 ? System.Numerics.BigInteger.Pow(10, k) * den <= num : den <= num * System.Numerics.BigInteger.Pow(10, -k);

    /// <summary>k lowered by one for each of the next `steps` rounds in which 10^k is above num / den.</summary>
    internal static int ExponentDown(System.Numerics.BigInteger num, System.Numerics.BigInteger den, int steps, int k)
    {
        for (int i = 0; i < steps; i++) k = PowerOfTenWithin(k, num, den) ? k : k - 1;
        return k;
    }

    /// <summary>k raised by one for each of the next `steps` rounds in which 10^(k+1) is still within num / den.</summary>
    internal static int ExponentUp(System.Numerics.BigInteger num, System.Numerics.BigInteger den, int steps, int k)
    {
        for (int i = 0; i < steps; i++) k = PowerOfTenWithin(k + 1, num, den) ? k + 1 : k;
        return k;
    }

    /// <summary>The k with 10^k &lt;= num / den &lt; 10^(k+1), for positive num and den: estimated from the bit lengths, then corrected (down four times, up four times).</summary>
    internal static int DecimalExponent(System.Numerics.BigInteger num, System.Numerics.BigInteger den)
    {
        int estimate = (int)(((long)num.GetBitLength() - (long)den.GetBitLength()) * 30103 / 100000);
        return ExponentUp(num, den, 4, ExponentDown(num, den, 4, estimate));
    }

    /// <summary>The numerator of the double mantissa * 2^exponent as the fraction NumOf / DenOf.</summary>
    internal static System.Numerics.BigInteger NumOf(System.Numerics.BigInteger mantissa, int exponent) =>
        exponent >= 0 ? mantissa * System.Numerics.BigInteger.Pow(2, exponent) : mantissa;

    /// <summary>The denominator of the double mantissa * 2^exponent as the fraction NumOf / DenOf.</summary>
    internal static System.Numerics.BigInteger DenOf(int exponent) =>
        exponent >= 0 ? 1 : System.Numerics.BigInteger.Pow(2, -exponent);

    /// <summary>The value mantissa * 2^exponent in ten-thousandths as the runtime's "0.0000" prints it: the runtime first rounds a double
    /// to its 15 significant digits (exactly, a tie to the even digit), then rounds that decimal to four places, half up. This differs
    /// from the exact value rounded half up on a value such as 0.00015 (the double is a little below the tie, its 15 digits are exactly it).</summary>
    internal static System.Numerics.BigInteger Fixed4Rounded(System.Numerics.BigInteger mantissa, int exponent)
    {
        if (mantissa.IsZero) return 0;
        System.Numerics.BigInteger num = NumOf(mantissa, exponent), den = DenOf(exponent);
        int k = DecimalExponent(num, den);
        int shift = 14 - k;
        System.Numerics.BigInteger n = shift >= 0 ? num * System.Numerics.BigInteger.Pow(10, shift) : num;
        System.Numerics.BigInteger d = shift >= 0 ? den : den * System.Numerics.BigInteger.Pow(10, -shift);
        System.Numerics.BigInteger q = System.Numerics.BigInteger.DivRem(n, d, out System.Numerics.BigInteger r);
        System.Numerics.BigInteger twice = 2 * r;
        if (twice > d || (twice == d && !q.IsEven)) q += 1;
        // q * 10^(k-14) in ten-thousandths is q * 10^(k-10)
        if (k >= 10) return q * System.Numerics.BigInteger.Pow(10, k - 10);
        System.Numerics.BigInteger unit = System.Numerics.BigInteger.Pow(10, 10 - k);
        return (q + unit / 2) / unit;
    }

    /// <summary>The model of a four-decimal text for a finite double given as its sign and mantissa * 2^exponent: the runtime's 15
    /// significant digits of the exact value, rounded to four decimals half up (Fixed4Rounded). It is the Lean port's text and the
    /// subject of its laws; the tool prints through Fixed4, which uses the runtime's own "0.0000", and a test holds the two equal.</summary>
    internal static string Fixed4Core(bool negative, System.Numerics.BigInteger mantissa, int exponent) =>
        Fixed4Text(negative, Fixed4Rounded(mantissa, exponent));

    /// <summary>x.ToString("0.0000", InvariantCulture). A value that is a whole number of sixteenths below 1e9 has at most four decimals
    /// and at most 14 digits, so the runtime's 15-digit rounding changes nothing and Fixed4Core prints the same text.</summary>
    internal static string Fixed4(double x)
    {
        double sixteenths = x * 16;
        if (Math.Abs(x) < 1e9 && sixteenths == Math.Floor(sixteenths))
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            int exponentBits = (int)((bits >> 52) & 0x7FF);
            long fraction = bits & 0xFFFFFFFFFFFFFL;
            return exponentBits == 0 ? Fixed4Core(bits < 0, fraction, -1074) : Fixed4Core(bits < 0, fraction + (1L << 52), exponentBits - 1075);
        }
        return x.ToString("0.0000", CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// ArshuCore.Path, the length of a path's root and Path.GetFullPath for a given working folder (the one-argument form, the working folder as the
/// base): the csharp side of lean4/ArshuCore/ArshuCore/PathFullAST.lean, ported from the lean4 text. Pure static members, no Main; a tool says
/// `using static PathFullAST;` after `#:include ../ArshuCore/PathFullAST.cs` (beside PathAST.cs).
/// </summary>
static class PathFullAST
{
    /// <summary>A separator under the Windows rule: the slash or the backslash.</summary>
    internal static bool IsWinSep(char c) => c is '/' or '\\';

    /// <summary>The root length of a path that starts with a drive d: (Windows): none when d is no letter, else the drive, and the separator after it.</summary>
    internal static int DriveRootLength(string path) =>
        !char.IsAsciiLetter(path[0]) ? 0 : path.Length >= 3 && IsWinSep(path[2]) ? 3 : 2;

    /// <summary>The root length of a network path \\server\share (Windows).</summary>
    internal static int NetworkRootLength(string path)
    {
        int server = 0;
        while (2 + server < path.Length && !IsWinSep(path[2 + server])) server++;
        int afterServer = 2 + server;
        int share = 0;
        while (afterServer + 1 + share < path.Length && !IsWinSep(path[afterServer + 1 + share])) share++;
        return 2 + server + (afterServer >= path.Length ? 0 : 1) + share;
    }

    /// <summary>Path.GetPathRoot(path).Length under the rule of one operating system (windows: the Windows rule, with drives, network roots and the
    /// backslash; else the slash alone). The system is an argument, so either rule is reachable on any build.</summary>
    internal static int PathRootLengthOn(bool windows, string path)
    {
        if (!windows) return path.StartsWith('/') ? 1 : 0;
        if (path.Length >= 2 && path[1] == ':') return DriveRootLength(path);
        if (path.Length >= 2 && IsWinSep(path[0]) && IsWinSep(path[1])) return NetworkRootLength(path);
        return path.Length > 0 && IsWinSep(path[0]) ? 1 : 0;
    }

    /// <summary>Path.GetPathRoot(path).Length: the rule of the operating system of the build.</summary>
    internal static int PathRootLength(string path) => PathRootLengthOn(PathAST.IsWindows, path);

    /// <summary>A relative path made to start at the working folder cwd: a rooted path on a Windows drive takes the drive of cwd.</summary>
    internal static string JoinedPath(string cwd, string path)
    {
        bool rooted = path.Length > 0 && PathAST.IsSep(path[0]);
        return
            PathAST.HasDrive(path) ? path
            : rooted ? (PathAST.IsWindows && PathAST.HasDrive(cwd) && (path.Length < 2 || !PathAST.IsSep(path[1])) ? cwd[..2] + path : path)
            : PathAST.Combine(cwd, path);
    }

    /// <summary>The names a path's remainder (after its root) keeps: split at the separators, "." and the empty name dropped, ".." removing the name before it.</summary>
    internal static List<string> KeptSegments(string all)
    {
        var kept = new List<string>();
        foreach (string segment in all.Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }))
        {
            if (segment == "" || segment == ".") continue;
            if (segment == "..") { if (kept.Count > 0) kept.RemoveAt(kept.Count - 1); continue; }
            kept.Add(segment);
        }
        return kept;
    }

    /// <summary>Path.GetFullPath(path) for a working folder cwd: a relative path under it, "." and ".." resolved, the OS's separator.</summary>
    internal static string FullPath(string cwd, string path)
    {
        string joined = JoinedPath(cwd, path);
        int rootLength = PathRootLength(joined);
        string root = new string(joined[..rootLength].Select(c => PathAST.IsSep(c) ? PathAST.Sep[0] : c).ToArray());
        var kept = KeptSegments(joined[rootLength..]);
        string separator = root.Length > 0 && !(PathAST.IsSep(root[^1]) || kept.Count == 0) ? PathAST.Sep : "";
        return root + separator + string.Join(PathAST.Sep, kept);
    }
}

/// <summary>
/// A one-shot, command-line launcher for an Arshu session: a terminal running an AI harness (claude, codex or pi) and a
/// shared Chromium-based browser splitting the primary monitor's work area (side by side or stacked, in a chosen
/// ratio), with the DevTools protocol on 127.0.0.1:9222 so the harness's browser tools act on the window the user
/// watches. It opens both windows and exits: no panel, no capture, no background process.
/// The terminal starts the
/// harness on a skill (--skill, else DefaultSkill, else arshu-launcher, which asks what to do; --skillargs is the
/// skill's own arguments). --group names the session group the launch is tracked in (default Default): the cost
/// reader (ArshuCostAST.cs) totals every session of a group, whatever launch started it.
///
/// Repository-independent: copy this file and the skills folder into any folder (a repository or not) on Windows,
/// macOS or Linux and run it from there with .NET 10+. It needs no package.
/// The help, the doctor and the skills name the command that was run (LaunchCommand). It embeds the skills arshu-launcher-install and arshu-launcher-doctor (EmbeddedSkills), embeds arshu-launcher too, and takes
/// arshu-browser (FolderSkills) from the nearest skills folder at or above it (absent, the install skill downloads them from
/// SkillsRemote in runArshuLauncher.json) and writes them to the harness's skills folder
/// there when missing, never over a copy already there; other skills are named in runArshuLauncher.json with their
/// SKILL.md path. Launching checks, in order: the harness is supported and installed (else it says how to install it
/// and stops), the skills are in place, then what the session needs (a terminal and a browser). Anything of
/// that missing starts the harness in the launcher's own console on arshu-launcher-install (a bootstrap) instead.
///
/// A launch opens no second terminal unless asked to. Inside a harness (CallingHarness), or started by any other program (input that
/// is no console), the caller's harness is the session's: the browser opens beside its terminal, or alone in its share of the
/// work area when that window cannot be moved, nothing else starts, and what is missing is printed with its fix. A named
/// harness only says whose skills folder gets the embedded skills; it need not be on PATH. From a plain terminal the
/// harness starts in that terminal, beside the browser. --newterminal opens a terminal of its own instead, and so does a
/// harness named inside another one, whose terminal then stays where it is.
///
/// runArshuLauncher.json (beside where it runs, per machine; created on the first session) holds the defaults for
/// --harness, --skill, --position and --ratio, Skills and DefaultBrowser; a --skill, --position or --ratio given on the command
/// line becomes the new default once the session opens.
///
/// The session records where its browser is (&lt;working folder&gt;/.arshu/arshu-launcher/session.json: cdp, harness, skill,
/// skipHarness) for a skill to attach to.
///
/// Platforms (run it from the desktop session, not over ssh): Windows (Windows Terminal, Win32 placement), macOS
/// (Terminal.app through AppleScript, the browser placed by its window flags) and Linux (gnome-terminal, konsole,
/// xfce4-terminal or xterm; on X11 both windows are placed through libX11, on Wayland both open unplaced).
///
/// Usage: dotnet run csharp/ArshuLauncher/runArshuLauncher.cs -- [--harness claude|codex|pi] [--skill <name>] [--skillargs "<args>"]
///        [--position left:right|right:left|top:bottom|bottom:top] [--ratio 1:4]
/// </summary>
class RunArshuLauncher
{
    // The DevTools port: 9222 (the port browser MCP servers attach to), or the one ARSHU_CDP_PORT names - a test run beside another Arshu session gives its tool another port;
    // a value that is no port is an error (CdpPortError), never a fallback to 9222.
    private static readonly int CdpPort = ReadCdpPort(out CdpPortError);
    private static readonly string? CdpPortError;
    static int ReadCdpPort(out string? error)
    {
        error = null;
        string? text = Environment.GetEnvironmentVariable("ARSHU_CDP_PORT");
        if (string.IsNullOrEmpty(text)) return 9222;
        if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port) && port is >= 1024 and <= 65535) return port;
        error = $"Error: ARSHU_CDP_PORT '{text}' is not a port: a whole number from 1024 to 65535.";
        return 9222;
    }
    private const string TerminalWindowClass = "CASCADIA_HOSTING_WINDOW_CLASS";
    private const string ConsoleWindowClass = "ConsoleWindowClass";
    private const string ChromeWindowClass = "Chrome_WidgetWin_1";
    private const string DefaultsFileName = "runArshuLauncher.json";
    // This file by its path from the workspace (the current folder), as `dotnet run` takes it from there.
    private static string LauncherSourcePath => Path.GetRelativePath(Directory.GetCurrentDirectory(), (string)AppContext.GetData("EntryPointFilePath")!).Replace('\\', '/');
    // Run from source, the SDK sets EntryPointFilePath; a compiled build has none.
    private static readonly bool FromSource = AppContext.GetData("EntryPointFilePath") is string;

    /// <summary>
    /// A harness the terminal can start: its command, the folder it reads a project's skills from (under the folder
    /// the launcher runs from), how a prompt starts one of them, and how to install it.
    /// </summary>
    sealed record Harness(string Name, string Command, string SkillsDir, string SkillPrefix, string InstallWindows, string InstallUnix);

    private static readonly Harness[] Harnesses =
    {
        new("claude", "claude", ".claude/skills", "/",
            "irm https://claude.ai/install.ps1 | iex   (PowerShell)", "curl -fsSL https://claude.ai/install.sh | bash"),
        new("codex", "codex", ".agents/skills", "$",
            "npm install -g @openai/codex   (Node.js first: winget install --id OpenJS.NodeJS.LTS -e)",
            "npm install -g @openai/codex   (Node.js first), or on macOS brew install --cask codex"),
        new("pi", "pi", ".agents/skills", "/skill:",
            "npm install -g @earendil-works/pi-coding-agent   (Node.js first: winget install --id OpenJS.NodeJS.LTS -e)",
            "npm install -g @earendil-works/pi-coding-agent   (Node.js first)"),
    };

    /// <summary>
    /// A skill embedded in the tool (EmbeddedSkills), written to the harness's skills folder when it is not there yet;
    /// a copy already there is the user's and is never overwritten.
    /// </summary>
    sealed record ArshuSkill(string Name, string Text, string HelperName = "", string HelperText = "")
    {
        /// <summary>The files the skill folder holds: SKILL.md, and the helper when the skill has one.</summary>
        public IEnumerable<(string Name, string Text)> Files()
        {
            yield return ("SKILL.md", Text);
            if (HelperName.Length > 0) yield return (HelperName, HelperText);
        }
    }

    // The skill the harness starts on when no skill is given: it lists the available skills and loads the chosen one.
    private const string ChooserSkill = "arshu-launcher";
    // The skill a bootstrap starts on (the harness in the launcher's console) when the session cannot open yet.
    private const string InstallSkill = "arshu-launcher-install";
    // The session group a launch is tracked in when --group names none (the cost reader's DefaultGroup).
    private const string DefaultGroup = "Default";
    private const string DoctorSkill = "arshu-launcher-doctor";
    // The skill that gathers the launcher's log and opens a mail to the author (--feedback, --feedback-send).
    private const string FeedbackSkill = "arshu-feedback";
    // Drives the shared browser with Playwright (its helper browser.mjs beside SKILL.md); the same skill in runArshuLauncherWeb.cs.
    private const string BrowserSkill = "arshu-browser";
    // The skills not embedded: a launch copies them from the tracked skills folder (FindSkillsFolder), one source for every tool.
    private const string SkillsFolderName = "skills";
    private static readonly FolderSkill[] FolderSkills = { new(BrowserSkill, new[] { "SKILL.md", "browser.mjs" }) };

    /// <summary>
    /// The launcher's defaults (runArshuLauncher.json); an empty DefaultHarness makes --harness mandatory. Skills names
    /// the skills besides the embedded ones, each with its SKILL.md path (relative to the launch folder unless
    /// absolute); one is offered only while that file exists. DefaultBrowser is "" (Google Chrome, on every OS), "auto"
    /// (FindBrowser's order) or the path of a Chromium-based browser.
    /// </summary>
    sealed record ArshuDefaults(string DefaultHarness, string DefaultSkill, string DefaultPosition, string DefaultRatio,
        IReadOnlyDictionary<string, string> Skills, string DefaultBrowser, string SkillsRemote, string LauncherRemote,
        IReadOnlyList<string> SkillsSources, string SkillsSelected = "", int SkillsPageSize = 5);

    private static readonly ArshuDefaults InitialDefaults = new("", "", "left:right", "1:2", new Dictionary<string, string>(), "", "https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/skills",
        "https://raw.githubusercontent.com/Arshu/ArshuLauncher/main", Array.Empty<string>());
    private static readonly string[] DefaultsKeys = { "DefaultHarness", "DefaultSkill", "DefaultPosition", "DefaultRatio", "DefaultBrowser" };

    /// <summary>Every line the launcher prints is kept, with its UTC time, in .arshu/arshu-launcher/launcher.log (LauncherLogAST): the log is told the
    /// session folder once it is known and is finished however Main returns; the cost reader it carries keeps none (the cost bar runs it every few seconds).</summary>
    static int Main(string[] args)
    {
#if EMBEDDED_COST
        // A compiled build of this tool carries the cost reader: --cost runs it, so the
        // watcher and the Arshu skills need no script and no .NET. The script form of this tool has no such mode.
        if (args.Length > 0 && args[0] == "--cost") return ArshuCostAST.Launch(args[1..]);
#endif
        var log = LauncherLog.Start("arshu-launcher");
        try
        {
            if (CdpPortError != null)
            {
                Console.WriteLine(CdpPortError);
                return 1;
            }
            string? harnessName = null, skillName = null, skillArgs = null, position = null, ratio = null, groupName = null, updateSkill = null, installSkill = null, removeSkill = null;
            bool doctor = false, newTerminal = false, showStatusPage = false, watchPage = false, feedback = false, feedbackSend = false, yes = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a is "--help" or "-h") { PrintUsage(); return 0; }
                if (a == "--doctor") doctor = true;
                else if (a == "--newterminal") newTerminal = true;
                else if (a == "--status-page") showStatusPage = true;
                else if (a == "--watch-page") watchPage = true;
                else if (a == "--feedback") feedback = true;
                else if (a == "--feedback-send") feedbackSend = true;
                else if (a == "--yes") yes = true;
                else if (a is "--harness" or "--skill" or "--skillargs" or "--position" or "--ratio" or "--group" or "--update-skill" or "--install-skill" or "--remove-skill")
                {
                    if (++i >= args.Length)
                    {
                        Console.WriteLine($"Error: {a} needs a value.");
                        PrintUsage();
                        return 1;
                    }
                    if (a == "--harness") { DesktopAppHarness = IsAppHarness(args[i].ToLowerInvariant()); harnessName = AppHarnessBase(args[i].ToLowerInvariant()); }
                    else if (a == "--skill") skillName = args[i];
                    else if (a == "--skillargs") skillArgs = args[i].Trim();
                    else if (a == "--position") position = args[i].ToLowerInvariant();
                    else if (a == "--group") groupName = args[i].Trim();
                    else if (a == "--update-skill") updateSkill = args[i];
                    else if (a == "--install-skill") installSkill = args[i];
                    else if (a == "--remove-skill") removeSkill = args[i];
                    else ratio = args[i];
                }
                else
                {
                    Console.WriteLine($"Error: unknown argument '{a}'.");
                    PrintUsage();
                    return 1;
                }
            }

            // Never a second terminal: a harness, or any program (input that is no console), is the session's own, and a plain terminal runs the harness itself.
            var chain = ParentChain();
            Harness? caller = doctor || newTerminal ? null : CallingHarness(chain);
            // A harness named other than the caller starts in a terminal of its own; the caller's stays where it is.
            if (caller != null && harnessName != null && harnessName != caller.Name) { newTerminal = true; caller = null; }
            // Inside a harness nothing needs saying, so no arguments open the session; anywhere else they print the usage.
            if (args.Length == 0 && caller == null) { PrintUsage(); return 0; }
            // --status-page opens no session: it writes the open session's first page again and opens it in a new tab.
            if (showStatusPage && !doctor) return ShowStatusPage(Directory.GetCurrentDirectory());
            // --watch-page opens no session: it answers the first page's Install and Uninstall buttons until the session's browser closes.
            if (watchPage && !doctor) return WatchPageRun(Directory.GetCurrentDirectory());
            bool skipHarness = !doctor && !newTerminal && (caller != null || Console.IsInputRedirected);
            // --update-skill replaces the changed files of an installed catalog skill and opens no session.
            if (updateSkill != null && !doctor) return UpdateCatalogSkill(Directory.GetCurrentDirectory(), updateSkill, yes);
            // --install-skill installs the skill an OCI manifest describes and --remove-skill removes an installed one; neither opens a session.
            if (installSkill != null && !doctor) return SkillDownloadIO.InstallRef("arshu-launcher", FindSkillsFolder(), installSkill, yes, Console.IsInputRedirected);
            if (removeSkill != null && !doctor) return RemoveSkillRun(Directory.GetCurrentDirectory(), removeSkill, yes);
            // The free catalog skill --skill names is downloaded before anything refuses the launch, so inside a harness `--skill <name> --yes`
            // installs it for loading here (--doctor, --status-page, --feedback and --feedback-send change nothing).
            if (!doctor && !feedback && !feedbackSend && !showStatusPage && !watchPage)
            {
                DefaultCatalogSkills(Directory.GetCurrentDirectory(), yes);
                EnsureCatalogSkill(Directory.GetCurrentDirectory(), skillName, yes);
            }
            if (skipHarness && (skillName != null || skillArgs != null || groupName != null))
            {
                Console.WriteLine(caller != null
                    ? $"Error: this runs inside {caller.Name}, which is the session's harness, so --skill, --skillargs and --group have nothing to start or record; load the skill here, or pass --newterminal for a terminal of its own."
                    : "Error: a program started this, so it starts no harness and --skill, --skillargs and --group have nothing to start or record; pass --newterminal for a terminal of its own.");
                return 1;
            }
            if (groupName != null && !Regex.IsMatch(groupName, @"^[A-Za-z0-9 ._&+-]{1,40}\z"))
            {
                Console.WriteLine($"Error: --group '{groupName}' is not a session group name: 1-40 ASCII letters, digits, spaces or . _ & + -.");
                return 1;
            }
            groupName ??= DefaultGroup;

            var workspaceDir = Directory.GetCurrentDirectory();
            LauncherLog.OpenFolder("arshu-launcher", log, SessionFolder("arshu-launcher"));
            // The harness and the Arshu skills it runs (the browser's cost bar) find the cost reader through this variable (the script
            // ArshuCostAST.cs, or this binary when it carries the reader): they run in the user's folder, which seldom holds it, while
            // the launcher knows where it is.
            if (FindCostReader() is string costReader) Environment.SetEnvironmentVariable("ARSHU_COST_READER", costReader);
            // A skill of any brand finds the session through this variable, also when it runs from another folder; set before any terminal opens.
            Environment.SetEnvironmentVariable("SKILL_SESSION", SkillSessionFile(workspaceDir));
            string defaultsFile = Path.Combine(workspaceDir, DefaultsFileName);
            if (doctor) return Doctor(workspaceDir, defaultsFile, harnessName);
            // --feedback and --feedback-send open no session: they write the feedback file, or open a mail for it (arshu-feedback).
            if (feedback) return WriteFeedback(workspaceDir, defaultsFile);
            if (feedbackSend) return SendFeedback();
            ArshuDefaults? defaults = ReadDefaults(defaultsFile, out string defaultsError);
            if (defaults == null)
            {
                Console.WriteLine(defaultsError);
                return 1;
            }
            // --harness is for this run only; DefaultHarness is changed by editing the file.
            bool defaultsChanged = skillName != null || position != null || ratio != null;
            harnessName ??= caller?.Name ?? defaults.DefaultHarness;
            position ??= defaults.DefaultPosition;
            ratio ??= defaults.DefaultRatio;
            skillName ??= defaults.DefaultSkill;
            if (Array.IndexOf(HostRouteCoreAST.Positions, position) < 0)
            {
                Console.WriteLine($"Error: position '{position}' is not one of {string.Join(", ", HostRouteCoreAST.Positions)} (terminal:browser).");
                return 1;
            }
            if (ParseRatio(ratio) is not (int terminalPart, int browserPart))
            {
                Console.WriteLine($"Error: ratio '{ratio}' is not <terminal>:<browser> with whole numbers 1-99, e.g. 1:4.");
                return 1;
            }
            ratio = $"{terminalPart}:{browserPart}";
            // Side by side a terminal narrower than this falls short of the width it can take (Windows Terminal stopped at 691 px of 2560).
            if (position is "left:right" or "right:left" && browserPart > 2 * terminalPart)
            {
                Console.WriteLine("[arshu-launcher] side by side the terminal takes at least 1:2: using 1:2.");
                (terminalPart, browserPart, ratio, defaultsChanged) = (1, 2, "1:2", true);
            }

            bool isWindows = OperatingSystem.IsWindows(), isMac = OperatingSystem.IsMacOS(), isLinux = OperatingSystem.IsLinux();
            if (!isWindows && !isMac && !isLinux)
            {
                Console.WriteLine("Error: runArshuLauncher lays out its windows on Windows, macOS and Linux only.");
                return 1;
            }

            // 1. The harness: one of the supported ones, named by --harness or DefaultHarness.
            if (harnessName.Length == 0 && !skipHarness)
            {
                Console.WriteLine($"Error: no harness: pass --harness {HarnessNames()} or set DefaultHarness in {defaultsFile}.");
                return 1;
            }
            Harness? harness = harnessName.Length == 0 ? null : FindHarness(harnessName);
            if (harness == null && harnessName.Length > 0)
            {
                Console.WriteLine($"Error: harness '{harnessName}' is not supported; use {HarnessNames()}.");
                return 1;
            }
            // 2. The harness is installed: without it there is nothing to start, so this is the one prerequisite the
            // launcher cannot hand to the harness. A session inside its caller starts none.
            string? harnessPath = harness == null ? null : HarnessPath(harness);
            if (harnessPath == null && !skipHarness)
            {
                Console.WriteLine($"Error: {harness!.Name} is not on PATH. Install it with:\n  {(isWindows ? harness.InstallWindows : harness.InstallUnix)}\n" +
                                  $"then sign in once by running {harness.Command} in a NEW terminal, and run the launcher again from there.");
                return 1;
            }
            // The start skill is named before anything is written, so a refused name leaves no skills folder behind.
            string startSkill = "", skillPrompt = "", title = "", skillNotice = "";
            string? skillFile = null;
            if (!skipHarness)
            {
                // No skill starts the harness on arshu-launcher, which asks the user which skill to load.
                startSkill = skillName.Length == 0 ? ChooserSkill : skillName;
                skillFile = SkillFile(workspaceDir, harness!, defaults, startSkill);
                if (skillFile == null)
                {
                    Console.WriteLine($"Error: {UnknownSkill(startSkill, defaultsFile, defaults)}.");
                    return 1;
                }
            }
            // Only a launch that opens its own harness makes the defaults file, so only that one is a first run; inside a harness it would say so every time.
            if (!File.Exists(defaultsFile) && !skipHarness) Doctor(workspaceDir, defaultsFile, harnessName, firstRun: true);
            // 3. The embedded skills in the harness's skills folder (a copy already there is kept).
            if (harness != null)
            {
                string? skillsError = InstallSkills(workspaceDir, harness, FindSkillsFolder());
                if (skillsError != null)
                {
                    Console.WriteLine(skillsError);
                    return 1;
                }
            }
            else Console.WriteLine($"[arshu-launcher] no harness named: the skills step is skipped (--harness {HarnessNames()} installs {BrowserSkill} for the calling session).");

            if (!skipHarness)
            {
                if (!IsCarriedSkill(startSkill) && !File.Exists(skillFile!))
                {
                    Console.WriteLine($"Error: skill '{startSkill}' is configured at {skillFile}, which does not exist; fix its path in Skills of {defaultsFile}.");
                    return 1;
                }
                if (startSkill == ChooserSkill && !string.IsNullOrEmpty(skillArgs))
                {
                    Console.WriteLine($"Error: --skillargs are a named skill's arguments; pass --skill too, or leave both out for {ChooserSkill}.");
                    return 1;
                }
                if (!string.IsNullOrEmpty(skillArgs) && !SkillCore.SafeSkillArgs(skillArgs))
                {
                    Console.WriteLine("Error: --skillargs takes letters, digits, spaces and - _ , . / = : only (it is typed into the terminal's command line).");
                    return 1;
                }
                var lostSkills = LostSkills(workspaceDir, harness!, FindSkillsFolder());
                if (lostSkills.Contains(startSkill))
                {
                    // A skill is not required: the terminal and the browser are useful without one, so the harness starts plain.
                    // The harness takes over this terminal at once, so the browser's status page says it too.
                    skillNotice = $"no skill: {LostSkillsWhy(lostSkills, FindSkillsFolder(), defaults.SkillsRemote)}; {harness!.Name} starts without {startSkill}.";
                    Console.WriteLine("[arshu-launcher] " + skillNotice);
                    title = "Arshu Launcher";
                }
                else
                {
                    string? prompt = SkillPrompt(workspaceDir, harness!, skillFile!, startSkill, skillArgs, out string promptError);
                    if (prompt == null)
                    {
                        Console.WriteLine(promptError);
                        return 1;
                    }
                    skillPrompt = prompt;
                    title = $"Arshu Launcher - {startSkill}";
                }
            }

            // A session opens a terminal of its own only on --newterminal.
            bool hereTerminal = !skipHarness && !newTerminal;
            bool opensTerminal = newTerminal;

            // 4-5. What the session needs besides the harness. Anything missing is no refusal: the harness starts in this
            // console on arshu-launcher-install (a bootstrap) to set it up, and the next launch opens the session. Inside its caller
            // this console is the caller's shell, so what is missing is only printed with its fix.
            var missing = new List<string>();
            void Missing(string token, string why)
            {
                missing.Add(token);
                Console.WriteLine($"[arshu-launcher] missing {token}: {why}");
            }
            // Linux places windows through X11; Wayland lets no app place windows, so there both open unplaced.
            bool placeWindows = !(isLinux && IsWayland());
            string[]? linuxTerminal = null;
            if (opensTerminal && isWindows && FindOnPath("wt.exe") == null)
                Missing("terminal", "Windows Terminal (wt.exe) is not on PATH: winget install --id Microsoft.WindowsTerminal -e");
            if (opensTerminal && isMac && FindOnPath("osascript") == null)
                Missing("terminal", "osascript is not on PATH (it opens Terminal.app); it ships with macOS in /usr/bin");
            if (isLinux)
            {
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
                    Missing("desktop", "no desktop session (DISPLAY and WAYLAND_DISPLAY are empty): run the launcher from a terminal on the desktop, not over ssh");
                if (opensTerminal)
                {
                    linuxTerminal = LinuxTerminalCommand(workspaceDir, title, harness!.Command, skillPrompt);
                    if (linuxTerminal == null)
                        Missing("terminal", "no supported terminal on PATH (gnome-terminal, konsole, xfce4-terminal or xterm): sudo apt install gnome-terminal");
                }
            }
            string? foundBrowser = FindBrowser(defaults.DefaultBrowser, out string browserFound);
            if (foundBrowser == null) Missing("browser", browserFound);
            else Console.WriteLine($"[arshu-launcher] browser: {foundBrowser} ({browserFound})");

            if (missing.Count > 0)
            {
                if (skipHarness) return 1;
                if (RecordLaunch(harness!.Name, InstallSkill, workspaceDir, groupName) is { } bootstrapLedgerError)
                {
                    Console.WriteLine(bootstrapLedgerError);
                    return 1;
                }
                return Bootstrap(workspaceDir, harness, harnessPath!, missing);
            }
            string chrome = foundBrowser!;   // nothing is missing past the bootstrap

            string deskDir = SessionFolder("arshu-launcher");
            string profileDir = Path.Combine(deskDir, "profile");
            string sessionFile = Path.Combine(deskDir, "session.json");
            if (isMac) CloseWindowlessBrowser(sessionFile);
            if (PortAnswers(CdpPort))
            {
                Console.WriteLine($"Error: 127.0.0.1:{CdpPort} is already in use (an Arshu session's browser, or another browser started with " +
                                  "--remote-debugging-port, is still open). Nothing was started: attach to it, or close it and relaunch.");
                return 1;
            }

            string statusPage = Path.Combine(deskDir, "desk.html");
            // The page says why there is no cost bar, so the user need not have seen a console line the harness took over.
            string costNote = CostBarLack(workspaceDir) is { } costLack ? $"AI cost bar is not running: {costLack}." : "";
            string pageNotice = string.Join(" ", new[] { skillNotice, costNote }.Where(note => note.Length > 0));
            string firstPage = WithSkills(WithSkillNotice(StatusPage(harness?.Name ?? "", skillPrompt, skipHarness), pageNotice), workspaceDir, defaults, deskDir);
            try
            {
                // Nothing holds the profile once 9222 is free, so every session starts from an empty one.
                if (Directory.Exists(profileDir)) Directory.Delete(profileDir, true);
                Directory.CreateDirectory(profileDir);
                // Until the harness navigates the window it shows what to do next instead of a blank page.
                File.WriteAllText(statusPage, firstPage, new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A browser can hold the profile without answering on 9222: one that lost its DevTools port, or was started without it.
                Console.WriteLine($"Error: could not prepare the session's browser profile in {deskDir} ({e.Message}); close any browser still using {profileDir} and relaunch.");
                return 1;
            }

            Rect work = default;
            if (isWindows)
            {
                // Window placement works in physical pixels across monitors only when this process is per-monitor DPI aware.
                SetProcessDpiAwarenessContext(DpiAwarenessPerMonitorV2);
                if (!SystemParametersInfo(SpiGetWorkArea, 0, ref work, 0))
                {
                    Console.WriteLine($"Error: SystemParametersInfo(SPI_GETWORKAREA) failed ({Marshal.GetLastWin32Error()}).");
                    return 1;
                }
            }
            else if (placeWindows)
            {
                string? areaError = isMac ? MacWorkArea(out work) : X11.WorkArea(out work);
                if (areaError != null)
                {
                    Console.WriteLine(areaError);
                    return 1;
                }
            }
            Func<Rect, string?>? moveCaller = null;
            string callerWhy = "";
            bool callerDesktop = false;
            if (placeWindows && !opensTerminal) moveCaller = FindCallerTerminal(chain, out callerWhy, out callerDesktop);
            // A desktop app's window and the browser share the work area 1:1; the saved defaults keep the ratio given.
            (int layoutTerminal, int layoutBrowser, string layoutRatio) = callerDesktop && moveCaller != null ? (1, 1, "1:1") : (terminalPart, browserPart, ratio);
            Rect terminalArea = default, browserArea = default;
            if (placeWindows && !opensTerminal && moveCaller == null)
            {
                Layout(work, position, layoutTerminal, layoutBrowser, out _, out browserArea);
                Console.WriteLine($"[arshu-launcher] work area {work.Right - work.Left}x{work.Bottom - work.Top} at {work.Left},{work.Top}: the browser alone ({callerWhy})");
            }
            else if (placeWindows)
            {
                Layout(work, position, layoutTerminal, layoutBrowser, out terminalArea, out browserArea);
                Console.WriteLine($"[arshu-launcher] work area {work.Right - work.Left}x{work.Bottom - work.Top} at {work.Left},{work.Top}, {position} {layoutRatio}: " +
                                  $"terminal {terminalArea.Right - terminalArea.Left}x{terminalArea.Bottom - terminalArea.Top} | " +
                                  $"browser {browserArea.Right - browserArea.Left}x{browserArea.Bottom - browserArea.Top}");
                if (callerDesktop && moveCaller != null) Console.WriteLine("[arshu-launcher] desktop app: its window and the browser share the work area 1:1.");
            }
            else
                Console.WriteLine($"[arshu-launcher] Wayland lets no app place windows: {(skipHarness ? "the browser opens" : "the terminal and the browser open")} where the desktop puts them; " +
                                  "arrange them yourself, or log in to an X11 session for the layout.");
            // Browser first, as with a terminal of its own; this terminal moves once the session can open.
            void MoveCaller()
            {
                if (moveCaller?.Invoke(terminalArea) is string moveError) Console.WriteLine($"[arshu-launcher] {moveError}");
            }

            string browserLog = Path.Combine(deskDir, "browser.log");
            // Browser first: it is the slower window to appear, and the terminal is the one the user types into next.
            var chromeArgs = new List<string>
            {
                $"--remote-debugging-port={CdpPort}",
                $"--user-data-dir={profileDir}",
                "--no-first-run",
                "--no-default-browser-check",
            };
            // macOS places the browser by these flags alone (points, as the work area); Linux moves it through X11 after.
            if (!isWindows && placeWindows)
            {
                chromeArgs.Add($"--window-position={browserArea.Left},{browserArea.Top}");
                chromeArgs.Add($"--window-size={browserArea.Right - browserArea.Left},{browserArea.Bottom - browserArea.Top}");
            }
            chromeArgs.Add(new Uri(statusPage).AbsoluteUri);

            using var browser = OpenBrowser(chrome, chromeArgs, browserLog, browserArea, isWindows, isLinux && placeWindows, out string browserError);
            if (browser == null)
            {
                Console.WriteLine(browserError);
                return 1;
            }
            // From here a launch that fails closes what it opened, so no browser outlives a refused session.
            if (!WaitForCdp(browser))
            {
                Console.WriteLine(browser.HasExited
                    ? $"Error: the browser exited with code {browser.ExitCode} before its DevTools protocol answered on 127.0.0.1:{CdpPort}." +
                      (isWindows ? "" : $"\nIts output ({browserLog}):\n{TailOf(browserLog)}") + InCodexSandbox()
                    : $"Error: the browser opened but its DevTools protocol never answered on 127.0.0.1:{CdpPort}.");
                CloseSession(browser);
                return 1;
            }

            MoveCaller();
            if (!skipHarness && RecordLaunch(harness!.Name, skillPrompt.Length == 0 ? "" : startSkill, workspaceDir, groupName) is { } ledgerError)
            {
                Console.WriteLine(ledgerError);
                CloseSession(browser);
                return 1;
            }
            if (opensTerminal)
            {
                // The terminal runs the harness as a session of its own, not as a child of a Claude that ran this launcher.
                ForgetParentClaudeSession();
                string? terminalError = isWindows ? OpenWindowsTerminal(workspaceDir, title, harness!.Command, skillPrompt, terminalArea)
                    : isMac ? OpenMacTerminal(workspaceDir, title, harness!.Command, skillPrompt, terminalArea)
                    : OpenLinuxTerminal(linuxTerminal!, browser.Id, placeWindows ? terminalArea : (Rect?)null);
                if (terminalError != null)
                {
                    Console.WriteLine(terminalError);
                    CloseSession(browser);
                    return 1;
                }
            }

            WriteSession(sessionFile, browser.Id, profileDir, workspaceDir, harness?.Name ?? "", startSkill, skipHarness);
            WriteSkillSession(workspaceDir, harness?.Name ?? "", startSkill);
            StartCostBar(workspaceDir, harness?.Name);
            // Load types into this terminal (the harness runs here), or into the terminal of the harness this ran inside.
            LaunchLoadAST.LoadNoteConsole(deskDir, hereTerminal ? Environment.ProcessId : skipHarness ? LaunchLoadAST.LoadHarnessProcess(chain) : null);
            LaunchLoadAST.LoadStartWatcher(workspaceDir);
            // Only an opened session makes its command-line choices the defaults, so a refused run changes nothing.
            // A run that starts no harness does not create the file.
            if (defaultsChanged || (!skipHarness && !File.Exists(defaultsFile)))
            {
                WriteDefaults(defaultsFile, defaults with { DefaultSkill = "", DefaultPosition = position, DefaultRatio = ratio });
                Console.WriteLine($"[arshu-launcher] defaults saved to {defaultsFile}: skill {(skillName.Length == 0 ? "(none: " + ChooserSkill + " asks)" : skillName)}, position {position}, ratio {ratio}");
            }

            Console.WriteLine($"[arshu-launcher] browser pid {browser.Id} on CDP 127.0.0.1:{CdpPort}; session file {sessionFile}");
            if (skipHarness)
            {
                Console.WriteLine($"[arshu-launcher] done: the browser stays open on its own; attach from your harness with {BrowserSkill} (CDP http://127.0.0.1:{CdpPort}) and close it to end the session.");
                return 0;
            }
            if (hereTerminal)
            {
                Console.WriteLine($"[arshu-launcher] this terminal starts {harness!.Name} {SkillCore.OnSkill(skillPrompt)}; exiting it closes the browser.");
                // Windows ends this process as soon as the handler returns, so closing the console closes the browser in the handler.
                using var hungUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => CloseSession(browser));
                // The first page's buttons are answered by --watch-page, which the session's skill starts (slice 7): the launcher only launches.
                int exitCode = RunHarnessHere(workspaceDir, harness, harnessPath!, skillPrompt, new List<string>());
                CloseSession(browser);
                RemoveSessionFile(sessionFile);
                RemoveSessionFile(SkillSessionFile(workspaceDir));
                return exitCode;
            }
            Console.WriteLine($"[arshu-launcher] the {position.Split(':')[0]} terminal starts {harness!.Name} {SkillCore.OnSkill(skillPrompt)}");
            Console.WriteLine("[arshu-launcher] done: the windows stay open on their own; close them to end the session.");
            return 0;
        }
        finally
        {
            LauncherLog.Finish("arshu-launcher", log, () => SessionFolder("arshu-launcher"));
        }
    }

    /// <summary>
    /// Opens the browser in its area, detached from this console so it outlives the launcher. Null, with the error,
    /// when its window never appears (the browser is closed again).
    /// </summary>
    static Process? OpenBrowser(string chrome, List<string> chromeArgs, string browserLog, Rect browserArea, bool isWindows, bool placeOnX11, out string error)
    {
        error = "";
        Process opened;
        IntPtr? window;
        if (isWindows)
        {
            // Shell-executed so the browser inherits none of this console's handles: an inherited stdout keeps a
            // caller's pipe (`dotnet run ... | tail`) open until the browser closes, which hangs the caller.
            var chromeStart = new ProcessStartInfo(chrome) { UseShellExecute = true };
            foreach (var arg in chromeArgs) chromeStart.ArgumentList.Add(arg);
            opened = Process.Start(chromeStart) ?? throw new InvalidOperationException($"could not start {chrome}");
            window = WaitForWindow(ChromeWindowClass, hwnd => WindowProcessId(hwnd) == opened.Id);
            if (window is IntPtr shown) Place(shown, browserArea);
        }
        else
        {
            opened = StartDetached(chrome, chromeArgs, browserLog);
            if (!placeOnX11) return opened;
            window = X11.WaitForWindow(w => w.Pid == opened.Id);
            if (window is IntPtr x11Window) X11.Place(x11Window, browserArea);
        }
        if (window != null) return opened;
        error = NeverAppeared("the browser's window");
        CloseSession(opened);
        opened.Dispose();
        return null;
    }

    /// <summary>Removes the session file when this tool ends its session: a file left behind names a session that has ended.</summary>
    static void RemoveSessionFile(string sessionFile)
    {
        try { File.Delete(sessionFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.WriteLine($"[arshu-launcher] {sessionFile} stays behind: {e.Message}"); }
    }

    /// <summary>Where a skill of any brand finds the session of a working folder.</summary>
    static string SkillSessionFile(string workspaceDir) => Path.Combine(workspaceDir, ".agent-session", "session.json");

    /// <summary>The session as this launcher offers it to any skill, beside session.json, under names that carry no brand.</summary>
    static void WriteSkillSession(string workspaceDir, string harness, string skill)
    {
        string file = SkillSessionFile(workspaceDir);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var stream = File.Create(file);
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteNumber("version", 1);
        json.WriteString("launcher", "arshu-launcher");
        json.WriteString("cdp", $"http://127.0.0.1:{CdpPort}");
        json.WriteString("harness", harness);
        json.WriteString("skill", skill);
        json.WriteString("browserSkill", Path.Combine(FindSkillsFolder(), BrowserSkill));
        json.WriteString("playwright", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".arshu-browser", "node"));
        json.WriteString("costReader", Environment.GetEnvironmentVariable("ARSHU_COST_READER") ?? "");
        json.WriteEndObject();
    }

    static void WriteSession(string sessionFile, int browserPid, string profileDir, string workspaceDir, string harness, string skill, bool skipHarness)
    {
        using var stream = File.Create(sessionFile);
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("cdp", $"http://127.0.0.1:{CdpPort}");
        json.WriteNumber("browserPid", browserPid);
        json.WriteString("profileDir", profileDir);
        json.WriteString("workspace", workspaceDir);
        json.WriteString("harness", harness);
        json.WriteString("skill", skill);
        json.WriteBoolean("skipHarness", skipHarness);
        json.WriteString("startedUtc", DateTime.UtcNow.ToString("o"));
        json.WriteEndObject();
    }

    /// <summary>
    /// Appends one line to the launch ledger (.arshu-cost/launches.jsonl in the workspace folder) for the harness about
    /// to start, then starts the cost reader's watcher on that folder, detached. Null, or the error naming the file and the cause.
    /// </summary>
    static string? RecordLaunch(string harness, string skill, string workspaceDir, string group)
    {
        string dir = Path.Combine(workspaceDir, ".arshu-cost");
        string ledger = Path.Combine(dir, "launches.jsonl");
        try
        {
            Directory.CreateDirectory(dir);
            using var stream = new FileStream(ledger, FileMode.Append, FileAccess.Write);
            using (var json = new Utf8JsonWriter(stream))
            {
                json.WriteStartObject();
                json.WriteString("startUtc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture));
                json.WriteString("kind", "Launcher");
                json.WriteString("tool", "runArshuLauncher");
                json.WriteString("harness", harness);
                json.WriteString("folder", workspaceDir);
                json.WriteString("skill", skill);
                json.WriteString("group", group);
                json.WriteEndObject();
            }
            stream.WriteByte((byte)'\n');
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Error: cannot append to the launch ledger {ledger} ({e.Message}).";
        }
        if (FindCostReader() is not string reader)
        {
            Console.WriteLine($"[arshu-cost] {CostReaderAST.CostReaderMissing}");
            return null;
        }
        // The watcher outlives this tool and holds none of its streams; it is not waited for.
#if EMBEDDED_COST
        var (readerFile, args) = CostReaderAST.EmbeddedCostReaderCommand(reader, workspaceDir, harness);
#else
        var (readerFile, args) = CostReaderAST.CostReaderCommand(reader, workspaceDir, harness);
#endif
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var start = new ProcessStartInfo(readerFile) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
                foreach (var arg in args) start.ArgumentList.Add(arg);
                Process.Start(start)?.Dispose();
            }
            else StartDetached(readerFile, args, "/dev/null").Dispose();
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return $"Error: cannot start the cost reader {reader} ({e.Message}).";
        }
        return null;
    }

#if EMBEDDED_COST
    /// <summary>This tool itself: the cost reader is compiled into the binary, or inlined into the single file run with dotnet (then its path is the entry file's).</summary>
    static string? FindCostReader() => AppContext.GetData("EntryPointFilePath") as string ?? Environment.ProcessPath;
#else
    /// <summary>Find a standalone source or binary using the same locations as the AST launcher.</summary>
    static string? FindCostReader()
    {
        foreach (var candidate in CostReaderAST.CostReaderAllCandidates(ToolDir(), OperatingSystem.IsWindows()))
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        return null;
    }
#endif

    /// <summary>The processes this one runs under, nearest first (itself included): pid and lowercase name without extension.</summary>
    static List<(int Pid, string Name)> ParentChain()
    {
        var chain = new List<(int Pid, string Name)>();
        if (OperatingSystem.IsWindows())
        {
            var processes = new Dictionary<int, (int Parent, string Name)>();
            IntPtr snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
            var entry = new ProcessEntry32 { Size = Marshal.SizeOf<ProcessEntry32>() };
            for (bool more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
                processes[entry.ProcessId] = (entry.ParentProcessId, entry.ExeFile);
            CloseToolhelpSnapshot(snapshot);
            for (int pid = Environment.ProcessId; chain.Count < MaxParents && processes.TryGetValue(pid, out var process); pid = process.Parent)
                chain.Add((pid, Path.GetFileNameWithoutExtension(process.Name).ToLowerInvariant()));
            // An exited parent ends the walk (a nested script of a harness's shell); Claude Code names its own process, which leads on to the terminal.
            // Not under a multiplexer: its panes inherit CLAUDE_PID from whoever started it, and that process sits in an unrelated tab.
            if (!chain.Exists(p => p.Name == "windowsterminal") && !chain.Exists(p => Multiplexers.Contains(p.Name)) && int.TryParse(Environment.GetEnvironmentVariable("CLAUDE_PID"), out int harness))
            {
                for (int pid = harness; chain.Count < MaxParents && processes.TryGetValue(pid, out var process); pid = process.Parent)
                    chain.Add((pid, Path.GetFileNameWithoutExtension(process.Name).ToLowerInvariant()));
            }
            // A pipeline in a harness's Git bash (pi's shell tool: `timeout 120 dotnet run ... | tail`) runs the launch under a forked subshell that has
            // exited, which ends the walk short of the harness. The processes on this console still lead there: the one whose parent is alive and not on
            // the console is the shell the harness started, and the walk goes on from it.
            else if (!chain.Exists(p => p.Name == "windowsterminal") && !chain.Exists(p => Multiplexers.Contains(p.Name)))
            {
                var attached = new uint[64];
                uint count = GetConsoleProcessList(attached, (uint)attached.Length);
                var onConsole = attached.Take((int)Math.Min(count, (uint)attached.Length)).Select(id => (int)id).ToHashSet();
                foreach (int root in onConsole)
                {
                    if (chain.Exists(p => p.Pid == root) || !processes.TryGetValue(root, out var start) || onConsole.Contains(start.Parent) || !processes.ContainsKey(start.Parent))
                        continue;
                    for (int pid = root; chain.Count < MaxParents && processes.TryGetValue(pid, out var process); pid = process.Parent)
                        chain.Add((pid, Path.GetFileNameWithoutExtension(process.Name).ToLowerInvariant()));
                    break;
                }
            }
            return chain;
        }
        for (int pid = Environment.ProcessId; pid > 1 && chain.Count < MaxParents;)
        {
            (string psOut, int exit) = RunTool("ps", new[] { "-o", "ppid=", "-o", "comm=", "-p", pid.ToString() });
            string[] parts = psOut.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (exit != 0 || parts.Length < 2 || !int.TryParse(parts[0], out int parent)) break;
            chain.Add((pid, Path.GetFileNameWithoutExtension(parts[1]).ToLowerInvariant()));
            pid = parent;
        }
        return chain;
    }

    /// <summary>
    /// The harness this launch runs inside, which is then the session's own: Claude Code and pi mark their children (CLAUDECODE, PI_CODING_AGENT), and any
    /// harness shows in the parent processes by its command (one running on node shows as node, but its tools' input is no console).
    /// </summary>
    static Harness? CallingHarness(List<(int Pid, string Name)> chain)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAUDECODE"))) return FindHarness("claude");
        if (Environment.GetEnvironmentVariable("PI_CODING_AGENT") == "true") return FindHarness("pi");
        // codex runs its commands in a PID namespace of its own (ps shows ppid 1), so no parent process names it; its children carry its thread id.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CODEX_THREAD_ID"))) return FindHarness("codex");
        foreach (var (_, name) in chain)
            if (FindHarness(name) is Harness harness) return harness;
        return null;
    }

    private const int MaxParents = 32;
    private static readonly string[] Multiplexers = { "herdr", "tmux", "psmux", "screen", "zellij" };
    private static readonly string[] Ides = { "code", "code - insiders", "cursor", "devenv", "idea64", "rider64" };
    private const uint Th32csSnapProcess = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry32
    {
        public int Size, Usage, ProcessId;
        public UIntPtr DefaultHeapId;
        public int ModuleId, Threads, ParentProcessId, PriorityBase, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll")]
    static extern uint GetConsoleProcessList([Out] uint[] processes, uint count);
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode)]
    static extern bool Process32First(IntPtr snapshot, ref ProcessEntry32 entry);
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode)]
    static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry32 entry);
    [DllImport("kernel32.dll", EntryPoint = "CloseHandle")]
    static extern bool CloseToolhelpSnapshot(IntPtr handle);

    /// <summary>What moves the Windows Terminal tab of the shell: the whole window when it is the only tab, else the tab alone, into a new window.</summary>
    static Func<Rect, string?>? CallerTab(int shell, out string why)
    {
        why = "";
        string[] tab = TerminalTab("find", shell);
        if (tab[0] != "window")
        {
            why = string.Join(" ", tab.Skip(1));
            return null;
        }
        var window = (IntPtr)long.Parse(tab[1]);
        if (tab[2] == "1") return area => { Place(window, area); return null; };
        return area =>
        {
            // A refusal over the focus or the palette leaves the tab as it was, and the focus is often only taken for a
            // moment (the browser that just opened, Explorer), so those are tried again; the others are final.
            string[] moved = TerminalTab("move", shell);
            for (int attempt = 1; attempt < 4 && moved[0] != "moved" && (moved[1].Contains("focus") || moved[1].Contains("palette") || moved[1].Contains("could not be selected")); attempt++)
            {
                Thread.Sleep(500);
                moved = TerminalTab("move", shell);
            }
            if (moved[0] != "moved") return $"this tab stays in its window: {moved[1]}";
            Place((IntPtr)long.Parse(moved[1]), area);
            return null;
        };
    }

    /// <summary>
    /// What moves the terminal this launch runs in (a second terminal is what the session avoids); null, with why, when
    /// that window cannot be told for certain: an IDE's or an app's terminal, a Windows Terminal tab it cannot find, a
    /// macOS terminal other than Terminal.app, a Linux terminal with no WINDOWID that is not the active window, Wayland. In a Windows Terminal window
    /// with several tabs only this tab moves, into a new window.
    /// </summary>
    static Func<Rect, string?>? FindCallerTerminal(List<(int Pid, string Name)> chain, out string why, out bool desktop)
    {
        why = "";
        desktop = false;
        if (OperatingSystem.IsWindows())
        {
            // Under a multiplexer the chain names whichever tab started its server, not this window.
            if (chain.Find(p => Multiplexers.Contains(p.Name)).Name is string multiplexer)
            {
                why = $"this runs inside {multiplexer}, whose window cannot be told from the process chain";
                return null;
            }
            // The process under Windows Terminal is the shell in this tab, and shares its console.
            int terminal = chain.FindIndex(p => p.Name == "windowsterminal");
            if (terminal > 0) return CallerTab(chain[terminal - 1].Pid, out why);
            if (TopLevelWindows(ConsoleWindowClass).Contains(GetConsoleWindow()))
            {
                IntPtr console = GetConsoleWindow();
                return area => { Place(console, area); return null; };
            }
            // Started from Explorer (a harness typed into its cmd, a double-clicked batch file) no parent is a terminal, and a harness's shell tool
            // gives the launcher no console at all: the consoles of the processes below the first IDE still name the window.
            string[] answer = CallerLookup(chain.TakeWhile(p => !Ides.Contains(p.Name)).Select(p => p.Pid));
            if (answer[0] == "tab" && int.TryParse(answer[1], out int tabShell)) return CallerTab(tabShell, out why);
            if (answer[0] == "console" && long.TryParse(answer[1], out long handle))
            {
                var window = (IntPtr)handle;
                return area => { Place(window, area); return null; };
            }
            // Run inside a desktop app (Claude, Codex, ChatGPT) no console names a window: the app's own window is the one to place.
            string[] app = DesktopLookup(chain.Select(p => p.Pid));
            if (app is ["app", string appHandle] && long.TryParse(appHandle, out long appWindow))
            {
                desktop = true;
                why = "";
                var appHwnd = (IntPtr)appWindow;
                return area => { Place(appHwnd, area); return null; };
            }
            why = answer[0] == "refused" ? answer[1] : "this runs in no terminal window it can move (an IDE's or an app's)";
            return null;
        }
        if (OperatingSystem.IsMacOS())
        {
            if (Environment.GetEnvironmentVariable("TERM_PROGRAM") != "Apple_Terminal")
            {
                why = "only Terminal.app can be moved";
                return null;
            }
            (string id, int exit) = RunTool("osascript", new[] { "-e", "tell application \"Terminal\" to id of front window" });
            id = id.Trim();
            if (exit != 0 || id.Length == 0)
            {
                why = $"Terminal.app gave no window through osascript: {id}";
                return null;
            }
            return area =>
            {
                (string output, int moved) = RunTool("osascript", new[] { "-e",
                    $"tell application \"Terminal\" to set bounds of (first window whose id is {id}) to {{{area.Left}, {area.Top}, {area.Right}, {area.Bottom}}}" });
                return moved == 0 ? null : $"Terminal.app could not be moved through osascript: {output.Trim()}";
            };
        }
        if (IsWayland())
        {
            why = "Wayland lets no app place windows";
            return null;
        }
        // A multiplexer's panes inherit WINDOWID from the client that started its server, which may be another window.
        if (chain.Find(p => Multiplexers.Contains(p.Name)).Name is string server)
        {
            why = $"this runs inside {server}, whose window cannot be told from the process chain";
            return null;
        }
        if (long.TryParse(Environment.GetEnvironmentVariable("WINDOWID"), out long x11Window))
            return area => { X11.Place((IntPtr)x11Window, area); return null; };
        // gnome-terminal sets none, but a launch runs in the window just typed in.
        if (X11.ActiveWindow() is X11.Window active && chain.Exists(p => p.Pid == active.Pid))
            return area => { X11.Place(active.Id, area); return null; };
        why = "this terminal sets no WINDOWID and is not the active window";
        return null;
    }

    /// <summary>
    /// Finds or moves the Windows Terminal tab of the shell, whichever window holds it: wt.exe has no move-tab, so this
    /// goes through UI Automation and the tab's command palette. A marker in the console title names the one tab (the
    /// title alone does not: tabs can share one, and a harness animates its own). "find" answers "window handle tabs",
    /// "move" takes the focus for a moment and answers "moved handle"; else the first part is "refused" with why.
    /// </summary>
    static string[] TerminalTab(string action, int shell)
    {
        string script = $"$action = '{action}'\n$shell = {shell}\n{TerminalTabScript}";
        (string output, int exit) = RunTool("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) });
        output = output.Trim();
        string[] answer = output.Split(' ', action == "find" ? 3 : 2);
        return exit == 0 && answer.Length > 1 ? answer : new[] { "refused", $"PowerShell failed ({exit}): {output}" };
    }

    /// <summary>Windows: the first of the processes whose console names a window (CallerLookupScript): "tab id", "console handle" or "none 0"; else "refused" with why.</summary>
    static string[] CallerLookup(IEnumerable<int> ids)
    {
        string script = $"$ids = @({string.Join(",", ids)})\n{CallerLookupScript}";
        (string output, int exit) = RunTool("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) });
        output = output.Trim();
        string[] answer = output.Split(' ', 2);
        return exit == 0 && answer.Length > 1 ? answer : new[] { "refused", $"PowerShell failed ({exit}): {output}" };
    }

    /// <summary>
    /// Asks each process of `$ids`, in order, for the console it is attached to: "tab id" when Windows Terminal hosts it (the console window is a
    /// hidden pseudo window the terminal window owns), "console handle" for a visible classic console window, else "none 0".
    /// </summary>
    private const string CallerLookupScript = """
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class Caller
{
    [DllImport("kernel32")] public static extern bool FreeConsole();
    [DllImport("kernel32")] public static extern bool AttachConsole(int pid);
    [DllImport("kernel32")] public static extern IntPtr GetConsoleWindow();
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr window, StringBuilder name, int size);
    public static string Class(IntPtr window)
    {
        var name = new StringBuilder(256);
        GetClassNameW(window, name, 256);
        return name.ToString();
    }
}
'@
function Answer($text) { [Console]::Out.WriteLine($text); exit 0 }
foreach ($id in $ids)
{
    [Caller]::FreeConsole() | Out-Null
    if (-not [Caller]::AttachConsole($id)) { continue }
    $console = [Caller]::GetConsoleWindow()
    if ($console -eq [IntPtr]::Zero) { continue }
    if ([Caller]::Class($console) -ceq 'ConsoleWindowClass')
    {
        if ([Caller]::IsWindowVisible($console)) { Answer "console $console" }
        continue
    }
    $owner = [Caller]::GetAncestor($console, 3)
    if ($owner -ne $console -and [Caller]::Class($owner) -ceq 'CASCADIA_HOSTING_WINDOW_CLASS') { Answer "tab $id" }
}
Answer 'none 0'
""";

    /// <summary>
    /// Asks each process of `$ids`, in order, whether it is a desktop app that has a window (Claude, Codex or ChatGPT, by the folder its program
    /// runs from), and answers "app handle" for the first, else "none 0". A launch inside such an app runs under its process, which no console names.
    /// </summary>
    private const string DesktopAppScript = """
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class AppWindow
{
    delegate bool Callback(IntPtr window, IntPtr data);
    [DllImport("user32")] static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] static extern int GetWindowTextLengthW(IntPtr window);
    public static long Of(uint id)
    {
        long found = 0;
        EnumWindows((window, data) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner == id && found == 0 && IsWindowVisible(window) && GetWindowTextLengthW(window) > 0) found = (long)window;
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
'@
foreach ($id in $ids)
{
    $process = Get-Process -Id $id -ErrorAction SilentlyContinue
    if (-not $process) { continue }
    $path = ''
    try { $path = $process.MainModule.FileName } catch { }
    if ($path -imatch 'AnthropicClaude|WindowsApps\\(Claude_|OpenAI\.)|\\Codex\\|ChatGPT')
    {
        $window = [AppWindow]::Of([uint32]$id)
        if ($window -ne 0)
        {
            [Console]::Out.WriteLine("app $window")
            exit 0
        }
    }
}
[Console]::Out.WriteLine('none 0')
""";

    /// <summary>Windows: the first of the processes that is a desktop app with a window (DesktopAppScript): "app handle", else "none 0".</summary>
    static string[] DesktopLookup(IEnumerable<int> ids)
    {
        string script = $"$ids = @({string.Join(",", ids)})\n{DesktopAppScript}";
        (string output, int exit) = RunTool("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) });
        output = output.Trim();
        string[] answer = output.Split(' ', 2);
        return exit == 0 && answer.Length > 1 ? answer : new[] { "refused", $"PowerShell failed ({exit}): {output}" };
    }

    private const string TerminalTabScript = """
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class Tab
{
    [DllImport("kernel32")] public static extern bool FreeConsole();
    [DllImport("kernel32")] public static extern bool AttachConsole(int pid);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern int GetConsoleTitleW(StringBuilder title, int size);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool SetConsoleTitleW(string title);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("user32")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [StructLayout(LayoutKind.Sequential)] struct Key { public ushort Code, Scan; public uint Flags, Time; public IntPtr Extra; public uint Pad1, Pad2; }
    [StructLayout(LayoutKind.Sequential)] struct KeyInput { public uint Type; public Key Key; }
    [DllImport("user32")] static extern uint SendInput(uint count, KeyInput[] inputs, int size);
    public static void Front(IntPtr window)
    {
        uint process, front = GetWindowThreadProcessId(GetForegroundWindow(), out process), self = GetCurrentThreadId();
        AttachThreadInput(self, front, true);
        SetForegroundWindow(window);
        AttachThreadInput(self, front, false);
    }
    public static string FrontProcess()
    {
        uint process;
        GetWindowThreadProcessId(GetForegroundWindow(), out process);
        return System.Diagnostics.Process.GetProcessById((int)process).ProcessName;
    }
    public static void Keys(params byte[] keys)
    {
        foreach (byte key in keys) keybd_event(key, 0, 0, UIntPtr.Zero);
        for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, UIntPtr.Zero);
    }
    public static bool Type(string text)
    {
        var inputs = new KeyInput[text.Length * 2];
        for (int i = 0; i < text.Length; i++)
        {
            inputs[2 * i] = new KeyInput { Type = 1, Key = new Key { Scan = text[i], Flags = 4 } };
            inputs[2 * i + 1] = new KeyInput { Type = 1, Key = new Key { Scan = text[i], Flags = 6 } };
        }
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(KeyInput))) == inputs.Length;
    }
}
'@
$element = [Windows.Automation.AutomationElement]
$controls = [Windows.Automation.ControlType]
$terminalWindow = New-Object Windows.Automation.PropertyCondition($element::ClassNameProperty, 'CASCADIA_HOSTING_WINDOW_CLASS')
$tabItem = New-Object Windows.Automation.PropertyCondition($element::ControlTypeProperty, $controls::TabItem)
$listItem = New-Object Windows.Automation.PropertyCondition($element::ControlTypeProperty, $controls::ListItem)
$selection = [Windows.Automation.SelectionItemPattern]::Pattern
function Answer($text) { [Console]::Out.WriteLine($text); exit 0 }
function TerminalWindows { $element::RootElement.FindAll('Children', $terminalWindow) }
function FindTab
{
    $marker = 'arshu-' + [guid]::NewGuid().ToString('N')
    for ($try = 0; $try -lt 40; $try++)
    {
        [Tab]::SetConsoleTitleW($marker) | Out-Null
        Start-Sleep -Milliseconds 40
        foreach ($window in TerminalWindows)
        {
            $tabs = $window.FindAll('Descendants', $tabItem)
            for ($i = 0; $i -lt $tabs.Count; $i++)
            {
                if ($tabs[$i].Current.Name -ceq $marker)
                {
                    [Tab]::SetConsoleTitleW($title) | Out-Null
                    return @{ Window = $window; Index = $i; Count = $tabs.Count }
                }
            }
        }
    }
    [Tab]::SetConsoleTitleW($title) | Out-Null
    Answer 'refused its tab was not found by its title (a tab that keeps its own title cannot be found)'
}
function SelectedTab($window)
{
    $tabs = $window.FindAll('Descendants', $tabItem)
    for ($i = 0; $i -lt $tabs.Count; $i++) { if ($tabs[$i].GetCurrentPattern($selection).Current.IsSelected) { return $i } }
    return -1
}
function FocusTab($index)
{
    $start = New-Object Diagnostics.ProcessStartInfo 'wt.exe'
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.Arguments = "-w 0 focus-tab -t $index"
    [Diagnostics.Process]::Start($start).WaitForExit()
}
[Tab]::FreeConsole() | Out-Null
if (-not [Tab]::AttachConsole($shell)) { Answer "refused could not attach to the tab's console (process $shell)" }
$buffer = New-Object Text.StringBuilder 1024
[Tab]::GetConsoleTitleW($buffer, 1024) | Out-Null
$title = $buffer.ToString()
$tab = FindTab
$handle = [IntPtr]$tab.Window.Current.NativeWindowHandle
if ($action -eq 'find') { Answer "window $handle $($tab.Count)" }
$selected = SelectedTab $tab.Window
# A browser that has just opened can still take the focus back, so the terminal has to stay in front.
$held = 0
for ($try = 0; $try -lt 100 -and $held -lt 6; $try++)
{
    if ([Tab]::GetForegroundWindow() -eq $handle) { $held++ }
    else
    {
        $held = 0
        [Tab]::Front($handle)
    }
    Start-Sleep -Milliseconds 50
}
if ($held -lt 6) { Answer "refused the terminal did not keep the focus ($([Tab]::FrontProcess()) holds it)" }
FocusTab $tab.Index
Start-Sleep -Milliseconds 250
if ((SelectedTab $tab.Window) -ne $tab.Index) { FocusTab $selected; Answer 'refused its tab could not be selected' }
if ([Tab]::GetForegroundWindow() -ne $handle) { FocusTab $selected; Answer "refused the terminal lost the focus ($([Tab]::FrontProcess()) holds it)" }
[Tab]::Keys(0x11, 0x10, 0x50)
$open = $false
for ($try = 0; $try -lt 20 -and -not $open; $try++)
{
    Start-Sleep -Milliseconds 50
    $open = $element::FocusedElement.Current.ControlType -eq $controls::Edit
}
# Without the palette the text would land in the harness's prompt.
if (-not $open) { FocusTab $selected; Answer 'refused the command palette did not open on Ctrl+Shift+P' }
function InPalette { [Tab]::GetForegroundWindow() -eq $handle -and $element::FocusedElement.Current.ControlType -eq $controls::Edit }
function Offered
{
    foreach ($item in $tab.Window.FindAll('Descendants', $listItem))
    {
        if ($item.GetCurrentPattern($selection).Current.IsSelected) { return $item.Current.Name }
    }
    return $null
}
$command = 'Move tab to a new window'
$match = $null
# The list filters after the typing, and a palette still loading can lose it; the second go replaces what is there.
for ($attempt = 0; $attempt -lt 2 -and $match -cne $command -and (InPalette); $attempt++)
{
    if ($attempt -gt 0) { [Tab]::Keys(0x11, 0x41) }
    if (-not [Tab]::Type($command)) { break }
    for ($try = 0; $try -lt 30 -and $match -cne $command; $try++)
    {
        Start-Sleep -Milliseconds 50
        $match = Offered
    }
}
if ($match -cne $command -or -not (InPalette))
{
    # Out of the palette, Esc would reach the harness and interrupt it.
    $palette = InPalette
    if ($palette)
    {
        $typed = $element::FocusedElement.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
        [Tab]::Keys(0x1B)
        Start-Sleep -Milliseconds 300
    }
    FocusTab $selected
    Answer "refused the command palette offered '$match' for '$typed' (focus in the palette: $palette, front process $([Tab]::FrontProcess()); a terminal in another language names the action differently)"
}
$before = @(TerminalWindows | ForEach-Object { $_.Current.NativeWindowHandle })
[Tab]::Keys(0x0D)
for ($try = 0; $try -lt 60; $try++)
{
    Start-Sleep -Milliseconds 100
    foreach ($window in TerminalWindows)
    {
        if ($before -notcontains $window.Current.NativeWindowHandle)
        {
            $moved = FindTab
            if ($moved.Window.Current.NativeWindowHandle -ne $window.Current.NativeWindowHandle) { Answer 'refused the new window does not hold this tab' }
            Answer "moved $($window.Current.NativeWindowHandle)"
        }
    }
}
Answer 'refused no new window appeared'
""";

    /// <summary>
    /// A launcher started from inside a Claude session (its ! prefix or Bash tool) inherits that session's markers, and
    /// the terminal's Claude would take itself for a child session (it then stops saving its transcript). Only the
    /// per-session markers go; settings a user exports (CLAUDE_CODE_USE_BEDROCK and the like) stay.
    /// </summary>
    static void ForgetParentClaudeSession()
    {
        foreach (var name in new[] { "CLAUDECODE", "CLAUDE_CODE_CHILD_SESSION", "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_EXECPATH",
                     "CLAUDE_CODE_MESSAGING_SOCKET", "CLAUDE_CODE_MESSAGING_TOKEN", "CLAUDE_CODE_SESSION_ATTENDED",
                     "CLAUDE_CODE_SESSION_ID", "CLAUDE_PID", "CLAUDE_EFFORT" })
            Environment.SetEnvironmentVariable(name, null);
    }

    static bool IsWayland() =>
        string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Starts a GUI program on macOS/Linux so it outlives this launcher and holds none of its streams (an inherited stdout
    /// keeps a caller's pipe open): sh redirects them to /dev/null and execs the program, so the pid stays the program's.
    /// </summary>
    static Process StartDetached(string file, IEnumerable<string> args, string logFile)
    {
        var start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
        start.ArgumentList.Add("-c");
        // setsid (Linux) first: nohup alone keeps the program in the caller's process group, and a harness that ends its command by killing the group (codex) took the browser with it
        start.ArgumentList.Add("log=$1; shift; if command -v setsid >/dev/null 2>&1; then exec setsid nohup \"$0\" \"$@\" </dev/null >\"$log\" 2>&1; elif command -v perl >/dev/null 2>&1; then exec perl -MPOSIX -e 'POSIX::setsid(); exec @ARGV' nohup \"$0\" \"$@\" </dev/null >\"$log\" 2>&1; fi; exec nohup \"$0\" \"$@\" </dev/null >\"$log\" 2>&1");
        start.ArgumentList.Add(file);
        start.ArgumentList.Add(logFile);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new InvalidOperationException($"could not start {file}");
    }

    /// <summary>The main screen's visible frame (below the menu bar, beside the Dock) in points, top-left origin.</summary>
    static string? MacWorkArea(out Rect work)
    {
        work = default;
        const string Script = "ObjC.import('AppKit'); var s = $.NSScreen.mainScreen; var f = s.frame; var v = s.visibleFrame; " +
                              "[v.origin.x, f.size.height - v.origin.y - v.size.height, v.size.width, v.size.height].map(Math.round).join(',')";
        (string output, int exit) = RunTool("osascript", new[] { "-l", "JavaScript", "-e", Script });
        var m = Regex.Match(output, @"^(-?\d+),(-?\d+),(\d+),(\d+)\s*$");
        if (exit != 0 || !m.Success) return $"Error: could not read the screen's visible area through osascript: {output.Trim()}";
        int x = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value);
        work = new Rect { Left = x, Top = y, Right = x + int.Parse(m.Groups[3].Value), Bottom = y + int.Parse(m.Groups[4].Value) };
        return null;
    }

    /// <summary>
    /// The X11 window manager's view through libX11, which every X11 desktop has (the EWMH requests wmctrl makes): the
    /// work area, the managed windows with their pids, and moving, raising and closing one. Window placement on Linux
    /// needs nothing installed besides the desktop.
    /// </summary>
    static class X11
    {
        private const string Lib = "libX11.so.6";
        private const int ClientMessage = 33;
        private const long SubstructureNotifyMask = 1L << 19, SubstructureRedirectMask = 1L << 20;
        private const long SourcePager = 2;   // EWMH source indication: a pager-like tool, which window managers obey
        private static IntPtr display;

        public sealed record Window(IntPtr Id, int Pid);

        static IntPtr Display
        {
            get
            {
                if (display != IntPtr.Zero) return display;
                display = XOpenDisplay(null);
                if (display == IntPtr.Zero) throw new InvalidOperationException($"cannot open the X11 display '{Environment.GetEnvironmentVariable("DISPLAY")}'");
                return display;
            }
        }

        static IntPtr Root => XDefaultRootWindow(Display);
        static IntPtr Atom(string name) => XInternAtom(Display, name, false);

        /// <summary>A window property of 32-bit items (Xlib hands them over as C longs); empty when it is not set.</summary>
        static long[] Property(IntPtr window, string name)
        {
            if (XGetWindowProperty(Display, window, Atom(name), 0, 4096, false, IntPtr.Zero, out _, out int format, out ulong count,
                    out _, out IntPtr data) != 0 || data == IntPtr.Zero)
                return Array.Empty<long>();
            try
            {
                var items = new long[format == 32 ? (int)count : 0];
                for (int i = 0; i < items.Length; i++) items[i] = Marshal.ReadInt64(data, i * 8);
                return items;
            }
            finally { XFree(data); }
        }

        /// <summary>The current desktop's work area (_NET_WORKAREA), in pixels; on several monitors it spans them all.</summary>
        public static string? WorkArea(out Rect work)
        {
            work = default;
            long[] current = Property(Root, "_NET_CURRENT_DESKTOP"), areas = Property(Root, "_NET_WORKAREA");
            int desktop = current.Length > 0 ? (int)current[0] : 0;
            if (areas.Length < desktop * 4 + 4) return "Error: the window manager publishes no work area (_NET_WORKAREA); use an EWMH desktop (GNOME, KDE, Xfce, ...).";
            int x = (int)areas[desktop * 4], y = (int)areas[desktop * 4 + 1];
            work = new Rect { Left = x, Top = y, Right = x + (int)areas[desktop * 4 + 2], Bottom = y + (int)areas[desktop * 4 + 3] };
            return null;
        }

        /// <summary>The managed top-level windows (_NET_CLIENT_LIST) with their _NET_WM_PID.</summary>
        public static List<Window> Windows()
        {
            var windows = new List<Window>();
            foreach (long id in Property(Root, "_NET_CLIENT_LIST"))
            {
                long[] pid = Property(new IntPtr(id), "_NET_WM_PID");
                windows.Add(new Window(new IntPtr(id), pid.Length > 0 ? (int)pid[0] : 0));
            }
            return windows;
        }

        /// <summary>The window with the focus (_NET_ACTIVE_WINDOW) and its _NET_WM_PID; null when none has it.</summary>
        public static Window? ActiveWindow()
        {
            long[] active = Property(Root, "_NET_ACTIVE_WINDOW");
            if (active.Length == 0 || active[0] == 0) return null;
            long[] pid = Property(new IntPtr(active[0]), "_NET_WM_PID");
            return new Window(new IntPtr(active[0]), pid.Length > 0 ? (int)pid[0] : 0);
        }

        /// <summary>The first window that matches, or null when none appears within WindowWait.</summary>
        public static IntPtr? WaitForWindow(Func<Window, bool> match)
        {
            var deadline = DateTime.UtcNow + WindowWait;
            while (DateTime.UtcNow < deadline)
            {
                foreach (var window in Windows())
                {
                    if (match(window)) return window.Id;
                }
                Thread.Sleep(200);
            }
            return null;
        }

        /// <summary>Un-maximizes the window and fits its frame (client area plus decorations) to the rectangle.</summary>
        public static void Place(IntPtr window, Rect area)
        {
            Send(window, "_NET_WM_STATE", 0 /* remove */, (long)Atom("_NET_WM_STATE_MAXIMIZED_VERT"), (long)Atom("_NET_WM_STATE_MAXIMIZED_HORZ"), SourcePager);
            // x and y place the frame's corner while width and height size the client, so the decorations
            // (_NET_FRAME_EXTENTS: left, right, top, bottom; none on windows that draw their own) come off the size
            long[] frame = Property(window, "_NET_FRAME_EXTENTS");
            int horizontal = frame.Length == 4 ? (int)(frame[0] + frame[1]) : 0, vertical = frame.Length == 4 ? (int)(frame[2] + frame[3]) : 0;
            // gravity 0 (the window's own), x, y, width and height given, from a pager
            Send(window, "_NET_MOVERESIZE_WINDOW", (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11) | (SourcePager << 12),
                area.Left, area.Top, area.Right - area.Left - horizontal, area.Bottom - area.Top - vertical);
        }

        public static void Activate(IntPtr window) => Send(window, "_NET_ACTIVE_WINDOW", SourcePager);

        /// <summary>An EWMH request: a client message about the window, sent to the root window where the window manager listens.</summary>
        static void Send(IntPtr window, string type, long l0 = 0, long l1 = 0, long l2 = 0, long l3 = 0, long l4 = 0)
        {
            var message = new XClientMessageEvent
            {
                type = ClientMessage, window = window, message_type = Atom(type), format = 32, l0 = l0, l1 = l1, l2 = l2, l3 = l3, l4 = l4,
            };
            XSendEvent(Display, Root, false, SubstructureRedirectMask | SubstructureNotifyMask, ref message);
            XFlush(Display);
        }

        /// <summary>XClientMessageEvent inside the 192-byte XEvent union (LP64: x86-64 and arm64).</summary>
        [StructLayout(LayoutKind.Explicit, Size = 192)]
        struct XClientMessageEvent
        {
            [FieldOffset(0)] public int type;
            [FieldOffset(8)] public ulong serial;
            [FieldOffset(16)] public int send_event;
            [FieldOffset(24)] public IntPtr display;
            [FieldOffset(32)] public IntPtr window;
            [FieldOffset(40)] public IntPtr message_type;
            [FieldOffset(48)] public int format;
            [FieldOffset(56)] public long l0;
            [FieldOffset(64)] public long l1;
            [FieldOffset(72)] public long l2;
            [FieldOffset(80)] public long l3;
            [FieldOffset(88)] public long l4;
        }

        [DllImport(Lib)] static extern IntPtr XOpenDisplay(string? name);
        [DllImport(Lib)] static extern IntPtr XDefaultRootWindow(IntPtr display);
        [DllImport(Lib)] static extern IntPtr XInternAtom(IntPtr display, string name, bool onlyIfExists);
        [DllImport(Lib)] static extern int XGetWindowProperty(IntPtr display, IntPtr window, IntPtr property, long offset, long length, bool delete,
            IntPtr requestedType, out IntPtr actualType, out int actualFormat, out ulong items, out ulong bytesAfter, out IntPtr data);
        [DllImport(Lib)] static extern int XFree(IntPtr data);
        [DllImport(Lib)] static extern int XSendEvent(IntPtr display, IntPtr window, bool propagate, long mask, ref XClientMessageEvent message);
        [DllImport(Lib)] static extern int XFlush(IntPtr display);
    }

    /// <summary>
    /// The first installed Linux terminal, running the harness on the skill prompt in the workspace and staying at a
    /// shell when the harness exits (as cmd /k does on Windows).
    /// </summary>
    static string[]? LinuxTerminalCommand(string workspaceDir, string title, string harnessCommand, string skillPrompt)
    {
        string script = $"cd {CommandLineAST.ShQuote(workspaceDir)} && {harnessCommand}{(skillPrompt.Length == 0 ? "" : " " + CommandLineAST.ShQuote(skillPrompt))}; exec bash";
        foreach (var (name, prefix) in new (string, string[])[]
                 {
                     ("gnome-terminal", new[] { "--title", title, "--" }),
                     ("konsole", new[] { "-p", "tabtitle=" + title, "-e" }),
                     ("xfce4-terminal", new[] { "--title", title, "-x" }),
                     ("xterm", new[] { "-T", title, "-e" }),
                 })
        {
            string? path = FindOnPath(name);
            if (path == null) continue;
            var command = new List<string> { path };
            command.AddRange(prefix);
            command.AddRange(new[] { "bash", "-c", script });
            return command.ToArray();
        }
        return null;
    }

    /// <summary>
    /// The command that runs this launcher with the given arguments, as the help, the doctor and the embedded skills
    /// name it: `dotnet run &lt;this file from the workspace&gt; -- &lt;args&gt;` from source, else the published binary by its path.
    /// </summary>
    static string LaunchCommand(string args = "")
    {
        string binary = Environment.ProcessPath!;
        string launcher = FromSource ? (LauncherSourcePath.Contains(' ') ? $"dotnet run \"{LauncherSourcePath}\"" : $"dotnet run {LauncherSourcePath}") : binary.Contains(' ') ? $"\"{binary}\"" : binary;
        return args.Length == 0 ? launcher : FromSource ? $"{launcher} -- {args}" : $"{launcher} {args}";
    }

    // The embedded skills write {{launch}}, {{launch --doctor}} and {{launch --harness claude}} for the command that runs the launcher.
    static string LaunchText(string text) => text.Replace("{{launch --doctor}}", LaunchCommand("--doctor").Replace("dotnet run ", "dotnet run --interactive ").Replace("dotnet run ", "dotnet run --no-build ")).Replace("{{launch --harness claude}}", LaunchCommand("--harness claude")).Replace("{{launch}}", LaunchCommand());

    /// <summary>
    /// Opens a Terminal.app window running the harness on the skill prompt in the workspace, titled and placed through
    /// AppleScript (Terminal's bounds are points, as the work area). macOS asks once to let the calling terminal
    /// control Terminal.
    /// </summary>
    static string? OpenMacTerminal(string workspaceDir, string title, string harnessCommand, string skillPrompt, Rect area)
    {
        static string AppleScriptString(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        string command = $"cd {CommandLineAST.ShQuote(workspaceDir)} && {harnessCommand}{(skillPrompt.Length == 0 ? "" : " " + CommandLineAST.ShQuote(skillPrompt))}";
        string script = string.Join("\n",
            "tell application \"Terminal\"",
            "  activate",
            $"  set t to do script {AppleScriptString(command)}",
            $"  set custom title of t to {AppleScriptString(title)}",
            // the window holding the new tab, not the front one: the terminal the launcher runs in can be in front
            "  set tt to tty of t",
            "  set w to first window whose tty of selected tab is tt",
            $"  set bounds of w to {{{area.Left}, {area.Top}, {area.Right}, {area.Bottom}}}",
            "end tell");
        (string output, int exit) = RunTool("osascript", new[] { "-e", script });
        return exit == 0 ? null : $"Error: Terminal.app could not be opened through osascript: {output.Trim()}";
    }

    /// <summary>
    /// Opens a Windows Terminal window running the harness on the skill prompt in the workspace and places it. cmd /k
    /// keeps the tab at a prompt in the workspace when the harness exits; cmd resolves the harness's .exe or .cmd from
    /// PATH; the prompt holds no cmd or wt metacharacter (SkillPrompt).
    /// </summary>
    /// <summary>
    /// The hint for a start that failed inside Codex (CODEX_THREAD_ID): Codex runs its shell commands in a sandbox, where on Windows the
    /// browser exits at once and wt.exe is denied; the launch works when Codex runs the command outside the sandbox. Empty elsewhere.
    /// </summary>
    static string InCodexSandbox() => string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CODEX_THREAD_ID")) ? "" :
        "\nThis runs inside Codex, whose sandbox stops the browser and the terminal from starting: run the launcher outside the sandbox" +
        " (approve running the command without the sandbox, or start codex with --sandbox danger-full-access).";

    static string? OpenWindowsTerminal(string workspaceDir, string title, string harnessCommand, string skillPrompt, Rect area)
    {
        var terminalsBefore = new HashSet<IntPtr>(TopLevelWindows(TerminalWindowClass));
        var wt = new ProcessStartInfo("wt.exe") { UseShellExecute = true };
        foreach (var arg in new[] { "-w", "new", "-d", workspaceDir, "--title", title, "cmd.exe", "/k", harnessCommand })
            wt.ArgumentList.Add(arg);
        if (skillPrompt.Length > 0) wt.ArgumentList.Add(skillPrompt);
        // wt.exe hands the window to WindowsTerminal.exe and exits, so the new window is found as the one that was not
        // there before. A start that is refused (a harness's sandbox denies the WindowsApps alias) is an error the caller
        // reports and closes the browser on, not an exception that leaves the browser open and the log without a line.
        try { Process.Start(wt)?.Dispose(); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return $"Error: cannot start Windows Terminal (wt.exe: {e.Message})." + InCodexSandbox();
        }
        if (WaitForWindow(TerminalWindowClass, hwnd => !terminalsBefore.Contains(hwnd)) is not IntPtr window)
            return NeverAppeared("the Windows Terminal window");
        Place(window, area);
        SetForegroundWindow(window);
        return null;
    }

    /// <summary>
    /// Starts the Linux terminal command and, on X11 (area given), places its window: the new window that is not the
    /// browser's.
    /// </summary>
    static string? OpenLinuxTerminal(string[] command, int browserPid, Rect? area)
    {
        var windowsBefore = area != null ? new HashSet<IntPtr>(X11.Windows().ConvertAll(w => w.Id)) : new HashSet<IntPtr>();
        StartDetached(command[0], command[1..], "/dev/null").Dispose();
        if (area is Rect placed)
        {
            // gnome-terminal opens its windows from a D-Bus server, on the display that server started with: one
            // started outside this desktop (e.g. by an ssh login's session bus) opens no window here.
            if (X11.WaitForWindow(w => !windowsBefore.Contains(w.Id) && w.Pid != browserPid) is not IntPtr window)
                return NeverAppeared($"the terminal window ({Path.GetFileName(command[0])})") +
                       " Run the launcher from a terminal on this desktop, whose session bus the terminal's server shares.";
            X11.Place(window, placed);
            X11.Activate(window);
        }
        return null;
    }

    /// <summary>Ends a launch that failed after the browser opened: the terminal is opened last, so only the browser is left.</summary>
    static void CloseSession(Process browser)
    {
        lock (browser)   // the console closing and the harness exiting arrive together
        {
            if (browser.HasExited) return;
            browser.Kill(true);
            browser.WaitForExit();
        }
    }

    /// <summary>
    /// Checks everything the launcher needs and prints each as [ok], [missing] (the session cannot open) or [optional]
    /// with the fix for each. The harness checked is --harness, else DefaultHarness, else each supported one. Exit 0
    /// when the session can open.
    /// </summary>
    static int Doctor(string workspaceDir, string defaultsFile, string? harnessName, bool firstRun = false)
    {
        bool isWindows = OperatingSystem.IsWindows(), isMac = OperatingSystem.IsMacOS(), isLinux = OperatingSystem.IsLinux();
        int missing = 0, checks = 0, problems = 0;
        // The first run says what the launcher checked and what is left to fix, not each line.
        var held = new List<string>();
        void Check(bool ok, string what, string fix, bool required = true)
        {
            checks++;
            if (!firstRun) Console.WriteLine($"  [{(ok ? "ok" : required ? "missing" : "optional")}] {what}");
            else if (!ok) held.Add($"  [{(required ? "missing" : "optional")}] {what}");
            if (!ok)
            {
                problems++;
                if (firstRun) held.Add($"            fix: {fix}");
                else Console.WriteLine($"            fix: {fix}");
                if (required) missing++;
            }
        }
        string os = isWindows ? "Windows" : isMac ? "macOS" : isLinux ? "Linux" : RuntimeInformation.OSDescription;
        if (!firstRun) Console.WriteLine($"runArshuLauncher doctor ({os}, {RuntimeInformation.OSArchitecture}, .NET {Environment.Version}) in {workspaceDir}");
        Check(isWindows || isMac || isLinux, $"platform {os}", "use Windows, macOS or Linux");
        if (FromSource) Check(Environment.Version.Major >= 10, $".NET {Environment.Version} runs file-based apps (dotnet run file.cs)", "install the .NET 10 SDK or later: https://dotnet.microsoft.com/download");
        ArshuDefaults? defaults = ReadDefaults(defaultsFile, out string defaultsError);
        Check(defaults != null, File.Exists(defaultsFile) ? $"{DefaultsFileName} readable" : $"{DefaultsFileName} (created on the first session)", defaultsError.Replace("Error: ", ""));
        harnessName ??= defaults?.DefaultHarness ?? "";
        Harness? chosen = harnessName.Length == 0 ? null : FindHarness(harnessName);
        if (harnessName.Length > 0 && chosen == null) Check(false, $"harness '{harnessName}' supported", $"use {HarnessNames()}");
        foreach (var h in Harnesses)
        {
            if (chosen != null && h != chosen) continue;
            string? path = HarnessPath(h);
            Check(path != null, $"{h.Name} on PATH{(path != null ? $" ({path})" : "")}{(path == null && DesktopAppHarness ? " (not needed inside the desktop app; only for a terminal of its own)" : "")}",
                $"{(isWindows ? h.InstallWindows : h.InstallUnix)}, then sign in once by running {h.Command} in a new terminal", required: chosen != null && !DesktopAppHarness);
            if (path == null) continue;
            var absent = SkillsAbsentFrom(workspaceDir, h);
            Check(true, absent.Count == 0 ? $"{h.Name} skills in {h.SkillsDir}: {CarriedSkillNames()}"
                : $"{h.Name} skills in {h.SkillsDir}: the launcher installs {string.Join(", ", absent)} on its next run", "");
        }
        if (chosen == null) Check(Harnesses.Any(h => HarnessPath(h) != null), $"a supported harness installed ({HarnessNames()})", "install one of them (above)");
        string remote = defaults?.SkillsRemote ?? InitialDefaults.SkillsRemote;
        Check(true, $"skills folder {FindSkillsFolder()}, SkillsRemote {(remote.Length == 0 ? "\"\" (downloads nothing: set to \"\" in the defaults file or by --skillsremote, which turns the built-in catalog off)" : remote)}", "");
        string? costReader = FindCostReader();
        Check(costReader != null, costReader != null ? $"cost reader {costReader}" : CostReaderAST.CostReaderMissing, CostReaderAST.CostReaderFix, required: false);
        if (defaults != null)
        {
            foreach (var (name, path) in defaults.Skills)
            {
                string file = Path.GetFullPath(path, workspaceDir);
                Check(File.Exists(file), $"skill {name} ({file})", $"fix its path in Skills of {DefaultsFileName}, or remove it", required: false);
            }
        }
        if (chosen != null)
        {
            var lost = LostSkills(workspaceDir, chosen, FindSkillsFolder());
            Check(lost.Count == 0, $"{chosen.Name} skills all at hand", LostSkillsWhy(lost, FindSkillsFolder(), defaults?.SkillsRemote ?? InitialDefaults.SkillsRemote), required: false);
        }
        if (isWindows) Check(FindOnPath("wt.exe") != null, "Windows Terminal (wt.exe; only --newterminal)", "winget install --id Microsoft.WindowsTerminal -e", required: false);
        if (isMac) Check(FindOnPath("osascript") != null, "osascript (moves or opens Terminal.app)", "part of macOS; check PATH includes /usr/bin", required: false);
        if (isLinux)
        {
            bool desktop = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
            Check(desktop, "a desktop session (DISPLAY or WAYLAND_DISPLAY)", "run the launcher from a terminal on the desktop, not over ssh");
            Check(!IsWayland(), "an X11 session (the windows are placed)", "log in to an X11 session (\"Ubuntu on Xorg\", or xrdp for a remote desktop); on Wayland both windows open unplaced", required: false);
            Check(LinuxTerminalCommand(workspaceDir, "", "", "") != null, "a terminal: gnome-terminal, konsole, xfce4-terminal or xterm (only --newterminal)", "sudo apt install gnome-terminal (or xterm)", required: false);
        }
        string? browser = FindBrowser(defaults?.DefaultBrowser ?? InitialDefaults.DefaultBrowser, out string browserFound);
        Check(browser != null, browser != null ? $"browser {browser} ({browserFound})" : "a Chromium-based browser", browserFound);
        var (ownBrowser, sessionProblem) = OwnSessionBrowser();
        if (sessionProblem != null) Console.WriteLine(sessionProblem);
        Check(!PortAnswers(CdpPort) || ownBrowser, $"port {CdpPort} free (no Arshu session open)", "close the open session's browser window");
        // The launch's own skill checks on the defaults, once nothing above is missing: Ready means a launch with this
        // harness and no --skill opens the session (a missing or command-line-unsafe DefaultSkill file refused it).
        if (chosen != null && defaults != null && missing == 0)
        {
            string startSkill = defaults.DefaultSkill.Length == 0 ? ChooserSkill : defaults.DefaultSkill;
            string? skillFile = SkillFile(workspaceDir, chosen, defaults, startSkill);
            string? problem = skillFile == null ? UnknownSkill(startSkill, DefaultsFileName, defaults)
                : !IsCarriedSkill(startSkill) && !File.Exists(skillFile)
                    ? $"skill '{startSkill}' is configured at {skillFile}, which does not exist; fix its path in Skills of {DefaultsFileName}"
                : SkillPrompt(workspaceDir, chosen, skillFile, startSkill, null, out string promptError) == null ? promptError.Replace("Error: ", "")
                : null;
            if (problem != null) Check(false, $"a launch with {chosen.Name} on the defaults", problem);
        }
        if (!firstRun) Console.WriteLine("arshu-browser (optional: drives the shared browser with Playwright):");
        string? node = FindOnPath(isWindows ? "node.exe" : "node");
        string nodeVersion = node == null ? "" : RunTool(node, new[] { "--version" }).Output.Trim();
        bool nodeOk = Regex.Match(nodeVersion, @"^v(\d+)\.") is { Success: true } v && int.Parse(v.Groups[1].Value) >= 20;
        Check(nodeOk, node != null ? $"Node.js 20 or later ({node} {nodeVersion})" : "Node.js 20 or later (Playwright needs it)",
            isWindows ? "winget install --id OpenJS.NodeJS.LTS -e" : isMac ? "brew install node"
                : "NodeSource's LTS: curl -fsSL https://deb.nodesource.com/setup_lts.x | sudo -E bash - && sudo apt install -y nodejs (the distro's own nodejs can be older)", required: false);
        string? playwright = PlaywrightPackage(workspaceDir);
        Check(playwright != null, playwright != null ? $"Playwright ({playwright})" : "Playwright (the project's own, or arshu-browser's)",
            $"node <harness skills folder>/{BrowserSkill}/browser.mjs setup (playwright-core into ~/.arshu-browser/node), or npm install -D playwright in the project", required: false);
        if (firstRun)
        {
            Console.WriteLine($"[arshu-launcher] first run: {checks - problems} of {checks} checks passed{(problems == 0 ? "." : "; to fix:")}");
            foreach (string line in held) Console.WriteLine(line);
            return missing == 0 ? 0 : 1;
        }
        Console.WriteLine(missing == 0 ? $"Ready: {LaunchCommand()}" : $"{missing} required item(s) missing; fix them and run --doctor again.");
        return missing == 0 ? 0 : 1;
    }

    /// <summary>
    /// Why the cost bar cannot start, with the fix; null when it can: the skills folder's browser.mjs, node and Playwright are all there. The status
    /// page says it too, so a user who never saw the console line still knows.
    /// </summary>
    static string? CostBarLack(string workspaceDir)
    {
        string script = Path.Combine(FindSkillsFolder(), BrowserSkill, "browser.mjs");
        return !File.Exists(script) ? $"{script} is missing (the launcher downloads the {BrowserSkill} skill from SkillsRemote; run --doctor)"
            : FindOnPath(OperatingSystem.IsWindows() ? "node.exe" : "node") == null ? "node is not installed (Node.js 20+)"
            : PlaywrightPackage(workspaceDir) == null ? "Playwright is not installed (node <skills folder>/arshu-browser/browser.mjs setup)" : null;
    }

    /// <summary>
    /// The defaults file's values, or the initial defaults when the file does not exist yet. A file that exists but
    /// lacks a key, holds a value of the wrong kind or a value a launch would refuse (DefaultHarness not supported,
    /// DefaultPosition or DefaultRatio not one, DefaultSkill neither embedded nor in Skills) is an error naming the key,
    /// not a silent default, so the doctor reports it before a launch would. The old key Browser is refused the same way.
    /// </summary>
    static ArshuDefaults? ReadDefaults(string file, out string error)
    {
        error = "";
        string Fix(string what) => $"Error: {file} {what}; fix it or delete the file to start from the initial defaults.";
        if (Directory.Exists(file))
        {
            error = Fix("is a folder, not a file");
            return null;
        }
        if (!File.Exists(file)) return InitialDefaults;
        string text;
        try { text = File.ReadAllText(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = Fix($"cannot be read ({e.Message})");
            return null;
        }
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = int.MaxValue });
            // Every string must be valid UTF-16 (a lone surrogate escape is not JSON here), and nesting has no limit, as the lean4 parser reads it.
            using (var strings = new Utf8JsonWriter(Stream.Null, new JsonWriterOptions { MaxDepth = int.MaxValue })) doc.RootElement.WriteTo(strings);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = Fix("is not a JSON object");
                return null;
            }
            if (doc.RootElement.TryGetProperty("Browser", out _))
            {
                error = Fix("has Browser: renamed to DefaultBrowser (\"\" is Google Chrome, \"auto\" the search, or a browser's path)");
                return null;
            }
            var values = new Dictionary<string, string>();
            foreach (var key in DefaultsKeys)
            {
                if (!doc.RootElement.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String)
                {
                    error = Fix($"has no string {key}");
                    return null;
                }
                values[key] = TextAST.AsciiTrim(value.GetString()!);
            }
            string harness = values["DefaultHarness"].ToLowerInvariant();
            if (harness.Length > 0 && FindHarness(harness) == null)
            {
                error = Fix($"has DefaultHarness '{values["DefaultHarness"]}' (use \"\" or one of {HarnessNames()})");
                return null;
            }
            string position = values["DefaultPosition"].ToLowerInvariant();
            if (Array.IndexOf(HostRouteCoreAST.Positions, position) < 0)
            {
                error = Fix($"has DefaultPosition '{values["DefaultPosition"]}' (use one of {string.Join(", ", HostRouteCoreAST.Positions)}, terminal:browser)");
                return null;
            }
            if (ParseRatio(values["DefaultRatio"]) is null)
            {
                error = Fix($"has DefaultRatio '{values["DefaultRatio"]}' (use <terminal>:<browser> with whole numbers 1-99, e.g. 1:4)");
                return null;
            }
            if (!doc.RootElement.TryGetProperty("Skills", out var skillsElement) || skillsElement.ValueKind != JsonValueKind.Object)
            {
                error = Fix("has no Skills object (name -> SKILL.md path, e.g. \"Skills\": { \"my-skill\": \".claude/skills/my-skill/SKILL.md\" }, or {})");
                return null;
            }
            var skills = new Dictionary<string, string>();
            foreach (var skill in skillsElement.EnumerateObject())
            {
                if (!Regex.IsMatch(skill.Name, "^[a-z0-9]+(-[a-z0-9]+)*\\z") || IsCarriedSkill(skill.Name)
                    || skill.Value.ValueKind != JsonValueKind.String || TextAST.AsciiTrim(skill.Value.GetString()!).Length == 0)
                {
                    error = Fix($"has Skills entry '{skill.Name}': a skill name is lowercase letters, digits and single hyphens, not one of the tool's skills ({CarriedSkillNames()}), with its SKILL.md path as a string");
                    return null;
                }
                skills[skill.Name] = TextAST.AsciiTrim(skill.Value.GetString()!);
            }
            string defaultSkill = values["DefaultSkill"];
            if (defaultSkill.Length > 0 && !IsCarriedSkill(defaultSkill) && !skills.ContainsKey(defaultSkill))
            {
                error = Fix($"has DefaultSkill '{defaultSkill}' (use \"\", one of the tool's skills ({CarriedSkillNames()}) or a name in Skills)");
                return null;
            }
            string skillsRemote = InitialDefaults.SkillsRemote;
            if (doc.RootElement.TryGetProperty("SkillsRemote", out var remoteElement))
            {
                if (remoteElement.ValueKind != JsonValueKind.String)
                {
                    error = Fix("has no string SkillsRemote");
                    return null;
                }
                skillsRemote = TextAST.AsciiTrim(remoteElement.GetString()!);
            }
            if (!SkillCore.ValidRemoteOrLocal(skillsRemote))
            {
                error = Fix($"has SkillsRemote '{skillsRemote}' (use \"\" for no download, an https URL of letters, digits and . _ ~ / -, or http://127.0.0.1:<port>/ for a local test server)");
                return null;
            }
            string launcherRemote = InitialDefaults.LauncherRemote;
            if (doc.RootElement.TryGetProperty("LauncherRemote", out var launcherElement))
            {
                if (launcherElement.ValueKind != JsonValueKind.String)
                {
                    error = Fix("has no string LauncherRemote");
                    return null;
                }
                launcherRemote = TextAST.AsciiTrim(launcherElement.GetString()!);
            }
            if (!SkillCore.ValidRemoteOrLocal(launcherRemote))
            {
                error = Fix($"has LauncherRemote '{launcherRemote}' (use \"\" for no update check, an https URL of letters, digits and . _ ~ / -, or http://127.0.0.1:<port>/ for a local test server)");
                return null;
            }
            var sources = new List<string>();
            const string badSources = "has SkillsSources that is not a list of https source addresses (or http://127.0.0.1:<port>/ for a local test server)";
            if (doc.RootElement.TryGetProperty("SkillsSources", out var sourcesElement))
            {
                if (sourcesElement.ValueKind != JsonValueKind.Array)
                {
                    error = Fix(badSources);
                    return null;
                }
                foreach (var item in sourcesElement.EnumerateArray())
                {
                    string source = item.ValueKind == JsonValueKind.String ? TextAST.AsciiTrim(item.GetString()!) : "";
                    if (source.Length == 0 || !SkillCore.ValidRemoteOrLocal(source))
                    {
                        error = Fix(badSources);
                        return null;
                    }
                    sources.Add(source);
                }
            }
            string selected = "";
            if (doc.RootElement.TryGetProperty("SkillsSelected", out var selectedElement))
            {
                selected = selectedElement.ValueKind == JsonValueKind.String ? TextAST.AsciiTrim(selectedElement.GetString()!) : "?";
                if (selected.Length > 0 && !sources.Contains(selected))
                {
                    error = Fix("has SkillsSelected that is neither \"\" nor one of SkillsSources");
                    return null;
                }
            }
            int pageSize = InitialDefaults.SkillsPageSize;
            if (doc.RootElement.TryGetProperty("SkillsPageSize", out var sizeElement))
            {
                string digits = sizeElement.ValueKind == JsonValueKind.Number ? sizeElement.GetRawText() : "";
                if (!digits.All(char.IsAsciiDigit) || !int.TryParse(digits, out pageSize) || pageSize is < 1 or > 1000)
                {
                    error = Fix("has SkillsPageSize that is not a whole number from 1 to 1000");
                    return null;
                }
            }
            return new ArshuDefaults(harness, defaultSkill, position, values["DefaultRatio"], skills, values["DefaultBrowser"], skillsRemote, launcherRemote,
                sources.ToArray(), selected, pageSize);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)   // GetString() throws the latter on a lone surrogate escape
        {
            error = Fix($"is not valid JSON ({e.Message})");
            return null;
        }
    }

    static void WriteDefaults(string file, ArshuDefaults defaults)
    {
        using var stream = File.Create(file);
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("DefaultHarness", defaults.DefaultHarness);
        json.WriteString("DefaultSkill", defaults.DefaultSkill);
        json.WriteString("DefaultPosition", defaults.DefaultPosition);
        json.WriteString("DefaultRatio", defaults.DefaultRatio);
        json.WriteStartObject("Skills");
        foreach (var (name, path) in defaults.Skills) json.WriteString(name, path);
        json.WriteEndObject();
        json.WriteString("DefaultBrowser", defaults.DefaultBrowser);
        json.WriteString("SkillsRemote", defaults.SkillsRemote);
        json.WriteString("LauncherRemote", defaults.LauncherRemote);
        if (defaults.SkillsSources.Count > 0)
        {
            json.WriteStartArray("SkillsSources");
            foreach (string source in defaults.SkillsSources) json.WriteStringValue(source);
            json.WriteEndArray();
        }
        if (defaults.SkillsSelected.Length > 0) json.WriteString("SkillsSelected", defaults.SkillsSelected);
        if (defaults.SkillsPageSize != InitialDefaults.SkillsPageSize) json.WriteNumber("SkillsPageSize", defaults.SkillsPageSize);
        json.WriteEndObject();
    }

    /// <summary>The sources of the first page's Remote tab; none with SkillsRemote "".</summary>
    static SkillCatalog.PageSources SourcesOf(ArshuDefaults defaults) => defaults.SkillsRemote.Length == 0 ? new SkillCatalog.PageSources()
        : new SkillCatalog.PageSources { Primary = defaults.SkillsRemote, Added = defaults.SkillsSources, Selected = defaults.SkillsSelected };

    /// <summary>The catalog the first page and the commands that name a skill read: the selected source, else SkillsRemote.</summary>
    static string SelectedRemote(ArshuDefaults defaults) =>
        SourcesOf(defaults).Selected.Length == 0 ? defaults.SkillsRemote : defaults.SkillsSelected;

    /// <summary>A click of the source picker: the defaults file read, changed (SkillCatalog.SourceChange) and written; what the page says.</summary>
    static string SourceDo(string defaultsFile, SkillCatalog.PageRequest request)
    {
        if (ReadDefaults(defaultsFile, out _) is not ArshuDefaults defaults) return $"The defaults file {defaultsFile} cannot be used; run --doctor.";
        if (SkillZipAST.SkillZip.Unhex(request.Name) is not { } url) return "That is not a source address.";
        var sources = new SkillCatalog.PageSources { Primary = defaults.SkillsRemote, Added = defaults.SkillsSources, Selected = defaults.SkillsSelected };
        var (next, said) = SkillCatalog.SourceChange(request.Verb, url, sources);
        if (next.Selected != sources.Selected || !next.Added.SequenceEqual(sources.Added))
            WriteDefaults(defaultsFile, defaults with { SkillsSources = next.Added, SkillsSelected = next.Selected });
        return said;
    }

    // Defaults text is read by ASCII rules only: whitespace is space, tab, CR and LF.
    /// <summary>The harness a --harness value names: the desktop apps claudeapp and codexapp (Claude Desktop, Codex Desktop) run the commands of claude and codex inside the app, so they are those harnesses.</summary>
    /// <summary>True for the desktop apps claudeapp and codexapp: they run inside the app, so the command-line assistant of the same name is not needed (the doctor lists it as optional).</summary>
    static bool IsAppHarness(string name) => name is "claudeapp" or "codexapp";

    /// <summary>Set when --harness names a desktop app, so the doctor does not demand its command-line twin.</summary>
    static bool DesktopAppHarness;

    static string AppHarnessBase(string name) => name == "claudeapp" ? "claude" : name == "codexapp" ? "codex" : name;

    static Harness? FindHarness(string name) => Array.Find(Harnesses, h => h.Name == name);

    static string HarnessNames() => string.Join(", ", Harnesses.Select(h => h.Name));

    /// <summary>The harness's executable on PATH (on Windows its .exe, or the .cmd an npm install adds), or null.</summary>
    static string? HarnessPath(Harness harness) => OperatingSystem.IsWindows()
        ? FindOnPath(harness.Command + ".exe") ?? FindOnPath(harness.Command + ".cmd")
        : FindOnPath(harness.Command);

    static string CarriedSkillNames() => string.Join(", ", EmbeddedSkills.Select(s => s.Name).Concat(FolderSkills.Select(s => s.Name)));

    /// <summary>Where the harness finds the named skill in the launch folder: &lt;SkillsDir&gt;/&lt;name&gt;/SKILL.md.</summary>
    static string HarnessSkillFile(string workspaceDir, Harness harness, string name) =>
        Path.GetFullPath(Path.Combine(workspaceDir, harness.SkillsDir, name, "SKILL.md"));

    /// <summary>Whether every file of the embedded skill is in the harness's skills folder.</summary>
    static bool SkillInstalled(string workspaceDir, Harness harness, string name, IEnumerable<string> files)
    {
        string dir = Path.GetDirectoryName(HarnessSkillFile(workspaceDir, harness, name))!;
        return files.All(f => File.Exists(Path.Combine(dir, f)));
    }

    /// <summary>
    /// The Playwright package arshu-browser's helper would load: the project's own (playwright or playwright-core in
    /// node_modules here), else the one its setup installs into ~/.arshu-browser/node; null when neither is there.
    /// </summary>
    static string? PlaywrightPackage(string workspaceDir)
    {
        string shared = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".arshu-browser", "node");
        foreach (string dir in new[] { Path.Combine(workspaceDir, "node_modules", "playwright"), Path.Combine(workspaceDir, "node_modules", "playwright-core"),
                     Path.Combine(shared, "node_modules", "playwright-core") })
        {
            if (File.Exists(Path.Combine(dir, "package.json"))) return dir;
        }
        return null;
    }

    /// <summary>
    /// Starts the cost bar of this session in the shared browser (arshu-browser's `costbar start`, a daemon that outlives this
    /// process and ends when the browser closes), so every session shows what it spends without anyone asking. It needs the
    /// skills folder's browser.mjs, node and Playwright; with any of them missing the launch goes on and says why there is no bar.
    /// </summary>
    static void StartCostBar(string workspaceDir, string? harnessName)
    {
        string script = Path.Combine(FindSkillsFolder(), BrowserSkill, "browser.mjs");
        string? missing = CostBarLack(workspaceDir);
        if (missing == null)
        {
            // Windows: shell-executed, so the daemon inherits none of this process's handles. A redirected start passes on every
            // inheritable handle, and a caller's pipe (`dotnet run ... | head`) then stays open until the daemon ends, which hangs the
            // caller; the environment goes on this process, which ends right after. node is named by its file: the shell takes a bare
            // "node" for a folder of that name in the workspace and runs nothing.
            bool windows = OperatingSystem.IsWindows();
            var info = windows
                ? new ProcessStartInfo("node.exe") { WorkingDirectory = workspaceDir, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }
                // Linux: in its own session (setsid), or a harness that ends its command by killing the process group (codex) kills node before it has started the daemon
                : new ProcessStartInfo(File.Exists("/usr/bin/setsid") ? "setsid" : File.Exists("/usr/bin/perl") ? "perl" : "node") { WorkingDirectory = workspaceDir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            if (info.FileName == "perl") { info.ArgumentList.Add("-MPOSIX"); info.ArgumentList.Add("-e"); info.ArgumentList.Add("POSIX::setsid(); exec @ARGV"); }
            if (info.FileName is "setsid" or "perl") info.ArgumentList.Add("node");
            info.ArgumentList.Add(script);
            info.ArgumentList.Add("costbar");
            info.ArgumentList.Add("start");
            if (windows)
            {
                if (!string.IsNullOrEmpty(harnessName)) Environment.SetEnvironmentVariable("ARSHU_HARNESS", harnessName);
                Environment.SetEnvironmentVariable("ARSHU_TOOL", "Arshu Launcher");
            }
            else
            {
                if (!string.IsNullOrEmpty(harnessName)) info.Environment["ARSHU_HARNESS"] = harnessName;
                info.Environment["ARSHU_TOOL"] = "Arshu Launcher";
            }
            try { var costbar = Process.Start(info); if (!windows) costbar?.StandardInput.Close(); costbar?.Dispose(); }
            catch (System.ComponentModel.Win32Exception) { missing = "node is not installed (Node.js 20+)"; }
        }
        Console.WriteLine(missing == null ? "[arshu-launcher] cost bar starting in the browser (arshu-browser costbar)" : $"[arshu-launcher] no cost bar: {missing}");
    }

    static bool IsCarriedSkill(string name) => Array.Exists(EmbeddedSkills, s => s.Name == name) || Array.Exists(FolderSkills, s => s.Name == name);

    /// <summary>The folder the tool runs from: its source's when run from source, else the binary's.</summary>
    static string ToolDir() => Path.GetDirectoryName(AppContext.GetData("EntryPointFilePath") as string ?? Environment.ProcessPath!)!;

    /// <summary>
    /// The folder this tool keeps its session files in (browser profile, status page, session.json, log, extracted native library):
    /// .arshu/&lt;name&gt; in the working folder, else beside the tool, so a copied folder carries them and nothing lives outside it.
    /// A .gitignore holding * keeps the folder out of git.
    /// </summary>
    static string SessionFolder(string name)
    {
        string last = "";
        var failures = new List<string>();
        foreach (string root in new[] { Directory.GetCurrentDirectory(), ToolDir() })
        {
            last = Path.Combine(root, ".arshu", name);
            try
            {
                Directory.CreateDirectory(last);
                string ignore = Path.Combine(root, ".arshu", ".gitignore");
                if (!File.Exists(ignore)) File.WriteAllText(ignore, "*" + Environment.NewLine);
                return last;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or System.Security.SecurityException) { failures.Add($"{last} ({e.Message})"); }
        }
        // Neither place can hold the folder: say so (both causes) instead of handing back a path that fails later without one.
        Console.WriteLine($"Error: cannot keep the session files: {string.Join(" and ", failures)}.");
        return last;
    }

    /// <summary>
    /// The skills folder: `skills` in the folder the launcher starts in (its workspace). Not searched for upward from the tool's
    /// own folder: a launcher run from a folder below one that holds a skills folder must not take that one for its own (owner 2026-12-18).
    /// </summary>
    static string FindSkillsFolder() => Path.Combine(Directory.GetCurrentDirectory(), SkillsFolderName);

    /// <summary>
    /// The skills a launch can start: those named in Skills plus every folder of the skills folder that holds a SKILL.md
    /// (&lt;name&gt;/SKILL.md, or &lt;project&gt;/skills/&lt;name&gt;/SKILL.md) and is neither a skill the tool carries nor already in Skills, so a skill put there needs no
    /// entry. A name is never listed twice: an entry in Skills wins over the folder.
    /// </summary>
    static IReadOnlyDictionary<string, string> KnownSkills(ArshuDefaults defaults)
    {
        var known = new Dictionary<string, string>(defaults.Skills);
        string folder = FindSkillsFolder();
        if (Directory.Exists(folder))
        {
            static IEnumerable<string> Sorted(string parent) => Directory.GetDirectories(parent).OrderBy(d => d, StringComparer.Ordinal);
            // The folder itself, then the skills folder of each project folder there: <project>/skills/<name>/SKILL.md.
            var levels = new[] { folder }.Concat(Sorted(folder).Select(project => Path.Combine(project, SkillsFolderName)).Where(Directory.Exists));
            foreach (string dir in levels.SelectMany(Sorted))
            {
                string name = Path.GetFileName(dir), file = Path.Combine(dir, "SKILL.md");
                if (Regex.IsMatch(name, "^[a-z0-9]+(-[a-z0-9]+)*\\z") && !IsCarriedSkill(name) && !known.ContainsKey(name) && File.Exists(file)) known[name] = file;
            }
        }
        return known;
    }

    /// <summary>Whether the skills folder holds every file of the skill.</summary>
    static bool FolderHolds(string skillsFolder, FolderSkill skill) => skill.Files.All(f => File.Exists(Path.Combine(skillsFolder, skill.Name, f)));

    /// <summary>The skills, embedded or from the folder, whose files the harness's skills folder lacks.</summary>
    static List<string> SkillsAbsentFrom(string workspaceDir, Harness harness) =>
        EmbeddedSkills.Where(s => !SkillInstalled(workspaceDir, harness, s.Name, s.Files().Select(f => f.Name))).Select(s => s.Name)
            .Concat(FolderSkills.Where(s => !SkillInstalled(workspaceDir, harness, s.Name, s.Files)).Select(s => s.Name)).ToList();

    /// <summary>The folder skills neither the harness's skills folder nor the skills folder holds: no launch can install them.</summary>
    static List<string> LostSkills(string workspaceDir, Harness harness, string skillsFolder) =>
        FolderSkills.Where(s => !SkillInstalled(workspaceDir, harness, s.Name, s.Files) && !FolderHolds(skillsFolder, s)).Select(s => s.Name).ToList();

    /// <summary>What is lost and where it comes from, for the doctor and a launch.</summary>
    static string LostSkillsWhy(IReadOnlyList<string> lost, string skillsFolder, string remote) =>
        $"{string.Join(", ", lost)} not in {skillsFolder}: " + (remote.Length == 0
            ? "copy the skills folder that ships with the tool there"
            : $"{InstallSkill} downloads them from {remote} (SkillsRemote in {DefaultsFileName})");

    /// <summary>
    /// Writes the harness copy of each carried skill (the shared SkillCarryApply): an embedded skill's files from the tool and a folder skill's from
    /// skillsFolder. A copy is written when missing, refreshed when the source differs and nobody changed it, adopted when it equals what this launch
    /// writes, and kept (and named once) when it was edited; the `.arshu-written.json` record says what was written. Null, or why a file could not be written.
    /// </summary>
    static string? InstallSkills(string workspaceDir, Harness harness, string skillsFolder)
    {
        byte[] Carried(string text) => new UTF8Encoding(false).GetBytes(LaunchText(text).ReplaceLineEndings("\n"));
        string? Apply(string skill, IReadOnlyList<(string Path, byte[] Bytes)> source)
        {
            string dir = Path.GetDirectoryName(HarnessSkillFile(workspaceDir, harness, skill))!;
            bool fresh = !Directory.Exists(dir);
            try
            {
                if (SkillCarryApply(harness.Name, skill, dir, source) is { } line) Console.WriteLine($"[arshu-launcher] {line}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return $"Error: could not write the {skill} skill to {dir} ({e.Message}); run the launcher from a folder you can write to.";
            }
            if (fresh)
                foreach (var (name, _) in source) Console.WriteLine($"[arshu-launcher] installed the {skill} skill's {name} for {harness.Name}: {Path.Combine(dir, name)}");
            return null;
        }
        foreach (var skill in EmbeddedSkills)
            if (Apply(skill.Name, skill.Files().Select(file => (file.Name, Carried(file.Text + "\n"))).ToList()) is string error) return error;
        foreach (var skill in FolderSkills)
        {
            if (!FolderHolds(skillsFolder, skill) && !SkillInstalled(workspaceDir, harness, skill.Name, skill.Files))
                Console.WriteLine($"[arshu-launcher] the {skill.Name} skill is not in {skillsFolder}; --doctor says how to get it.");
            var held = skill.Files.Where(name => File.Exists(Path.Combine(skillsFolder, skill.Name, name))).ToList();
            if (held.Count == 0) continue;
            if (Apply(skill.Name, held.Select(name => (name, Carried(File.ReadAllText(Path.Combine(skillsFolder, skill.Name, name))))).ToList()) is string error) return error;
        }
        return null;
    }

    /// <summary>
    /// The named skill's SKILL.md for this harness: an embedded skill's in the harness's skills folder, a configured
    /// one's at its path in Skills; null when it is neither.
    /// </summary>
    static string? SkillFile(string workspaceDir, Harness harness, ArshuDefaults defaults, string name) =>
        IsCarriedSkill(name) ? HarnessSkillFile(workspaceDir, harness, name)
        : KnownSkills(defaults).TryGetValue(name, out var path) ? Path.GetFullPath(path, workspaceDir) : null;

    /// <summary>Why a start skill is refused when it is neither embedded nor configured in Skills (no closing period).</summary>
    static string UnknownSkill(string name, string defaultsFile, ArshuDefaults defaults) =>
        $"skill '{name}' is neither embedded nor in the skills folder ({CarriedSkillNames()}) nor configured in Skills of {defaultsFile}" +
        $"{(KnownSkills(defaults).Count == 0 ? "" : $" ({string.Join(", ", KnownSkills(defaults).Keys)})")}";

    /// <summary>
    /// The harness's first message: the skill by the harness's own command (claude /name, codex $name, pi /skill:name)
    /// when it sits in the harness's skills folder, else an instruction to read its SKILL.md and follow it; the
    /// arguments follow either way. Null when the text holds a character the terminal's command line (cmd, wt, sh)
    /// treats specially.
    /// </summary>
    static string? SkillPrompt(string workspaceDir, Harness harness, string skillFile, string name, string? skillArgs, out string error)
    {
        error = "";
        bool native = string.Equals(skillFile, HarnessSkillFile(workspaceDir, harness, name),
            OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        string prompt = native
            ? harness.SkillPrefix + name + (string.IsNullOrEmpty(skillArgs) ? "" : " " + skillArgs)
            : $"Read the Arshu skill {skillFile} and follow it" + (string.IsNullOrEmpty(skillArgs) ? "." : $", with the arguments: {skillArgs}");
        foreach (char c in prompt)
        {
            if (c is '"' or '\'' or '`' or ';' or '&' or '|' or '<' or '>' or '^' or '%' or '!' or '\r' or '\n')
            {
                error = $"Error: {harness.Name}'s first message would hold '{c}', which the terminal's command line treats specially: {prompt}";
                return null;
            }
        }
        return prompt;
    }

    /// <summary>
    /// The session cannot open yet: runs the harness in this console on arshu-launcher-install, told what is missing,
    /// and returns its exit code. The next launch opens the session once nothing is missing.
    /// </summary>
    static int Bootstrap(string workspaceDir, Harness harness, string harnessPath, List<string> missing) =>
        RunHarnessHere(workspaceDir, harness, harnessPath, $"{harness.SkillPrefix}{InstallSkill} missing {string.Join(" ", missing)}", missing);

    /// <summary>Runs the harness in this console, on the prompt, and returns its exit code.</summary>
    static int RunHarnessHere(string workspaceDir, Harness harness, string harnessPath, string prompt, List<string> missing)
    {
        if (missing.Count > 0)
            Console.WriteLine($"[arshu-launcher] the session cannot open until that is set up: {harness.Name} starts here on {InstallSkill} to install it. " +
                              "When it is done, exit it and run the launcher again.");
        // Ctrl+C belongs to the harness (it interrupts its turn); the launcher waits for it to exit.
        Console.CancelKeyPress += (_, e) => e.Cancel = true;
        using var process = StartHarnessHere(workspaceDir, harness, harnessPath, prompt);
        process.WaitForExit();
        return process.ExitCode;
    }

    /// <summary>Starts the harness on the prompt in this console, a session of its own.</summary>
    static Process StartHarnessHere(string workspaceDir, Harness harness, string harnessPath, string prompt)
    {
        ForgetParentClaudeSession();
        // cmd resolves the harness's .exe or .cmd on Windows; elsewhere the harness runs directly.
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "cmd.exe" : harnessPath) { UseShellExecute = false, WorkingDirectory = workspaceDir };
        if (OperatingSystem.IsWindows())
        {
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add(harness.Command);
        }
        if (prompt.Length > 0) start.ArgumentList.Add(prompt);
        return Process.Start(start) ?? throw new InvalidOperationException($"could not start {harnessPath}");
    }

    static string? FindOnPath(string file)
    {
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir.Trim('"'), file);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    static void PrintUsage()
    {
        Console.WriteLine($"Usage: {LaunchCommand("[--harness claude|codex|pi] [--skill <name>] [--skillargs \"<skill arguments>\"]")}");
        Console.WriteLine("           [--position <terminal:browser>] [--ratio <terminal>:<browser>]");
        Console.WriteLine($"       {LaunchCommand("--doctor [--harness claude|codex|pi]")}");
        Console.WriteLine($"       {LaunchCommand("--status-page")}");
        Console.WriteLine($"       {LaunchCommand("--watch-page")}");
        Console.WriteLine($"       {LaunchCommand("--feedback | --feedback-send")}");
        Console.WriteLine($"       {LaunchCommand("--update-skill <name> [--yes]")}");
        Console.WriteLine($"       {LaunchCommand("--install-skill <url>@sha256:<hex> [--yes]")}");
        Console.WriteLine($"       {LaunchCommand("--remove-skill <name> [--yes]")}");
        Console.WriteLine("""

Opens an Arshu Launcher session: the terminal it runs in, with its AI harness, and a shared Chromium-based browser (DevTools
protocol on 127.0.0.1:9222) splitting the primary monitor, and never a second terminal. Inside a harness it opens the
browser beside that harness and exits; from a plain terminal the harness starts right there. Copy this file and the skills folder into any folder (a repository or not)
and run it from there, on the desktop (not over ssh): runArshuLauncher.cs with the .NET 10 SDK or later. Nothing else
is needed; runArshuLauncher.json is created there on the first session.

  --harness <name>       what the terminal starts, for this run only (never saved): claude, codex or pi (claudeapp, codexapp: the desktop apps, run from inside them); required
                         while DefaultHarness in runArshuLauncher.json is empty. It must be installed: the launcher
                         prints its install command when it is not.
  --skill <name>         the skill the harness starts on (default: DefaultSkill; when that is empty too, the harness
                         starts on arshu-launcher, which asks what to do). arshu-browser
                         (drives the shared browser with Playwright: Node.js and a standard Playwright) comes from
                         the skills folder beside the launcher or above it; arshu-launcher, arshu-launcher-install, arshu-launcher-doctor and arshu-feedback are embedded;
                         all are written to the harness's skills folder
                         (.claude/skills, .agents/skills for codex and pi) when missing, never over a copy already there;
                         other skills are found as <name>/SKILL.md or <project>/skills/<name>/SKILL.md in the skills folder without an entry, or named with their SKILL.md path in Skills of runArshuLauncher.json (an entry wins over the folder).
                         A name none of these knows is downloaded into the skills folder when the remote catalog lists it as a
                         free skill with a skill.json (every file checked against its SHA-256 before any is written); inside a
                         harness it is downloaded too, then loaded there. Only a free markdown skill of the built-in catalog
                         is downloaded without a yes on the console or --yes.
  --skillargs "<args>"   the skill's own arguments, e.g. --skill my-review --skillargs "login page".
                         Letters, digits, spaces and - _ , . / = : only (it is typed into the terminal's command line).
  --group <name>         the session group this launch is tracked in (default: Default; for this run only, never saved).
                         A group is made by using its name: 1-40 ASCII letters, digits, spaces or . _ & + -. The Arshu cost
                         bar shows the current session's cost and its group's total over every launch in the group
                         (ArshuCostAST.cs --groups lists them).
  --position <t:b>       where the terminal and the browser go: left:right, right:left (side by side) or
                         top:bottom, bottom:top (stacked); the terminal is the first named side.
  --ratio <t>:<b>        the terminal's share against the browser's along the split, e.g. 1:2, 1:1. Side by side the
                         terminal takes at least 1:2: a narrower ratio becomes 1:2. Stacked, any ratio holds, e.g. 1:4.
  --newterminal          open a terminal of its own running the harness. Without it no second terminal opens: inside a
                         harness (claude, codex, pi), or started by any other program (input that is no console), that
                         harness is the session's and the browser opens beside its terminal (--position, --ratio; the
                         its share alone when that window cannot be moved), so --skill, --skillargs and --group are refused and
                         --harness is not needed there (from a program it only overrides whose skills folder gets the skills; inside a harness,
                         another one named starts in a terminal of its own and the caller's stays where it is). From a plain terminal the harness
                         starts right there, and its exit ends the session.
  --doctor               check every prerequisite and print how to fix what is missing; opens no window.
  --status-page          write the first page of the open session again, with the skills as they are now, and open it in a
                         new tab of the session's browser: for when its tab was closed or navigated away. Opens no session.
  --watch-page           answer the first page's Install and Uninstall buttons of the open session until its browser closes; the
                         arshu-launcher skill starts it as a background task of the harness. Opens no session.
  --feedback             write the feedback file (.arshu/arshu-launcher/feedback.txt: the launcher's facts, the doctor's checks
                         and the session's logs, with the home folder, the user name and tokens hidden) and print where it is.
                         Sends nothing; the arshu-feedback skill shows it to the user first.
  --feedback-send        open the mail program with a mail to the launcher's author (the facts, the note the arshu-feedback
                         skill wrote, the file to attach) and the folder that holds the file. Sends nothing: the user sends it.
  --yes                  answer yes to the question before a skill is downloaded, installed or removed (a node, native or mixed skill, or one of
                         another catalog; --install-skill and --remove-skill always ask on a console); without a console that question is
                         otherwise answered no. With --remove-skill it also removes a harness copy you changed.
  --update-skill <name>  replace the files of an installed skill that differ from its manifest at its source (all are
                         downloaded and checked first; a file the new manifest drops is deleted only when you did not change it;
                         files the manifest never listed are left). Opens no session.
  --install-skill <url>@sha256:<hex>
                         install the skill whose OCI manifest is at <url> (an https address, or http://127.0.0.1:<port>/ for a local
                         test server), which must have the SHA-256 <hex>: the digest a reply mail to a skill request carries. What the
                         skill is (name, kind, version, files, size) is shown and the console always asks; --yes answers only a run
                         with no console. A skill already installed is refused (use --update-skill). Opens no session.
  --remove-skill <name>  remove an installed skill: its folder in the skills folder and the harness copies the launcher wrote
                         (.claude/skills/<name>, .agents/skills/<name> of the working folder) that you did not change. A copy you
                         changed is named and kept unless --yes. A skill the launcher carries or the catalog marks as a default is refused.
                         The console asks; --yes answers only a run with no console. Opens no session.

When something the session needs is missing (a terminal, a browser) but the harness is installed, the launcher starts
the harness in its own console on arshu-launcher-install, told what is missing; run the launcher again once it is
installed. Inside a harness nothing starts: the launcher prints what is missing with its fix and exits 1.

Defaults live in runArshuLauncher.json in the folder the launcher runs from (DefaultHarness, DefaultSkill,
DefaultPosition, DefaultRatio, Skills, DefaultBrowser, SkillsRemote, LauncherRemote; initially "", "", left:right, 1:2, {}, "",
https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/skills, https://raw.githubusercontent.com/Arshu/ArshuLauncher/main;
either remote may also be http://127.0.0.1:<port>/ for a local test server). A --skill, --position or
--ratio given here becomes the new default once the session opens; the rest change only by editing the file. Skills
maps a skill's name to its SKILL.md path (relative to the launch folder unless absolute); DefaultBrowser "" is Google
Chrome on every OS (google-chrome on Linux) and nothing else, "auto" takes the newest Playwright Chromium, else Google
Chrome, else Microsoft Edge or Chromium, or name a browser's path.

Platforms: Windows (Windows Terminal), macOS (Terminal.app; allow it to be controlled when macOS asks) and Linux
(gnome-terminal, konsole, xfce4-terminal or xterm; the windows are placed on X11, on Wayland both open unplaced).

Writes <working folder>/.arshu/arshu-launcher/session.json (cdp, browserPid, harness, skill, skipHarness) for a skill to
attach to. The session ends when you close its windows.

The defaults file may also hold SkillsSources (the sources added on the first page's Remote tab, each an https folder that holds
skills.json), SkillsSelected (the one shown there; without it SkillsRemote) and SkillsPageSize (the rows a list shows at a time,
initially 5). A skill named by --skill, --update-skill or --remove-skill is looked up in the selected source.

The first page of the session's browser lists the skills in four groups: Remote Skills (the catalog beside the skills at
SkillsRemote, then https://launcher.arshucs.com/skills/skills.json; asked at most once a day and kept in
.arshu/arshu-launcher/skills-remote.txt: a free skill is downloaded with --skill <name>, one marked email is asked for by mail and installed with
--install-skill; one already on this PC is listed too, tagged installed, auto-installed or update available), Installed Skills (the skills folder
and Skills of runArshuLauncher.json that skills.json does not list: downloaded, received by email or added by you, each with its origin
and, when the launcher can, --remove-skill <name>), Local Skills (skills.json of the working folder) and Embedded Skills (carried by the
launcher). ARSHU_SKILLS_CATALOG names another catalog address, or off for none. A skill opens its pages in new tabs, so the first
page stays in its tab. Above the groups, Updates names an installed skill whose files differ from its manifest at its source
(--update-skill) and this launcher's file when the runArshuLauncher.json at LauncherRemote lists another SHA-256 for it
("" checks nothing), then Feedback.
""");
    }

    /// <summary>The status page with the notice (why the harness starts without its skill) as a line before the last one; unchanged when there is none.</summary>
    static string WithSkillNotice(string page, string skillNotice) =>
        skillNotice.Length == 0 ? page : page.Replace(StatusLastItem, $"    <li><strong>{WebUtility.HtmlEncode(skillNotice)}</strong></li>\n" + StatusLastItem);

    private const string StatusLastItem = "    <li>Whatever the session opens";

    static string StatusPage(string harnessName, string skillPrompt, bool skipHarness)
    {
        string shared = skipHarness ? "This window is shared with the AI session that opened it" : "This window is shared with the AI session in the terminal";
        string starting = skipHarness ? $"    <li>Browser-only Arshu Launcher session: attach from your harness with <code>{BrowserSkill}</code> (CDP <code>http://127.0.0.1:{CdpPort}</code>).</li>\n"
            : $"    <li>{WebUtility.HtmlEncode(harnessName)} is starting in the terminal{(skillPrompt.Length == 0 ? "" : " on <code>" + WebUtility.HtmlEncode(skillPrompt) + "</code>")}.</li>\n";
        return ("""
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Arshu Launcher</title>
<style>
  :root { color-scheme: light dark; --fg: #1d1d1f; --bg: #f7f7f5; --muted: #6b6b6b; --code: #ebebe8; }
  @media (prefers-color-scheme: dark) { :root { --fg: #ececec; --bg: #1b1b1d; --muted: #9a9a9a; --code: #2a2a2d; } }
  body { margin: 0 auto; max-width: 900px; padding: 32px 20px; font: 16px/1.55 system-ui, sans-serif; color: var(--fg); background: var(--bg); overflow-wrap: anywhere; }
  h1 { font-size: 22px; margin: 0 0 4px; } p.sub { color: var(--muted); margin: 0 0 20px; }
  ol { padding-left: 22px; } li { margin: 8px 0; }
  code { background: var(--code); padding: 2px 6px; border-radius: 4px; font-size: 14px; }
  @media (max-width: 600px) { body { padding: 20px 14px; } }
</style></head>
<body>
  <h1>Arshu Launcher</h1>
  <p class="sub">
""" + shared + """
.</p>
  <ol>

""" + starting + """
    <li>Whatever the session opens shows in this window, and you can click and type here too.</li>
  </ol>
</body></html>
""");
    }

    /// <summary>
    /// The session's browser: "" is Google Chrome (google-chrome on Linux) and no search, a path is that browser, and
    /// "auto" is the first found of the newest Playwright Chromium (what a Playwright harness installs and launches
    /// itself), Google Chrome, then Microsoft Edge or Chromium. Any Chromium-based browser serves: the session gives it a
    /// profile of its own and the DevTools port. Null with why and how to get one; otherwise found says where it came from.
    /// </summary>
    static string? FindBrowser(string configured, out string found)
    {
        if (configured.Length == 0)
        {
            string?[] chrome = OperatingSystem.IsLinux() ? new[] { FindOnPath("google-chrome") } : InstalledBrowsers()[0].Candidates;
            foreach (var candidate in chrome)
            {
                if (candidate == null || !File.Exists(candidate)) continue;
                found = "Google Chrome";
                return candidate;
            }
            found = $"Google Chrome is not installed: {ChromeInstall()}; or set DefaultBrowser in {DefaultsFileName} to \"auto\" or a browser's path";
            return null;
        }
        if (configured != "auto")
        {
            string path = Environment.ExpandEnvironmentVariables(configured);
            bool exists = File.Exists(path);
            found = exists ? $"DefaultBrowser in {DefaultsFileName}" : $"DefaultBrowser in {DefaultsFileName} is {path}, which does not exist: fix the path, or set it to \"auto\"";
            return exists ? path : null;
        }
        string? playwright = NewestPlaywrightChromium();
        if (playwright != null)
        {
            found = "the newest Playwright Chromium";
            return playwright;
        }
        foreach (var (name, candidates) in InstalledBrowsers())
        {
            foreach (var candidate in candidates)
            {
                if (candidate == null || !File.Exists(candidate)) continue;
                found = name;
                return candidate;
            }
        }
        found = "no Chromium-based browser (Playwright Chromium, Google Chrome, Microsoft Edge or Chromium): " + ChromeInstall() +
                $", or with Node.js: npx playwright install chromium; or set DefaultBrowser in {DefaultsFileName} to a browser's path";
        return null;
    }

    /// <summary>This OS's command that installs Google Chrome.</summary>
    static string ChromeInstall() => OperatingSystem.IsWindows() ? "winget install --id Google.Chrome -e" : OperatingSystem.IsMacOS() ? "brew install --cask google-chrome"
        : "install Google Chrome's .deb (wget https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb && sudo apt install ./google-chrome-stable_current_amd64.deb)";

    /// <summary>The newest chromium-&lt;revision&gt; build in Playwright's browser cache (PLAYWRIGHT_BROWSERS_PATH, else the OS's default).</summary>
    static string? NewestPlaywrightChromium()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        (string cache, string[] builds) = OperatingSystem.IsWindows()
            ? (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ms-playwright"),
               new[] { Path.Combine("chrome-win64", "chrome.exe"), Path.Combine("chrome-win", "chrome.exe") })
            : OperatingSystem.IsMacOS()
                ? (Path.Combine(home, "Library", "Caches", "ms-playwright"),
                   new[] { "chrome-mac-arm64", "chrome-mac-x64" }.Select(d => Path.Combine(d, "Google Chrome for Testing.app", "Contents", "MacOS", "Google Chrome for Testing"))
                       .Append(Path.Combine("chrome-mac", "Chromium.app", "Contents", "MacOS", "Chromium")).ToArray())
                : (Path.Combine(home, ".cache", "ms-playwright"),
                   new[] { Path.Combine("chrome-linux64", "chrome"), Path.Combine("chrome-linux", "chrome") });
        string root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH") is { Length: > 0 } configured ? configured : cache;
        if (!Directory.Exists(root)) return null;
        // The file system lists the revisions in no set order, so they are ordered once here, newest first.
        var revisions = new List<(int Revision, string Dir)>();
        foreach (var dir in Directory.EnumerateDirectories(root, "chromium-*"))
        {
            if (int.TryParse(Path.GetFileName(dir)["chromium-".Length..], out int revision)) revisions.Add((revision, dir));
        }
        revisions.Sort((a, b) => b.Revision.CompareTo(a.Revision));
        foreach (var (_, dir) in revisions)
        {
            foreach (var build in builds)
            {
                string exe = Path.Combine(dir, build);
                if (File.Exists(exe)) return exe;
            }
        }
        return null;
    }

    /// <summary>The browsers "auto" looks for after Playwright's, in order, with where each installs on this OS.</summary>
    static (string Name, string?[] Candidates)[] InstalledBrowsers()
    {
        if (OperatingSystem.IsWindows())
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string chrome = Path.Combine("Google", "Chrome", "Application", "chrome.exe"), edge = Path.Combine("Microsoft", "Edge", "Application", "msedge.exe");
            return new (string, string?[])[]
            {
                ("Google Chrome", new string?[] { Path.Combine(programFiles, chrome), Path.Combine(programFilesX86, chrome), Path.Combine(localAppData, chrome) }),
                ("Microsoft Edge", new string?[] { Path.Combine(programFilesX86, edge), Path.Combine(programFiles, edge) }),
            };
        }
        if (OperatingSystem.IsMacOS())
        {
            string userApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications");
            string chrome = Path.Combine("Google Chrome.app", "Contents", "MacOS", "Google Chrome"), chromium = Path.Combine("Chromium.app", "Contents", "MacOS", "Chromium");
            return new (string, string?[])[]
            {
                ("Google Chrome", new string?[] { Path.Combine("/Applications", chrome), Path.Combine(userApps, chrome) }),
                ("Chromium", new string?[] { Path.Combine("/Applications", chromium), Path.Combine(userApps, chromium) }),
            };
        }
        return new (string, string?[])[]
        {
            ("Google Chrome", new[] { FindOnPath("google-chrome"), FindOnPath("google-chrome-stable") }),
            ("Microsoft Edge", new[] { FindOnPath("microsoft-edge"), FindOnPath("microsoft-edge-stable") }),
            ("Chromium", new[] { FindOnPath("chromium"), FindOnPath("chromium-browser") }),
        };
    }

    /// <summary>
    /// Closes the last session's browser when it has no page left: macOS keeps an app running after its last window
    /// closes, and that browser would hold the port and refuse every later session. The pid must still be a browser on
    /// this port; any other browser there is left alone, and the launch refuses it.
    /// </summary>
    static void CloseWindowlessBrowser(string sessionFile)
    {
        if (!File.Exists(sessionFile) || !PortAnswers(CdpPort)) return;
        using var session = JsonDocument.Parse(File.ReadAllText(sessionFile));
        int pid = session.RootElement.GetProperty("browserPid").GetInt32();
        if (!RunTool("ps", new[] { "-o", "command=", "-p", pid.ToString() }).Output.Contains($"--remote-debugging-port={CdpPort}")) return;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        using var targets = JsonDocument.Parse(http.GetStringAsync($"http://127.0.0.1:{CdpPort}/json/list").Result);
        foreach (var target in targets.RootElement.EnumerateArray())
            if (target.GetProperty("type").GetString() == "page") return;
        using var browser = Process.GetProcessById(pid);
        browser.Kill(true);
        browser.WaitForExit();
        Console.WriteLine($"[arshu-launcher] closed the last session's browser (pid {pid}): its window was closed, but macOS keeps the app running.");
    }

    /// <summary>
    /// True when the browser this tool's open session started still runs (the browserPid of its session.json, in the working folder or beside the
    /// tool): the doctor run inside that session finds the DevTools port held by it, which is the session working, not a problem.
    /// </summary>
    static (bool Own, string? Problem) OwnSessionBrowser()
    {
        foreach (string root in new[] { Directory.GetCurrentDirectory(), ToolDir() })
        {
            string file = Path.Combine(root, ".arshu", "arshu-launcher", "session.json");
            if (!File.Exists(file)) continue;
            // JsonDocument has no TryParse: the parser's message is the answer, reported and not dropped (a missing file is no session, not a problem).
            try
            {
                using JsonDocument session = JsonDocument.Parse(File.ReadAllText(file));
                return (session.RootElement.ValueKind == JsonValueKind.Object && session.RootElement.TryGetProperty("browserPid", out var pid) && pid.TryGetInt32(out int browserPid)
                    && (OperatingSystem.IsWindows()
                        ? RunTool("tasklist", new[] { "/FI", $"PID eq {browserPid}", "/NH", "/FO", "CSV" }).Output.Split('\n').Any(line => line.Contains($"\"{browserPid}\"")
                            && new[] { "chrome.exe", "msedge.exe", "chromium.exe" }.Any(image => line.StartsWith($"\"{image}\"", StringComparison.OrdinalIgnoreCase)))
                        : RunTool("ps", new[] { "-o", "command=", "-p", browserPid.ToString() }).Output.Contains($"--remote-debugging-port={CdpPort}")), null);
            }
            catch (JsonException e) { return (false, $"the session file {file} is unreadable: {e.Message}; it names no browser"); }
        }
        return (false, null);
    }

    /// <summary>
    /// The skills found on this PC besides the embedded ones, each with the path of its SKILL.md: those Skills of the defaults file names and the
    /// skills folder adds, then the tool's folder skills that the skills folder holds.
    /// </summary>
    static List<(string Name, string File)> LocalSkillFiles(string workspaceDir, ArshuDefaults defaults)
    {
        string skillsFolder = FindSkillsFolder();
        return KnownSkills(defaults).Select(skill => (skill.Key, Path.GetFullPath(skill.Value, workspaceDir)))
            .Concat(FolderSkills.Where(skill => FolderHolds(skillsFolder, skill)).Select(skill => (skill.Name, Path.Combine(skillsFolder, skill.Name, "SKILL.md")))).ToList();
    }

    /// <summary>The names of the skills an update note is about: a note with a command (`--update-skill &lt;name&gt;`); the launcher's own file has none.</summary>
    static List<string> UpdateNames(IEnumerable<SkillCatalog.UpdateNote> notes) => notes.Where(note => note.Command.Length > 0).Select(note => note.What).ToList();

    /// <summary>The folders of a skill's harness copies in the working folder, with the names of the harnesses that share each (codex and pi share one).</summary>
    static List<(string Harness, string Dir)> CopyFolders(string workspaceDir, string name)
    {
        var copies = new List<(string Harness, string Dir)>();
        foreach (var harness in Harnesses)
        {
            string dir = Path.GetDirectoryName(HarnessSkillFile(workspaceDir, harness, name))!;
            int at = copies.FindIndex(copy => copy.Dir == dir);
            if (at >= 0) copies[at] = (copies[at].Harness + "/" + harness.Name, dir);
            else copies.Add((harness.Name, dir));
        }
        return copies;
    }

    /// <summary>The names --remove-skill refuses because the launcher carries them: the embedded skills and the folder skills.</summary>
    static List<string> CarriedNames() => EmbeddedSkills.Select(skill => skill.Name).Concat(FolderSkills.Select(skill => skill.Name)).ToList();

    /// <summary>The first page with its list of skills (Remote, Installed, Local and Embedded: ArshuCore.SkillCatalogIO), the Feedback section with its "Send
    /// feedback" link, and above them the Updates of this launcher (LauncherRemote) and of the installed skills (ArshuCore.SkillDownloadIO).</summary>
    static string WithSkills(string page, string workspaceDir, ArshuDefaults defaults, string deskDir)
    {
        string launch = LaunchCommand();
        var facts = FeedbackFacts(launch);
        string link = Feedback.MailLinkFit(Feedback.Address, Feedback.Subject("arshu-launcher"), Feedback.MailBody("", facts, ""));
        var (_, entries) = SkillCatalogIO.RemoteRead("arshu-launcher", SelectedRemote(defaults), InitialDefaults.SkillsRemote, deskDir);
        string own = AppContext.GetData("EntryPointFilePath") as string ?? Environment.ProcessPath!;
        var notes = SkillDownloadIO.Notes("arshu-launcher", defaults.LauncherRemote, DefaultsFileName, own, FindSkillsFolder(), launch, entries);
        string listed = SkillCatalogIO.Page("arshu-launcher", launch, link, page, workspaceDir, deskDir, SelectedRemote(defaults), InitialDefaults.SkillsRemote, FindSkillsFolder(), facts, UpdateNames(notes),
            EmbeddedSkills.Select(skill => new SkillRecordAST.ArshuSkill(skill.Name, skill.Text, skill.HelperName, skill.HelperText)).ToArray(), LocalSkillFiles(workspaceDir, defaults), SourcesOf(defaults), defaults.SkillsPageSize);
        return SkillCatalog.WithUpdates(notes, listed);
    }

    /// <summary>The catalog's default skills (free `default` entries with a source), downloaded when missing, without a question (nothing when the
    /// defaults file cannot be read). The older skills list is gone (owner 2026-12-15: no backward compatibility).</summary>
    static void DefaultCatalogSkills(string workspaceDir, bool yes)
    {
        if (ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out _) is not ArshuDefaults defaults) return;
        SkillDownloadIO.Defaults("arshu-launcher", defaults.SkillsRemote, InitialDefaults.SkillsRemote, SessionFolder("arshu-launcher"), FindSkillsFolder(), yes, Console.IsInputRedirected);
    }

    /// <summary>The --remove-skill run: the catalog's default skills and the carried ones are refused; the harness copies of the working folder are removed
    /// with the skill (ArshuCore.SkillDownloadIO.Remove). 0 when removed, 1 with why.</summary>
    static int RemoveSkillRun(string workspaceDir, string name, bool yes)
    {
        ArshuDefaults? defaults = ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out string defaultsError);
        if (defaults == null)
        {
            Console.WriteLine(defaultsError);
            return 1;
        }
        var (_, entries) = SkillCatalogIO.RemoteRead("arshu-launcher", SelectedRemote(defaults), InitialDefaults.SkillsRemote, SessionFolder("arshu-launcher"));
        return SkillDownloadIO.Remove("arshu-launcher", FindSkillsFolder(), name, CarriedNames(), SkillManifest.DefaultEntries(entries).Select(entry => entry.Name).ToList(),
            CopyFolders(workspaceDir, name), yes, Console.IsInputRedirected);
    }

    /// <summary>The free catalog skill `name` that --skill names and neither the launcher nor this folder has, downloaded into the skills folder
    /// (ArshuCore.SkillDownloadIO.Ensure; any kind but a free markdown skill of the built-in catalog only after a yes on the console or --yes).
    /// A defaults file that cannot be read downloads nothing: the launch says why next.</summary>
    static void EnsureCatalogSkill(string workspaceDir, string? name, bool yes)
    {
        if (ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out _) is not ArshuDefaults defaults) return;
        if (SkillCatalog.Wanted(name, skill => IsCarriedSkill(skill) || KnownSkills(defaults).ContainsKey(skill)) is not { } wanted) return;
        SkillDownloadIO.Ensure("arshu-launcher", SelectedRemote(defaults), InitialDefaults.SkillsRemote, SessionFolder("arshu-launcher"), FindSkillsFolder(), FeedbackFacts(LaunchCommand()), wanted, yes, Console.IsInputRedirected);
    }

    /// <summary>The --update-skill run: the changed and missing files of the installed catalog skill `name` are downloaded, all checked, then
    /// written (ArshuCore.SkillDownloadIO.UpdateFrom). 0 when it is up to date or updated, 1 with why.</summary>
    static int UpdateCatalogSkill(string workspaceDir, string name, bool yes)
    {
        ArshuDefaults? defaults = ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out string defaultsError);
        if (defaults == null)
        {
            Console.WriteLine(defaultsError);
            return 1;
        }
        return SkillDownloadIO.UpdateFrom("arshu-launcher", SelectedRemote(defaults), InitialDefaults.SkillsRemote, SessionFolder("arshu-launcher"), FindSkillsFolder(), name, yes, Console.IsInputRedirected);
    }

    // ---- feedback (PLAN_SKILLS_DOWNLOAD.md, arshu-feedback) ----

    /// <summary>The note the arshu-feedback skill writes into the session folder: the user's own words.</summary>
    const string FeedbackNoteName = "feedback-note.txt";

    /// <summary>The feedback file --feedback writes into the session folder.</summary>
    const string FeedbackFileName = "feedback.txt";

    /// <summary>The facts a feedback mail and file carry, with the home folder and the user's name hidden: the command that runs the launcher,
    /// the OS and the runtime.</summary>
    static List<(string Name, string Value)> FeedbackFacts(string launch) => new()
    {
        ("launcher", Feedback.Redact(FeedbackHome(), FeedbackUser(), launch)),
        ("os", $"{(OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsLinux() ? "Linux" : RuntimeInformation.OSDescription)} {RuntimeInformation.OSArchitecture}"),
        ("runtime", $".NET {Environment.Version}"),
    };

    /// <summary>The user's name as the OS gives it, for the redaction.</summary>
    static string FeedbackUser() => Environment.GetEnvironmentVariable(OperatingSystem.IsWindows() ? "USERNAME" : "USER") ?? "";

    /// <summary>The user's home folder, for the redaction.</summary>
    static string FeedbackHome() => Environment.GetEnvironmentVariable(OperatingSystem.IsWindows() ? "USERPROFILE" : "HOME") ?? "";

    /// <summary>A file's text: "" when it is not there, "(not readable)" when it cannot be read (a log the browser holds open).</summary>
    static string FeedbackReadFile(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file) : ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "(not readable)"; }
    }

    /// <summary>What --doctor prints, as text: the doctor writes its checks to the console.</summary>
    static string DoctorText(string workspaceDir, string defaultsFile)
    {
        TextWriter console = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        try { Doctor(workspaceDir, defaultsFile, null); }
        finally { Console.SetOut(console); }
        return captured.ToString();
    }

    /// <summary>--feedback: writes the feedback file (the facts, the note, the doctor's checks and the session's logs, redacted) into the
    /// session folder and prints where it is and how to mail it. Sends nothing and opens nothing.</summary>
    static int WriteFeedback(string workspaceDir, string defaultsFile)
    {
        string dir = SessionFolder("arshu-launcher");
        string home = FeedbackHome(), user = FeedbackUser();
        string file = Path.Combine(dir, FeedbackFileName);
        var sections = new List<(string Title, string Text)>
        {
            (Feedback.NoteTitle, FeedbackReadFile(Path.Combine(dir, FeedbackNoteName))),
            ($"{Feedback.LauncherLogName}, last {Feedback.LauncherLogTailCount} lines", Feedback.Tail(Feedback.LauncherLogTailCount, FeedbackReadFile(Path.Combine(dir, Feedback.LauncherLogName)))),
            ("doctor", DoctorText(workspaceDir, defaultsFile)),
            ("session.json", FeedbackReadFile(Path.Combine(dir, "session.json"))),
            ("browser.log, last 200 lines", Feedback.Tail(200, FeedbackReadFile(Path.Combine(dir, "browser.log")))),
            ("status-page.log, last 50 lines", Feedback.Tail(50, FeedbackReadFile(Path.Combine(dir, "status-page.log")))),
            ("skills-remote.txt, first 3 lines", Feedback.Head(3, FeedbackReadFile(Path.Combine(dir, SkillCatalogIO.CacheName)))),
            ("launches.jsonl, last 20 lines", Feedback.Tail(20, FeedbackReadFile(Path.Combine(workspaceDir, ".arshu-cost", "launches.jsonl")))),
            (Path.GetFileName(defaultsFile), FeedbackReadFile(defaultsFile)),
        }.ConvertAll(part => (part.Title, Feedback.Redact(home, user, part.Text)));
        File.WriteAllText(file, Feedback.FileText("arshu-launcher", FeedbackFacts(LaunchCommand()), sections), new UTF8Encoding(false));
        Console.WriteLine($"[arshu-launcher] the feedback file is written: {file}. Read it: nothing has been sent. To mail it: {LaunchCommand("--feedback-send")}");
        return 0;
    }

    /// <summary>Opens a link or a folder with the program the OS gives it (the mail program for a mailto link, the file manager for a folder):
    /// null, or why it could not.</summary>
    static string? FeedbackOpen(string target)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var started = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                return null;
            }
            (string output, int code) = RunTool(OperatingSystem.IsMacOS() ? "open" : "xdg-open", new[] { target });
            return code == 0 ? null : TextAST.AsciiTrim(output);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return e.Message; }
    }

    /// <summary>The arguments that open Explorer on the folder of `file` with the file selected (Windows).</summary>
    static string[] FeedbackRevealArgs(string file) => new[] { "/select," + file };

    /// <summary>Opens the folder that holds the feedback file with the file selected, so the user drags it into the mail: Explorer (Windows), the
    /// Finder (`open -R`, macOS); the folder alone elsewhere. null, or why it did not open.</summary>
    static string? FeedbackReveal(string dir, string file)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
                foreach (string arg in FeedbackRevealArgs(file)) start.ArgumentList.Add(arg);
                using var started = Process.Start(start);
                return null;
            }
            if (OperatingSystem.IsMacOS())
            {
                (string output, int code) = RunTool("open", new[] { "-R", file });
                return code == 0 ? null : TextAST.AsciiTrim(output);
            }
            return FeedbackOpen(dir);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return e.Message; }
    }

    /// <summary>--feedback-send: opens the mail program with a mail to the feedback address (the subject, the facts and the user's note, and the
    /// file to attach when --feedback wrote one, with its lines that report a problem) and the folder that holds the file, the file selected; prints the address, the subject and the file for a PC with
    /// no mail program. Sends nothing: the user sends the mail.</summary>
    static int SendFeedback()
    {
        string dir = SessionFolder("arshu-launcher");
        string home = FeedbackHome(), user = FeedbackUser();
        string file = Path.Combine(dir, FeedbackFileName);
        string attach = File.Exists(file) ? file : "";
        string subject = Feedback.Subject("arshu-launcher");
        string note = Feedback.Redact(home, user, FeedbackReadFile(Path.Combine(dir, FeedbackNoteName)));
        string fileText = attach.Length == 0 ? "" : FeedbackReadFile(file);
        string body = Feedback.MailBody(Feedback.Redact(home, user, attach), FeedbackFacts(LaunchCommand()), note) +
            Feedback.ProblemSection(Feedback.KeyLines(fileText));
        string? mailProblem = FeedbackOpen(Feedback.MailLinkFit(Feedback.Address, subject, body));
        string? folderProblem = attach.Length == 0 ? null : FeedbackReveal(dir, file);
        Console.WriteLine(Feedback.SentLine("arshu-launcher", Feedback.Address, subject, attach));
        if (mailProblem != null) Console.WriteLine($"Error: --feedback-send: the mail program did not open ({mailProblem}).");
        if (folderProblem != null) Console.WriteLine($"Error: --feedback-send: the folder {dir} did not open ({folderProblem}).");
        return mailProblem != null ? 1 : 0;
    }

    /// <summary>The open session's session.json in this folder, or beside the tool; null when there is none.</summary>
    static string? OpenSessionFile(string workspaceDir) =>
        new[] { workspaceDir, ToolDir() }.Select(root => Path.Combine(root, ".arshu", "arshu-launcher", "session.json")).FirstOrDefault(File.Exists);

    /// <summary>Whether a session.json says the session started no harness (skipHarness): the first page of a browser-only session.</summary>
    static bool StatusPageSkipHarness(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("skipHarness", out var skip) && skip.ValueKind == JsonValueKind.True;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>
    /// --status-page: writes the first page of the open session again, with the skills as they are now, and opens it in a new tab of the session's
    /// browser through its DevTools port (StatusPageAST, the same for every launcher: owner 2026-12-15). Opens no session.
    /// </summary>
    static int ShowStatusPage(string workspaceDir)
    {
        ArshuDefaults? defaults = ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out string defaultsError);
        if (defaults == null)
        {
            Console.WriteLine(defaultsError);
            return 1;
        }
        return StatusPageAST.ShowStatusPage("arshu-launcher", OpenSessionFile(workspaceDir), (file, text) =>
            {
                try { using var doc = JsonDocument.Parse(text); return null; }
                catch (JsonException e) { return $"{file} is not JSON ({e.Message})"; }
            },
            text => StatusPage(StatusPageAST.StatusPageHarness(text), "", StatusPageSkipHarness(text)), (page, dir) => WithSkills(page, workspaceDir, defaults, dir));
    }

    /// <summary>
    /// --watch-page: answers the first page's Install and Uninstall buttons of the open session until its browser closes (LaunchWatchAST, the same for
    /// every launcher: owner 2026-12-15, PLAN_SKILLS_DOWNLOAD slice 7). The arshu-launcher skill starts it as a background task of the harness.
    /// </summary>
    static int WatchPageRun(string workspaceDir)
    {
        ArshuDefaults? defaults = ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out string defaultsError);
        if (defaults == null)
        {
            Console.WriteLine(defaultsError);
            return 1;
        }
        string defaultsFile = Path.Combine(workspaceDir, DefaultsFileName);
        // The file as it is at each redraw; one that can no longer be read is said, and the page is drawn without its settings.
        ArshuDefaults Now()
        {
            if (ReadDefaults(defaultsFile, out string why) is { } now) return now;
            Console.WriteLine(why);
            return InitialDefaults;
        }
        return LaunchWatchAST.WatchPage("arshu-launcher", SelectedRemote(defaults), InitialDefaults.SkillsRemote, FindSkillsFolder(), workspaceDir, OpenSessionFile(workspaceDir),
            CarriedNames(), FeedbackFacts(LaunchCommand()), (page, dir) => WithSkills(page, workspaceDir, Now(), dir),
            () => (SelectedRemote(Now()), SourcesOf(Now())), request => SourceDo(defaultsFile, request));
    }

    static bool PortAnswers(int port)
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(IPAddress.Loopback, port).Wait(TimeSpan.FromMilliseconds(500)) && client.Connected;
        }
        catch (AggregateException) { return false; }
        catch (SocketException) { return false; }
    }

    static string TailOf(string file)
    {
        var lines = File.Exists(file) ? File.ReadAllLines(file) : Array.Empty<string>();
        return lines.Length == 0 ? "(empty)" : string.Join("\n", lines.TakeLast(10));
    }

    static bool WaitForCdp(Process browser)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + WindowWait;
        while (DateTime.UtcNow < deadline && !browser.HasExited)
        {
            try
            {
                if (http.GetAsync($"http://127.0.0.1:{CdpPort}/json/version").Result.IsSuccessStatusCode) return true;
            }
            catch (AggregateException) { }
            Thread.Sleep(250);
        }
        return false;
    }

    /// <summary>The first top-level window of the class that matches, or null when none appears within WindowWait.</summary>
    static IntPtr? WaitForWindow(string windowClass, Func<IntPtr, bool> match)
    {
        var deadline = DateTime.UtcNow + WindowWait;
        while (DateTime.UtcNow < deadline)
        {
            foreach (var hwnd in TopLevelWindows(windowClass))
            {
                if (match(hwnd)) return hwnd;
            }
            Thread.Sleep(200);
        }
        return null;
    }

    static List<IntPtr> TopLevelWindows(string windowClass)
    {
        var found = new List<IntPtr>();
        var name = new StringBuilder(256);
        EnumWindows((hwnd, _) =>
        {
            name.Clear();
            if (IsWindowVisible(hwnd) && GetClassName(hwnd, name, name.Capacity) > 0 && name.ToString() == windowClass)
                found.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static int WindowProcessId(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        return (int)pid;
    }

    /// <summary>
    /// Moves a window so its VISIBLE frame fills the given rectangle. Windows 10/11 windows carry invisible resize
    /// borders inside their window rect, so placing the raw rect leaves gaps between the two windows; the DWM
    /// extended frame tells how wide those borders are.
    /// </summary>
    static void Place(IntPtr hwnd, Rect area)
    {
        int x = area.Left, y = area.Top, w = area.Right - area.Left, h = area.Bottom - area.Top;
        ShowWindow(hwnd, SwRestore);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, SwpNoZOrder | SwpNoActivate);
        if (GetWindowRect(hwnd, out Rect outer)
            && DwmGetWindowAttribute(hwnd, DwmwaExtendedFrameBounds, out Rect frame, Marshal.SizeOf<Rect>()) == 0)
        {
            int left = frame.Left - outer.Left, top = frame.Top - outer.Top;
            int right = outer.Right - frame.Right, bottom = outer.Bottom - frame.Bottom;
            SetWindowPos(hwnd, IntPtr.Zero, x - left, y - top, w + left + right, h + top + bottom, SwpNoZOrder | SwpNoActivate);
        }
    }

    /// <summary>
    /// The skills the launcher carries, the same for every harness (each reads SKILL.md with name + description
    /// frontmatter): arshu-launcher asks what to do, arshu-launcher-install sets up what the session needs,
    /// arshu-launcher-doctor troubleshoots a launch, arshu-feedback mails the author with the launcher's log.
    /// </summary>
    private static readonly ArshuSkill[] EmbeddedSkillTexts =
    {
        new(InstallSkill, """
---
name: arshu-launcher-install
description: Install or update what the arshu-session launcher (runArshuLauncher.cs) needs on this machine besides .NET and the harness - a terminal, a Chromium-based browser, and for arshu-browser Node.js 20+ with Playwright - asking before each install. The launcher starts the harness on this skill in its own console when the session cannot open yet, with "missing <items>" as the arguments.
---

# arshu-launcher-install

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Arshu Launcher session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in
`<working folder>/.arshu/arshu-launcher/session.json` (no such file: `Arshu Launcher session browser: no session file`).
Skip it when this conversation already shows that line.

The arshu-session launcher (run from this folder with `{{launch}}`) opens
a terminal running this harness beside a shared Chromium-based browser. When it started you here with the arguments
`missing <items>`, those items stopped the session from opening (`terminal`, `desktop`, `browser`): start with them.
(Run from a harness, the launcher starts nothing: it prints what is missing and exits.)
Inside the Claude or Codex desktop app (`--harness claudeapp` or `codexapp`) no terminal opens and the command-line `claude` or `codex` is not needed: the app's own window and the browser share the screen (placing the window works on Windows only for now). Never ask the user to install a command-line assistant for that.

A lost skill (never an item of `missing`; the doctor prints it as `[optional]`): a skill this launcher takes from its `skills` folder is neither there nor in this harness's skills folder; the
doctor names that folder. Read `SkillsRemote` in `runArshuLauncher.json`. When it is a URL, ask the user, then download
`<SkillsRemote>/arshu-launcher/SKILL.md`, `<SkillsRemote>/arshu-browser/SKILL.md` and
`<SkillsRemote>/arshu-browser/browser.mjs` to the same paths under that folder (`curl -fsSL --create-dirs -o <file> <url>`).
When it is empty nothing is downloaded: the folder ships with the tool, so ask the user to copy it there.

1. Run `{{launch --doctor}}` in this folder and read every `[missing]` and `[optional]` line;
   each names its fix.
2. Show the user the list with the install command for each (the doctor prints it; the table below is the same) and
   ask which to install: installs change the machine, so never run one unasked. Before installing Node.js or
   Playwright, ask whether they will use `arshu-browser` at all.
3. Run the agreed commands one at a time and report each result. A tool installed by winget, brew or apt is on PATH
   only in NEW terminals: say so.
4. Run `--doctor` again and report what is now `[ok]` and what is still missing.
5. Tell the user to exit this harness and run `{{launch}}` again (in a new terminal when PATH
   changed): the launcher opens the session once nothing is missing.

| Item | Windows | macOS | Linux (Debian/Ubuntu; dnf/pacman elsewhere) |
|---|---|---|---|
| terminal | Windows Terminal: `winget install --id Microsoft.WindowsTerminal -e` (built into Windows 11) | Terminal.app is built in; allow "control Terminal" when macOS asks | `sudo apt install gnome-terminal` (or konsole, xfce4-terminal, xterm) |
| desktop | - | - | run the launcher from a terminal on the desktop, not over ssh |
| browser | Microsoft Edge is built in; or `winget install --id Google.Chrome -e` | `brew install --cask google-chrome` | Google Chrome's .deb: `wget https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb && sudo apt install ./google-chrome-stable_current_amd64.deb` |
| node, playwright (optional, arshu-browser) | Node.js 20+: `winget install --id OpenJS.NodeJS.LTS -e`, then `node .claude/skills/arshu-browser/browser.mjs setup` (in the harness's skills folder) | `brew install node`, then the same setup | NodeSource's LTS (the distro's own nodejs can be older than 20): `curl -fsSL https://deb.nodesource.com/setup_lts.x \| sudo -E bash - && sudo apt install -y nodejs`, then the same setup |
| x11-session (optional, window placement) | - | - | log in to an X11 session ("Ubuntu on Xorg"); on Wayland both windows open unplaced |

The browser is chosen by `DefaultBrowser` in `runArshuLauncher.json`: `""` is Google Chrome and nothing else (on Linux
`google-chrome`); `auto` takes the newest Playwright Chromium, else Google Chrome, else Microsoft Edge or Chromium; a
path names one. With Node.js, `npx playwright install chromium`
installs Playwright's Chromium. On Ubuntu 23.10+ AppArmor can block the sandbox of a Chromium it has no profile for
(Playwright's included): if the browser exits at once, use Google Chrome's .deb.
"""),
        new(DoctorSkill, """
---
name: arshu-launcher-doctor
description: Troubleshoot the arshu-session launcher (runArshuLauncher.cs) - run its doctor, explain each problem with its fix, match a failed launch against the known causes, and fix what the user agrees to.
---

# arshu-launcher-doctor

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Arshu Launcher session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in
`<working folder>/.arshu/arshu-launcher/session.json` (no such file: `Arshu Launcher session browser: no session file`).
Skip it when this conversation already shows that line.

The arshu-session launcher (run from this folder with `{{launch}}`) opens a
terminal running this harness beside a shared browser on a DevTools port of 127.0.0.1 (`cdp` in the session file), then exits.
Run from inside the Claude or Codex desktop app (`--harness claudeapp` or `codexapp`) it opens no terminal: the app's window is placed beside the browser (Windows only for now), and the command-line `claude` or `codex` is not needed.

1. Run `{{launch --doctor}}` in this folder and explain each line that is not `[ok]` in plain
   words, with its fix.
2. If the user came here after a failed launch, ask what happened and match it against the known causes:
   - "127.0.0.1:<port> is already in use": a previous session's browser (or another browser started with
     `--remote-debugging-port=<port>`) still holds that port; close that window.
   - "<harness> is not on PATH" right after installing: open a new terminal (PATH is read when a terminal starts).
   - `claude` or `codex` is not on PATH but the user works in the desktop app: nothing to fix. Run the launcher from the app's chat with `--harness claudeapp` or `codexapp`; the command-line assistant is only for a terminal of its own (`--newterminal`).
   - The windows did not land where expected: `--position terminal:browser` and `--ratio terminal:browser` (saved as
     defaults); on Linux Wayland no app can place windows (log in to X11); on macOS allow the terminal to control
     Terminal in System Settings > Privacy & Security > Automation.
   - "the terminal window (gnome-terminal) did not appear": the terminal's D-Bus server runs outside this desktop
     (typical when launched over ssh); run the launcher from a terminal on the desktop. The launcher closes the
     browser it opened.
   - The browser exits at once on Ubuntu 23.10+: AppArmor can block the sandbox of a Chromium it has no profile for;
     set `DefaultBrowser` in `runArshuLauncher.json` to Google Chrome (`""`).
   - `runArshuLauncher.json` "has Browser: renamed to DefaultBrowser": rename the key in the file; `""` is Google
     Chrome, `auto` the search as before, or a browser's path.
   - `runArshuLauncher.json` "has no ..." / "is not valid JSON": fix the named key (the message says what it takes),
     or delete the file to start from the initial defaults.
   - `arshu-browser` says `Node.js ... is too old` or `no Playwright`: Playwright needs Node.js 20 or later (the
     distro's own nodejs can be older, e.g. 18 on Ubuntu 24.04; use NodeSource's LTS there), then
     `node <skills folder>/arshu-browser/browser.mjs setup` installs playwright-core into `~/.arshu-browser/node`
     (or the project's own `npm install -D playwright`).
   - A skill still shows old text after the launcher was updated: the launcher never overwrites a skill's files;
     delete that skill's folder and launch again.
3. Offer to run the fixes, asking before each change to the machine, then run `--doctor` again and report.
"""),
        new(FeedbackSkill, """
---
name: arshu-feedback
description: Send feedback about the arshu-session launcher (runArshuLauncher.cs or runArshuLauncherWeb.cs) to its author - ask what went wrong, gather the launcher's log into one redacted file, show it to the user, then open a mail with the file to attach. Nothing is sent without the user. Use for "send feedback", "report a problem", "Arshu feedback".
---

# arshu-feedback

The arshu-session launcher (run from this folder with `{{launch}}`) writes a feedback file and opens a mail for it; it never
sends anything itself. The user reads the mail and sends it. The first page of the session has a "Send feedback" link for a
short mail without the log. The launcher keeps its files in its session folder: `.arshu/arshu-launcher` in this folder
(`.arshu/arshu-launcher-web` for the web launcher, runArshuLauncherWeb), `<session folder>` below.

1. Ask the user, in one message: what went wrong (or what they want to say), what they expected, and whether the launcher's log
   may go with the mail.
2. Write their answer, in their own words, to `<session folder>/feedback-note.txt`.
3. If the log may go with it, run `{{launch}} --feedback`. It writes `<session folder>/feedback.txt`: the launcher's facts,
   the note, the last lines of the launcher's own log (every line it printed, with its time), the doctor's checks, the session
   file, the last lines of the browser's log, the launch ledger and the defaults file, with the home folder, the user name and
   tokens hidden. Show the user what each section holds, briefly, and point at
   anything that still looks private; take it out of the file if they ask. Ask for a yes before going on.
   If the log may not go with it, delete `<session folder>/feedback.txt` when it is there.
4. Run `{{launch}} --feedback-send`. It opens the mail program with a mail to the launcher's author: the subject, the facts and
   the note filled in; when the file is there it also opens its folder, and the mail names the file to attach.
5. Tell the user: attach that file (drag it from the folder that opened), read the mail, and send it. With no mail program, the
   command printed the address, the subject and the file: they can send it from their webmail.
"""),
        new(ChooserSkill, """
---
name: arshu-launcher
description: Start an Arshu session by asking the user what to do - load one of the skills configured in runArshuLauncher.json, install the launcher's prerequisites (arshu-launcher-install) or troubleshoot them (arshu-launcher-doctor) - then do it. Also drives the Host of an open session: record video, take screenshots, move the terminal and the browser, restart the browser or end the session ("record the session", "screenshot the session", "move the browser to the left"). The arshu-session launcher starts the harness on this skill when no skill is given.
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
  `skills/<name>/SKILL.md` or `skills/<project>/skills/<name>/SKILL.md` in the working directory, else the harness's skills folder. Read it and follow it from its start, with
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

## Capture, layout, restart and quit

For a request to record or screenshot the session, move the terminal or the browser, restart the browser or end the session: read `host.md`
beside this SKILL.md and follow it. When that request is why this skill was loaded, skip "1. Ask". A web session
(`.arshu/arshu-launcher-web/session.json`) is served by the `host.md` of `arshu-launcher-web`.

## From a harness already running

Run from a harness, the launcher opens no terminal and no new harness: `{{launch --harness claude}}` (or `codex`, `pi`,
which also installs `arshu-browser` for it) opens the shared browser beside this terminal and returns. `--position` and
`--ratio` place them; when this terminal's window cannot be moved, the browser takes its share of the screen alone. Run the
launcher directly, not through a `.bat` wrapper: its `pause` would hang your shell. Then drive it with `arshu-browser`.
""", "host.md", """
# Host: capture, layout, restart and quit

The Launcher launches and nothing else. `ArshuHostAST` serves capture, layout, restart and quit for the session it opened: it starts no
browser and no terminal, it attaches to what `<working folder>/.arshu/arshu-launcher/session.json` records (the DevTools address, the
browser's pid and window, the terminal's window, the layout). It refuses the published `runArshuLauncher`'s `session.json`, which records no `position`.
When it refuses for that, tell the user that capture, layout, restart and quit need the AST launcher.

## 1. Check the session

`session.json` must exist and its browser must run. If it does not, the Launcher is not running: start it first (a separate step, never in the
same command), from this folder and in the background (Claude Code: Bash `run_in_background: true`; elsewhere `&`, `nohup`, or `start` on
Windows), then continue. Do not pass `--skill` or `--newterminal`.

## 2. Start the Host (background)

From the same working folder, in the background, whichever form is installed; if neither is, tell the user that this install has no Host and stop:

- binary beside the Launcher: `csharp/Tools/ArshuHost/<win64|osxarm64|linux64>/ArshuHostAST` (`.exe` on Windows)
- source of the ArshuTools repository: `dotnet run csharp/ArshuHost/ArshuHostAST.cs`

Options: `--session <file>` (another session file), `--folder <path>` (look for the default session file in that folder), `--help`.
Read its output once, for the ready line: `[arshu-host] ready: ... on http://localhost:<port>/ (token in <session file>) ...`. A line starting with
`Error:` is a refusal (no session file, the browser is gone, its DevTools protocol does not answer): fix what it names (usually start the Launcher
again) and start the Host again. Do not poll its output after that.

### Start the Panel too, when it is there

After the Host's ready line, start the Panel (the small always-on-top square that drives the same session) from the same working folder, in the
background, when one of these exists; if neither does, say nothing and go on:

- binary beside the Host: `csharp/Tools/ArshuPanel/<win64|osxarm64|linux64>/ArshuPanelAST` (`.exe` on Windows)
- source of this repository: `dotnet run csharp/ArshuPanel/ArshuPanelAST.cs`

No arguments: it takes the session of the working folder, detaches by itself and keeps one panel per folder, so starting it again when one runs is harmless
(it exits at once). Do not wait for it and do not poll it. It needs the Host's capture endpoint, so start it after the Host.

## 3. Drive it

The Host wrote `capture` (the address) and `captureToken` into `session.json`. Every request carries the token in the header
`X-Arshu-Capture-Token` and goes to 127.0.0.1 only; a request without it gets 403.

- `GET /status`: the last outcome, the recording's time, file and size, the capture folder.
- `POST /screenshot` and `POST /video/start`, `POST /video/stop`: the whole work area, or with `?target=browser` the page in front. Files go to
  `captureDir` of `session.json`, else `ArshuCaptures` in the working folder. Video needs ffmpeg (the install skill names it); macOS uses its own screencapture.
- `POST /screenshot?window=terminal` or `?window=browser` (and `POST /video/start` with the same): that window of the session by itself, also where another
  window covers it (the browser's with its frame and tabs). Windows only, and the ffmpeg must have the `gfxcapture` filter (ffmpeg 8 or later); a minimized
  window cannot be captured. There a capture that names neither `?target=` nor `?window=` is the session's two windows as one picture in the layout's order,
  not the work area, so a window lying over the session is not in it. Naming both `?target=` and `?window=` is refused.
- `POST /layout?to=<position>`: `left:right`, `right:left`, `top:bottom` or `bottom:top` (terminal : browser).
- `POST /restart`: closes the browser and opens it again (the recorded program, an empty profile). The terminal stays.
- `POST /quit`: ends the session, closes the browser (and the terminal the Launcher opened) and removes `session.json`. Ctrl+C does the same.

Say what each call returned; a refused or failed call is reported, not retried silently. Then drive the page with the `arshu-browser` skill.

## Notes

- Closing the browser leaves the session alive for `POST /restart`.
- The Host ends by itself when the terminal window the Launcher recorded in `session.json` is gone (the harness that ran in it ended): it stops a
  recording, removes `capture`, `captureToken` and `captureDir` from `session.json`, leaves the browser open and exits 0. Start it again (step 2) to serve
  the same session when its terminal exists.
- The Launcher records its own command line in `session.json` (`commandLine`) and the Host serves it in `GET /status`. The Panel's Restart of the
  Launcher row starts the Launcher again with those arguments; it opens a new session and writes a fresh `session.json` without the capture keys. The Panel
  does not start the Host or the Panel: these steps do, so after such a restart run step 2 again.
- Every AST tool needs `ARSHU_CDP_PORT` named when it starts (the Launcher and the Host must agree on the port; the Host reads it from `session.json`).
- The Panel is started by these steps (step 2, after the Host) when it is installed; it finds the session itself and outlives it (only its Quit ends it).
"""),
    };

    /// <summary>The embedded skills as the tool uses them: EmbeddedSkillTexts as ArshuSkill records.</summary>
    private static readonly ArshuSkill[] EmbeddedSkills = EmbeddedSkillTexts.Select(t => new ArshuSkill(t.Name, t.Text, t.HelperName, t.HelperText)).ToArray();

    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    const uint SpiGetWorkArea = 0x0030;
    const int SwRestore = 9;
    const uint SwpNoZOrder = 0x0004;
    const uint SwpNoActivate = 0x0010;
    const int DwmwaExtendedFrameBounds = 9;
    static readonly IntPtr DpiAwarenessPerMonitorV2 = new IntPtr(-4);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, ref Rect rect, uint winIni);
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Rect value, int size);
}

#!/usr/bin/dotnet run
#:property StartupObject=RunJointLauncher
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
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Buffers;
using static ProcessAST;
using static SkillCoreAST;
using static SkillRecordAST;
using static SkillFetchAST;
using static SkillFetchFileAST;
using static SkillCatalogAST;
using static SkillCatalogIOAST;
using static FeedbackAST;
using static LauncherLogAST;
using static HostLayoutAST;
using static PathAST;
using static PathCombineAllAST;
using static PathFileNameAST;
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

    public const string CostReaderMissing = "ArshuCostAST.cs not found beside this tool: this session's cost is not captured";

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

    /// <summary>The program and arguments that start the watcher: dotnet for the source file, the binary itself otherwise.</summary>
    public static (string File, List<string> Args) CostReaderCommand(string reader, string workspaceDir, string harness) =>
        reader.EndsWith(".cs")
            ? ("dotnet", CostWatchArgs(reader, workspaceDir, harness))
            : (reader, new List<string> { "--watch", "--folder", workspaceDir, "--harness", harness });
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
static class ProcessAST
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
/// ArshuCore.SkillCore, the csharp side of lean4/ArshuCore/ArshuCore/SkillCoreAST.lean: the pure skill rules the Launcher, Session and Editor
/// (desktop and web) share, as a nested class of its own (a nested class's member has the class's name in front in lean4:
/// SkillCore.IsSkillName = skillCoreIsSkillName). A core file for `#:include ../ArshuCore/SkillCoreAST.cs`: pure static members, no Main;
/// a tool calls them as `SkillCore.IsSkillName(...)`. What takes a tool's own harness, defaults or skills list stays with the tool.
/// </summary>
static class SkillCoreAST
{
    /// <summary>The skill rules: functions of their arguments only (no harness table, no file), so a lean4 port can prove them.</summary>
    internal static class SkillCore
    {
        /// <summary>The skills not embedded: a launch copies them from the tracked skills folder (FindSkillsFolder), one source for every tool.</summary>
        public const string SkillsFolderName = "skills";

        /// <summary>A character the first message's skill arguments may hold: ASCII letters and digits, and space - _ , . / = :</summary>
        public static bool SafeSkillArgChar(char c) => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_' or ',' or '.' or '/' or '=' or ':';

        public static bool SafeSkillArgs(string text) => text.All(SafeSkillArgChar);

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

        public static bool IsRemoteChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '~' or '/' or '-';

        /// <summary>A skills remote: empty (no download), or an https URL plain enough for the install skill to put on a command line.</summary>
        public static bool ValidSkillsRemote(string text) => text.Length == 0 || (text.StartsWith("https://", StringComparison.Ordinal) && text.Length > 8 && text[8..].All(IsRemoteChar));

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
    internal sealed record JointSkill(string Name, string Text, string HelperName = "", string HelperText = "");

    /// <summary>A skill read from the skills folder: its name and the files its folder holds.</summary>
    internal sealed record FolderSkill(string Name, string[] Files);

    /// <summary>The files the skill folder holds: SKILL.md, and the helper when the skill has one.</summary>
    internal static IEnumerable<(string Name, string Text)> Files(JointSkill skill)
    {
        yield return ("SKILL.md", skill.Text);
        if (skill.HelperName.Length > 0) yield return (skill.HelperName, skill.HelperText);
    }
}

/// <summary>
/// ArshuCore.SkillFetch, the csharp side of lean4/ArshuCore/ArshuCore/SkillFetchAST.lean: what a launcher downloads when the skills folder lacks a
/// folder skill (a binary-only install has no skills/ folder beside it): where the list of skills comes from (a manifest skills.json beside the
/// skills at SkillsRemote), and which files are still missing (the address of each file is in SkillFetchFileAST.cs). The download itself is each tool's. A core file for
/// `#:include ../ArshuCore/SkillFetchAST.cs` (after SkillCoreAST.cs and SkillRecordAST.cs): no Main; a tool says `using static SkillFetchAST;`.
/// </summary>
static class SkillFetchAST
{
    internal static class SkillFetch
    {
        /// <summary>Why a manifest is refused.</summary>
        public enum ManifestProblem { NotJson, NoSkillsObject, BadEntry, NoSkills }

        /// <summary>The reason in words, as a launch prints it after the manifest's address.</summary>
        public static string ProblemMessage(ManifestProblem problem) => problem switch
        {
            ManifestProblem.NotJson => "it is not JSON",
            ManifestProblem.NoSkillsObject => "it has no \"skills\" object",
            ManifestProblem.BadEntry => "an entry is not a skill name with plain file names",
            _ => "it lists no skills",
        };

        /// <summary>The manifest's name, beside the skill folders at SkillsRemote.</summary>
        public const string ManifestName = "skills.json";

        /// <summary>SkillsRemote without its trailing slashes.</summary>
        public static string Base(string remote) => remote.TrimEnd('/');

        /// <summary>The address of the manifest.</summary>
        public static string ManifestUrl(string remote) => Base(remote) + "/" + ManifestName;

        /// <summary>A file name a manifest may name: letters, digits, dot, underscore and hyphen only, so it is never a path (no separator, no drive).</summary>
        public static bool PlainFile(string file) =>
            file.Length > 0 && file != "." && file != ".." && file.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

        /// <summary>One manifest entry: a skill name and its files; null when the name is no skill name, a file is no plain file name or there are no files.</summary>
        public static FolderSkill? Entry(string name, JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.Array) return null;
            var files = new List<string>();
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String) return null;
                files.Add(item.GetString()!);
            }
            return SkillCore.IsSkillName(name) && files.Count > 0 && files.All(PlainFile) ? new FolderSkill(name, files.ToArray()) : null;
        }

        /// <summary>The skills a manifest lists, {"skills": {"&lt;name&gt;": ["SKILL.md", ...]}}, in its order, else the reason: it is no such object or any
        /// entry is invalid (a manifest is taken whole or not at all).</summary>
        public static (FolderSkill[]? Skills, ManifestProblem? Problem) ParseManifest(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("skills", out var members) || members.ValueKind != JsonValueKind.Object) return (null, ManifestProblem.NoSkillsObject);
                var skills = members.EnumerateObject().Select(member => Entry(member.Name, member.Value)).ToList();
                return skills.Any(skill => skill == null) ? (null, ManifestProblem.BadEntry)
                    : skills.Count == 0 ? (null, ManifestProblem.NoSkills) : (skills.Select(skill => skill!).ToArray(), null);
            }
            catch (JsonException)
            {
                return (null, ManifestProblem.NotJson);
            }
        }

        /// <summary>The files of the listed skills that `present` says are not there yet, as (skill, file), in order.</summary>
        public static List<(string Skill, string File)> Missing(FolderSkill[] skills, Func<string, string, bool> present) =>
            skills.SelectMany(skill => skill.Files.Where(file => !present(skill.Name, file)).Select(file => (skill.Name, file))).ToList();
    }
}

/// <summary>
/// ArshuCore.SkillFetchFile, the csharp side of lean4/ArshuCore/ArshuCore/SkillFetchFileAST.lean: the address a launcher downloads one file of a
/// skill from. A file of its own: a tool that only lists the remote skills (the Launcher Web's first page) takes SkillFetchAST.cs without it. A core
/// file for `#:include ../ArshuCore/SkillFetchFileAST.cs` (after SkillFetchAST.cs): no Main; a tool says `using static SkillFetchFileAST;`.
/// </summary>
static class SkillFetchFileAST
{
    internal static class SkillFetchFile
    {
        /// <summary>The address of one file of one skill.</summary>
        public static string Url(string remote, string name, string file) => SkillFetch.Base(remote) + "/" + name + "/" + file;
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

    /// <summary>A rooted path in canonical form: the root, then the resolved components joined by the separator.</summary>
    internal static string NormalizeRooted(string path)
    {
        bool drive = PathAST.HasDrive(path);
        string root = drive ? path[..2] : "";
        string rest = drive ? path[2..] : path;
        var components = ResolveComponents(rest.Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }));
        bool trailing = path.Length > 0 && PathAST.IsSep(path[^1]) && components.Count > 0;
        // A UNC path (Windows, two leading separators) keeps both of them as its root.
        bool unc = !drive && PathAST.IsWindows && path.Length >= 2 && PathAST.IsSep(path[0]) && PathAST.IsSep(path[1]);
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
    /// <summary>Path.GetFullPath(path, basePath): the path made absolute against basePath (an absolute path) and normalised, a trailing
    /// separator kept and a UNC path (Windows) taking no root. Not PathFullAST.FullPath(cwd, path), the one-argument form.</summary>
    internal static string FullPathFrom(string path, string basePath)
    {
        if (PathAST.HasDrive(path)) return PathNormalAST.NormalizeRooted(path);
        if (!PathAST.IsRooted(path)) return PathNormalAST.NormalizeRooted(PathAST.Combine(basePath, path));
        // A UNC path (Windows, two leading separators) already names its machine: it takes no root. Any other rooted path
        // takes its base's root: the drive, or the \server\share of a UNC base.
        static bool IsUnc(string cs) => PathAST.IsWindows && cs.Length >= 2 && PathAST.IsSep(cs[0]) && PathAST.IsSep(cs[1]);
        string baseRoot = "";
        if (PathAST.HasDrive(basePath)) baseRoot = basePath[..2];
        else if (IsUnc(basePath))
        {
            var parts = PathNormalAST.ResolveComponents(basePath.Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }));
            if (parts.Count >= 2) baseRoot = PathAST.Sep + PathAST.Sep + parts[0] + PathAST.Sep + parts[1];
        }
        return PathNormalAST.NormalizeRooted((IsUnc(path) ? "" : baseRoot) + path);
    }
}

/// <summary>
/// ArshuCore.SkillCatalog, the csharp side of lean4/ArshuCore/ArshuCore/SkillCatalogAST.lean: the catalog of skills a launcher shows on its first
/// page (PLAN_SKILLS_DOWNLOAD.md): the `"catalog"` object of a `skills.json` (version 2: pointers only, a description, a kind, how the skill is
/// obtained and links, never the skill's files), the rules each field keeps, the four groups (embedded, folder, local, remote), and the section of the
/// page that lists them. Functions of their arguments only: reading the files and the remote address is each tool's (SkillCatalogIOAST.cs). A core
/// file for `#:include ../ArshuCore/SkillCatalogAST.cs` (after JsonAST.cs, TextAST.cs, SkillCoreAST.cs, SkillRecordAST.cs, SkillFetchAST.cs and
/// CalendarAST.cs): no Main; a tool says `using static SkillCatalogAST;`. lean4's `htmlEncode` is WebUtility.HtmlEncode and `roundTripUtc` is
/// .NET's "o" format here (csharp/ToolsStructure/bclSubstitutes.json); lean4's String.length, take and drop count code points, so the length
/// rules count runes.
/// </summary>
static class SkillCatalogAST
{
    internal static class SkillCatalog
    {
        /// <summary>What a skill runs on the user's PC. Unknown is every word the catalog does not define: it is never read as markdown.</summary>
        public enum SkillKind { Markdown, Node, Native, Mixed, Unknown }

        /// <summary>How a skill is obtained.</summary>
        public enum SkillAccess { Free, Email, Paid }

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

        /// <summary>What the page warns of for a kind; "" for markdown, which the harness only reads.</summary>
        public static string KindWarning(SkillKind kind) => KindTexts(kind).Warning;

        /// <summary>The access's word on the page.</summary>
        public static string AccessWord(SkillAccess access) => access switch
        {
            SkillAccess.Free => "free",
            SkillAccess.Email => "by email",
            _ => "paid",
        };

        /// <summary>The lower-case extension of a file name, without its dot; "" when the name has none.</summary>
        public static string Extension(string file)
        {
            string[] parts = file.Split(".");
            return parts.Length >= 2 ? TextAST.AsciiLower(parts[^1]) : "";
        }

        /// <summary>A file the harness only reads.</summary>
        public static bool TextFile(string file) => Extension(file) is "md" or "txt";

        /// <summary>A file Node.js runs.</summary>
        public static bool ScriptFile(string file) => Extension(file) is "mjs" or "js" or "cjs";

        /// <summary>The kind the names of a skill's files show: markdown when every file is text, node when the others are all JavaScript, else
        /// unknown (no file at all is unknown too). The statement on the page for a skill no catalog describes.</summary>
        public static SkillKind KindOfFiles(IReadOnlyList<string> files) =>
            files.Count == 0 ? SkillKind.Unknown
            : files.All(TextFile) ? SkillKind.Markdown
            : files.All(file => TextFile(file) || ScriptFile(file)) ? SkillKind.Node
            : SkillKind.Unknown;

        /// <summary>One skill of a catalog. Source, Request, Payment and Price are "" when the entry has none.</summary>
        public sealed record CatalogEntry(string Name)
        {
            public string Description { get; init; } = "";
            public SkillKind Kind { get; init; } = SkillKind.Unknown;
            public SkillAccess Access { get; init; } = SkillAccess.Free;
            public bool IsDefault { get; init; }
            public string Source { get; init; } = "";
            public string Request { get; init; } = "";
            public string Payment { get; init; } = "";
            public string Price { get; init; } = "";
            public IReadOnlyList<string> Requires { get; init; } = Array.Empty<string>();
            public IReadOnlyList<string> Platforms { get; init; } = Array.Empty<string>();
            public IReadOnlyList<(string Name, string Url)> Links { get; init; } = Array.Empty<(string, string)>();

            /// <summary>Field by field, the lists by their items (lean4's derived BEq).</summary>
            public bool Equals(CatalogEntry? other) =>
                other is not null && Name == other.Name && Description == other.Description && Kind == other.Kind && Access == other.Access && IsDefault == other.IsDefault
                && Source == other.Source && Request == other.Request && Payment == other.Payment && Price == other.Price
                && Requires.SequenceEqual(other.Requires) && Platforms.SequenceEqual(other.Platforms) && Links.SequenceEqual(other.Links);

            public override int GetHashCode() => HashCode.Combine(Name, Description, Kind, Access, IsDefault, Source, Request, HashCode.Combine(Payment, Price, Requires.Count, Platforms.Count, Links.Count));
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

        /// <summary>The rules of an entry, each with the field it is about. A free skill alone may have a Source (a pointer to paid files must not be
        /// public) and be a default; an email skill has a Request, a paid one a Payment, and no other entry has either.</summary>
        public static List<(string Field, bool Ok)> EntryRules(CatalogEntry entry) => new()
        {
            ("name", SkillCore.IsSkillName(entry.Name)),
            ("description", PlainText(entry.Description) && CodePoints(entry.Description) <= DescriptionMax),
            ("source", entry.Source.Length == 0 || (entry.Access == SkillAccess.Free && SkillCore.ValidSkillsRemote(entry.Source))),
            ("default", !entry.IsDefault || entry.Access == SkillAccess.Free),
            ("request", entry.Access == SkillAccess.Email ? Mailto(entry.Request) : entry.Request.Length == 0),
            ("payment", entry.Access == SkillAccess.Paid ? HttpsLink(entry.Payment) : entry.Payment.Length == 0),
            ("price", Word(entry.Price) && (entry.Access == SkillAccess.Paid || entry.Price.Length == 0)),
            ("requires", entry.Requires.All(Word)),
            ("platforms", entry.Platforms.All(Word)),
            ("links", entry.Links.All(link => LinkNames.Contains(link.Name) && HttpsLink(link.Url))),
        };

        /// <summary>The field of the first rule an entry breaks; null when it keeps them all.</summary>
        public static string? EntryProblem(CatalogEntry entry) => EntryRules(entry).Where(rule => !rule.Ok).Select(rule => rule.Field).FirstOrDefault();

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

        /// <summary>The access a catalog's word names. No word means free only when the entry has a source; null otherwise.</summary>
        public static SkillAccess? AccessOf(string word, string source) => word switch
        {
            "free" => SkillAccess.Free,
            "email" => SkillAccess.Email,
            "paid" => SkillAccess.Paid,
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
            if (Text(value, "description") is not { } description) return (null, CatalogProblem.OfEntry(name, "description"));
            if (Text(value, "kind") is not { } kind) return (null, CatalogProblem.OfEntry(name, "kind"));
            if (Text(value, "source") is not { } source) return (null, CatalogProblem.OfEntry(name, "source"));
            if ((Text(value, "access") is { } word ? AccessOf(word, source) : null) is not { } access) return (null, CatalogProblem.OfEntry(name, "access"));
            if (Flag(value, "default") is not { } isDefault) return (null, CatalogProblem.OfEntry(name, "default"));
            if (Text(value, "request") is not { } request) return (null, CatalogProblem.OfEntry(name, "request"));
            if (Text(value, "payment") is not { } payment) return (null, CatalogProblem.OfEntry(name, "payment"));
            if (Text(value, "price") is not { } price) return (null, CatalogProblem.OfEntry(name, "price"));
            if (Texts(value, "requires") is not { } requires) return (null, CatalogProblem.OfEntry(name, "requires"));
            if (Texts(value, "platforms") is not { } platforms) return (null, CatalogProblem.OfEntry(name, "platforms"));
            if (Links(value) is not { } links) return (null, CatalogProblem.OfEntry(name, "links"));
            return (new CatalogEntry(name)
            {
                Description = description, Kind = KindOf(kind), Access = access, IsDefault = isDefault, Source = source, Request = request, Payment = payment,
                Price = price, Requires = requires, Platforms = platforms, Links = links,
            }, null);
        }

        /// <summary>One entry of a catalog, read and checked; the problem names the field it is refused for.</summary>
        public static (CatalogEntry? Entry, CatalogProblem? Problem) Entry(string name, JsonElement value)
        {
            var (entry, problem) = Read(name, value);
            if (problem != null) return (null, problem);
            string? field = EntryProblem(entry!);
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
        /// `skills.json` has only its `skills` map); a catalog is taken whole or not at all, so one wrong entry refuses it with the entry's name and field.</summary>
        public static (List<CatalogEntry>? Entries, CatalogProblem? Problem) Parse(string text)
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
                    var (entry, problem) = Entry(member.Name, member.Value);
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

        /// <summary>The entry of a skill no catalog describes: its description from its SKILL.md, its kind from the names of its files.</summary>
        public static CatalogEntry OfFiles(string name, string skillText, IReadOnlyList<string> files) =>
            new(name) { Description = Short(DescriptionOf(skillText)), Kind = KindOfFiles(files) };

        /// <summary>The entry of a skill the tool carries.</summary>
        public static CatalogEntry OfEmbedded(JointSkill skill) => OfFiles(skill.Name, skill.Text, SkillRecordAST.Files(skill).Select(file => file.Name).ToList());

        /// <summary>The entry of a skill an old manifest lists: a default free download.</summary>
        public static CatalogEntry OfListed(FolderSkill skill) => new(skill.Name) { Kind = KindOfFiles(skill.Files), IsDefault = true };

        /// <summary>A skill found on this PC besides the embedded ones: named in Skills of the defaults file or found in the skills folder. Present: its
        /// SKILL.md is there; SkillText its text and Files the names of the files beside it (both empty when it is not).</summary>
        public sealed record LocalSkill(string Name, bool Present, string SkillText, IReadOnlyList<string> Files);

        /// <summary>A row of the page: a skill in one group. Usable: a launch can start on it now.</summary>
        public sealed record SkillRow(CatalogEntry Entry, bool Usable);

        /// <summary>The embedded group: the skills the tool carries, always usable.</summary>
        public static List<SkillRow> EmbeddedRows(IReadOnlyList<JointSkill> embedded) => embedded.Select(skill => new SkillRow(OfEmbedded(skill), true)).ToList();

        /// <summary>The skills found on this PC besides the embedded ones, each with the path of its SKILL.md: those the defaults name (`known`, a
        /// path being read from the working folder), then the tool's folder skills that the skills folder holds (`held`).</summary>
        public static List<(string Name, string Path)> Found(IEnumerable<(string Name, string Path)> known, string workspaceDir, string skillsFolder, IEnumerable<string> held) =>
            known.Select(skill => (skill.Name, PathFromAST.FullPathFrom(skill.Path, workspaceDir)))
                .Concat(held.Select(name => (name, PathCombineAllAST.CombineAll(skillsFolder, name, "SKILL.md")))).ToList();

        /// <summary>The local group: the entries of the folder's own `skills.json` catalog alone, in its order, each usable when the skill is found in
        /// the folder (owner 2026-12-10). A folder without one lists none.</summary>
        public static List<SkillRow> LocalRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<LocalSkill> found) =>
            catalog.Select(entry => new SkillRow(entry, found.Any(skill => skill.Name == entry.Name && skill.Present))).ToList();

        /// <summary>The folder group: the skills found in the folder (the Skills of the defaults file and the skills folder) that the folder's
        /// `skills.json` does not list, in the order found (owner 2026-12-10: no skill is shown twice). A skill whose file is missing is listed as
        /// not usable, never hidden.</summary>
        public static List<SkillRow> FolderRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<LocalSkill> found) =>
            found.Where(skill => !catalog.Any(entry => entry.Name == skill.Name))
                .Select(skill => new SkillRow(OfFiles(skill.Name, skill.SkillText, skill.Files), skill.Present)).ToList();

        /// <summary>What the folder group says under its heading.</summary>
        public const string FolderNote = "Found in this folder: the Skills of the defaults file and the skills folder that skills.json does not list.";

        /// <summary>What the local group says under its heading: why the folder's `skills.json` is not used, else where its rows come from.</summary>
        public static string LocalNote(string problem) =>
            problem.Length != 0 ? problem : "Listed in skills.json of this folder.";

        /// <summary>The remote group: the catalog's entries in its order, then the skills of the old `skills` map that the catalog does not describe.
        /// Usable when the skill is embedded or found on this PC (`usable` holds those names).</summary>
        public static List<SkillRow> RemoteRows(IReadOnlyList<CatalogEntry> catalog, IReadOnlyList<FolderSkill> listed, IReadOnlyList<string> usable)
        {
            var others = listed.Where(skill => !catalog.Any(entry => entry.Name == skill.Name)).Select(OfListed);
            return catalog.Concat(others).Select(entry => new SkillRow(entry, usable.Contains(entry.Name))).ToList();
        }

        /// <summary>The names a launch can start on now: the embedded skills and the skills found on this PC whose file is there.</summary>
        public static List<string> Usable(IReadOnlyList<JointSkill> embedded, IReadOnlyList<LocalSkill> found) =>
            embedded.Select(skill => skill.Name).Concat(found.Where(skill => skill.Present).Select(skill => skill.Name)).ToList();

        /// <summary>The second address of the default catalog, tried when the first does not answer (owner decision 9: GitHub first).</summary>
        public const string SiteUrl = "https://launcher.arshucs.com/skills/skills.json";

        /// <summary>A catalog address a test may name: a local http address on 127.0.0.1 with a port, of link characters only.</summary>
        public static bool LocalUrl(string text) =>
            text.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) && text.Length > 17 && text[17..].All(IsLinkChar);

        /// <summary>The addresses the remote catalog is read from, in order. `named` is the value of JOINT_SKILLS_CATALOG: `off` reads none, an https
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
            RemoteKind.Off => "The remote catalog is not read (SkillsRemote is empty or JOINT_SKILLS_CATALOG is off).",
            RemoteKind.Read => $"Read from {state.Url} on {state.Date}.",
            RemoteKind.Old => $"The remote catalog could not be read now ({state.Why}): this is the list read from {state.Url} on {state.Date}.",
            RemoteKind.Unread => $"The remote catalog could not be read: {state.Url} ({state.Why}).",
            _ => $"The remote catalog at {state.Url} is not used: {state.Why}.",
        };

        /// <summary>Why the value of JOINT_SKILLS_CATALOG is not used; null when it is empty, `off` or an address that may be read.</summary>
        public static string? NamedProblem(string named) =>
            named.Length == 0 || named == "off" || HttpsLink(named) || LocalUrl(named) ? null
            : $"JOINT_SKILLS_CATALOG '{named}' is neither off, an https address nor an http://127.0.0.1:<port>/ address: it is not used.";

        /// <summary>Whether the remote address is asked now: there is one, and no cache that stands in for it.</summary>
        public static bool Asks(long now, CatalogCache? cache, IReadOnlyList<string> urls) =>
            urls.Count > 0 && !(cache != null && CacheUsed(now, urls, cache));

        /// <summary>The entries of a catalog text with the skills its old `skills` map lists (none when it has no such map).</summary>
        public static (List<CatalogEntry>? Entries, List<FolderSkill>? Listed, CatalogProblem? Problem) Listing(string text)
        {
            var (entries, problem) = Parse(text);
            if (problem != null) return (null, null, problem);
            var (skills, _) = SkillFetch.ParseManifest(text);
            return (entries, skills != null ? skills.ToList() : new List<FolderSkill>(), null);
        }

        /// <summary>Whether an answer is a catalog: only such an answer is kept.</summary>
        public static bool Keeps((string Url, string Text)? answer) => answer is { } a && Parse(a.Text).Problem == null;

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
        public static (RemoteState State, List<CatalogEntry> Entries, List<FolderSkill> Listed) FromCache(string why, CatalogCache cache)
        {
            var (entries, listed, problem) = Listing(cache.Text);
            if (problem != null || cache.Read == 0) return (RemoteState.OfUnread(cache.Url, Why(why, cache)), new List<CatalogEntry>(), new List<FolderSkill>());
            if (cache.Asked == cache.Read) return (RemoteState.OfRead(cache.Url, RoundTripUtc(cache.Read)), entries!, listed!);
            return (RemoteState.OfOld(cache.Url, RoundTripUtc(cache.Read), Why(why, cache)), entries!, listed!);
        }

        /// <summary>What the remote group shows: its state, the catalog's entries and the skills of the old map. `answer` is the address that answered
        /// now with its text (null: none was asked, or none answered, with `why`), `cache` what the cache file holds. An answer that is no catalog is
        /// said, not replaced by the cache; with no answer the cache for these addresses is shown, and with neither the first address and why.</summary>
        public static (RemoteState State, List<CatalogEntry> Entries, List<FolderSkill> Listed) RemoteOf(
            long now, (string Url, string Text)? answer, string why, CatalogCache? cache, IReadOnlyList<string> urls)
        {
            if (urls.Count == 0) return (RemoteState.Off(), new List<CatalogEntry>(), new List<FolderSkill>());
            if (answer is { } a)
            {
                var (entries, listed, problem) = Listing(a.Text);
                return problem != null
                    ? (RemoteState.OfRefused(a.Url, ProblemMessage(problem)), new List<CatalogEntry>(), new List<FolderSkill>())
                    : (RemoteState.OfRead(a.Url, RoundTripUtc(now)), entries!, listed!);
            }
            return cache != null && urls.Contains(cache.Url)
                ? FromCache(why, cache)
                : (RemoteState.OfUnread(urls[0], why), new List<CatalogEntry>(), new List<FolderSkill>());
        }

        /// <summary>The folder's own catalog (`text`: the content of its `skills.json`, null when it has none): its entries, and why it is not used ("" when
        /// it is, or there is none).</summary>
        public static (List<CatalogEntry> Entries, string Why) LocalOf(string file, string? text)
        {
            if (text == null) return (new List<CatalogEntry>(), "");
            var (entries, problem) = Parse(text);
            return problem == null ? (entries!, "") : (new List<CatalogEntry>(), $"{file} is not used: {ProblemMessage(problem)}.");
        }

        /// <summary>The mail a request for a skill opens: the catalog's address with the subject filled in (a skill name needs no encoding).</summary>
        public static string RequestLink(CatalogEntry entry) => $"{entry.Request}?subject=Skill%20request:%20{entry.Name}";

        /// <summary>A link of the page that opens in a new tab, so the first page stays in its own.</summary>
        public static string Anchor(string url, string label) =>
            $"<a href=\"{WebUtility.HtmlEncode(url)}\" target=\"_blank\" rel=\"noopener\">{WebUtility.HtmlEncode(label)}</a>";

        /// <summary>The skill whose row carries the "Send feedback" link.</summary>
        public const string FeedbackSkill = "joint-feedback";

        /// <summary>The "Send feedback" link of the joint-feedback row: a short mail without the log, which the skill adds. "" when there is no link.</summary>
        public static string FeedbackOffer(string feedbackLink) =>
            feedbackLink.Length == 0 ? ""
            : "<br>" + Anchor(feedbackLink, "Send feedback") + " now: a short mail with the launcher's facts. To send its log with it, load the skill.";

        /// <summary>What a row offers: the words that load a usable skill and the command that starts on it (and the joint-feedback row's mail link); a
        /// default download that the next launch fetches; where a free skill's files are; the request mail; the payment page.</summary>
        public static string Offer(string launch, string feedbackLink, SkillRow row)
        {
            var entry = row.Entry;
            if (row.Usable)
                return $"Say <code>load {WebUtility.HtmlEncode(entry.Name)}</code> to the harness, or start on it: <code>{WebUtility.HtmlEncode(launch)} --skill {WebUtility.HtmlEncode(entry.Name)}</code>" +
                    (entry.Name == FeedbackSkill ? FeedbackOffer(feedbackLink) : "");
            switch (entry.Access)
            {
                case SkillAccess.Email:
                    return "Not installed. " + Anchor(RequestLink(entry), "Ask for it by email");
                case SkillAccess.Paid:
                    return "Not installed. " + Anchor(entry.Payment, "Buy it" + (entry.Price.Length == 0 ? "" : $" ({entry.Price})"));
                default:
                    return entry.IsDefault ? "Not installed. A launch downloads it when the harness's skills folder lacks it."
                        : entry.Source.Length == 0 ? "Not available: its SKILL.md is not on this PC."
                        : $"Not installed. Its files are at <code>{WebUtility.HtmlEncode(entry.Source)}</code>.";
            }
        }

        /// <summary>A small label of a row.</summary>
        public static string Tag(string text) => $"<span class=\"tag\">{WebUtility.HtmlEncode(text)}</span>";

        /// <summary>A tag with a mark, which colours it: `warn` or `ok`.</summary>
        public static string MarkedTag(string mark, string text) => $"<span class=\"tag {mark}\">{WebUtility.HtmlEncode(text)}</span>";

        /// <summary>An optional line of a row: nothing when there is no text. `text` is markup already.</summary>
        public static string Line(string cls, string text) => text.Length == 0 ? "" : $"\n      <div class=\"{cls}\">{text}</div>";

        /// <summary>One row: the name with its kind, access and state, then the description, the kind's warning, what is needed, the offer and the links.</summary>
        public static string RowHtml(string launch, string feedbackLink, SkillRow row)
        {
            var entry = row.Entry;
            var needs = new List<string>();
            if (entry.Requires.Count > 0) needs.Add("Needs: " + string.Join(", ", entry.Requires));
            if (entry.Platforms.Count > 0) needs.Add("Runs on: " + string.Join(", ", entry.Platforms));
            string links = string.Join(" ", entry.Links.Select(link => Anchor(link.Url, link.Name)));
            return $"    <li class=\"skill\">\n      <div><strong>{WebUtility.HtmlEncode(entry.Name)}</strong> " +
                (entry.Kind == SkillKind.Markdown ? Tag(KindWord(entry.Kind)) : MarkedTag("warn", KindWord(entry.Kind))) + " " +
                Tag(AccessWord(entry.Access)) + " " +
                (row.Usable ? MarkedTag("ok", "installed") : Tag("not installed")) + "</div>" +
                Line("desc", WebUtility.HtmlEncode(entry.Description)) +
                Line("warn", WebUtility.HtmlEncode(KindWarning(entry.Kind))) +
                Line("desc", WebUtility.HtmlEncode(string.Join("; ", needs))) +
                Line("get", Offer(launch, feedbackLink, row)) +
                Line("links", links) + "\n    </li>\n";
        }

        /// <summary>One group: its heading with the count, its note (plain text) and its rows, or that it lists nothing.</summary>
        public static string GroupHtml(string launch, string feedbackLink, string title, string note, IReadOnlyList<SkillRow> rows) =>
            $"  <h2>{WebUtility.HtmlEncode(title)} ({rows.Count})</h2>\n" +
            (note.Length == 0 ? "" : $"  <p class=\"sub\">{WebUtility.HtmlEncode(note)}</p>\n") +
            (rows.Count == 0 ? "  <p class=\"sub\">None.</p>\n" : "  <ul class=\"skills\">\n" + string.Concat(rows.Select(row => RowHtml(launch, feedbackLink, row))) + "  </ul>\n");

        /// <summary>Where the section starts in the page.</summary>
        public const string SectionStart = "<!-- skills -->\n";

        /// <summary>Where the section ends in the page.</summary>
        public const string SectionEnd = "<!-- /skills -->\n";

        /// <summary>The styles of the section, inside the section so a page of any tool takes them with it.</summary>
        public const string Style =
            "  <style>\n" +
            "    h2 { font-size: 18px; margin: 32px 0 4px; } h3 { font-size: 15px; margin: 22px 0 2px; }\n" +
            "    ul.skills { list-style: none; padding: 0; margin: 8px 0; } li.skill { margin: 0 0 10px; padding: 10px 12px; background: var(--code); border-radius: 6px; }\n" +
            "    .tag { font-size: 12px; padding: 1px 6px; border-radius: 9px; border: 1px solid var(--muted); color: var(--muted); }\n" +
            "    .tag.ok { border-color: #2e7d32; color: #2e7d32; } .tag.warn { border-color: #b26a00; color: #b26a00; }\n" +
            "    .desc { color: var(--muted); font-size: 14px; } .warn { color: #b26a00; font-size: 14px; } .get, .links { font-size: 14px; margin-top: 4px; }\n" +
            "    li.skill code { background: var(--bg); }\n" +
            "  </style>\n";

        /// <summary>The section that lists the four groups. `launch` is the command that runs the tool; `feedbackLink` the mail link of the
        /// joint-feedback row ("" for none); `localNote` what the local group says under its heading (LocalNote).</summary>
        public static string Section(string launch, string feedbackLink, IReadOnlyList<SkillRow> embedded, IReadOnlyList<SkillRow> folders, IReadOnlyList<SkillRow> locals, IReadOnlyList<SkillRow> remotes, string localNote, RemoteState remote) =>
            SectionStart + Style +
            GroupHtml(launch, feedbackLink, "Embedded Skills", "Carried by this launcher.", embedded) +
            GroupHtml(launch, feedbackLink, "Folder Skills", FolderNote, folders) +
            GroupHtml(launch, feedbackLink, "Local Skills", localNote, locals) +
            GroupHtml(launch, feedbackLink, "Remote Skills", RemoteText(remote), remotes) +
            SectionEnd;

        /// <summary>The section from what a tool gathered: the skills it carries, the folder's own catalog (its file and content), the skills found on
        /// this PC, and what the remote group shows.</summary>
        public static string SectionOf(string launch, string feedbackLink, IReadOnlyList<JointSkill> embedded, string localFile, string? localText,
            IReadOnlyList<LocalSkill> found, (RemoteState State, List<CatalogEntry> Entries, List<FolderSkill> Listed) remote)
        {
            var localCatalog = LocalOf(localFile, localText);
            return Section(launch, feedbackLink, EmbeddedRows(embedded), FolderRows(localCatalog.Entries, found), LocalRows(localCatalog.Entries, found),
                RemoteRows(remote.Entries, remote.Listed, Usable(embedded, found)), LocalNote(localCatalog.Why), remote.State);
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

        /// <summary>A file's text when it is there, null when it is not.</summary>
        public static string? ReadIf(string file) => FileThere(file) ? Utf8.GetString(File.ReadAllBytes(file)) : null;

        /// <summary>A skill found on this PC with what the first page says of it: its SKILL.md's text and the names of the files beside it.</summary>
        public static SkillCatalog.LocalSkill LocalAt((string Name, string Path) found)
        {
            if (!FileThere(found.Path)) return new SkillCatalog.LocalSkill(found.Name, false, "", new List<string>());
            var beside = Directory.EnumerateFileSystemEntries(PathDirectoryAST.DirectoryName(found.Path)).Select(entry => Path.GetFileName(entry)).ToList();
            return new SkillCatalog.LocalSkill(found.Name, true, Utf8.GetString(File.ReadAllBytes(found.Path)), beside);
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
        public static (SkillCatalog.RemoteState State, List<SkillCatalog.CatalogEntry> Entries, List<FolderSkill> Listed) RemoteRead(
            string tag, string remote, string builtInRemote, string deskDir)
        {
            string named = Environment.GetEnvironmentVariable("JOINT_SKILLS_CATALOG") ?? "";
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

        /// <summary>The section of the first page that lists the skills: embedded, local and remote. `found` are the skills of this PC besides the
        /// embedded ones, each with the path of its SKILL.md; `feedbackLink` the mail link of the joint-feedback row ("" for none).</summary>
        public static string SectionRead(string tag, string launch, string feedbackLink, string workspaceDir, string deskDir, string remote, string builtInRemote,
            IReadOnlyList<JointSkill> embedded, IReadOnlyList<(string Name, string Path)> found)
        {
            string localFile = PathAST.Combine(workspaceDir, SkillFetch.ManifestName);
            return SkillCatalog.SectionOf(launch, feedbackLink, embedded, localFile, ReadIf(localFile), found.Select(LocalAt).ToList(),
                RemoteRead(tag, remote, builtInRemote, deskDir));
        }

        /// <summary>The first page with its list of skills. A list that cannot be made does not stop the launch: the page goes without it and the console
        /// says why.</summary>
        public static string Page(string tag, string launch, string feedbackLink, string page, string workspaceDir, string deskDir, string remote, string builtInRemote,
            IReadOnlyList<JointSkill> embedded, IReadOnlyList<(string Name, string Path)> found)
        {
            try
            {
                return SkillCatalog.WithSection(page, SectionRead(tag, launch, feedbackLink, workspaceDir, deskDir, remote, builtInRemote, embedded, found));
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
/// ArshuCore.Feedback, the csharp side of lean4/ArshuCore/ArshuCore/FeedbackAST.lean: what the joint-feedback skill and a launcher's `--feedback`
/// and `--feedback-send` compute (PLAN_SKILLS_DOWNLOAD.md, section "joint-feedback"): the mail link (`mailto:` with the subject and the body
/// percent-encoded, cut to the length Windows hands to a mail program), the redaction of a log (the home folder, the user's name between two
/// separators, the value after a secret's marker), the feedback file's text and the mail's body (the first page's "Send feedback" link is on the joint-feedback row,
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

        /// <summary>Where a secret's value ends: a space, a tab, a line end, a quote, or a separator of a query, a list or markup.</summary>
        public static bool Stop(char c) =>
            c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '"' || c == '\'' || c == '&' || c == ',' || c == ';' || c == '<' || c == '>';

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

        /// <summary>The log every launcher keeps of the lines it prints, in its session folder (.joint/&lt;tool&gt;/).</summary>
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
    }
}

/// <summary>
/// ArshuCore.LauncherLog, the csharp side of lean4/ArshuCore/ArshuCore/LauncherLogAST.lean: the log every launcher keeps of the lines it prints
/// (PLAN_SKILLS_DOWNLOAD.md, slice 3). The launcher's Console.Out is passed through a writer that prints each text and keeps each line it ends,
/// with its UTC time, in `.joint/&lt;tool&gt;/launcher.log`. Lines printed before the session folder is known are held and written once it is;
/// a log grown past its limit is cut when it is opened. The log stays on the PC: it is redacted only when feedback is sent. Every decision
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

        /// <summary>Takes a printed text: the lines it ends are written to the log (held while the folder is not known); the rest waits for its
        /// end. A log that cannot be written stops, and the real Console.Out says why, once.</summary>
        public static void TakeText(string tag, LauncherLogHandle log, string text)
        {
            long ticks = (DateTime.UtcNow - DateTime.UnixEpoch).Ticks;
            string? failure = null;
            lock (log.State)
            {
                LauncherLogState s = log.State;
                if (s.Stopped) return;
                var (lines, rest) = FeedbackAST.Feedback.LauncherLogSplit(s.Pending, text);
                string kept = string.Concat(lines.Select(line => FeedbackAST.Feedback.LauncherLogLine(ticks, line)));
                s.Pending = rest;
                if (s.File is not string file)
                {
                    if (lines.Count != 0) s.Held.Add(kept);
                }
                else if ((lines.Count == 0 ? null : WriteLines(file, kept)) is string reason)
                {
                    s.Pending = "";
                    s.File = null;
                    s.Held = new();
                    s.Stopped = true;
                    failure = FeedbackAST.Feedback.LauncherLogFailedLine(tag, file, reason);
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
            lock (log.State)
            {
                LauncherLogState s = log.State;
                if (s.Stopped || s.File != null) return;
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
            lock (log.State) return !log.State.Stopped && log.State.File == null;
        }

        /// <summary>Whether the last text printed did not end its line.</summary>
        public static bool Unended(LauncherLogHandle log)
        {
            lock (log.State) return log.State.Pending.Length != 0;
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
/// A core file for `#:include ../ArshuCore/HostLayoutAST.cs`: pure static members, no Main; a tool says `using static HostLayoutAST;`.
/// </summary>
static class HostLayoutAST
{
    /// <summary>How long a window may take to appear.</summary>
    internal static readonly TimeSpan WindowWait = TimeSpan.FromSeconds(30);

    /// <summary>The narrowest ratio a side-by-side layout gives the terminal.</summary>
    internal const string NarrowestRatio = "1:2";

    internal static string NeverAppeared(string what) => $"Error: {what} did not appear within {WindowWait.TotalSeconds:0}s.";

    /// <summary>The terminal window the session opened, so ending the session can close it.</summary>
    internal abstract record TerminalWindow
    {
        internal sealed record Windows(IntPtr Handle) : TerminalWindow;
        internal sealed record X11(IntPtr Window) : TerminalWindow;
        internal sealed record Mac(string Window, string Tty) : TerminalWindow;
    }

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
/// ArshuCostAST: ArshuCostAST.cs (tested and published, left unchanged) restructured as the shape a lean4 port proves:
/// the parsing of the command line, of the transcripts, the store and the ledger, the pricing, the merge, the grouping
/// and every rendering are functions of their input alone (a transcript arrives as its lines, a folder test as a
/// predicate), and the effects (reading the files, the store write, the ccusage process, the watcher, the console) sit
/// around them in Run, CollectAndMerge, ReadLive and Watch. The same command line, output and files as ArshuCostAST.cs.
///
/// The cost reader of the joint tools. It lists every harness session (Claude Code, codex, pi) whose working folder is
/// the given folder, whoever started it, one row per (session, model), newest first, with a TOTAL row, as a markdown
/// table (or --json). The history lives in the folder itself, in &lt;folder&gt;/.joint-cost/: launches.jsonl (written by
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
    private const string StoreFolder = ".joint-cost";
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
            else if (!(b == 0 || b == 9 || b == 11 || b == 12 || b == 32 || b == 0xEF || b == 0xBB || b == 0xBF)) SeenContent = true;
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
        if (TimestampLiteral('.', cs) is not { } r) return (0, cs);
        int count = r.TakeWhile(char.IsAsciiDigit).Count();
        if (count == 0) return null;
        long fraction = r[..count].PadRight(7, '0').Take(7).Aggregate(0L, (n, c) => n * 10 + (c - '0'));
        return (fraction, r[count..]);
    }

    /// <summary>What ends a timestamp after its time: nothing, Z, or +HH[:mm] / -HH[:mm], as the seconds east of UTC (lean4 timestampOffset).</summary>
    internal static long? TimestampOffset(string cs)
    {
        if (cs.Length == 0 || cs == "Z") return 0;
        char sign = cs[0];
        if ((sign != '+' && sign != '-') || TimestampDigits(2, cs[1..]) is not { } hour) return null;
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
        return IsSeparator(y[^1]) || IsSeparator(x[y.Length]);
    }

    private static bool IsSeparator(char c) => IsSep(c);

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
            SetEntry(costs, file.Length >= 36 ? file[^36..] : file, c);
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
            if (kind != "Launcher" && kind != "Session" && kind != "Editor" && kind != AttachKind) return (null, new CostError.LaunchKind(path, line, kind!));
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
        var pairs = new List<(TimeSpan Gap, (string, string) Key, LaunchEntry LaunchEntry)>();
        foreach (var s in sessions)
            foreach (LaunchEntry l in launches)
            {
                TimeSpan gap = s.First - l.StartUtc;
                bool attach = l.Kind == AttachKind;
                if (l.Harness == s.Key.Harness && SameFolder(l.Folder, s.Folder) && (attach ? gap <= TimeSpan.Zero : gap >= TimeSpan.Zero && gap <= MatchWindow))
                    pairs.Add((attach ? -gap : gap, s.Key, l));
            }
        var matched = new Dictionary<(string, string), LaunchEntry>();
        var used = new HashSet<LaunchEntry>();
        foreach (var p in pairs.OrderBy(p => p.Gap))
        {
            if (matched.ContainsKey(p.Key) || used.Contains(p.LaunchEntry)) continue;
            matched[p.Key] = p.LaunchEntry;
            used.Add(p.LaunchEntry);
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
            // joint bar shows. No session yet: the default group, empty.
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
        var opened = OpenAttached(sessions, AttachPool(launches.Concat(theirs), source), harness, folder);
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
        return member == true ? new List<string> { file } : new List<string>();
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

    /// <summary>The rows and skipped records of the transcript's records before a time: none for an empty prefix, which has no timestamps to
    /// make a session of.</summary>
    internal static (List<Usage> Rows, List<string> Skipped) AttachBefore(Func<IEnumerable<string>, ((List<Usage> Rows, List<string> Skipped)? Result, CostError? Error)> scan, IEnumerable<string> lines, DateTimeOffset t)
    {
        var (result, error) = EmptyBefore(scan(LinesBefore(lines, t)));
        Raise(error);
        return result!.Value;
    }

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
        var table = own.SelectMany(w => w.Until is { } until ? new[] { w.From, until } : new[] { w.From }).Select(t => (t, AttachBefore(scan, lines, t))).ToList();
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

    /// <summary>What one source folder's attached sessions give <paramref name="folder"/> (ReadAttached).</summary>
    internal static (List<Usage> Rows, List<string> Skipped) ReadSourceAttached(string folder, List<string> harnesses, string home, DateTimeOffset now, List<LaunchEntry> launches, Func<string, string>? ccusageOf, string source)
    {
        var theirs = ReadLaunches(Combine(Combine(source, StoreFolder), LaunchesFile));
        var pool = AttachPool(launches.Concat(theirs), source);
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
        var pool = DetachPool(launches, folder);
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

    /// <summary>The watcher of one harness until it ends.</summary>
    private static int RunWatch(CostArgs a, string folder, string home, (string Harness, TimeSpan Interval, TimeSpan Idle) target)
    {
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
    /// <summary>Path.GetPathRoot(path).Length under the rule of one operating system (windows: the Windows rule, with drives, network roots and the
    /// backslash; else the slash alone). The system is an argument, so either rule is reachable on any build.</summary>
    internal static int PathRootLengthOn(bool windows, string path)
    {
        if (!windows) return path.Length > 0 && path[0] == '/' ? 1 : 0;
        if (path.Length >= 2 && path[1] == ':') return !char.IsAsciiLetter(path[0]) ? 0 : path.Length >= 3 && path[2] is '/' or '\\' ? 3 : 2;
        if (path.Length >= 2 && path[0] is '/' or '\\' && path[1] is '/' or '\\')
        {
            int server = 0;
            while (2 + server < path.Length && path[2 + server] is not ('/' or '\\')) server++;
            int afterServer = 2 + server;
            int share = 0;
            while (afterServer + 1 + share < path.Length && path[afterServer + 1 + share] is not ('/' or '\\')) share++;
            return 2 + server + (afterServer >= path.Length ? 0 : 1) + share;
        }
        return path.Length > 0 && path[0] is '/' or '\\' ? 1 : 0;
    }

    /// <summary>Path.GetPathRoot(path).Length: the rule of the operating system of the build.</summary>
    internal static int PathRootLength(string path) => PathRootLengthOn(PathAST.IsWindows, path);

    /// <summary>Path.GetFullPath(path) for a working folder cwd: a relative path under it, "." and ".." resolved, the OS's separator.</summary>
    internal static string FullPath(string cwd, string path)
    {
        bool rooted = path.Length > 0 && PathAST.IsSep(path[0]);
        string joined =
            PathAST.HasDrive(path) ? path
            : rooted ? (PathAST.IsWindows && PathAST.HasDrive(cwd) && (path.Length < 2 || !PathAST.IsSep(path[1])) ? cwd[..2] + path : path)
            : PathAST.Combine(cwd, path);
        int rootLength = PathRootLength(joined);
        string root = new string(joined[..rootLength].Select(c => PathAST.IsSep(c) ? PathAST.Sep[0] : c).ToArray());
        var kept = new List<string>();
        foreach (string segment in joined[rootLength..].Split(PathAST.IsWindows ? new[] { '/', '\\' } : new[] { '/' }))
        {
            if (segment == "" || segment == ".") continue;
            if (segment == "..") { if (kept.Count > 0) kept.RemoveAt(kept.Count - 1); continue; }
            kept.Add(segment);
        }
        string separator = root.Length > 0 && !(PathAST.IsSep(root[^1]) || kept.Count == 0) ? PathAST.Sep : "";
        return root + separator + string.Join(PathAST.Sep, kept);
    }
}

/// <summary>
/// A one-shot, command-line launcher for a joint session: a terminal running an AI harness (claude, codex or pi) and a
/// shared Chromium-based browser splitting the primary monitor's work area (side by side or stacked, in a chosen
/// ratio), with the DevTools protocol on 127.0.0.1:9222 so the harness's browser tools act on the window the user
/// watches. It opens both windows and exits: no panel, no capture, no background process.
/// The terminal starts the
/// harness on a skill (--skill, else DefaultSkill, else joint-launcher, which asks what to do; --skillargs is the
/// skill's own arguments). --group names the session group the launch is tracked in (default Default): the cost
/// reader (ArshuCostAST.cs) totals every session of a group, whatever launch started it.
///
/// Repository-independent: copy this file and the skills folder into any folder (a repository or not) on Windows,
/// macOS or Linux and run it from there with .NET 10+. It needs no package. ArshuBuild.cs compiles it to the
/// NativeAOT single file runJointLauncher-&lt;os&gt;-&lt;arch&gt; (e.g. runJointLauncher-win-x64.exe), which runs the
/// same way without .NET; the help, the doctor and the skills name whichever was run (LaunchCommand). It embeds the skills joint-launcher-install and joint-launcher-doctor (EmbeddedSkills), takes joint-launcher
/// and joint-browser (FolderSkills) from the nearest skills folder at or above it (absent, the install skill downloads them from
/// SkillsRemote in runJointLauncher.json) and writes them to the harness's skills folder
/// there when missing, never over a copy already there; other skills are named in runJointLauncher.json with their
/// SKILL.md path. Launching checks, in order: the harness is supported and installed (else it says how to install it
/// and stops), the skills are in place, then what the session needs (a terminal and a browser). Anything of
/// that missing starts the harness in the launcher's own console on joint-launcher-install (a bootstrap) instead.
///
/// A launch opens no second terminal unless asked to. Inside a harness (CallingHarness), or started by any other program (input that
/// is no console), the caller's harness is the session's: the browser opens beside its terminal, or over the whole work
/// area when that window cannot be moved, nothing else starts, and what is missing is printed with its fix. A named
/// harness only says whose skills folder gets the embedded skills; it need not be on PATH. From a plain terminal the
/// harness starts in that terminal, beside the browser. --newterminal opens a terminal of its own instead, and so does a
/// harness named inside another one, whose terminal then stays where it is.
///
/// runJointLauncher.json (beside where it runs, per machine; created on the first session) holds the defaults for
/// --harness, --skill, --position and --ratio, Skills and DefaultBrowser; a --skill, --position or --ratio given on the command
/// line becomes the new default once the session opens.
///
/// The session records where its browser is (&lt;working folder&gt;/.joint/joint-launcher/session.json: cdp, harness, skill,
/// skipHarness) for a skill to attach to.
///
/// Platforms (run it from the desktop session, not over ssh): Windows (Windows Terminal, Win32 placement), macOS
/// (Terminal.app through AppleScript, the browser placed by its window flags) and Linux (gnome-terminal, konsole,
/// xfce4-terminal or xterm; on X11 both windows are placed through libX11, on Wayland both open unplaced).
///
/// Usage: dotnet run csharp/ArshuLauncher/runJointLauncher.cs -- (or runJointLauncher-&lt;os&gt;-&lt;arch&gt;) [--harness claude|codex|pi] [--skill <name>] [--skillargs "<args>"]
///        [--position left:right|right:left|top:bottom|bottom:top] [--ratio 1:4]
/// </summary>
class RunJointLauncher
{
    // The DevTools port: 9222 (the port browser MCP servers attach to), or the one JOINT_CDP_PORT names - a test run beside another joint session gives its tool another port;
    // a value that is no port is an error (CdpPortError), never a fallback to 9222.
    private static readonly int CdpPort = ReadCdpPort(out CdpPortError);
    private static readonly string? CdpPortError;
    static int ReadCdpPort(out string? error)
    {
        error = null;
        string? text = Environment.GetEnvironmentVariable("JOINT_CDP_PORT");
        if (string.IsNullOrEmpty(text)) return 9222;
        if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port) && port is >= 1024 and <= 65535) return port;
        error = $"Error: JOINT_CDP_PORT '{text}' is not a port: a whole number from 1024 to 65535.";
        return 9222;
    }
    private const string TerminalWindowClass = "CASCADIA_HOSTING_WINDOW_CLASS";
    private const string ConsoleWindowClass = "ConsoleWindowClass";
    private const string ChromeWindowClass = "Chrome_WidgetWin_1";
    private const string DefaultsFileName = "runJointLauncher.json";
    // This file by its path from the workspace (the current folder), as `dotnet run` takes it from there.
    private static string LauncherSourcePath => Path.GetRelativePath(Directory.GetCurrentDirectory(), (string)AppContext.GetData("EntryPointFilePath")!).Replace('\\', '/');
    // Run from source, the SDK sets EntryPointFilePath; the published single-file binary (ArshuBuild.cs) has none.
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
    sealed record JointSkill(string Name, string Text, string HelperName = "", string HelperText = "")
    {
        /// <summary>The files the skill folder holds: SKILL.md, and the helper when the skill has one.</summary>
        public IEnumerable<(string Name, string Text)> Files()
        {
            yield return ("SKILL.md", Text);
            if (HelperName.Length > 0) yield return (HelperName, HelperText);
        }
    }

    // The skill the harness starts on when no skill is given: it lists the available skills and loads the chosen one.
    private const string ChooserSkill = "joint-launcher";
    // The skill a bootstrap starts on (the harness in the launcher's console) when the session cannot open yet.
    private const string InstallSkill = "joint-launcher-install";
    // The session group a launch is tracked in when --group names none (the cost reader's DefaultGroup).
    private const string DefaultGroup = "Default";
    private const string DoctorSkill = "joint-launcher-doctor";
    // The skill that gathers the launcher's log and opens a mail to the author (--feedback, --feedback-send).
    private const string FeedbackSkill = "joint-feedback";
    // Drives the shared browser with Playwright (its helper browser.mjs beside SKILL.md); the same skill in runJointSession.cs.
    private const string BrowserSkill = "joint-browser";
    // The skills not embedded: a launch copies them from the tracked skills folder (FindSkillsFolder), one source for every tool.
    private const string SkillsFolderName = "skills";
    private static readonly FolderSkill[] FolderSkills = { new(ChooserSkill, new[] { "SKILL.md" }), new(BrowserSkill, new[] { "SKILL.md", "browser.mjs" }) };

    /// <summary>
    /// The launcher's defaults (runJointLauncher.json); an empty DefaultHarness makes --harness mandatory. Skills names
    /// the skills besides the embedded ones, each with its SKILL.md path (relative to the launch folder unless
    /// absolute); one is offered only while that file exists. DefaultBrowser is "" (Google Chrome, on every OS), "auto"
    /// (FindBrowser's order) or the path of a Chromium-based browser.
    /// </summary>
    sealed record JointDefaults(string DefaultHarness, string DefaultSkill, string DefaultPosition, string DefaultRatio,
        IReadOnlyDictionary<string, string> Skills, string DefaultBrowser, string SkillsRemote);

    private static readonly JointDefaults InitialDefaults = new("", "", "left:right", "1:2", new Dictionary<string, string>(), "", "https://raw.githubusercontent.com/Arshu/ArshuLauncher/main/skills");
    private static readonly string[] DefaultsKeys = { "DefaultHarness", "DefaultSkill", "DefaultPosition", "DefaultRatio", "DefaultBrowser" };

    /// <summary>Every line the launcher prints is kept, with its UTC time, in .joint/joint-launcher/launcher.log (LauncherLogAST): the log is told the
    /// session folder once it is known and is finished however Main returns; the cost reader it carries keeps none (the cost bar runs it every few seconds).</summary>
    static int Main(string[] args)
    {
#if EMBEDDED_COST
        // The NativeAOT binary carries the cost reader (ArshuBuildAST.cs compiles ArshuCostAST.cs into it): --cost runs it, so the
        // watcher and the joint skills need no script and no .NET. The script form of this tool has no such mode.
        if (args.Length > 0 && args[0] == "--cost") return ArshuCostAST.Launch(args[1..]);
#endif
        var log = LauncherLog.Start("joint-launcher");
        try
        {
            if (CdpPortError != null)
            {
                Console.WriteLine(CdpPortError);
                return 1;
            }
            string? harnessName = null, skillName = null, skillArgs = null, position = null, ratio = null, groupName = null;
            bool doctor = false, newTerminal = false, showStatusPage = false, feedback = false, feedbackSend = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a is "--help" or "-h") { PrintUsage(); return 0; }
                if (a == "--doctor") doctor = true;
                else if (a == "--newterminal") newTerminal = true;
                else if (a == "--status-page") showStatusPage = true;
                else if (a == "--feedback") feedback = true;
                else if (a == "--feedback-send") feedbackSend = true;
                else if (a is "--harness" or "--skill" or "--skillargs" or "--position" or "--ratio" or "--group")
                {
                    if (++i >= args.Length)
                    {
                        Console.WriteLine($"Error: {a} needs a value.");
                        PrintUsage();
                        return 1;
                    }
                    if (a == "--harness") harnessName = args[i].ToLowerInvariant();
                    else if (a == "--skill") skillName = args[i];
                    else if (a == "--skillargs") skillArgs = args[i].Trim();
                    else if (a == "--position") position = args[i].ToLowerInvariant();
                    else if (a == "--group") groupName = args[i].Trim();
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
            bool skipHarness = !doctor && !newTerminal && (caller != null || Console.IsInputRedirected);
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
            LauncherLog.OpenFolder("joint-launcher", log, SessionFolder("joint-launcher"));
            // The harness and the joint skills it runs (the browser's cost bar) find the cost reader through this variable (the script
            // ArshuCostAST.cs, or this binary when it carries the reader): they run in the user's folder, which seldom holds it, while
            // the launcher knows where it is.
            if (FindCostReader() is string costReader) Environment.SetEnvironmentVariable("JOINT_COST_READER", costReader);
            string defaultsFile = Path.Combine(workspaceDir, DefaultsFileName);
            if (doctor) return Doctor(workspaceDir, defaultsFile, harnessName);
            // --feedback and --feedback-send open no session: they write the feedback file, or open a mail for it (joint-feedback).
            if (feedback) return WriteFeedback(workspaceDir, defaultsFile);
            if (feedbackSend) return SendFeedback();
            JointDefaults? defaults = ReadDefaults(defaultsFile, out string defaultsError);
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
                Console.WriteLine("[joint-launcher] side by side the terminal takes at least 1:2: using 1:2.");
                (terminalPart, browserPart, ratio, defaultsChanged) = (1, 2, "1:2", true);
            }

            bool isWindows = OperatingSystem.IsWindows(), isMac = OperatingSystem.IsMacOS(), isLinux = OperatingSystem.IsLinux();
            if (!isWindows && !isMac && !isLinux)
            {
                Console.WriteLine("Error: runJointLauncher lays out its windows on Windows, macOS and Linux only.");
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
                // No skill starts the harness on joint-launcher, which asks the user which skill to load.
                startSkill = skillName.Length == 0 ? ChooserSkill : skillName;
                skillFile = SkillFile(workspaceDir, harness!, defaults, startSkill);
                if (skillFile == null)
                {
                    Console.WriteLine($"Error: {UnknownSkill(startSkill, defaultsFile, defaults)}.");
                    return 1;
                }
            }
            // A folder skill neither the harness's skills folder nor the skills folder holds is downloaded (not by --doctor, which changes nothing).
            if (harness != null && LostSkills(workspaceDir, harness, FindSkillsFolder()).Count > 0) FetchMissingSkills(FindSkillsFolder(), defaults.SkillsRemote);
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
            else Console.WriteLine($"[joint-launcher] no harness named: the skills step is skipped (--harness {HarnessNames()} installs {BrowserSkill} for the calling session).");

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
                    Console.WriteLine("[joint-launcher] " + skillNotice);
                    title = "Joint session";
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
                    title = $"Joint session - {startSkill}";
                }
            }

            // A session opens a terminal of its own only on --newterminal.
            bool hereTerminal = !skipHarness && !newTerminal;
            bool opensTerminal = newTerminal;

            // 4-5. What the session needs besides the harness. Anything missing is no refusal: the harness starts in this
            // console on joint-launcher-install (a bootstrap) to set it up, and the next launch opens the session. Inside its caller
            // this console is the caller's shell, so what is missing is only printed with its fix.
            var missing = new List<string>();
            void Missing(string token, string why)
            {
                missing.Add(token);
                Console.WriteLine($"[joint-launcher] missing {token}: {why}");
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
            else Console.WriteLine($"[joint-launcher] browser: {foundBrowser} ({browserFound})");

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

            string deskDir = SessionFolder("joint-launcher");
            string profileDir = Path.Combine(deskDir, "profile");
            string sessionFile = Path.Combine(deskDir, "session.json");
            if (isMac) CloseWindowlessBrowser(sessionFile);
            if (PortAnswers(CdpPort))
            {
                Console.WriteLine($"Error: 127.0.0.1:{CdpPort} is already in use (a joint session's browser, or another browser started with " +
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
            if (placeWindows && !opensTerminal) moveCaller = FindCallerTerminal(chain, out callerWhy);
            Rect terminalArea = default, browserArea = default;
            if (placeWindows && !opensTerminal && moveCaller == null)
            {
                browserArea = work;
                Console.WriteLine($"[joint-launcher] work area {work.Right - work.Left}x{work.Bottom - work.Top} at {work.Left},{work.Top}: the browser alone ({callerWhy})");
            }
            else if (placeWindows)
            {
                Layout(work, position, terminalPart, browserPart, out terminalArea, out browserArea);
                Console.WriteLine($"[joint-launcher] work area {work.Right - work.Left}x{work.Bottom - work.Top} at {work.Left},{work.Top}, {position} {ratio}: " +
                                  $"terminal {terminalArea.Right - terminalArea.Left}x{terminalArea.Bottom - terminalArea.Top} | " +
                                  $"browser {browserArea.Right - browserArea.Left}x{browserArea.Bottom - browserArea.Top}");
            }
            else
                Console.WriteLine($"[joint-launcher] Wayland lets no app place windows: {(skipHarness ? "the browser opens" : "the terminal and the browser open")} where the desktop puts them; " +
                                  "arrange them yourself, or log in to an X11 session for the layout.");
            // Browser first, as with a terminal of its own; this terminal moves once the session can open.
            void MoveCaller()
            {
                if (moveCaller?.Invoke(terminalArea) is string moveError) Console.WriteLine($"[joint-launcher] {moveError}");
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
                      (isWindows ? "" : $"\nIts output ({browserLog}):\n{TailOf(browserLog)}")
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
            StartCostBar(workspaceDir, harness?.Name);
            // Only an opened session makes its command-line choices the defaults, so a refused run changes nothing.
            // A run that starts no harness does not create the file.
            if (defaultsChanged || (!skipHarness && !File.Exists(defaultsFile)))
            {
                WriteDefaults(defaultsFile, defaults with { DefaultSkill = "", DefaultPosition = position, DefaultRatio = ratio });
                Console.WriteLine($"[joint-launcher] defaults saved to {defaultsFile}: skill {(skillName.Length == 0 ? "(none: " + ChooserSkill + " asks)" : skillName)}, position {position}, ratio {ratio}");
            }

            Console.WriteLine($"[joint-launcher] browser pid {browser.Id} on CDP 127.0.0.1:{CdpPort}; session file {sessionFile}");
            if (skipHarness)
            {
                Console.WriteLine($"[joint-launcher] done: the browser stays open on its own; attach from your harness with {BrowserSkill} (CDP http://127.0.0.1:{CdpPort}) and close it to end the session.");
                return 0;
            }
            if (hereTerminal)
            {
                Console.WriteLine($"[joint-launcher] this terminal starts {harness!.Name} {SkillCore.OnSkill(skillPrompt)}; exiting it closes the browser.");
                // Windows ends this process as soon as the handler returns, so closing the console closes the browser in the handler.
                using var hungUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => CloseSession(browser));
                int exitCode = RunHarnessHere(workspaceDir, harness, harnessPath!, skillPrompt, new List<string>());
                CloseSession(browser);
                RemoveSessionFile(sessionFile);
                return exitCode;
            }
            Console.WriteLine($"[joint-launcher] the {position.Split(':')[0]} terminal starts {harness!.Name} {SkillCore.OnSkill(skillPrompt)}");
            Console.WriteLine("[joint-launcher] done: the windows stay open on their own; close them to end the session.");
            return 0;
        }
        finally
        {
            LauncherLog.Finish("joint-launcher", log, () => SessionFolder("joint-launcher"));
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
        catch (IOException e) { Console.WriteLine($"[joint-launcher] {sessionFile} stays behind: {e.Message}"); }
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
    /// Appends one line to the launch ledger (.joint-cost/launches.jsonl in the workspace folder) for the harness about
    /// to start, then starts the cost reader's watcher on that folder, detached. Null, or the error naming the file and the cause.
    /// </summary>
    static string? RecordLaunch(string harness, string skill, string workspaceDir, string group)
    {
        string dir = Path.Combine(workspaceDir, ".joint-cost");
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
                json.WriteString("tool", "runJointLauncher");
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
            Console.WriteLine($"[joint-cost] {CostReaderAST.CostReaderMissing}");
            return null;
        }
        // The watcher outlives this tool and holds none of its streams; it is not waited for.
        var (readerFile, args) = CostCommand(reader, "--watch", "--folder", workspaceDir, "--harness", harness);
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

    /// <summary>How the reader runs: "dotnet run ArshuCostAST.cs -- args" for the script, "&lt;binary&gt; --cost args" for the reader
    /// a binary carries. The two ways to ship this tool stay independent: the script needs the .cs beside it (or in ../ArshuCost)
    /// and the binary needs nothing.</summary>
    static (string File, List<string> Args) CostCommand(string reader, params string[] args)
    {
        bool script = reader.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        var list = script ? new List<string> { "run", reader, "--" } : new List<string> { "--cost" };
        // A tool script that carries the reader (the inlined single file, run with dotnet) takes it behind --cost, as the binary does;
        // the reader's own script takes the arguments directly.
        if (script && !Path.GetFileName(reader).Equals("ArshuCostAST.cs", StringComparison.OrdinalIgnoreCase)) list.Add("--cost");
        list.AddRange(args);
        return (script ? "dotnet" : reader, list);
    }

#if EMBEDDED_COST
    /// <summary>This tool itself: the cost reader is compiled into the binary, or inlined into the single file run with dotnet (then its path is the entry file's).</summary>
    static string? FindCostReader() => AppContext.GetData("EntryPointFilePath") as string ?? Environment.ProcessPath;
#else
    /// <summary>The cost reader (ArshuCostAST.cs) beside this tool, else in ../ArshuCost; null when neither has it.</summary>
    static string? FindCostReader()
    {
        foreach (var candidate in CostReaderAST.CostReaderCandidates(ToolDir()))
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
    static Func<Rect, string?>? FindCallerTerminal(List<(int Pid, string Name)> chain, out string why)
    {
        why = "";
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
    $marker = 'joint-' + [guid]::NewGuid().ToString('N')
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
    static string? OpenWindowsTerminal(string workspaceDir, string title, string harnessCommand, string skillPrompt, Rect area)
    {
        var terminalsBefore = new HashSet<IntPtr>(TopLevelWindows(TerminalWindowClass));
        var wt = new ProcessStartInfo("wt.exe") { UseShellExecute = true };
        foreach (var arg in new[] { "-w", "new", "-d", workspaceDir, "--title", title, "cmd.exe", "/k", harnessCommand })
            wt.ArgumentList.Add(arg);
        if (skillPrompt.Length > 0) wt.ArgumentList.Add(skillPrompt);
        // wt.exe hands the window to WindowsTerminal.exe and exits, so the new window is found as the one that was not
        // there before.
        Process.Start(wt)?.Dispose();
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
        if (!firstRun) Console.WriteLine($"runJointLauncher doctor ({os}, {RuntimeInformation.OSArchitecture}, .NET {Environment.Version}) in {workspaceDir}");
        Check(isWindows || isMac || isLinux, $"platform {os}", "use Windows, macOS or Linux");
        if (FromSource) Check(Environment.Version.Major >= 10, $".NET {Environment.Version} runs file-based apps (dotnet run file.cs)", "install the .NET 10 SDK or later: https://dotnet.microsoft.com/download");
        JointDefaults? defaults = ReadDefaults(defaultsFile, out string defaultsError);
        Check(defaults != null, File.Exists(defaultsFile) ? $"{DefaultsFileName} readable" : $"{DefaultsFileName} (created on the first session)", defaultsError.Replace("Error: ", ""));
        harnessName ??= defaults?.DefaultHarness ?? "";
        Harness? chosen = harnessName.Length == 0 ? null : FindHarness(harnessName);
        if (harnessName.Length > 0 && chosen == null) Check(false, $"harness '{harnessName}' supported", $"use {HarnessNames()}");
        foreach (var h in Harnesses)
        {
            if (chosen != null && h != chosen) continue;
            string? path = HarnessPath(h);
            Check(path != null, $"{h.Name} on PATH{(path != null ? $" ({path})" : "")}",
                $"{(isWindows ? h.InstallWindows : h.InstallUnix)}, then sign in once by running {h.Command} in a new terminal", required: chosen != null);
            if (path == null) continue;
            var absent = SkillsAbsentFrom(workspaceDir, h);
            Check(true, absent.Count == 0 ? $"{h.Name} skills in {h.SkillsDir}: {CarriedSkillNames()}"
                : $"{h.Name} skills in {h.SkillsDir}: the launcher installs {string.Join(", ", absent)} on its next run", "");
        }
        if (chosen == null) Check(Harnesses.Any(h => HarnessPath(h) != null), $"a supported harness installed ({HarnessNames()})", "install one of them (above)");
        string remote = defaults?.SkillsRemote ?? InitialDefaults.SkillsRemote;
        Check(true, $"skills folder {FindSkillsFolder()}, SkillsRemote {(remote.Length == 0 ? "(none)" : remote)}", "");
        string? costReader = FindCostReader();
        Check(costReader != null, costReader != null ? $"cost reader {costReader}" : CostReaderAST.CostReaderMissing, "copy ArshuCostAST.cs beside the tool", required: false);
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
        Check(!PortAnswers(CdpPort) || ownBrowser, $"port {CdpPort} free (no joint session open)", "close the open session's browser window");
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
        if (!firstRun) Console.WriteLine("joint-browser (optional: drives the shared browser with Playwright):");
        string? node = FindOnPath(isWindows ? "node.exe" : "node");
        string nodeVersion = node == null ? "" : RunTool(node, new[] { "--version" }).Output.Trim();
        bool nodeOk = Regex.Match(nodeVersion, @"^v(\d+)\.") is { Success: true } v && int.Parse(v.Groups[1].Value) >= 20;
        Check(nodeOk, node != null ? $"Node.js 20 or later ({node} {nodeVersion})" : "Node.js 20 or later (Playwright needs it)",
            isWindows ? "winget install --id OpenJS.NodeJS.LTS -e" : isMac ? "brew install node"
                : "NodeSource's LTS: curl -fsSL https://deb.nodesource.com/setup_lts.x | sudo -E bash - && sudo apt install -y nodejs (the distro's own nodejs can be older)", required: false);
        string? playwright = PlaywrightPackage(workspaceDir);
        Check(playwright != null, playwright != null ? $"Playwright ({playwright})" : "Playwright (the project's own, or joint-browser's)",
            $"node <harness skills folder>/{BrowserSkill}/browser.mjs setup (playwright-core into ~/.joint-browser/node), or npm install -D playwright in the project", required: false);
        if (firstRun)
        {
            Console.WriteLine($"[joint-launcher] first run: {checks - problems} of {checks} checks passed{(problems == 0 ? "." : "; to fix:")}");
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
            : PlaywrightPackage(workspaceDir) == null ? "Playwright is not installed (node <skills folder>/joint-browser/browser.mjs setup)" : null;
    }

    static readonly HttpClient SkillHttp = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>Downloads one address: its bytes, else why not (an HTTP error status fails, as curl -f does).</summary>
    static (byte[]? Body, string Why) Download(string url)
    {
        try
        {
            using var response = SkillHttp.GetAsync(url).GetAwaiter().GetResult();
            return response.IsSuccessStatusCode ? (response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult(), "") : (null, $"HTTP {(int)response.StatusCode}");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return (null, e.Message);
        }
    }

    /// <summary>Downloads one file to dest; null, or why not.</summary>
    static string? FetchFile(string url, string dest)
    {
        var (body, why) = Download(url);
        if (body == null) return why;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, body);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>The skills to download: those the manifest at SkillsRemote lists, else the built-in list with the reason the manifest was not used.</summary>
    static (FolderSkill[] Skills, string Note) FetchSkillList(string remote)
    {
        string url = SkillFetch.ManifestUrl(remote);
        var (body, why) = Download(url);
        if (body == null) return (FolderSkills, $"could not read {url} ({why})");
        var (skills, problem) = SkillFetch.ParseManifest(Encoding.UTF8.GetString(body));
        return skills != null ? (skills, "") : (FolderSkills, $"{url} is no skill manifest ({SkillFetch.ProblemMessage(problem!.Value)})");
    }

    /// <summary>
    /// Downloads the files of the listed skills that the skills folder lacks, from SkillsRemote: a binary-only install has no skills folder beside it,
    /// and joint-launcher and joint-browser are not embedded. A file already there is the user's and is kept. True when a file was written; a failure
    /// is printed with its address and the launch goes on without that skill.
    /// </summary>
    static bool FetchMissingSkills(string skillsFolder, string remote)
    {
        if (remote.Length == 0) return false;
        var (skills, note) = FetchSkillList(remote);
        if (note.Length > 0) Console.WriteLine($"[joint-launcher] skill manifest not used: {note}; the built-in list is used.");
        var missing = SkillFetch.Missing(skills, (name, file) => File.Exists(Path.Combine(skillsFolder, name, file)));
        if (missing.Count == 0) return false;
        Console.WriteLine($"[joint-launcher] downloading {missing.Count} skill file(s) from {remote} into {skillsFolder}");
        bool wrote = false;
        foreach (var (name, file) in missing)
        {
            string url = SkillFetchFile.Url(remote, name, file);
            if (FetchFile(url, Path.Combine(skillsFolder, name, file)) is { } why) Console.WriteLine($"[joint-launcher] could not download {url}: {why}");
            else
            {
                Console.WriteLine($"[joint-launcher] downloaded {name}/{file}");
                wrote = true;
            }
        }
        return wrote;
    }

    /// <summary>
    /// The defaults file's values, or the initial defaults when the file does not exist yet. A file that exists but
    /// lacks a key, holds a value of the wrong kind or a value a launch would refuse (DefaultHarness not supported,
    /// DefaultPosition or DefaultRatio not one, DefaultSkill neither embedded nor in Skills) is an error naming the key,
    /// not a silent default, so the doctor reports it before a launch would. The old key Browser is refused the same way.
    /// </summary>
    static JointDefaults? ReadDefaults(string file, out string error)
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
            if (!SkillCore.ValidSkillsRemote(skillsRemote))
            {
                error = Fix($"has SkillsRemote '{skillsRemote}' (use \"\" for no download, or an https URL of letters, digits and . _ ~ / -)");
                return null;
            }
            return new JointDefaults(harness, defaultSkill, position, values["DefaultRatio"], skills, values["DefaultBrowser"], skillsRemote);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)   // GetString() throws the latter on a lone surrogate escape
        {
            error = Fix($"is not valid JSON ({e.Message})");
            return null;
        }
    }

    static void WriteDefaults(string file, JointDefaults defaults)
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
        json.WriteEndObject();
    }

    // Defaults text is read by ASCII rules only: whitespace is space, tab, CR and LF.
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
    /// The Playwright package joint-browser's helper would load: the project's own (playwright or playwright-core in
    /// node_modules here), else the one its setup installs into ~/.joint-browser/node; null when neither is there.
    /// </summary>
    static string? PlaywrightPackage(string workspaceDir)
    {
        string shared = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".joint-browser", "node");
        foreach (string dir in new[] { Path.Combine(workspaceDir, "node_modules", "playwright"), Path.Combine(workspaceDir, "node_modules", "playwright-core"),
                     Path.Combine(shared, "node_modules", "playwright-core") })
        {
            if (File.Exists(Path.Combine(dir, "package.json"))) return dir;
        }
        return null;
    }

    /// <summary>
    /// Starts the cost bar of this session in the shared browser (joint-browser's `costbar start`, a daemon that outlives this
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
            // caller; the environment goes on this process, which ends right after.
            bool windows = OperatingSystem.IsWindows();
            var info = windows
                ? new ProcessStartInfo("node") { WorkingDirectory = workspaceDir, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }
                // Linux: in its own session (setsid), or a harness that ends its command by killing the process group (codex) kills node before it has started the daemon
                : new ProcessStartInfo(File.Exists("/usr/bin/setsid") ? "setsid" : File.Exists("/usr/bin/perl") ? "perl" : "node") { WorkingDirectory = workspaceDir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            if (info.FileName == "perl") { info.ArgumentList.Add("-MPOSIX"); info.ArgumentList.Add("-e"); info.ArgumentList.Add("POSIX::setsid(); exec @ARGV"); }
            if (info.FileName != "node") info.ArgumentList.Add("node");
            info.ArgumentList.Add(script);
            info.ArgumentList.Add("costbar");
            info.ArgumentList.Add("start");
            if (windows)
            {
                if (!string.IsNullOrEmpty(harnessName)) Environment.SetEnvironmentVariable("JOINT_HARNESS", harnessName);
                Environment.SetEnvironmentVariable("JOINT_TOOL", "Joint Launcher");
            }
            else
            {
                if (!string.IsNullOrEmpty(harnessName)) info.Environment["JOINT_HARNESS"] = harnessName;
                info.Environment["JOINT_TOOL"] = "Joint Launcher";
            }
            try { var costbar = Process.Start(info); if (!windows) costbar?.StandardInput.Close(); costbar?.Dispose(); }
            catch (System.ComponentModel.Win32Exception) { missing = "node is not installed (Node.js 20+)"; }
        }
        Console.WriteLine(missing == null ? "[joint-launcher] cost bar starting in the browser (joint-browser costbar)" : $"[joint-launcher] no cost bar: {missing}");
    }

    static bool IsCarriedSkill(string name) => Array.Exists(EmbeddedSkills, s => s.Name == name) || Array.Exists(FolderSkills, s => s.Name == name);

    /// <summary>The folder the tool runs from: its source's when run from source, else the binary's.</summary>
    static string ToolDir() => Path.GetDirectoryName(AppContext.GetData("EntryPointFilePath") as string ?? Environment.ProcessPath!)!;

    /// <summary>
    /// The folder this tool keeps its session files in (browser profile, status page, session.json, log, extracted native library):
    /// .joint/&lt;name&gt; in the working folder, else beside the tool, so a copied folder carries them and nothing lives outside it.
    /// A .gitignore holding * keeps the folder out of git.
    /// </summary>
    static string SessionFolder(string name)
    {
        string last = "";
        var failures = new List<string>();
        foreach (string root in new[] { Directory.GetCurrentDirectory(), ToolDir() })
        {
            last = Path.Combine(root, ".joint", name);
            try
            {
                Directory.CreateDirectory(last);
                string ignore = Path.Combine(root, ".joint", ".gitignore");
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
    /// The nearest folder named skills that holds the browser skill, from the tool's own folder upward (the repository's
    /// sits above every tool, csharp and lean4 alike); with none, the one beside the tool, where the install skill puts
    /// what it downloads.
    /// </summary>
    static string FindSkillsFolder()
    {
        string tool = ToolDir();
        for (string? dir = tool; dir != null; dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, SkillsFolderName, BrowserSkill, "SKILL.md"))) return Path.Combine(dir, SkillsFolderName);
        return Path.Combine(tool, SkillsFolderName);
    }

    /// <summary>
    /// The skills a launch can start: those named in Skills plus every folder of the skills folder that holds a SKILL.md
    /// (&lt;name&gt;/SKILL.md) and is neither a skill the tool carries nor already in Skills, so a skill put there needs no
    /// entry. A name is never listed twice: an entry in Skills wins over the folder.
    /// </summary>
    static IReadOnlyDictionary<string, string> KnownSkills(JointDefaults defaults)
    {
        var known = new Dictionary<string, string>(defaults.Skills);
        string folder = FindSkillsFolder();
        if (Directory.Exists(folder))
            foreach (string dir in Directory.GetDirectories(folder).OrderBy(d => d, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(dir), file = Path.Combine(dir, "SKILL.md");
                if (Regex.IsMatch(name, "^[a-z0-9]+(-[a-z0-9]+)*\\z") && !IsCarriedSkill(name) && !known.ContainsKey(name) && File.Exists(file)) known[name] = file;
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
    /// Writes each skill file the harness's skills folder lacks, an embedded skill's from the tool and a folder skill's from
    /// skillsFolder; a copy already there is the user's and is kept. Null, or why a file could not be written.
    /// </summary>
    static string? InstallSkills(string workspaceDir, Harness harness, string skillsFolder)
    {
        string? Write(string skill, string name, Func<string> text)
        {
            string dir = Path.GetDirectoryName(HarnessSkillFile(workspaceDir, harness, skill))!;
            string file = Path.Combine(dir, name);
            if (File.Exists(file)) return null;
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(file, LaunchText(text()).ReplaceLineEndings("\n"), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return $"Error: could not write the {skill} skill's {name} to {file} ({e.Message}); run the launcher from a folder you can write to.";
            }
            Console.WriteLine($"[joint-launcher] installed the {skill} skill's {name} for {harness.Name}: {file}");
            return null;
        }
        foreach (var skill in EmbeddedSkills)
            foreach (var (name, text) in skill.Files())
                if (Write(skill.Name, name, () => text + "\n") is string error) return error;
        foreach (var skill in FolderSkills)
        {
            if (!FolderHolds(skillsFolder, skill) && !SkillInstalled(workspaceDir, harness, skill.Name, skill.Files))
                Console.WriteLine($"[joint-launcher] the {skill.Name} skill is not in {skillsFolder}; --doctor says how to get it.");
            foreach (string name in skill.Files)
            {
                string source = Path.Combine(skillsFolder, skill.Name, name);
                if (File.Exists(source) && Write(skill.Name, name, () => File.ReadAllText(source)) is string error) return error;
            }
        }
        return null;
    }

    /// <summary>
    /// The named skill's SKILL.md for this harness: an embedded skill's in the harness's skills folder, a configured
    /// one's at its path in Skills; null when it is neither.
    /// </summary>
    static string? SkillFile(string workspaceDir, Harness harness, JointDefaults defaults, string name) =>
        IsCarriedSkill(name) ? HarnessSkillFile(workspaceDir, harness, name)
        : KnownSkills(defaults).TryGetValue(name, out var path) ? Path.GetFullPath(path, workspaceDir) : null;

    /// <summary>Why a start skill is refused when it is neither embedded nor configured in Skills (no closing period).</summary>
    static string UnknownSkill(string name, string defaultsFile, JointDefaults defaults) =>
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
            : $"Read the joint skill {skillFile} and follow it" + (string.IsNullOrEmpty(skillArgs) ? "." : $", with the arguments: {skillArgs}");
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
    /// The session cannot open yet: runs the harness in this console on joint-launcher-install, told what is missing,
    /// and returns its exit code. The next launch opens the session once nothing is missing.
    /// </summary>
    static int Bootstrap(string workspaceDir, Harness harness, string harnessPath, List<string> missing) =>
        RunHarnessHere(workspaceDir, harness, harnessPath, $"{harness.SkillPrefix}{InstallSkill} missing {string.Join(" ", missing)}", missing);

    /// <summary>Runs the harness in this console, on the prompt, and returns its exit code.</summary>
    static int RunHarnessHere(string workspaceDir, Harness harness, string harnessPath, string prompt, List<string> missing)
    {
        if (missing.Count > 0)
            Console.WriteLine($"[joint-launcher] the session cannot open until that is set up: {harness.Name} starts here on {InstallSkill} to install it. " +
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
        Console.WriteLine($"       {LaunchCommand("--feedback | --feedback-send")}");
        Console.WriteLine("""

Opens a joint session: the terminal it runs in, with its AI harness, and a shared Chromium-based browser (DevTools
protocol on 127.0.0.1:9222) splitting the primary monitor, and never a second terminal. Inside a harness it opens the
browser beside that harness and exits; from a plain terminal the harness starts right there. Copy this file and the skills folder into any folder (a repository or not)
and run it from there, on the desktop (not over ssh): runJointLauncher.cs with the .NET 10 SDK or later, or the
single-file binary runJointLauncher-<os>-<arch> (e.g. runJointLauncher-win-x64.exe), which needs no .NET. Nothing else
is needed; runJointLauncher.json is created there on the first session.

  --harness <name>       what the terminal starts, for this run only (never saved): claude, codex or pi; required
                         while DefaultHarness in runJointLauncher.json is empty. It must be installed: the launcher
                         prints its install command when it is not.
  --skill <name>         the skill the harness starts on (default: DefaultSkill; when that is empty too, the harness
                         starts on joint-launcher, which asks what to do). joint-launcher and joint-browser
                         (drives the shared browser with Playwright: Node.js and a standard Playwright) come from
                         the skills folder beside the launcher or above it, joint-launcher-install, joint-launcher-doctor and joint-feedback are embedded;
                         all are written to the harness's skills folder
                         (.claude/skills, .agents/skills for codex and pi) when missing, never over a copy already there;
                         other skills are found as <name>/SKILL.md in the skills folder without an entry, or named with their SKILL.md path in Skills of runJointLauncher.json (an entry wins over the folder).
  --skillargs "<args>"   the skill's own arguments, e.g. --skill my-review --skillargs "login page".
                         Letters, digits, spaces and - _ , . / = : only (it is typed into the terminal's command line).
  --group <name>         the session group this launch is tracked in (default: Default; for this run only, never saved).
                         A group is made by using its name: 1-40 ASCII letters, digits, spaces or . _ & + -. The joint cost
                         bar shows the current session's cost and its group's total over every launch in the group
                         (ArshuCostAST.cs --groups lists them).
  --position <t:b>       where the terminal and the browser go: left:right, right:left (side by side) or
                         top:bottom, bottom:top (stacked); the terminal is the first named side.
  --ratio <t>:<b>        the terminal's share against the browser's along the split, e.g. 1:2, 1:1. Side by side the
                         terminal takes at least 1:2: a narrower ratio becomes 1:2. Stacked, any ratio holds, e.g. 1:4.
  --newterminal          open a terminal of its own running the harness. Without it no second terminal opens: inside a
                         harness (claude, codex, pi), or started by any other program (input that is no console), that
                         harness is the session's and the browser opens beside its terminal (--position, --ratio; the
                         whole work area when that window cannot be moved), so --skill, --skillargs and --group are refused and
                         --harness is not needed there (from a program it only overrides whose skills folder gets the skills; inside a harness,
                         another one named starts in a terminal of its own and the caller's stays where it is). From a plain terminal the harness
                         starts right there, and its exit ends the session.
  --doctor               check every prerequisite and print how to fix what is missing; opens no window.
  --status-page          write the first page of the open session again, with the skills as they are now, and open it in a
                         new tab of the session's browser: for when its tab was closed or navigated away. Opens no session.
  --feedback             write the feedback file (.joint/joint-launcher/feedback.txt: the launcher's facts, the doctor's checks
                         and the session's logs, with the home folder, the user name and tokens hidden) and print where it is.
                         Sends nothing; the joint-feedback skill shows it to the user first.
  --feedback-send        open the mail program with a mail to the launcher's author (the facts, the note the joint-feedback
                         skill wrote, the file to attach) and the folder that holds the file. Sends nothing: the user sends it.

When something the session needs is missing (a terminal, a browser) but the harness is installed, the launcher starts
the harness in its own console on joint-launcher-install, told what is missing; run the launcher again once it is
installed. Inside a harness nothing starts: the launcher prints what is missing with its fix and exits 1.

Defaults live in runJointLauncher.json in the folder the launcher runs from (DefaultHarness, DefaultSkill,
DefaultPosition, DefaultRatio, Skills, DefaultBrowser; initially "", "", left:right, 1:2, {}, ""). A --skill, --position or
--ratio given here becomes the new default once the session opens; the rest change only by editing the file. Skills
maps a skill's name to its SKILL.md path (relative to the launch folder unless absolute); DefaultBrowser "" is Google
Chrome on every OS (google-chrome on Linux) and nothing else, "auto" takes the newest Playwright Chromium, else Google
Chrome, else Microsoft Edge or Chromium, or name a browser's path.

Platforms: Windows (Windows Terminal), macOS (Terminal.app; allow it to be controlled when macOS asks) and Linux
(gnome-terminal, konsole, xfce4-terminal or xterm; the windows are placed on X11, on Wayland both open unplaced).

Writes <working folder>/.joint/joint-launcher/session.json (cdp, browserPid, harness, skill, skipHarness) for a skill to
attach to. The session ends when you close its windows.

The first page of the session's browser lists the skills in four groups: embedded (carried by the launcher), folder
(Skills of runJointLauncher.json and the skills folder that skills.json does not list), local (skills.json of the
working folder) and remote (the catalog beside the skills at SkillsRemote, then
https://launcher.arshucs.com/skills/skills.json; asked at most once a day and kept in
.joint/joint-launcher/skills-remote.txt). JOINT_SKILLS_CATALOG names another catalog address, or off for none. A skill
opens its pages in new tabs, so the first page stays in its tab.
""");
    }

    /// <summary>The status page with the notice (why the harness starts without its skill) as a line before the last one; unchanged when there is none.</summary>
    static string WithSkillNotice(string page, string skillNotice) =>
        skillNotice.Length == 0 ? page : page.Replace(StatusLastItem, $"    <li><strong>{WebUtility.HtmlEncode(skillNotice)}</strong></li>\n" + StatusLastItem);

    private const string StatusLastItem = "    <li>Whatever the session opens";

    static string StatusPage(string harnessName, string skillPrompt, bool skipHarness)
    {
        string shared = skipHarness ? "This window is shared with the AI session that opened it" : "This window is shared with the AI session in the terminal";
        string starting = skipHarness ? $"    <li>Browser-only joint session: attach from your harness with <code>{BrowserSkill}</code> (CDP <code>http://127.0.0.1:{CdpPort}</code>).</li>\n"
            : $"    <li>{WebUtility.HtmlEncode(harnessName)} is starting in the terminal{(skillPrompt.Length == 0 ? "" : " on <code>" + WebUtility.HtmlEncode(skillPrompt) + "</code>")}.</li>\n";
        return ("""
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>Joint session</title>
<style>
  :root { color-scheme: light dark; --fg: #1d1d1f; --bg: #f7f7f5; --muted: #6b6b6b; --code: #ebebe8; }
  @media (prefers-color-scheme: dark) { :root { --fg: #ececec; --bg: #1b1b1d; --muted: #9a9a9a; --code: #2a2a2d; } }
  body { margin: 0; padding: 48px; font: 16px/1.55 system-ui, sans-serif; color: var(--fg); background: var(--bg); }
  h1 { font-size: 22px; margin: 0 0 4px; } p.sub { color: var(--muted); margin: 0 0 28px; }
  ol { padding-left: 22px; } li { margin: 10px 0; }
  code { background: var(--code); padding: 2px 6px; border-radius: 4px; font-size: 14px; }
</style></head>
<body>
  <h1>Joint session</h1>
  <p class="sub">
""" + shared + """
 (DevTools protocol on 127.0.0.1:{{cdp}}).</p>
  <ol>

""" + starting + """
    <li>Whatever the session opens shows here; a browser tool attached to 127.0.0.1:{{cdp}} drives this window.</li>
  </ol>
</body></html>
""").Replace("{{cdp}}", CdpPort.ToString(System.Globalization.CultureInfo.InvariantCulture));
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
        Console.WriteLine($"[joint-launcher] closed the last session's browser (pid {pid}): its window was closed, but macOS keeps the app running.");
    }

    /// <summary>
    /// True when the browser this tool's open session started still runs (the browserPid of its session.json, in the working folder or beside the
    /// tool): the doctor run inside that session finds the DevTools port held by it, which is the session working, not a problem.
    /// </summary>
    static (bool Own, string? Problem) OwnSessionBrowser()
    {
        foreach (string root in new[] { Directory.GetCurrentDirectory(), ToolDir() })
        {
            string file = Path.Combine(root, ".joint", "joint-launcher", "session.json");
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
    static List<(string Name, string File)> LocalSkillFiles(string workspaceDir, JointDefaults defaults)
    {
        string skillsFolder = FindSkillsFolder();
        return KnownSkills(defaults).Select(skill => (skill.Key, Path.GetFullPath(skill.Value, workspaceDir)))
            .Concat(FolderSkills.Where(skill => FolderHolds(skillsFolder, skill)).Select(skill => (skill.Name, Path.Combine(skillsFolder, skill.Name, "SKILL.md")))).ToList();
    }

    /// <summary>The first page with its list of skills (embedded, local and remote: ArshuCore.SkillCatalogIO), the joint-feedback row with its "Send
    /// feedback" link.</summary>
    static string WithSkills(string page, string workspaceDir, JointDefaults defaults, string deskDir)
    {
        string launch = LaunchCommand();
        string link = Feedback.MailLinkFit(Feedback.Address, Feedback.Subject("joint-launcher"), Feedback.MailBody("", FeedbackFacts(launch), ""));
        return SkillCatalogIO.Page("joint-launcher", launch, link, page, workspaceDir, deskDir, defaults.SkillsRemote, InitialDefaults.SkillsRemote,
            EmbeddedSkills.Select(skill => new SkillRecordAST.JointSkill(skill.Name, skill.Text, skill.HelperName, skill.HelperText)).ToArray(), LocalSkillFiles(workspaceDir, defaults));
    }

    // ---- feedback (PLAN_SKILLS_DOWNLOAD.md, joint-feedback) ----

    /// <summary>The note the joint-feedback skill writes into the session folder: the user's own words.</summary>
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
        string dir = SessionFolder("joint-launcher");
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
            ("launches.jsonl, last 20 lines", Feedback.Tail(20, FeedbackReadFile(Path.Combine(workspaceDir, ".joint-cost", "launches.jsonl")))),
            (Path.GetFileName(defaultsFile), FeedbackReadFile(defaultsFile)),
        }.ConvertAll(part => (part.Title, Feedback.Redact(home, user, part.Text)));
        File.WriteAllText(file, Feedback.FileText("joint-launcher", FeedbackFacts(LaunchCommand()), sections), new UTF8Encoding(false));
        Console.WriteLine($"[joint-launcher] the feedback file is written: {file}. Read it: nothing has been sent. To mail it: {LaunchCommand("--feedback-send")}");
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
        string dir = SessionFolder("joint-launcher");
        string home = FeedbackHome(), user = FeedbackUser();
        string file = Path.Combine(dir, FeedbackFileName);
        string attach = File.Exists(file) ? file : "";
        string subject = Feedback.Subject("joint-launcher");
        string note = Feedback.Redact(home, user, FeedbackReadFile(Path.Combine(dir, FeedbackNoteName)));
        string fileText = attach.Length == 0 ? "" : FeedbackReadFile(file);
        string body = Feedback.MailBody(Feedback.Redact(home, user, attach), FeedbackFacts(LaunchCommand()), note) +
            Feedback.ProblemSection(Feedback.KeyLines(fileText));
        string? mailProblem = FeedbackOpen(Feedback.MailLinkFit(Feedback.Address, subject, body));
        string? folderProblem = attach.Length == 0 ? null : FeedbackReveal(dir, file);
        Console.WriteLine(Feedback.SentLine("joint-launcher", Feedback.Address, subject, attach));
        if (mailProblem != null) Console.WriteLine($"Error: --feedback-send: the mail program did not open ({mailProblem}).");
        if (folderProblem != null) Console.WriteLine($"Error: --feedback-send: the folder {dir} did not open ({folderProblem}).");
        return mailProblem != null ? 1 : 0;
    }

    /// <summary>
    /// What --status-page reads of a session.json: the browser's profile and pid, the harness, and whether the session started none; null when the
    /// text names no profile.
    /// </summary>
    static (string ProfileDir, int? Pid, string Harness, bool SkipHarness)? StatusPageSession(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("profileDir", out var profileDir) || profileDir.ValueKind != JsonValueKind.String) return null;
            string harness = root.TryGetProperty("harness", out var named) && named.ValueKind == JsonValueKind.String ? named.GetString()! : "";
            int? pid = root.TryGetProperty("browserPid", out var browserPid) && browserPid.ValueKind == JsonValueKind.Number && browserPid.TryGetInt32(out int id) ? id : null;
            return (profileDir.GetString()!, pid, harness, root.TryGetProperty("skipHarness", out var skip) && skip.ValueKind == JsonValueKind.True);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether the browser of a session still runs, from the browserPid and the profile of its session.json (not from this run's DevTools port,
    /// which may be another one): on Windows a browser image has the pid, elsewhere the pid's command line carries the profile.
    /// </summary>
    static bool StatusPageBrowserRuns(int? pid, string profileDir) =>
        pid is int id && (OperatingSystem.IsWindows()
            ? RunTool("tasklist", new[] { "/FI", $"PID eq {id}", "/NH", "/FO", "CSV" }).Output.Split('\n').Any(line => line.Contains($"\"{id}\"")
                && new[] { "chrome.exe", "msedge.exe", "chromium.exe" }.Any(image => line.StartsWith($"\"{image}\"", StringComparison.OrdinalIgnoreCase)))
            : RunTool("ps", new[] { "-o", "command=", "-p", id.ToString() }).Output.Contains($"--user-data-dir={profileDir}"));

    /// <summary>
    /// --status-page: writes the first page of the open session again, with the skills as they are now, and opens it in a new tab of the session's
    /// browser (the browser that holds the profile takes the address). Opens no session.
    /// </summary>
    static int ShowStatusPage(string workspaceDir)
    {
        string? sessionFile = new[] { workspaceDir, ToolDir() }.Select(root => Path.Combine(root, ".joint", "joint-launcher", "session.json")).FirstOrDefault(File.Exists);
        if (sessionFile == null)
        {
            Console.WriteLine("Error: --status-page: no joint session is open in this folder (no .joint/joint-launcher/session.json); open one first.");
            return 1;
        }
        string sessionText = File.ReadAllText(sessionFile);
        if (StatusPageSession(sessionText) is not var (profileDir, pid, harness, skipHarness))
        {
            Console.WriteLine($"Error: --status-page: {sessionFile} names no browser profile; open the session again.");
            return 1;
        }
        if (!StatusPageBrowserRuns(pid, profileDir))
        {
            Console.WriteLine($"Error: --status-page: the browser of the session in {sessionFile} is not running; open the session again.");
            return 1;
        }
        JointDefaults? defaults = ReadDefaults(Path.Combine(workspaceDir, DefaultsFileName), out string defaultsError);
        if (defaults == null)
        {
            Console.WriteLine(defaultsError);
            return 1;
        }
        // The session file names no browser: it is the one a launch finds, from DefaultBrowser.
        if (FindBrowser(defaults.DefaultBrowser, out _) is not string chrome)
        {
            Console.WriteLine("Error: --status-page: no browser was found (DefaultBrowser); --doctor says how to get one.");
            return 1;
        }
        string dir = Path.GetDirectoryName(sessionFile)!;
        string pageFile = Path.Combine(dir, "desk.html");
        string page = File.Exists(pageFile) ? File.ReadAllText(pageFile) : StatusPage(harness, "", skipHarness);
        File.WriteAllText(pageFile, WithSkills(page, workspaceDir, defaults, dir), new UTF8Encoding(false));
        string[] args = { $"--user-data-dir={profileDir}", new Uri(pageFile).AbsoluteUri };
        // One tab for the first page: the tabs that show it now are closed once the new one is there.
        int? cdpPort = StatusPageCdpPort(sessionText);
        List<string> old = cdpPort is int listPort ? StatusPageTabs(StatusPageGet(listPort, "/json/list"), args[1]) : new();
        if (OperatingSystem.IsWindows())
        {
            var start = new ProcessStartInfo(chrome) { UseShellExecute = true };
            foreach (string arg in args) start.ArgumentList.Add(arg);
            using var started = Process.Start(start);
            if (started == null)
            {
                Console.WriteLine($"Error: --status-page: could not start {chrome}.");
                return 1;
            }
        }
        else StartDetached(chrome, args, Path.Combine(dir, "status-page.log")).Dispose();
        bool closed = cdpPort is int closePort && StatusPageCloseOld(closePort, args[1], old);
        Console.WriteLine($"[joint-launcher] the first page is open in a new tab{(closed ? " (its older tab is closed)" : "")}: {pageFile}");
        return 0;
    }

    /// <summary>The DevTools port of a session.json (its `cdp`, http://127.0.0.1:&lt;port&gt;); null when it names none.</summary>
    static int? StatusPageCdpPort(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("cdp", out var cdp) || cdp.ValueKind != JsonValueKind.String) return null;
            string port = cdp.GetString()!.Split(':')[^1];
            if (port.Length == 0 || !port.All(char.IsAsciiDigit)) return null;
            return int.TryParse(port, out int n) && 0 < n && n < 65536 ? n : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>The ids of the tabs of a DevTools target list (/json/list) that show the page at `uri`: the first page's older tabs.</summary>
    static List<string> StatusPageTabs(string targets, string uri)
    {
        try
        {
            using var doc = JsonDocument.Parse(targets);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return new();
            return doc.RootElement.EnumerateArray()
                .Where(t => t.ValueKind == JsonValueKind.Object && t.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "page"
                    && t.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String && url.GetString() == uri
                    && t.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                .Select(t => t.GetProperty("id").GetString()!).ToList();
        }
        catch (JsonException) { return new(); }
    }

    /// <summary>The text of a GET to the session's browser on 127.0.0.1 ("" when it does not answer within 2 s).</summary>
    static string StatusPageGet(int port, string path)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            return http.GetStringAsync($"http://127.0.0.1:{port}{path}").Result;
        }
        catch (AggregateException) { return ""; }
        catch (HttpRequestException) { return ""; }
    }

    /// <summary>Waits (at most 3 s) until a tab other than `old` shows the page, then closes the old ones, so the page has one tab: the new one.
    /// The old tabs stay when no new tab shows up (closing the last tab would close the window). Whether they were closed.</summary>
    static bool StatusPageCloseOld(int port, string uri, List<string> old)
    {
        if (old.Count == 0) return false;
        for (int i = 0; i < 15; i++)
        {
            if (StatusPageTabs(StatusPageGet(port, "/json/list"), uri).Any(id => !old.Contains(id)))
            {
                foreach (string id in old) StatusPageGet(port, $"/json/close/{id}");
                return true;
            }
            Thread.Sleep(200);
        }
        return false;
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
    /// frontmatter): joint-launcher asks what to do, joint-launcher-install sets up what the session needs,
    /// joint-launcher-doctor troubleshoots a launch, joint-feedback mails the author with the launcher's log.
    /// </summary>
    private static readonly JointSkill[] EmbeddedSkillTexts =
    {
        new(InstallSkill, """
---
name: joint-launcher-install
description: Install or update what the joint-session launcher (runJointLauncher.cs) needs on this machine besides .NET and the harness - a terminal, a Chromium-based browser, and for joint-browser Node.js 20+ with Playwright - asking before each install. The launcher starts the harness on this skill in its own console when the session cannot open yet, with "missing <items>" as the arguments.
---

# joint-launcher-install

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Joint session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in
`<working folder>/.joint/joint-launcher/session.json` (no such file: `Joint session browser: no session file`).
Skip it when this conversation already shows that line.

The joint-session launcher (run from this folder with `{{launch}}`) opens
a terminal running this harness beside a shared Chromium-based browser. When it started you here with the arguments
`missing <items>`, those items stopped the session from opening (`terminal`, `desktop`, `browser`): start with them.
(Run from a harness, the launcher starts nothing: it prints what is missing and exits.)

A lost skill (never an item of `missing`; the doctor prints it as `[optional]`): a skill this launcher takes from its `skills` folder is neither there nor in this harness's skills folder; the
doctor names that folder. Read `SkillsRemote` in `runJointLauncher.json`. When it is a URL, ask the user, then download
`<SkillsRemote>/joint-launcher/SKILL.md`, `<SkillsRemote>/joint-browser/SKILL.md` and
`<SkillsRemote>/joint-browser/browser.mjs` to the same paths under that folder (`curl -fsSL --create-dirs -o <file> <url>`).
When it is empty nothing is downloaded: the folder ships with the tool, so ask the user to copy it there.

1. Run `{{launch --doctor}}` in this folder and read every `[missing]` and `[optional]` line;
   each names its fix.
2. Show the user the list with the install command for each (the doctor prints it; the table below is the same) and
   ask which to install: installs change the machine, so never run one unasked. Before installing Node.js or
   Playwright, ask whether they will use `joint-browser` at all.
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
| node, playwright (optional, joint-browser) | Node.js 20+: `winget install --id OpenJS.NodeJS.LTS -e`, then `node .claude/skills/joint-browser/browser.mjs setup` (in the harness's skills folder) | `brew install node`, then the same setup | NodeSource's LTS (the distro's own nodejs can be older than 20): `curl -fsSL https://deb.nodesource.com/setup_lts.x \| sudo -E bash - && sudo apt install -y nodejs`, then the same setup |
| x11-session (optional, window placement) | - | - | log in to an X11 session ("Ubuntu on Xorg"); on Wayland both windows open unplaced |

The browser is chosen by `DefaultBrowser` in `runJointLauncher.json`: `""` is Google Chrome and nothing else (on Linux
`google-chrome`); `auto` takes the newest Playwright Chromium, else Google Chrome, else Microsoft Edge or Chromium; a
path names one. With Node.js, `npx playwright install chromium`
installs Playwright's Chromium. On Ubuntu 23.10+ AppArmor can block the sandbox of a Chromium it has no profile for
(Playwright's included): if the browser exits at once, use Google Chrome's .deb.
"""),
        new(DoctorSkill, """
---
name: joint-launcher-doctor
description: Troubleshoot the joint-session launcher (runJointLauncher.cs) - run its doctor, explain each problem with its fix, match a failed launch against the known causes, and fix what the user agrees to.
---

# joint-launcher-doctor

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Joint session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in
`<working folder>/.joint/joint-launcher/session.json` (no such file: `Joint session browser: no session file`).
Skip it when this conversation already shows that line.

The joint-session launcher (run from this folder with `{{launch}}`) opens a
terminal running this harness beside a shared browser on DevTools port 127.0.0.1:9222, then exits.

1. Run `{{launch --doctor}}` in this folder and explain each line that is not `[ok]` in plain
   words, with its fix.
2. If the user came here after a failed launch, ask what happened and match it against the known causes:
   - "127.0.0.1:9222 is already in use": a previous session's browser (or another browser started with
     `--remote-debugging-port=9222`) is still open; close that window.
   - "<harness> is not on PATH" right after installing: open a new terminal (PATH is read when a terminal starts).
   - The windows did not land where expected: `--position terminal:browser` and `--ratio terminal:browser` (saved as
     defaults); on Linux Wayland no app can place windows (log in to X11); on macOS allow the terminal to control
     Terminal in System Settings > Privacy & Security > Automation.
   - "the terminal window (gnome-terminal) did not appear": the terminal's D-Bus server runs outside this desktop
     (typical when launched over ssh); run the launcher from a terminal on the desktop. The launcher closes the
     browser it opened.
   - The browser exits at once on Ubuntu 23.10+: AppArmor can block the sandbox of a Chromium it has no profile for;
     set `DefaultBrowser` in `runJointLauncher.json` to Google Chrome (`""`).
   - `runJointLauncher.json` "has Browser: renamed to DefaultBrowser": rename the key in the file; `""` is Google
     Chrome, `auto` the search as before, or a browser's path.
   - `runJointLauncher.json` "has no ..." / "is not valid JSON": fix the named key (the message says what it takes),
     or delete the file to start from the initial defaults.
   - `joint-browser` says `Node.js ... is too old` or `no Playwright`: Playwright needs Node.js 20 or later (the
     distro's own nodejs can be older, e.g. 18 on Ubuntu 24.04; use NodeSource's LTS there), then
     `node <skills folder>/joint-browser/browser.mjs setup` installs playwright-core into `~/.joint-browser/node`
     (or the project's own `npm install -D playwright`).
   - A skill still shows old text after the launcher was updated: the launcher never overwrites a skill's files;
     delete that skill's folder and launch again.
3. Offer to run the fixes, asking before each change to the machine, then run `--doctor` again and report.
"""),
        new(FeedbackSkill, """
---
name: joint-feedback
description: Send feedback about the joint-session launcher (runJointLauncher.cs or runJointLauncherWeb.cs) to its author - ask what went wrong, gather the launcher's log into one redacted file, show it to the user, then open a mail with the file to attach. Nothing is sent without the user. Use for "send feedback", "report a problem", "joint feedback".
---

# joint-feedback

The joint-session launcher (run from this folder with `{{launch}}`) writes a feedback file and opens a mail for it; it never
sends anything itself. The user reads the mail and sends it. The first page of the session has a "Send feedback" link for a
short mail without the log. The launcher keeps its files in its session folder: `.joint/joint-launcher` in this folder
(`.joint/joint-launcher-web` for the web launcher, runJointLauncherWeb), `<session folder>` below.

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
    };

    /// <summary>The embedded skills as the tool uses them: EmbeddedSkillTexts as JointSkill records.</summary>
    private static readonly JointSkill[] EmbeddedSkills = EmbeddedSkillTexts.Select(t => new JointSkill(t.Name, t.Text, t.HelperName, t.HelperText)).ToArray();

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

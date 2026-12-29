using System.Reflection;
using System.Text.RegularExpressions;

namespace SmartEngine.Tests;

/// <summary>
/// Enforces the layer rules in CLAUDE.md by scanning the repository source tree.
/// </summary>
public class ArchitectureTests
{
    private static readonly Lazy<string> RootLazy = new(FindRepoRoot);
    internal static string Root => RootLazy.Value;

    // Directories never scanned: VCS, Godot caches, downloaded tools, build output, and any other dot-directory
    // (e.g. .claude/worktrees holds whole copies of the repo, .vs is IDE state).
    private static readonly HashSet<string> SkippedDirs = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "out", "node_modules" };

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "SmartEngine.sln"))) return dir.FullName;
        throw new InvalidOperationException($"SmartEngine.sln not found above {AppContext.BaseDirectory}");
    }

    private static IEnumerable<string> EnumerateFiles(string dir)
    {
        if (!Directory.Exists(dir)) yield break;
        var stack = new Stack<string>();
        stack.Push(dir);
        while (stack.Count > 0)
        {
            string d = stack.Pop();
            foreach (var f in Directory.EnumerateFiles(d)) yield return f;
            foreach (var sub in Directory.EnumerateDirectories(d))
            {
                string name = Path.GetFileName(sub);
                if (name.StartsWith('.') || SkippedDirs.Contains(name)) continue;
                stack.Push(sub);
            }
        }
    }

    private static string Rel(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    private static IEnumerable<string> GameDirs(string sub) =>
        Directory.Exists(Path.Combine(Root, "Games"))
            ? Directory.EnumerateDirectories(Path.Combine(Root, "Games")).Select(g => Path.Combine(g, sub))
            : Enumerable.Empty<string>();

    private static bool IsProjectFile(string f) =>
        f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
        f.EndsWith(".props", StringComparison.OrdinalIgnoreCase) ||
        f.EndsWith(".targets", StringComparison.OrdinalIgnoreCase);

    private static void AssertNone(List<string> offenders, string rule)
    {
        Assert.True(offenders.Count == 0, $"{rule}\nOffending files:\n  " + string.Join("\n  ", offenders));
    }

    // ---------------------------------------------------------------- text analysis helpers (unit-tested below)

    private static readonly Regex BlockComment = new(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex LineComment = new(@"//[^\r\n]*", RegexOptions.Compiled);
    private static readonly Regex XmlComment = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

    internal static string StripCSharpComments(string code) => LineComment.Replace(BlockComment.Replace(code, " "), " ");

    internal static string StripXmlComments(string xml) => XmlComment.Replace(xml, " ");

    private static readonly Regex GodotUsage = new(
        @"\busing\s+(static\s+)?(\w+\s*=\s*)?(global::)?Godot\b|\bGodot\s*\.\s*[A-Za-z_]|global::Godot\b",
        RegexOptions.Compiled);

    /// <summary>True if C# source refers to the Godot namespace (comments ignored).</summary>
    internal static bool CSharpReferencesGodot(string code) => GodotUsage.IsMatch(StripCSharpComments(code));

    private static readonly Regex GodotProjectMarker = new(
        @"Sdk\s*=\s*""[^""]*Godot|<Sdk\b[^>]*Name\s*=\s*""[^""]*Godot|<(PackageReference|Reference)\b[^>]*Include\s*=\s*""[^""]*Godot",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>True if MSBuild XML itself uses a Godot SDK, package or assembly reference (comments ignored).</summary>
    internal static bool ProjectXmlReferencesGodot(string xml) => GodotProjectMarker.IsMatch(StripXmlComments(xml));

    private static readonly Regex ReferencedPaths = new(
        @"<(ProjectReference|Import|Compile|Content|None)\b[^>]*?\b(Include|Project)\s*=\s*""([^""]+)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Paths referenced by ProjectReference/Import/Compile/... items, with MSBuild directory properties
    /// expanded to <paramref name="projectDir"/>. Unknown properties are left as-is.</summary>
    internal static IEnumerable<string> ReferencedPathsOf(string xml, string projectDir)
    {
        foreach (Match m in ReferencedPaths.Matches(StripXmlComments(xml)))
        {
            string raw = m.Groups[3].Value
                .Replace("$(MSBuildThisFileDirectory)", projectDir + Path.DirectorySeparatorChar)
                .Replace("$(MSBuildProjectDirectory)", projectDir);
            if (raw.Contains("$(")) { yield return raw; continue; }
            string combined = Path.IsPathRooted(raw) ? raw : Path.Combine(projectDir, raw);
            yield return Path.GetFullPath(combined.Replace('\\', Path.DirectorySeparatorChar));
        }
    }

    private static readonly Regex TypeDeclaration = new(
        @"\b(class|record|struct)\s+\w+\s*(<[^>{]*>)?\s*(\([^)]*\))?\s*:\s*(?<bases>[^{;]+?)\s*(\bwhere\b|\{|;)",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly HashSet<string> GodotBaseTypes = new()
    {
        "GodotObject", "Node", "Node2D", "Node3D", "Control", "CanvasItem", "CanvasLayer", "Resource", "RefCounted",
        "Container", "Viewport", "Window", "SubViewport", "Sprite2D", "Area2D", "CharacterBody2D", "Camera2D",
    };

    private static readonly Regex PartialType = new(@"\bpartial\s+(class|record|struct)\b", RegexOptions.Compiled);

    /// <summary>Describes why C# source in Engine/Runtime breaks the "no Node subclasses" rule, or null.</summary>
    internal static string? RuntimeTypeViolation(string code)
    {
        string stripped = StripCSharpComments(code);
        if (PartialType.IsMatch(stripped)) return "declares a partial type";
        foreach (Match m in TypeDeclaration.Matches(stripped))
        {
            foreach (var part in m.Groups["bases"].Value.Split(','))
            {
                string name = part.Trim();
                int generic = name.IndexOf('<');
                if (generic >= 0) name = name[..generic];
                name = name.Replace("global::", "").Trim();
                if (name.StartsWith("Godot.")) name = name["Godot.".Length..];
                if (GodotBaseTypes.Contains(name)) return $"derives from {name}";
            }
        }
        return null;
    }

    private static readonly Regex GamesPathInCode = new(@"[""'@][^""'\r\n]*\bGames[/\\]", RegexOptions.Compiled);

    // ---------------------------------------------------------------- rules

    [Fact]
    public void RepoRoot_IsFound()
    {
        Assert.True(File.Exists(Path.Combine(Root, "SmartEngine.sln")));
        Assert.True(Directory.Exists(Path.Combine(Root, "Engine", "Core")));
    }

    [Fact]
    public void PureLayers_DoNotReferenceGodot()
    {
        var dirs = new List<string> { Path.Combine(Root, "Engine", "Core"), Path.Combine(Root, "Engine", "TestKit") };
        dirs.AddRange(GameDirs("Core"));
        dirs.AddRange(GameDirs("Tests"));

        var offenders = new List<string>();
        foreach (var file in dirs.SelectMany(EnumerateFiles))
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                if (CSharpReferencesGodot(File.ReadAllText(file))) offenders.Add($"{Rel(file)}: uses the Godot namespace");
            }
            else if (IsProjectFile(file))
            {
                string xml = File.ReadAllText(file);
                if (ProjectXmlReferencesGodot(xml)) offenders.Add($"{Rel(file)}: Godot SDK/package/assembly reference");
                foreach (var target in ReferencedPathsOf(xml, Path.GetDirectoryName(file)!))
                {
                    if (target.Contains("$(")) continue;
                    bool godot = File.Exists(target) && IsProjectFile(target) && ProjectXmlReferencesGodot(File.ReadAllText(target));
                    string norm = target.Replace('\\', '/');
                    bool runtime = norm.Contains("/Runtime/", StringComparison.OrdinalIgnoreCase)
                                   && target.StartsWith(Root, StringComparison.OrdinalIgnoreCase);
                    if (godot || runtime) offenders.Add($"{Rel(file)}: references Godot-side project {Rel(target)}");
                }
            }
        }
        AssertNone(offenders, "Engine/Core, Engine/TestKit, Games/*/Core and Games/*/Tests must not reference Godot.");
    }

    [Fact]
    public void CoreAssemblies_ReferenceNoGodotAssembly()
    {
        var assemblies = new[]
        {
            typeof(SmartEngine.Core.Spatial2D.GridMap).Assembly,
            typeof(SmartEngine.TestKit.BruteForceSpatialQuery).Assembly,
        };
        var offenders = assemblies
            .SelectMany(a => a.GetReferencedAssemblies().Select(r => (a, r)))
            .Where(x => x.r.Name != null && x.r.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase))
            .Select(x => $"{x.a.GetName().Name} -> {x.r.Name}")
            .ToList();
        Assert.Equal("SmartEngine.Core", assemblies[0].GetName().Name);
        AssertNone(offenders, "SmartEngine.Core / SmartEngine.TestKit must not reference any Godot assembly.");
    }

    [Fact]
    public void Engine_DoesNotReferenceGames()
    {
        string games = Path.Combine(Root, "Games") + Path.DirectorySeparatorChar;
        string engineTests = Path.Combine(Root, "Engine", "Tests") + Path.DirectorySeparatorChar;
        var offenders = new List<string>();
        foreach (var file in EnumerateFiles(Path.Combine(Root, "Engine")))
        {
            string text = File.ReadAllText(file);
            if (IsProjectFile(file))
            {
                foreach (var target in ReferencedPathsOf(text, Path.GetDirectoryName(file)!))
                {
                    bool hit = target.Contains("$(")
                        ? Regex.IsMatch(target, @"\bGames[/\\]")
                        : target.StartsWith(games, StringComparison.OrdinalIgnoreCase);
                    if (hit) offenders.Add($"{Rel(file)}: references {target}");
                }
            }
            else if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !file.StartsWith(engineTests, StringComparison.OrdinalIgnoreCase))
            {
                // Engine/Tests sources are exempt: scanning Games/ for rule violations is their job.
                if (GamesPathInCode.IsMatch(StripCSharpComments(text))) offenders.Add($"{Rel(file)}: contains a path into Games/");
            }
        }
        AssertNone(offenders, "Nothing under Engine/ may reference Games/.");
    }

    private static readonly string[] SceneExtensions = { ".tscn", ".tres", ".gd", ".scn" };

    /// <summary>boot.tscn is generated by the smart tool (not committed), so it may be there.</summary>
    private static bool IsAllowedBootScene(string rel)
    {
        var parts = rel.Split('/');
        return parts.Length == 4 && parts[0] == "Games" && parts[2] == "assets" && parts[3] == "boot.tscn";
    }

    [Fact]
    public void NoSceneOrScriptFiles_ExceptBootScenes()
    {
        var offenders = EnumerateFiles(Root)
            .Where(f => SceneExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(Rel)
            .Where(r => !IsAllowedBootScene(r))
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToList();
        AssertNone(offenders, "No .tscn/.tres/.gd/.scn files are allowed except the generated Games/<Name>/assets/boot.tscn.");
    }

    [Fact]
    public void EngineRuntime_HasNoGodotNodeSubclasses()
    {
        var offenders = new List<string>();
        foreach (var file in EnumerateFiles(Path.Combine(Root, "Engine", "Runtime")).Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            string? why = RuntimeTypeViolation(File.ReadAllText(file));
            if (why != null) offenders.Add($"{Rel(file)}: {why}");
        }
        AssertNone(offenders, "Engine/Runtime classes must not derive from Node/GodotObject (and must not be partial Godot classes).");
    }

    /// <summary>Runtime is compiled into every game: an internal type next to the public ones could clash with one of the game.</summary>
    [Fact]
    public void EngineRuntime_KeepsInternalTypesInANamespaceOfTheirOwn()
    {
        var offenders = new List<string>();
        foreach (var file in EnumerateFiles(Path.Combine(Root, "Engine", "Runtime")).Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            string code = File.ReadAllText(file);
            bool inside = code.Contains("namespace SmartEngine.Runtime.Internal;");
            foreach (Match type in Regex.Matches(code, @"^(public|internal) [\w ]*\b(?:class|record|struct|interface|enum) (\w+)", RegexOptions.Multiline))
                if (inside != (type.Groups[1].Value == "internal")) offenders.Add($"{Path.GetFileName(file)}: {type.Value}");
        }
        AssertNone(offenders, "Internal types of Engine/Runtime belong in SmartEngine.Runtime.Internal, public ones in SmartEngine.Runtime.");
    }

    // ---------------------------------------------------------------- the detectors themselves catch violations

    [Theory]
    [InlineData("using Godot;\nclass A {}", true)]
    [InlineData("using static Godot.GD;", true)]
    [InlineData("using G = Godot;", true)]
    [InlineData("class A { Godot.Vector2 v; }", true)]
    [InlineData("class A { global::Godot.Node n; }", true)]
    [InlineData("// using Godot;\nclass A {}", false)]
    [InlineData("/* Godot.Node */ class A {}", false)]
    [InlineData("/// implemented on top of the Godot runtime\nclass A {}", false)]
    [InlineData("class GodotLike { }", false)]
    public void Detector_GodotInCSharp(string code, bool expected) => Assert.Equal(expected, CSharpReferencesGodot(code));

    [Theory]
    [InlineData("<Project Sdk=\"Godot.NET.Sdk/4.7.2\"></Project>", true)]
    [InlineData("<Project><Sdk Name=\"Godot.NET.Sdk\" Version=\"4.7.2\" /></Project>", true)]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"GodotSharp\" Version=\"4\" /></ItemGroup></Project>", true)]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><Reference Include=\"GodotSharp\" /></ItemGroup></Project>", true)]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\"><!-- Must never reference Godot. Sdk=\"Godot.NET.Sdk\" --></Project>", false)]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"xunit\" /></ItemGroup></Project>", false)]
    public void Detector_GodotInProjectXml(string xml, bool expected) => Assert.Equal(expected, ProjectXmlReferencesGodot(xml));

    [Fact]
    public void Detector_ReferencedPaths()
    {
        string dir = Path.Combine(Root, "Engine", "Core");
        var paths = ReferencedPathsOf(
            "<Project><ItemGroup><ProjectReference Include=\"..\\..\\Games\\Sample\\Core\\Sample.Core.csproj\" />" +
            "<!-- <ProjectReference Include=\"..\\Hidden.csproj\" /> -->" +
            "</ItemGroup><Import Project=\"$(MSBuildThisFileDirectory)x.props\" /></Project>", dir).ToList();
        Assert.Equal(2, paths.Count);
        Assert.Equal(Path.GetFullPath(Path.Combine(Root, "Games", "Sample", "Core", "Sample.Core.csproj")), paths[0]);
        Assert.Equal(Path.GetFullPath(Path.Combine(dir, "x.props")), paths[1]);
    }

    [Theory]
    [InlineData("public partial class Foo : Node { }", "declares a partial type")]
    [InlineData("public class Foo : Node { }", "derives from Node")]
    [InlineData("public sealed class Foo : Godot.Node2D, IDisposable { }", "derives from Node2D")]
    [InlineData("class Hud : Control\n{\n}", "derives from Control")]
    [InlineData("class Res : Resource { }", "derives from Resource")]
    [InlineData("class Obj : GodotObject { }", "derives from GodotObject")]
    [InlineData("class Gen<T> : Node3D where T : class { }", "derives from Node3D")]
    [InlineData("public sealed class View : IDisposable { Node _owner; }", null)]
    [InlineData("public sealed class View<T> where T : Node { }", null)]
    [InlineData("public sealed class NodeView : ViewBase { }", null)]
    [InlineData("// class X : Node {}\npublic class Y { }", null)]
    public void Detector_RuntimeTypes(string code, string? expected) => Assert.Equal(expected, RuntimeTypeViolation(code));

    [Theory]
    [InlineData("Games/Sample/assets/boot.tscn", true)]
    [InlineData("Games/Sample/assets/other.tscn", false)]
    [InlineData("Games/Sample/assets/ui/boot.tscn", false)]
    [InlineData("Engine/Runtime/boot.tscn", false)]
    public void Detector_BootSceneWhitelist(string rel, bool expected) => Assert.Equal(expected, IsAllowedBootScene(rel));
}

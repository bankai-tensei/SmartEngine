namespace SmartEngine.Cli;

/// <summary>A small Godot project in .smart/ that shows something of a game without needing the rest of it to work.</summary>
/// <param name="program">Its code: modeling/&lt;program&gt;.cs.</param>
/// <param name="folder">Its folder in .smart/.</param>
/// <param name="runtime">Files of Runtime/ it uses.</param>
internal sealed class Viewer(string program, string folder, params string[] runtime)
{
    public static readonly Viewer Models = new("ModelViewer", "viewer", "ViewKit.cs", "PictureSheet.cs");
    public static readonly Viewer Shaders = new("ShaderViewer", "shaders", "ViewKit.cs", "PictureSheet.cs", "ScreenEffect.cs");

    public string Dir(GameProject game) => Path.Combine(game.WorkDir, folder);

    /// <summary>Does nothing if it is built already: that is most of the time a preview takes.</summary>
    public string? Build(GameProject game, List<string> output)
    {
        var dir = Dir(game);
        var files = ProjectFiles.Viewer(Program.EngineDir, program, runtime);
        var print = Files.Hash(string.Join('\n', files.Values.Concat(runtime.Select(f => File.ReadAllText(Path.Combine(Program.EngineDir, "Runtime", f))))));
        var stamp = new Stamp(Path.Combine(dir, "built.stamp"));
        if (stamp.Is(print) && File.Exists(Path.Combine(dir, ".godot", "mono", "temp", "bin", "Debug", program + ".dll"))) return null;
        foreach (var (path, text) in files) Files.WriteIfChanged(Path.Combine(dir, path), text);
        var problem = Dotnet.Build(Path.Combine(dir, program + ".csproj"), "Debug", output);
        if (problem == null) stamp.Set(print);
        return problem;
    }

    /// <summary>Lets it write pictures. Returns null or the failure.</summary>
    /// <param name="pictures">What it has to write, relative to <paramref name="outDir"/>.</param>
    public string? Render(GameProject game, IEnumerable<string> args, string outDir, IEnumerable<string> pictures, List<string> output)
    {
        var files = pictures.Select(p => Path.Combine(outDir, p)).ToList();
        Files.Delete(files);
        return GodotRunner.RunHidden(["--path", Dir(game), "--fixed-fps", "60", "--disable-vsync", "--", "--out", outDir, .. args],
                Dir(game), Path.Combine(outDir, "preview.log"), 180, output)
            ?? (files.FirstOrDefault(f => !File.Exists(f)) is { } lost ? $"{lost} was not created" : null);
    }

    public string? RunHeadless(GameProject game, IEnumerable<string> args, string log, List<string> output) =>
        GodotRunner.RunHeadless(["--path", Dir(game), "--", .. args], Dir(game), log, 120, output);

    /// <summary>Opens a window, for a human.</summary>
    public int Open(GameProject game, IEnumerable<string> args) =>
        Shell.Passthrough(GodotInstall.RequireExe(), ["--path", Dir(game), "--", .. args], Dir(game));
}

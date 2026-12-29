using System.Security;

namespace SmartEngine.Cli;

/// <summary>smart new: a game folder from the template.</summary>
internal static class NewCommand
{
    /// <param name="template">Folder below the engine: "template" or "template3d".</param>
    public static int Run(string name, string parent, string template)
    {
        GameConfig.CheckName(name);
        var root = Path.Combine(parent, name);
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new SmartException($"{root} already exists and is not empty.");

        string Fill(string s) => s.Replace("__NAME__", name).Replace("__LOWER__", name.ToLowerInvariant());
        var source = Path.Combine(Program.EngineDir, template);
        foreach (var file in Files.In(source, deep: true))
            Files.WriteIfChanged(Path.Combine(root, Fill(Path.GetRelativePath(source, file))), Fill(File.ReadAllText(file)));

        Files.WriteIfChanged(Path.Combine(root, ".config", "dotnet-tools.json"), $$"""
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "{{GameProject.PackageId}}": {
                  "version": "{{Program.Version}}",
                  "commands": ["smart"]
                }
              }
            }

            """);
        // The mapping makes sure the engine is never taken from nuget.org, whoever publishes that name there.
        Files.WriteIfChanged(Path.Combine(root, "nuget.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
                <add key="SmartEngine" value="{SecurityElement.Escape(GodotInstall.PortableFeed)}" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
                <packageSource key="SmartEngine"><package pattern="SmartEngine.*" /></packageSource>
              </packageSourceMapping>
            </configuration>

            """);
        Directory.CreateDirectory(GodotInstall.Feed); // NuGet fails on a missing folder source

        var game = GameProject.Load(root);
        ProjectFiles.Write(game);
        // So that the game can be run right away; verify keeps them up to date from then on.
        if (ModelBuilder.Sources(game) is { Count: > 0 } models)
        {
            List<string> output = [];
            var problem = Tools.MissingNode() ?? ModelBuilder.Build(game, models, ModelBuilder.TargetDir(game), output);
            if (problem != null) Console.WriteLine($"The 3D models could not be built yet, the game needs them: {problem}\n{string.Join('\n', output)}");
        }
        Console.WriteLine($"Created {root} (SmartEngine {Program.Version}).");
        Console.WriteLine($"Next: cd {name}, then: dotnet tool restore, dotnet smart verify");
        return 0;
    }
}

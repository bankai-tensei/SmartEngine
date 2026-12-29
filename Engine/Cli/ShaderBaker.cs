using System.Text;

namespace SmartEngine.Cli;

/// <summary>smart export --bake-shaders. Godot's shader baker compiles shaders while it exports, so that players do not wait for it
/// when they first start the game. It bakes the shaders of Godot itself and those of the materials in the exported files. Games
/// make their materials in code, so for the time of the export assets/ gets a file with a material for each shader file.</summary>
internal static class ShaderBaker
{
    private const string Name = "baked_shaders";

    /// <summary>In assets/. Removed after the export, and by the next command if that did not happen (<see cref="ProjectFiles.Write"/>).</summary>
    public const string MaterialsFile = Name + ".tres";

    /// <summary>Exports with the baker switched on.</summary>
    /// <param name="export">Lets Godot export, with a graphics card: without one the baker silently does nothing.</param>
    /// <returns>Null or the failure.</returns>
    public static string? Export(GameProject game, string pack, List<string> output, Func<string?> export)
    {
        // The results of earlier exports. The baker adds all of them to the game, also of shaders that have changed since then,
        // and does not see that a shader has changed when the file with its material has not.
        foreach (var old in Directory.Exists(CacheDir(game)) ? Directory.GetDirectories(CacheDir(game)) : []) Directory.Delete(old, recursive: true);
        var names = ShaderFiles.Names(game);
        var preset = Path.Combine(game.AssetsDir, "export_presets.cfg");
        // When it has a graphics card, Godot also writes project.godot anew.
        var generated = new[] { preset, Path.Combine(game.AssetsDir, "project.godot") }.Select(f => (File: f, Content: File.ReadAllBytes(f), Time: File.GetLastWriteTimeUtc(f))).ToList();
        try
        {
            Files.WriteIfChanged(preset, ProjectFiles.ExportPresets(game.Title, bakeShaders: true));
            Files.WriteIfChanged(Path.Combine(game.AssetsDir, MaterialsFile), Materials(names));
            return export() ?? Check(Packed(pack), output);
        }
        finally
        {
            Files.Delete(Path.Combine(game.AssetsDir, MaterialsFile));
            foreach (var (file, content, time) in generated)
            {
                File.WriteAllBytes(file, content);
                File.SetLastWriteTimeUtc(file, time); // or the next command would import all assets again
            }
        }
    }

    private static string CacheDir(GameProject game) => Path.Combine(game.AssetsDir, ".godot", "exported");

    /// <summary>A resource with a material for each shader. The baker looks into lists too, so it does not take a node of the right
    /// kind for each kind of shader.</summary>
    /// <param name="names">As in <see cref="ShaderFiles.Names"/>.</param>
    internal static string Materials(IReadOnlyList<string> names)
    {
        var text = new StringBuilder("[gd_resource type=\"Resource\" format=3]\n\n");
        for (int i = 0; i < names.Count; i++) text.Append($"[ext_resource type=\"Shader\" path=\"res://shaders/{names[i]}{ShaderFiles.Extension}\" id=\"{i}\"]\n");
        for (int i = 0; i < names.Count; i++) text.Append($"\n[sub_resource type=\"ShaderMaterial\" id=\"m{i}\"]\nshader = ExtResource(\"{i}\")\n");
        return text.Append($"\n[resource]\nmetadata/materials = [{string.Join(", ", names.Select((_, i) => $"SubResource(\"m{i}\")"))}]\n").ToString();
    }

    /// <summary>The baker does not say when it did nothing: looks at what is in the exported game.</summary>
    /// <param name="packed">Paths of the files in it.</param>
    internal static string? Check(IReadOnlyCollection<string> packed, List<string> output)
    {
        int baked = packed.Count(f => f.Contains("shader_cache/") && f.EndsWith(".cache", StringComparison.Ordinal));
        if (baked == 0) return "Godot did not bake any shaders. It needs a graphics card, and the renderer Forward+ or Mobile";
        if (!packed.Any(f => f.Contains(Name))) return "Godot did not see the shader files of the game";
        output.Add($"{baked} shaders baked");
        return null;
    }

    /// <summary>The files in a .pck of Godot 4.7 (core/io/file_access_pack.cpp).</summary>
    internal static List<string> Packed(string pack)
    {
        using var reader = new BinaryReader(File.OpenRead(pack));
        if (reader.ReadUInt32() != 0x43504447 || reader.ReadUInt32() is not (3 or 4)) throw new InvalidDataException($"{pack} is not a pack of Godot {ProjectFiles.GodotVersion}");
        reader.BaseStream.Position = 32; // version of Godot (3 numbers), flags, start of the contents
        reader.BaseStream.Position = reader.ReadInt64();
        var files = new List<string>();
        for (uint left = reader.ReadUInt32(); left > 0; left--)
        {
            files.Add(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())).TrimEnd('\0'));
            reader.BaseStream.Position += 8 + 8 + 16 + 4; // place, size, MD5, flags
        }
        return files;
    }
}

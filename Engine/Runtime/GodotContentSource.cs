using SmartEngine.Core;

namespace SmartEngine.Runtime;

/// <summary>Reads game data through Godot's virtual file system (res://, user://), so it also works inside an
/// exported .pck. The Core-side equivalent used by tests is <see cref="DirectoryContentSource"/>.</summary>
public sealed class GodotContentSource : IContentSource
{
    /// <param name="root">Folder all relative paths are resolved against, e.g. "res://data".</param>
    public GodotContentSource(string root = "res://data")
    {
        Root = root.EndsWith("://", StringComparison.Ordinal) ? root : root.TrimEnd('/');
    }

    public string Root { get; }

    public string PathOf(string relativePath)
    {
        var rel = relativePath.Replace('\\', '/').TrimStart('/');
        return Root.EndsWith("://", StringComparison.Ordinal) ? Root + rel : Root + "/" + rel;
    }

    public bool Exists(string relativePath) => Godot.FileAccess.FileExists(PathOf(relativePath));

    public string ReadText(string relativePath)
    {
        var path = PathOf(relativePath);
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (file == null)
            throw new FileNotFoundException($"Content file not found: {path} ({Godot.FileAccess.GetOpenError()})", path);
        return file.GetAsText();
    }
}

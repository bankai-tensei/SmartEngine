using System.Security.Cryptography;
using System.Text;

namespace SmartEngine.Cli;

internal static class Files
{
    /// <summary>The files in a folder in a stable order; none if there is no such folder.</summary>
    /// <param name="deep">Also those in the folders below.</param>
    public static List<string> In(string dir, string pattern = "*", bool deep = false) => Directory.Exists(dir)
        ? [.. Directory.EnumerateFiles(dir, pattern, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal)] : [];

    /// <summary>The same without folder and extension.</summary>
    public static List<string> NamesIn(string dir, string pattern) => [.. In(dir, pattern).Select(f => Path.GetFileNameWithoutExtension(f))];

    /// <summary>Unlike File.Delete, this may be called before the folder exists.</summary>
    public static void Delete(params IEnumerable<string> files)
    {
        foreach (var file in files) if (File.Exists(file)) File.Delete(file);
    }

    public static void WriteIfChanged(string path, string text)
    {
        text = text.Replace("\r\n", "\n");
        if (File.Exists(path) && File.ReadAllText(path) == text) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    public static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>The names asked for that do not exist, as a message, or null.</summary>
    /// <param name="kind">What they are, e.g. "model".</param>
    public static string? Unknown(IEnumerable<string> names, IReadOnlyCollection<string> all, string kind) =>
        names.Except(all).FirstOrDefault() is { } unknown ? $"no {kind} '{unknown}'. There are: {string.Join(", ", all)}" : null;
}

/// <summary>A small file that remembers what something was made from, so that it is not made again for nothing.</summary>
internal sealed class Stamp(string file)
{
    public bool Is(string value) => File.Exists(file) && File.ReadAllText(file) == value;

    public void Set(string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, value);
    }
}

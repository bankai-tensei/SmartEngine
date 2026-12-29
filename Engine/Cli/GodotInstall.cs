using System.IO.Compression;
using System.Security.Cryptography;

namespace SmartEngine.Cli;

/// <summary>The official Godot .NET build and export templates, shared by all games of this user in
/// %LOCALAPPDATA%\SmartEngine (override with SMARTENGINE_HOME). Godot runs in self-contained mode (_sc_ file), so
/// its settings and templates stay inside that folder too.</summary>
internal static class GodotInstall
{
    private const string Version = ProjectFiles.GodotVersion;
    private const string BaseUrl = $"https://github.com/godotengine/godot/releases/download/{Version}-stable/";

    private static string? HomeOverride => Environment.GetEnvironmentVariable("SMARTENGINE_HOME");

    public static string Home => HomeOverride ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartEngine");

    /// <summary>Folder feed the engine's tools/pack.ps1 publishes to.</summary>
    public static string Feed => Path.Combine(Home, "feed");

    /// <summary><see cref="Feed"/> as written to a game's nuget.config: valid for every user.</summary>
    public static string PortableFeed => HomeOverride != null ? Feed : @"%LOCALAPPDATA%\SmartEngine\feed";

    private static string Dir => Path.Combine(Home, "godot", Version);
    private static string TemplatesDir => Path.Combine(Dir, "editor_data", "export_templates", $"{Version}.stable.mono");
    private static string Exe => Path.Combine(Dir, $"Godot_v{Version}-stable_mono_win64.exe");

    public static string RequireExe() => File.Exists(Exe) ? Exe
        : throw new SmartException($"Godot {Version} is not installed. Run once: smart setup");

    public static void RequireTemplates()
    {
        RequireExe();
        if (!File.Exists(Path.Combine(TemplatesDir, "version.txt")))
            throw new SmartException($"The Godot {Version} export templates are not installed. Run once: smart setup --templates");
    }

    public static int Setup(bool templates)
    {
        var downloads = Path.Combine(Home, "downloads", Version);
        Directory.CreateDirectory(downloads);
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        if (!File.Exists(Exe)) Extract($"Godot_v{Version}-stable_mono_win64.zip", $"Godot_v{Version}-stable_mono_win64", Dir);
        File.WriteAllText(Path.Combine(Dir, "_sc_"), "");
        Console.WriteLine($"Godot: {Exe}");

        if (templates)
        {
            if (!File.Exists(Path.Combine(TemplatesDir, "version.txt")))
                Extract($"Godot_v{Version}-stable_mono_export_templates.tpz", "templates", TemplatesDir);
            Console.WriteLine($"Export templates: {TemplatesDir}");
        }
        return 0;

        // Unpacks next to the destination and moves the result there, so an interrupted setup leaves nothing half done.
        void Extract(string archive, string innerDir, string destination)
        {
            var file = Download(archive);
            var temp = destination + ".tmp";
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
            Console.WriteLine($"Unpacking {archive} ...");
            ZipFile.ExtractToDirectory(file, temp);
            if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
            Directory.Move(Path.Combine(temp, innerDir), destination);
            Directory.Delete(temp, recursive: true);
        }

        string Download(string name)
        {
            var sums = Path.Combine(downloads, "SHA512-SUMS.txt");
            if (!File.Exists(sums)) Fetch("SHA512-SUMS.txt", sums);
            var expected = File.ReadLines(sums).Select(l => l.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .FirstOrDefault(p => p.Length == 2 && p[1] == name)?[0] ?? throw new SmartException($"no checksum for {name} in {sums}");
            var path = Path.Combine(downloads, name);
            if (File.Exists(path) && Matches(path)) return path;
            Fetch(name, path);
            if (Matches(path)) return path;
            File.Delete(path);
            throw new SmartException($"checksum mismatch for {name}; run setup again.");

            bool Matches(string p)
            {
                using var stream = File.OpenRead(p);
                return Convert.ToHexString(SHA512.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        void Fetch(string name, string path)
        {
            Console.WriteLine($"Downloading {name} ...");
            try
            {
                using var source = http.GetStreamAsync(BaseUrl + name).GetAwaiter().GetResult();
                using (var target = File.Create(path + ".part")) source.CopyTo(target);
                File.Move(path + ".part", path, overwrite: true);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                throw new SmartException($"could not download {BaseUrl + name}: {ex.Message}");
            }
        }
    }
}

namespace SmartEngine.Cli;

/// <summary>Converts sound files that Godot cannot read: assets/x.m4a becomes assets/x.m4a.ogg next to it. Both are
/// committed, so only whoever adds or changes such a file needs ffmpeg.</summary>
internal static class SoundConverter
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".m4a", ".aac", ".flac", ".opus", ".wma", ".aif", ".aiff" };

    /// <summary>Adds a step only if there is something to convert. Returns false if a sound is missing afterwards.</summary>
    public static bool Run(GameProject game, Steps steps)
    {
        var stampFile = Path.Combine(game.WorkDir, "sounds.stamp");
        var done = File.Exists(stampFile) ? File.ReadAllLines(stampFile).ToHashSet() : [];
        var sources = Sources(game).Select(f => (Source: f, Target: f + ".ogg", Stamp: Stamp(game, f))).ToList();
        var stale = sources.Where(s => !File.Exists(s.Target) || !done.Contains(s.Stamp)).ToList();
        if (stale.Count == 0) return true;

        if (Tools.MissingFfmpeg() is { } missing)
        {
            missing += " (or provide the sound as .ogg, .wav or .mp3)";
            if (stale.All(s => File.Exists(s.Target)))
            {
                steps.Skip("sounds", $"using the existing .ogg files. {missing}");
                return true;
            }
            return steps.Run("sounds", output =>
            {
                output.AddRange(stale.Where(s => !File.Exists(s.Target)).Select(s => Path.GetRelativePath(game.Root, s.Source)));
                return missing;
            });
        }
        return steps.Run("sounds", output =>
        {
            var failed = new HashSet<string>();
            foreach (var (source, target, stamp) in stale)
            {
                if (Convert(source, target) is { } error)
                {
                    failed.Add(stamp);
                    output.Add($"{Path.GetRelativePath(game.Root, source)}: {error}");
                }
            }
            File.WriteAllLines(stampFile, sources.Select(s => s.Stamp).Where(s => !failed.Contains(s)));
            return failed.Count == 0 ? null : $"{failed.Count} sound(s) could not be converted";
        });
    }

    private static IEnumerable<string> Sources(GameProject game) => game.AssetFiles().Where(f => Extensions.Contains(Path.GetExtension(f)));

    private static string Stamp(GameProject game, string file)
    {
        var info = new FileInfo(file);
        return $"{Path.GetRelativePath(game.AssetsDir, file)}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
    }

    private static string? Convert(string source, string target)
    {
        var temp = Path.Combine(Path.GetTempPath(), $"smart-{Guid.NewGuid():N}.ogg");
        try
        {
            // bitexact: the same input gives the same file, so converting again shows no change in git.
            var (code, lines) = Shell.Capture("ffmpeg", ["-nostdin", "-y", "-v", "error", "-i", source, "-vn", "-map_metadata", "-1",
                "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "6", temp], Path.GetTempPath(), 300);
            if (code != 0) return lines.LastOrDefault(l => l.Length > 0) ?? $"ffmpeg: exit {code}";
            File.Move(temp, target, overwrite: true);
            return null;
        }
        finally
        {
            File.Delete(temp);
        }
    }
}

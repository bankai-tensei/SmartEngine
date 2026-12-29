namespace SmartEngine.Cli;

/// <summary>smart run: the game in a window, for a human to play.</summary>
internal static class RunCommand
{
    /// <param name="scenario">Null: the game as players get it, with its title screen if it has one.</param>
    public static int Run(GameProject game, string? scenario)
    {
        var exe = GodotInstall.RequireExe();
        var steps = new Steps();
        if (!GameAssets.Prepare(game, steps)) return steps.Finish();
        string[] options = scenario == null ? [] : ["--", "--scenario", scenario];
        return Shell.Passthrough(exe, ["--path", game.AssetsDir, .. options], game.AssetsDir);
    }
}

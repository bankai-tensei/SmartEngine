using System.Diagnostics;
using System.Text;

namespace SmartEngine.Cli;

internal static class Shell
{
    /// <summary>Exit code reported for a process killed at its time limit.</summary>
    public const int TimedOut = 124;

    private static ProcessStartInfo StartInfo(string file, IEnumerable<string> args, string cwd)
    {
        var info = new ProcessStartInfo(file) { WorkingDirectory = cwd, UseShellExecute = false };
        foreach (var a in args) info.ArgumentList.Add(a);
        return info;
    }

    /// <summary>Runs a process on this console and returns its exit code.</summary>
    public static int Passthrough(string file, IEnumerable<string> args, string cwd)
    {
        using var p = Process.Start(StartInfo(file, args, cwd))!;
        p.WaitForExit();
        return p.ExitCode;
    }

    /// <summary>Runs a process without a window and returns its exit code and output lines.</summary>
    public static (int Code, List<string> Lines) Capture(string file, IEnumerable<string> args, string cwd, int timeoutSec = 600)
    {
        var info = StartInfo(file, args, cwd);
        info.CreateNoWindow = true;
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en"; // output is searched for English words
        var lines = new List<string>();
        using var p = new Process { StartInfo = info };
        var closed = new CountdownEvent(2);
        // Threads of its own: those of the pool may all be busy for longer than the wait below.
        void Read(StreamReader output) => new Thread(() =>
        {
            while (output.ReadLine() is { } line)
                lock (lines) lines.Add(line);
            closed.Signal();
        }) { IsBackground = true }.Start();
        p.Start();
        Read(p.StandardOutput);
        Read(p.StandardError);
        bool exited = p.WaitForExit(timeoutSec * 1000);
        if (!exited) p.Kill(entireProcessTree: true);
        // Compiler servers started by dotnet can keep the pipes open: do not wait for them forever.
        closed.Wait(TimeSpan.FromSeconds(3));
        lock (lines) return (exited ? p.ExitCode : TimedOut, lines.ToList());
    }

    /// <summary>One command line for CreateProcess, quoted by the rules of CommandLineToArgvW.</summary>
    public static string CommandLine(string file, IEnumerable<string> args) =>
        string.Join(' ', args.Prepend(file).Select(Quote));

    internal static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny([' ', '\t', '"']) < 0) return arg;
        var sb = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                slashes++;
                continue;
            }
            // Backslashes are literal unless they precede a quote; then each one is doubled.
            sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }
        return sb.Append('\\', slashes * 2).Append('"').ToString();
    }
}

// Runs a process on a separate Win32 desktop that is never shown. The GPU renders normally (real screenshots),
// but no window appears on the user's screen and keyboard focus is never taken.
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;

namespace SmartEngine.Cli;

internal static class HiddenDesktop
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr devmode, int flags, uint access, IntPtr sa);
    [DllImport("user32.dll", SetLastError = true)] static extern bool CloseDesktop(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string? app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr env, string? cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string? lpReserved; public string? lpDesktop; public string? lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int pid, tid; }

    private static int _count; // several runs may be active at once, each on its own desktop

    /// <summary>Returns the exit code; Shell.TimedOut on timeout (process is killed). Throws on launch failure.</summary>
    /// <param name="environment">Variables to set for the process besides those of this one.</param>
    public static int Run(string commandLine, string workingDir, int timeoutMs, IReadOnlyDictionary<string, string>? environment = null)
    {
        string name = $"SmartEngineHidden{Environment.ProcessId}-{Interlocked.Increment(ref _count)}";
        IntPtr desk = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000 /*GENERIC_ALL*/, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new InvalidOperationException("CreateDesktop failed: " + Marshal.GetLastWin32Error());
        IntPtr block = environment == null ? IntPtr.Zero : Marshal.StringToHGlobalUni(EnvironmentBlock(environment));
        try
        {
            var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = name };
            if (!CreateProcessW(null, new StringBuilder(commandLine), IntPtr.Zero, IntPtr.Zero, false, 0x400 /*CREATE_UNICODE_ENVIRONMENT*/, block,
                    workingDir, ref si, out var pi))
                throw new InvalidOperationException("CreateProcess failed: " + Marshal.GetLastWin32Error());
            try
            {
                if (WaitForSingleObject(pi.hProcess, (uint)timeoutMs) != 0)
                {
                    TerminateProcess(pi.hProcess, 1);
                    WaitForSingleObject(pi.hProcess, 5000);
                    return Shell.TimedOut;
                }
                GetExitCodeProcess(pi.hProcess, out uint code);
                return unchecked((int)code);
            }
            finally { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
        }
        finally
        {
            Marshal.FreeHGlobal(block);
            CloseDesktop(desk);
        }
    }

    /// <summary>The variables of this process and <paramref name="more"/>, which win, in the form CreateProcess wants: sorted
    /// "name=value" texts that each end with a null character, and one more at the end.</summary>
    internal static string EnvironmentBlock(IReadOnlyDictionary<string, string> more)
    {
        var all = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry e in Environment.GetEnvironmentVariables()) all[(string)e.Key] = (string?)e.Value ?? "";
        foreach (var (name, value) in more) all[name] = value;
        return string.Concat(all.Select(p => $"{p.Key}={p.Value}\0")) + "\0";
    }
}

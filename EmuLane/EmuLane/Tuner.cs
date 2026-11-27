using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace EmuLane;

public record Profile(string Name, string Description, ProcessPriorityClass Priority, bool HighPower, uint TimerHundredNs);

public record Target(Process Proc)
{
    public string Label => $"{Proc.ProcessName} (PID {Proc.Id})";
}

public static class Tuner
{
    // Nama proses emulator yang umum. Sesuaikan jika emulator Anda berbeda.
    public static readonly string[] EmulatorNames =
        { "HD-Player", "dnplayer", "LdVBoxHeadless", "MEmu", "MuMuPlayer", "NemuPlayer" };

    public const string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    [DllImport("ntdll.dll")]
    static extern int NtSetTimerResolution(uint desired, bool set, out uint current);

    public static void SetTimer(uint hundredNs, bool set) => NtSetTimerResolution(hundredNs, set, out _);

    public static string? GetActiveScheme()
    {
        var o = RunPowerCfg("/getactivescheme");
        var m = Regex.Match(o, @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
        return m.Success ? m.Value : null;
    }

    public static bool SetScheme(string guid) => RunPowerCfg($"/setactive {guid}", out int code) != null && code == 0;

    static string RunPowerCfg(string args) => RunPowerCfg(args, out _) ?? "";

    static string? RunPowerCfg(string args, out int exitCode)
    {
        exitCode = -1;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("powercfg", args)
            { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
            if (p == null) return null;
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            exitCode = p.ExitCode;
            return o;
        }
        catch { return null; }
    }

    public static List<Target> FindEmulators() =>
        Process.GetProcesses()
            .Where(p => EmulatorNames.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase))
            .Select(p => new Target(p)).ToList();
}

public sealed class Session
{
    readonly Process _proc;
    readonly Profile _profile;
    readonly Action<string> _log;
    ProcessPriorityClass _prevPriority;
    string? _prevScheme;
    bool _timerSet, _stopped;

    public event Action? Ended;

    public Session(Process proc, Profile profile, Action<string> log)
    { _proc = proc; _profile = profile; _log = log; }

    public void Start()
    {
        try
        {
            _prevPriority = _proc.PriorityClass;
            _proc.PriorityClass = _profile.Priority;
            _log($"Prioritas {_prevPriority} -> {_profile.Priority}");
        }
        catch (Exception e) { _log("Prioritas gagal: " + e.Message); }

        if (_profile.HighPower)
        {
            _prevScheme = Tuner.GetActiveScheme();
            _log(Tuner.SetScheme(Tuner.HighPerformanceGuid)
                ? "Power plan: High Performance"
                : "Power plan tidak bisa diubah (dilewati)");
        }

        if (_profile.TimerHundredNs > 0)
        {
            Tuner.SetTimer(_profile.TimerHundredNs, true);
            _timerSet = true;
            _log($"Timer resolution {_profile.TimerHundredNs / 10000.0:0.0} ms");
        }

        try
        {
            _proc.EnableRaisingEvents = true;
            _proc.Exited += (_, _) => { _log("Emulator ditutup."); Stop(); };
        }
        catch (Exception e) { _log("Pemantau proses gagal: " + e.Message); }
    }

    public void Stop()
    {
        if (_stopped) return;
        _stopped = true;

        if (_timerSet) { Tuner.SetTimer(_profile.TimerHundredNs, false); _log("Timer dilepas"); }
        if (_prevScheme != null) { Tuner.SetScheme(_prevScheme); _log("Power plan dipulihkan"); }
        try { if (!_proc.HasExited) { _proc.PriorityClass = _prevPriority; _log("Prioritas dipulihkan"); } }
        catch { }

        Ended?.Invoke();
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace VramGuard.Services;

public sealed class RunningAppSnapshot
{
    public string AppName { get; set; } = string.Empty;
    public string ExePath { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int ProcessCount { get; set; }
    public long VramBytes { get; set; }
    public bool IsDesktopCandidate { get; set; }
}

public sealed class TelemetrySnapshot
{
    public string DGpuName { get; set; } = "Discrete GPU";
    public double DGpuUsedMb { get; set; }
    public double DGpuTotalMb { get; set; }
    public bool HasIGpu { get; set; }
    public string IGpuName { get; set; } = string.Empty;
    public List<RunningAppSnapshot> Apps { get; set; } = new();
}

public static class GpuTelemetryService
{
    private static readonly Regex PidRegex = new(@"^pid_(\d+)_", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static readonly HashSet<string> BrowserNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "brave", "firefox", "opera", "vivaldi", "arc", "zen", "waterfox", "librewolf"
    };

    public static readonly HashSet<string> ElectronNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "discord", "discordptb", "discordcanary", "slack", "spotify", "code", "cursor",
        "obsidian", "ms-teams", "teams", "notion", "telegram", "whatsapp", "signal",
        "postman", "figma", "linear", "tidal", "steamwebhelper", "epicwebhelper",
        "battle.net", "overwolf", "lghub", "icue", "armourycrate", "nzxt cam"
    };

    private static readonly HashSet<string> CoreOsExclusions = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "csrss", "fontdrvhost", "winlogon", "svchost", "sihost", "ctfmon",
        "searchhost", "startmenuexperiencehost", "shellexperiencehost", "textinputhost",
        "runtimebroker", "audiodg", "conhost"
    };

    public static TelemetrySnapshot Collect()
    {
        var snap = new TelemetrySnapshot();

        TryReadNvidiaSmi(snap);
        TryReadVideoControllers(snap);

        if (snap.DGpuTotalMb <= 0)
        {
            TryReadFallbackAdapterVram(snap);
        }

        Dictionary<int, long> pidVram = ReadPerProcessDedicatedVram();
        snap.Apps = AggregateRunningProcesses(pidVram);
        return snap;
    }

    private static void TryReadNvidiaSmi(TelemetrySnapshot snap)
    {
        string? smiPath = FindNvidiaSmi();
        if (smiPath is null) return;

        try
        {
            using var proc = new Process();
            proc.StartInfo = new ProcessStartInfo
            {
                FileName = smiPath,
                Arguments = "--query-gpu=name,memory.used,memory.total --format=csv,noheader,nounits",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            proc.Start();
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(2500);

            string? firstLine = output
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(firstLine))
            {
                string[] parts = firstLine.Split(',');
                if (parts.Length >= 3)
                {
                    snap.DGpuName = parts[0].Trim();
                    if (double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double used))
                        snap.DGpuUsedMb = used;
                    if (double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double total))
                        snap.DGpuTotalMb = total;
                }
            }
        }
        catch { }
    }

    private static string? FindNvidiaSmi()
    {
        string[] candidates =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"),
            @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe"
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static void TryReadVideoControllers(TelemetrySnapshot snap)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                string name = Convert.ToString(obj["Name"])?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (Regex.IsMatch(name, "Microsoft Basic|Parsec|Virtual|Remote|Citrix|Meta|Oculus|Indirect", RegexOptions.IgnoreCase))
                    continue;

                bool isIntegrated =
                    Regex.IsMatch(name, @"Intel.*(UHD|Iris|HD Graphics|Graphics\b)", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(name, @"^AMD Radeon(\(TM\))? Graphics$", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(name, @"Vega \d+ Graphics", RegexOptions.IgnoreCase);

                if (isIntegrated)
                {
                    snap.HasIGpu = true;
                    snap.IGpuName = name;
                }
                else if (snap.DGpuTotalMb <= 0)
                {
                    snap.DGpuName = name;
                }
            }
        }
        catch { }
    }

    private static void TryReadFallbackAdapterVram(TelemetrySnapshot snap)
    {
        try
        {
            const string displayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            using RegistryKey? baseKey = Registry.LocalMachine.OpenSubKey(displayClass);
            if (baseKey is not null)
            {
                long maxBytes = 0;
                foreach (string sub in baseKey.GetSubKeyNames())
                {
                    if (!sub.StartsWith("0", StringComparison.Ordinal)) continue;
                    using RegistryKey? subKey = baseKey.OpenSubKey(sub);
                    object? raw = subKey?.GetValue("HardwareInformation.qwMemorySize");
                    if (raw is long qw && qw > maxBytes) maxBytes = qw;
                    else if (raw is byte[] bytes && bytes.Length >= 8)
                    {
                        long parsed = BitConverter.ToInt64(bytes, 0);
                        if (parsed > maxBytes) maxBytes = parsed;
                    }
                }
                if (maxBytes > 0) snap.DGpuTotalMb = maxBytes / 1048576.0;
            }
        }
        catch { }

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory");
            long maxUsed = 0;
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                if (obj["DedicatedUsage"] is not null)
                {
                    long val = Convert.ToInt64(obj["DedicatedUsage"]);
                    if (val > maxUsed) maxUsed = val;
                }
            }
            snap.DGpuUsedMb = maxUsed / 1048576.0;
        }
        catch { }
    }

    private static Dictionary<int, long> ReadPerProcessDedicatedVram()
    {
        var pidVram = new Dictionary<int, long>();

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory");
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                if (obj["DedicatedUsage"] is null) continue;
                long usage = Convert.ToInt64(obj["DedicatedUsage"]);
                if (usage <= 0) continue;

                string name = Convert.ToString(obj["Name"]) ?? string.Empty;
                Match m = PidRegex.Match(name);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int pid))
                {
                    pidVram[pid] = pidVram.TryGetValue(pid, out long cur) ? cur + usage : usage;
                }
            }
        }
        catch { }

        if (pidVram.Count > 0) return pidVram;

        try
        {
            var cat = new PerformanceCounterCategory("GPU Process Memory");
            foreach (string instance in cat.GetInstanceNames())
            {
                Match m = PidRegex.Match(instance);
                if (!m.Success || !int.TryParse(m.Groups[1].Value, out int pid)) continue;
                try
                {
                    using var counter = new PerformanceCounter("GPU Process Memory", "Dedicated Usage", instance, readOnly: true);
                    long val = (long)counter.NextValue();
                    if (val > 0)
                    {
                        pidVram[pid] = pidVram.TryGetValue(pid, out long cur) ? cur + val : val;
                    }
                }
                catch { }
            }
        }
        catch { }

        return pidVram;
    }

    private static List<RunningAppSnapshot> AggregateRunningProcesses(Dictionary<int, long> pidVram)
    {
        var exeMap = new Dictionary<string, RunningAppSnapshot>(StringComparer.OrdinalIgnoreCase);
        string sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        int selfPid = Process.GetCurrentProcess().Id;

        foreach (Process proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id == selfPid || proc.Id <= 4) continue;

                string? exePath = NativeWin32.TryGetProcessPath(proc.Id);
                if (string.IsNullOrWhiteSpace(exePath)) continue;

                pidVram.TryGetValue(proc.Id, out long vram);
                bool hasWindow = false;
                try { hasWindow = proc.MainWindowHandle != IntPtr.Zero; } catch { }

                string baseName = Path.GetFileNameWithoutExtension(exePath);
                if (CoreOsExclusions.Contains(baseName)) continue;

                bool isBrowser = BrowserNames.Contains(baseName);
                bool isElectron = ElectronNames.Contains(baseName);
                bool isDesktop = isBrowser || isElectron;

                if (exePath.StartsWith(sys32, StringComparison.OrdinalIgnoreCase) && !hasWindow && vram < 20 * 1048576L)
                    continue;

                if (!hasWindow && vram <= 0 && !isDesktop)
                    continue;

                if (!exeMap.TryGetValue(exePath, out RunningAppSnapshot? entry) || entry is null)
                {
                    string friendly = baseName;
                    try
                    {
                        var info = FileVersionInfo.GetVersionInfo(exePath);
                        if (!string.IsNullOrWhiteSpace(info.FileDescription) && info.FileDescription.Length <= 42)
                        {
                            friendly = info.FileDescription.Trim();
                        }
                    }
                    catch { }

                    string category = isBrowser ? "Browser" : isElectron ? "Electron" : string.Empty;
                    entry = new RunningAppSnapshot
                    {
                        AppName = friendly,
                        ExePath = exePath,
                        Category = category,
                        IsDesktopCandidate = isDesktop
                    };
                    exeMap[exePath] = entry;
                }

                entry.ProcessCount++;
                entry.VramBytes += vram;
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }

        return exeMap.Values.ToList();
    }
}

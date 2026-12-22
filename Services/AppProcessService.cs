using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace VramGuard.Services;

public static class AppProcessService
{
    public static Task<bool> RestartExecutableAsync(string exePath)
    {
        return Task.Run(() =>
        {
            var matching = new List<Process>();
            foreach (Process proc in Process.GetProcesses())
            {
                try
                {
                    string? path = NativeWin32.TryGetProcessPath(proc.Id);
                    if (path is not null && string.Equals(path, exePath, StringComparison.OrdinalIgnoreCase))
                    {
                        matching.Add(proc);
                        continue;
                    }
                }
                catch { }
                proc.Dispose();
            }

            if (matching.Count > 0)
            {
                foreach (Process p in matching)
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                            p.CloseMainWindow();
                    }
                    catch { }
                }

                Thread.Sleep(900);

                foreach (Process p in matching)
                {
                    try
                    {
                        if (!p.HasExited)
                            p.Kill();
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }

                Thread.Sleep(350);
            }

            if (!File.Exists(exePath)) return false;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                return false;
            }
        });
    }
}

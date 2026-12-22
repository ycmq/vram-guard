using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace VramGuard.Services;

public sealed class GpuRegEntry
{
    public string OriginalPath { get; }
    public string RawValue { get; }
    public int Preference { get; }

    public GpuRegEntry(string originalPath, string rawValue, int preference)
    {
        OriginalPath = originalPath;
        RawValue = rawValue;
        Preference = preference;
    }
}

public sealed class GpuRegistryService
{
    private const string SubKeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private static readonly Regex PrefRegex = new(@"GpuPreference=(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly Dictionary<string, string?> _sessionBaseline = new(StringComparer.OrdinalIgnoreCase);

    public int SessionChangeCount => _sessionBaseline.Count;

    public Dictionary<string, GpuRegEntry> ReadAllPreferences()
    {
        var result = new Dictionary<string, GpuRegEntry>(StringComparer.OrdinalIgnoreCase);
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SubKeyPath, writable: false);
        if (key is null) return result;

        foreach (string name in key.GetValueNames())
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (string.Equals(name, "DirectXUserGlobalSettings", StringComparison.OrdinalIgnoreCase)) continue;

            string raw = Convert.ToString(key.GetValue(name)) ?? string.Empty;
            int pref = 0;
            Match m = PrefRegex.Match(raw);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int parsed))
            {
                pref = parsed;
            }
            result[name] = new GpuRegEntry(name, raw, pref);
        }

        return result;
    }

    public void SetPreference(string exePath, int preference)
    {
        if (preference is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(preference));

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(SubKeyPath)
            ?? throw new InvalidOperationException("Unable to open Windows DirectX GPU preferences registry key.");

        string existingName = exePath;
        foreach (string name in key.GetValueNames())
        {
            if (string.Equals(name, exePath, StringComparison.OrdinalIgnoreCase))
            {
                existingName = name;
                break;
            }
        }

        string existingRaw = Convert.ToString(key.GetValue(existingName)) ?? string.Empty;
        if (!_sessionBaseline.ContainsKey(exePath))
        {
            _sessionBaseline[exePath] = string.IsNullOrEmpty(existingRaw) ? null : existingRaw;
        }

        var otherTokens = existingRaw
            .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0 && !t.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (preference == 0 && otherTokens.Count == 0)
        {
            key.DeleteValue(existingName, throwOnMissingValue: false);
        }
        else
        {
            var tokens = new List<string> { $"GpuPreference={preference}" };
            tokens.AddRange(otherTokens);
            string updated = string.Join(";", tokens) + ";";
            key.SetValue(existingName, updated, RegistryValueKind.String);
        }
    }

    public int UndoSessionChanges()
    {
        if (_sessionBaseline.Count == 0) return 0;

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(SubKeyPath)
            ?? throw new InvalidOperationException("Unable to open Windows DirectX GPU preferences registry key.");
        string[] existingNames = key.GetValueNames();

        foreach (var kv in _sessionBaseline)
        {
            string targetName = existingNames.FirstOrDefault(n =>
                string.Equals(n, kv.Key, StringComparison.OrdinalIgnoreCase)) ?? kv.Key;

            if (kv.Value is null)
            {
                key.DeleteValue(targetName, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(targetName, kv.Value, RegistryValueKind.String);
            }
        }

        int restored = _sessionBaseline.Count;
        _sessionBaseline.Clear();
        return restored;
    }

    public void ExportProfile(string filePath)
    {
        var entries = ReadAllPreferences()
            .Where(kv => kv.Key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Value.OriginalPath, kv => kv.Value.Preference);

        var ser = new JavaScriptSerializer();
        string json = ser.Serialize(entries);
        File.WriteAllText(filePath, json);
    }

    public int ImportProfile(string filePath)
    {
        string json = File.ReadAllText(filePath);
        var ser = new JavaScriptSerializer();
        var entries = ser.Deserialize<Dictionary<string, int>>(json);
        if (entries is null || entries.Count == 0) return 0;

        int count = 0;
        foreach (var kv in entries)
        {
            if (string.IsNullOrWhiteSpace(kv.Key)) continue;
            int pref = Math.Max(0, Math.Min(2, kv.Value));
            SetPreference(kv.Key, pref);
            count++;
        }
        return count;
    }
}

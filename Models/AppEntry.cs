using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VramGuard.Models;

public sealed class AppEntry : INotifyPropertyChanged
{
    private bool _isSelected;
    private string _appName = string.Empty;
    private string _exePath = string.Empty;
    private string _category = string.Empty;
    private int _processCount;
    private bool _isRunning;
    private long _vramBytes;
    private int _preference;
    private int _initialPreference;
    private bool _isDesktopCandidate;
    private double _vramBarWidth;
    private string _vramBarColor = "#3B82F6";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                Notify();
                Notify(nameof(RowBg));
                Notify(nameof(RowBorder));
            }
        }
    }

    public string RowBg => _isSelected ? "#162136" : "#151923";
    public string RowBorder => _isSelected ? "#3B82F6" : "#222836";

    public string AppName
    {
        get => _appName;
        set { _appName = value; Notify(); }
    }

    public string ExePath
    {
        get => _exePath;
        set { _exePath = value; Notify(); }
    }

    public string Category
    {
        get => _category;
        set
        {
            _category = value;
            Notify();
            Notify(nameof(CategoryVisibility));
            Notify(nameof(CategoryBg));
            Notify(nameof(CategoryFg));
        }
    }

    public string CategoryVisibility => string.IsNullOrEmpty(_category) ? "Collapsed" : "Visible";

    public string CategoryBg => _category switch
    {
        "Browser" => "#1E293B",
        "Electron" => "#271F3A",
        "Configured" => "#1E2430",
        _ => "#1C212E"
    };

    public string CategoryFg => _category switch
    {
        "Browser" => "#60A5FA",
        "Electron" => "#C084FC",
        "Configured" => "#94A3B8",
        _ => "#9CA3AF"
    };

    public int ProcessCount
    {
        get => _processCount;
        set
        {
            _processCount = value;
            Notify();
            Notify(nameof(ProcessBadge));
            Notify(nameof(ProcessBadgeFg));
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            _isRunning = value;
            Notify();
            Notify(nameof(ProcessBadge));
            Notify(nameof(ProcessBadgeFg));
            Notify(nameof(NeedsRestart));
            Notify(nameof(NeedsRestartVisibility));
            Notify(nameof(RestartButtonVisibility));
        }
    }

    public string ProcessBadge
    {
        get
        {
            if (!_isRunning) return "Not running";
            return _processCount == 1 ? "1 proc" : $"{_processCount} procs";
        }
    }

    public string ProcessBadgeFg => _isRunning ? "#9CA3AF" : "#525B70";

    public long VramBytes
    {
        get => _vramBytes;
        set
        {
            _vramBytes = value;
            Notify();
            Notify(nameof(VramDisplay));
            Notify(nameof(VramTextColor));
        }
    }

    public string VramDisplay
    {
        get
        {
            if (_vramBytes <= 0) return _isRunning ? "0 MB" : "-";
            double mb = _vramBytes / 1048576.0;
            if (mb >= 1024.0) return $"{mb / 1024.0:0.00} GB";
            if (mb >= 10.0) return $"{Math.Round(mb):N0} MB";
            return $"{mb:0.0} MB";
        }
    }

    public string VramTextColor
    {
        get
        {
            double mb = _vramBytes / 1048576.0;
            if (mb >= 1024.0) return "#F87171";
            if (mb >= 300.0) return "#FBBF24";
            if (mb > 0.5) return "#E5E7EB";
            return "#6B7280";
        }
    }

    public double VramBarWidth
    {
        get => _vramBarWidth;
        set { _vramBarWidth = value; Notify(); }
    }

    public string VramBarColor
    {
        get => _vramBarColor;
        set { _vramBarColor = value; Notify(); }
    }

    public int Preference
    {
        get => _preference;
        set
        {
            if (_preference != value)
            {
                _preference = value;
                Notify();
                Notify(nameof(IsDefaultSelected));
                Notify(nameof(IsIGpuSelected));
                Notify(nameof(IsDGpuSelected));
                Notify(nameof(NeedsRestart));
                Notify(nameof(NeedsRestartVisibility));
            }
        }
    }

    public int InitialPreference
    {
        get => _initialPreference;
        set
        {
            _initialPreference = value;
            Notify();
            Notify(nameof(NeedsRestart));
            Notify(nameof(NeedsRestartVisibility));
        }
    }

    public bool IsDefaultSelected => _preference == 0;
    public bool IsIGpuSelected => _preference == 1;
    public bool IsDGpuSelected => _preference == 2;

    public bool NeedsRestart => _isRunning && (_preference != _initialPreference);
    public string NeedsRestartVisibility => NeedsRestart ? "Visible" : "Collapsed";
    public string RestartButtonVisibility => _isRunning ? "Visible" : "Collapsed";

    public bool IsDesktopCandidate
    {
        get => _isDesktopCandidate;
        set { _isDesktopCandidate = value; Notify(); }
    }
}

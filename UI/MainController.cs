using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using VramGuard.Models;
using VramGuard.Services;

namespace VramGuard.UI;

public sealed class MainController
{
    private readonly Window _window;
    private readonly GpuRegistryService _registry = new();
    private readonly ObservableCollection<AppEntry> _allItems = new();
    private readonly ObservableCollection<AppEntry> _filteredItems = new();
    private readonly Dictionary<string, int> _initialPrefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _autoTimer;

    private string _activeFilter = "All";
    private string _activeSort = "VramDesc";
    private bool _isRefreshing;

    private readonly Grid _rootGrid;
    private readonly Button _btnMin;
    private readonly Button _btnMax;
    private readonly Button _btnClose;
    private readonly TextBlock _txtDGpuPct;
    private readonly TextBlock _txtDGpuVram;
    private readonly TextBlock _txtDGpuName;
    private readonly Border _barDGpuVram;
    private readonly Ellipse _dotIGpu;
    private readonly TextBlock _txtIGpuStatus;
    private readonly TextBlock _txtIGpuName;
    private readonly TextBlock _txtIGpuCount;
    private readonly TextBlock _txtReclaimable;
    private readonly TextBlock _txtReclaimableHint;
    private readonly Button _btnQuickOffload;
    private readonly Button _btnRestartChanged;
    private readonly TextBox _txtSearch;
    private readonly TextBlock _txtSearchPlaceholder;
    private readonly Button _btnClearSearch;
    private readonly RadioButton _pillAll;
    private readonly RadioButton _pillVram;
    private readonly RadioButton _pillDesktop;
    private readonly RadioButton _pillIGpu;
    private readonly RadioButton _pillDGpu;
    private readonly RadioButton _pillChecked;
    private readonly ComboBox _cmbSort;
    private readonly Button _btnAddExe;
    private readonly Button _btnRefresh;
    private readonly Border _multiBarBorder;
    private readonly CheckBox _chkSelectAll;
    private readonly Button _btnCheckDesktop;
    private readonly Button _btnCheckHighVram;
    private readonly Button _btnClearChecks;
    private readonly TextBlock _txtSelectedCount;
    private readonly Button _btnBulkIGpu;
    private readonly Button _btnBulkDGpu;
    private readonly Button _btnBulkDefault;
    private readonly Button _btnRestartChecked;
    private readonly ListView _lstApps;
    private readonly TextBlock _txtEmptyState;
    private readonly TextBlock _txtStatus;
    private readonly Button _btnUndoSession;
    private readonly Button _btnExport;
    private readonly Button _btnImport;
    private readonly CheckBox _chkAutoRefresh;
    private readonly TextBlock _txtLastUpdated;

    public MainController(Window window)
    {
        _window = window;

        _rootGrid = Req<Grid>("RootGrid");
        _btnMin = Req<Button>("BtnMin");
        _btnMax = Req<Button>("BtnMax");
        _btnClose = Req<Button>("BtnClose");
        _txtDGpuPct = Req<TextBlock>("TxtDGpuPct");
        _txtDGpuVram = Req<TextBlock>("TxtDGpuVram");
        _txtDGpuName = Req<TextBlock>("TxtDGpuName");
        _barDGpuVram = Req<Border>("BarDGpuVram");
        _dotIGpu = Req<Ellipse>("DotIGpu");
        _txtIGpuStatus = Req<TextBlock>("TxtIGpuStatus");
        _txtIGpuName = Req<TextBlock>("TxtIGpuName");
        _txtIGpuCount = Req<TextBlock>("TxtIGpuCount");
        _txtReclaimable = Req<TextBlock>("TxtReclaimable");
        _txtReclaimableHint = Req<TextBlock>("TxtReclaimableHint");
        _btnQuickOffload = Req<Button>("BtnQuickOffload");
        _btnRestartChanged = Req<Button>("BtnRestartChanged");
        _txtSearch = Req<TextBox>("TxtSearch");
        _txtSearchPlaceholder = Req<TextBlock>("TxtSearchPlaceholder");
        _btnClearSearch = Req<Button>("BtnClearSearch");
        _pillAll = Req<RadioButton>("PillAll");
        _pillVram = Req<RadioButton>("PillVram");
        _pillDesktop = Req<RadioButton>("PillDesktop");
        _pillIGpu = Req<RadioButton>("PillIGpu");
        _pillDGpu = Req<RadioButton>("PillDGpu");
        _pillChecked = Req<RadioButton>("PillChecked");
        _cmbSort = Req<ComboBox>("CmbSort");
        _btnAddExe = Req<Button>("BtnAddExe");
        _btnRefresh = Req<Button>("BtnRefresh");
        _multiBarBorder = Req<Border>("MultiBarBorder");
        _chkSelectAll = Req<CheckBox>("ChkSelectAll");
        _btnCheckDesktop = Req<Button>("BtnCheckDesktop");
        _btnCheckHighVram = Req<Button>("BtnCheckHighVram");
        _btnClearChecks = Req<Button>("BtnClearChecks");
        _txtSelectedCount = Req<TextBlock>("TxtSelectedCount");
        _btnBulkIGpu = Req<Button>("BtnBulkIGpu");
        _btnBulkDGpu = Req<Button>("BtnBulkDGpu");
        _btnBulkDefault = Req<Button>("BtnBulkDefault");
        _btnRestartChecked = Req<Button>("BtnRestartChecked");
        _lstApps = Req<ListView>("LstApps");
        _txtEmptyState = Req<TextBlock>("TxtEmptyState");
        _txtStatus = Req<TextBlock>("TxtStatus");
        _btnUndoSession = Req<Button>("BtnUndoSession");
        _btnExport = Req<Button>("BtnExport");
        _btnImport = Req<Button>("BtnImport");
        _chkAutoRefresh = Req<CheckBox>("ChkAutoRefresh");
        _txtLastUpdated = Req<TextBlock>("TxtLastUpdated");

        _lstApps.ItemsSource = _filteredItems;

        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _autoTimer.Tick += async (_, _) =>
        {
            if (_chkAutoRefresh.IsChecked == true && _window.WindowState != WindowState.Minimized)
            {
                await RefreshAsync();
            }
        };

        WireEvents();
    }

    private T Req<T>(string name) where T : class =>
        _window.FindName(name) as T ?? throw new InvalidOperationException($"Missing XAML control '{name}'.");

    private void WireEvents()
    {
        _window.SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(_window).Handle;
            NativeWin32.ApplyDarkWindowFrame(hwnd);
        };

        _window.StateChanged += (_, _) =>
        {
            _rootGrid.Margin = _window.WindowState == WindowState.Maximized
                ? new Thickness(7)
                : new Thickness(0);
        };

        _window.Loaded += async (_, _) =>
        {
            await RefreshAsync();
            _autoTimer.Start();
        };

        _window.Closed += (_, _) => _autoTimer.Stop();

        _btnMin.Click += (_, _) => _window.WindowState = WindowState.Minimized;
        _btnMax.Click += (_, _) => _window.WindowState =
            _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        _btnClose.Click += (_, _) => _window.Close();

        _lstApps.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnRowButtonClick));

        _chkSelectAll.Click += (_, _) =>
        {
            bool check = _chkSelectAll.IsChecked == true;
            foreach (AppEntry item in _filteredItems) item.IsSelected = check;
            UpdateSummaryMetrics();
        };

        _btnCheckDesktop.Click += (_, _) =>
        {
            int count = 0;
            foreach (AppEntry item in _allItems)
            {
                if (item.IsDesktopCandidate && item.Preference != 1)
                {
                    item.IsSelected = true;
                    count++;
                }
            }
            UpdateSummaryMetrics();
            SetStatus(count > 0
                ? $"Checked {count} desktop/browser app(s) not yet on iGPU. Review or click 'Switch to iGPU'."
                : "All detected desktop/browser apps are already assigned to iGPU.");
        };

        _btnCheckHighVram.Click += (_, _) =>
        {
            const long threshold = 200L * 1048576L;
            int count = 0;
            foreach (AppEntry item in _allItems)
            {
                if (item.IsRunning && item.VramBytes >= threshold)
                {
                    item.IsSelected = true;
                    count++;
                }
            }
            UpdateSummaryMetrics();
            SetStatus(count > 0
                ? $"Checked {count} app(s) using over 200 MB of dedicated VRAM."
                : "No running apps currently exceed 200 MB of dedicated VRAM.");
        };

        _btnClearChecks.Click += (_, _) =>
        {
            foreach (AppEntry item in _allItems) item.IsSelected = false;
            _chkSelectAll.IsChecked = false;
            if (_activeFilter == "Checked") ApplyFilterAndSort();
            else UpdateSummaryMetrics();
            SetStatus("Cleared all checkboxes.");
        };

        _btnBulkIGpu.Click += (_, _) => SwitchCheckedApps(1, "iGPU (Power Saving)");
        _btnBulkDGpu.Click += (_, _) => SwitchCheckedApps(2, "dGPU (High Performance)");
        _btnBulkDefault.Click += (_, _) => SwitchCheckedApps(0, "Windows Default");
        _btnRestartChecked.Click += async (_, _) => await RestartBatchAsync(
            _allItems.Where(i => i.IsSelected && i.IsRunning).ToList(),
            "Restart Checked Apps");

        _btnQuickOffload.Click += (_, _) =>
        {
            var targets = _allItems.Where(i => i.IsDesktopCandidate && i.Preference != 1).ToList();
            if (targets.Count == 0)
            {
                SetStatus("All detected browsers and Electron apps are already assigned to iGPU.");
                return;
            }
            foreach (AppEntry entry in targets)
            {
                _registry.SetPreference(entry.ExePath, 1);
                entry.Preference = 1;
            }
            UpdateSummaryMetrics();
            SetStatus($"Offloaded {targets.Count} desktop app(s) to iGPU. Click 'Restart Changed' to apply immediately.");
        };

        _btnRestartChanged.Click += async (_, _) => await RestartBatchAsync(
            _allItems.Where(i => i.NeedsRestart).ToList(),
            "Restart Changed Apps");

        _txtSearch.TextChanged += (_, _) =>
        {
            bool hasText = !string.IsNullOrEmpty(_txtSearch.Text);
            _txtSearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            _btnClearSearch.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            ApplyFilterAndSort();
        };
        _btnClearSearch.Click += (_, _) => _txtSearch.Text = string.Empty;

        _pillAll.Checked += (_, _) => { _activeFilter = "All"; ApplyFilterAndSort(); };
        _pillVram.Checked += (_, _) => { _activeFilter = "Vram"; ApplyFilterAndSort(); };
        _pillDesktop.Checked += (_, _) => { _activeFilter = "Desktop"; ApplyFilterAndSort(); };
        _pillIGpu.Checked += (_, _) => { _activeFilter = "IGpu"; ApplyFilterAndSort(); };
        _pillDGpu.Checked += (_, _) => { _activeFilter = "DGpu"; ApplyFilterAndSort(); };
        _pillChecked.Checked += (_, _) => { _activeFilter = "Checked"; ApplyFilterAndSort(); };

        _cmbSort.SelectionChanged += (_, _) =>
        {
            if (_cmbSort.SelectedItem is ComboBoxItem cbi && cbi.Tag is string tag)
            {
                _activeSort = tag;
                ApplyFilterAndSort();
            }
        };

        _btnRefresh.Click += async (_, _) => await RefreshAsync();

        _btnAddExe.Click += async (_, _) =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Application Executable",
                Filter = "Applications (*.exe)|*.exe|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog(_window) == true)
            {
                _registry.SetPreference(dlg.FileName, 1);
                SetStatus($"Added {System.IO.Path.GetFileName(dlg.FileName)} and set to iGPU.");
                await RefreshAsync();
            }
        };

        _btnUndoSession.Click += async (_, _) =>
        {
            int restored = _registry.UndoSessionChanges();
            if (restored > 0)
            {
                SetStatus($"Restored {restored} GPU preference(s) to their state before this session.");
                await RefreshAsync();
            }
        };

        _btnExport.Click += (_, _) =>
        {
            var dlg = new SaveFileDialog
            {
                Title = "Export GPU Preferences Profile",
                FileName = "vramguard-profile.json",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                Filter = "JSON Profile (*.json)|*.json"
            };
            if (dlg.ShowDialog(_window) == true)
            {
                try
                {
                    _registry.ExportProfile(dlg.FileName);
                    SetStatus($"Exported GPU preferences to {System.IO.Path.GetFileName(dlg.FileName)}.");
                }
                catch (Exception ex)
                {
                    SetStatus($"Export failed: {ex.Message}");
                }
            }
        };

        _btnImport.Click += async (_, _) =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Import GPU Preferences Profile",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                Filter = "JSON Profile (*.json)|*.json"
            };
            if (dlg.ShowDialog(_window) == true)
            {
                try
                {
                    int imported = _registry.ImportProfile(dlg.FileName);
                    SetStatus($"Imported {imported} GPU preference(s) from {System.IO.Path.GetFileName(dlg.FileName)}.");
                    await RefreshAsync();
                }
                catch (Exception ex)
                {
                    SetStatus($"Import failed: {ex.Message}");
                }
            }
        };
    }

    private async void OnRowButtonClick(object sender, RoutedEventArgs e)
    {
        DependencyObject? src = e.OriginalSource as DependencyObject;
        while (src is not null && src is not ButtonBase)
        {
            src = VisualTreeHelper.GetParent(src);
        }
        if (src is not ButtonBase btn) return;

        string tag = Convert.ToString(btn.Tag) ?? string.Empty;
        if (tag == "RowCheck")
        {
            UpdateSummaryMetrics();
            if (_activeFilter == "Checked") ApplyFilterAndSort();
            return;
        }

        if (btn.DataContext is not AppEntry entry) return;

        try
        {
            switch (tag)
            {
                case "SetDefault":
                    _registry.SetPreference(entry.ExePath, 0);
                    entry.Preference = 0;
                    SetStatus($"Set {entry.AppName} to Windows Default.");
                    UpdateSummaryMetrics();
                    break;

                case "SetIGpu":
                    _registry.SetPreference(entry.ExePath, 1);
                    entry.Preference = 1;
                    SetStatus($"Set {entry.AppName} to iGPU (Power Saving).{(entry.IsRunning ? " Restart app to apply." : "")}");
                    UpdateSummaryMetrics();
                    break;

                case "SetDGpu":
                    _registry.SetPreference(entry.ExePath, 2);
                    entry.Preference = 2;
                    SetStatus($"Set {entry.AppName} to dGPU (High Performance).{(entry.IsRunning ? " Restart app to apply." : "")}");
                    UpdateSummaryMetrics();
                    break;

                case "RestartApp":
                    SetStatus($"Restarting {entry.AppName}...");
                    bool ok = await AppProcessService.RestartExecutableAsync(entry.ExePath);
                    _initialPrefs[entry.ExePath] = entry.Preference;
                    entry.InitialPreference = entry.Preference;
                    SetStatus(ok
                        ? $"Restarted {entry.AppName} with updated GPU preference."
                        : $"Closed {entry.AppName}. Reopen it manually to complete the GPU switch.");
                    UpdateSummaryMetrics();
                    await RefreshAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Error updating {entry.AppName}: {ex.Message}");
        }
    }

    private void SwitchCheckedApps(int preference, string label)
    {
        var selected = _allItems.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0) return;

        int runningAffected = 0;
        foreach (AppEntry item in selected)
        {
            _registry.SetPreference(item.ExePath, preference);
            item.Preference = preference;
            if (item.IsRunning) runningAffected++;
        }

        UpdateSummaryMetrics();
        string suffix = runningAffected > 0
            ? $" Click 'Restart Checked' to apply to {runningAffected} running app(s)."
            : string.Empty;
        SetStatus($"Switched {selected.Count} checked app(s) to {label}.{suffix}");
    }

    private async Task RestartBatchAsync(List<AppEntry> targets, string dialogTitle)
    {
        if (targets.Count == 0) return;

        string listText = string.Join("\n", targets.Select(t => $"  - {t.AppName}"));
        MessageBoxResult confirm = MessageBox.Show(
            _window,
            $"Restart these {targets.Count} running app(s) now so Windows applies their GPU assignment?\n\n{listText}\n\nSave any unsaved work first.",
            dialogTitle,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        SetStatus($"Restarting {targets.Count} app(s)...");
        foreach (AppEntry entry in targets)
        {
            await AppProcessService.RestartExecutableAsync(entry.ExePath);
            _initialPrefs[entry.ExePath] = entry.Preference;
            entry.InitialPreference = entry.Preference;
        }

        UpdateSummaryMetrics();
        SetStatus($"Restarted {targets.Count} app(s). VRAM usage will update in a moment.");
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_isRefreshing) return;
        _isRefreshing = true;
        _btnRefresh.IsEnabled = false;
        _btnRefresh.Content = "Scanning...";

        try
        {
            TelemetrySnapshot snap = await Task.Run(GpuTelemetryService.Collect);
            ApplyTelemetryToUi(snap);
        }
        catch (Exception ex)
        {
            SetStatus($"Scan warning: {ex.Message}");
        }
        finally
        {
            _isRefreshing = false;
            _btnRefresh.IsEnabled = true;
            _btnRefresh.Content = "Refresh";
        }
    }

    private void ApplyTelemetryToUi(TelemetrySnapshot snap)
    {
        _txtDGpuName.Text = snap.DGpuName;
        if (snap.DGpuTotalMb > 0)
        {
            double usedGb = snap.DGpuUsedMb / 1024.0;
            double totalGb = snap.DGpuTotalMb / 1024.0;
            int pct = (int)Math.Max(0, Math.Min(100, Math.Round((snap.DGpuUsedMb / snap.DGpuTotalMb) * 100.0)));

            _txtDGpuVram.Text = $"{usedGb:0.00} / {totalGb:0.0} GB";
            _txtDGpuPct.Text = $"{pct}%";

            string hex = pct >= 75 ? "#EF4444" : pct >= 50 ? "#F59E0B" : "#10B981";
            Brush barBrush = BrushFromHex(hex);
            _barDGpuVram.Background = barBrush;
            _txtDGpuPct.Foreground = barBrush;

            double availWidth = _barDGpuVram.Parent is FrameworkElement fe && fe.ActualWidth > 0 ? fe.ActualWidth : 260;
            _barDGpuVram.Width = Math.Max(4, availWidth * (pct / 100.0));
        }
        else
        {
            _txtDGpuVram.Text = FormatBytes((long)(snap.DGpuUsedMb * 1048576.0));
            _txtDGpuPct.Text = string.Empty;
        }

        if (snap.HasIGpu)
        {
            _dotIGpu.Fill = BrushFromHex("#10B981");
            _txtIGpuStatus.Text = "Ready for Offload";
            _txtIGpuStatus.Foreground = BrushFromHex("#6EE7B7");
            _txtIGpuName.Text = snap.IGpuName;
        }
        else
        {
            _dotIGpu.Fill = BrushFromHex("#F59E0B");
            _txtIGpuStatus.Text = "Not Detected";
            _txtIGpuStatus.Foreground = BrushFromHex("#FCD34D");
            _txtIGpuName.Text = "Enable iGPU Multi-Monitor in BIOS to offload";
        }

        Dictionary<string, GpuRegEntry> regMap = _registry.ReadAllPreferences();
        var existingByPath = _allItems.ToDictionary(i => i.ExePath, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        long maxVram = Math.Max(512L * 1048576L, snap.Apps.Select(a => a.VramBytes).DefaultIfEmpty(0).Max());

        foreach (RunningAppSnapshot app in snap.Apps)
        {
            seen.Add(app.ExePath);
            int pref = regMap.TryGetValue(app.ExePath, out GpuRegEntry? re) ? re.Preference : 0;
            if (!_initialPrefs.ContainsKey(app.ExePath))
                _initialPrefs[app.ExePath] = pref;

            if (!existingByPath.TryGetValue(app.ExePath, out AppEntry? entry))
            {
                entry = new AppEntry
                {
                    AppName = app.AppName,
                    ExePath = app.ExePath,
                    Category = app.Category,
                    InitialPreference = _initialPrefs[app.ExePath],
                    IsDesktopCandidate = app.IsDesktopCandidate
                };
                _allItems.Add(entry);
                existingByPath[app.ExePath] = entry;
            }

            entry.ProcessCount = app.ProcessCount;
            entry.IsRunning = true;
            entry.VramBytes = app.VramBytes;
            entry.Preference = pref;

            double ratio = maxVram > 0 ? Math.Min(1.0, app.VramBytes / (double)maxVram) : 0;
            entry.VramBarWidth = app.VramBytes > 0 ? Math.Max(4, Math.Round(116 * ratio)) : 0;
            double mb = app.VramBytes / 1048576.0;
            entry.VramBarColor = mb >= 1024 ? "#EF4444" : mb >= 300 ? "#F59E0B" : "#3B82F6";
        }

        foreach (GpuRegEntry reg in regMap.Values)
        {
            if (seen.Contains(reg.OriginalPath)) continue;
            if (!reg.OriginalPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;

            seen.Add(reg.OriginalPath);
            if (!_initialPrefs.ContainsKey(reg.OriginalPath))
                _initialPrefs[reg.OriginalPath] = reg.Preference;

            string baseName = System.IO.Path.GetFileNameWithoutExtension(reg.OriginalPath);
            bool isBrowser = GpuTelemetryService.BrowserNames.Contains(baseName);
            bool isElectron = GpuTelemetryService.ElectronNames.Contains(baseName);

            if (!existingByPath.TryGetValue(reg.OriginalPath, out AppEntry? entry))
            {
                entry = new AppEntry
                {
                    AppName = baseName,
                    ExePath = reg.OriginalPath,
                    Category = isBrowser ? "Browser" : isElectron ? "Electron" : "Configured",
                    InitialPreference = _initialPrefs[reg.OriginalPath],
                    IsDesktopCandidate = isBrowser || isElectron
                };
                _allItems.Add(entry);
                existingByPath[reg.OriginalPath] = entry;
            }

            entry.IsRunning = false;
            entry.ProcessCount = 0;
            entry.VramBytes = 0;
            entry.VramBarWidth = 0;
            entry.Preference = reg.Preference;
        }

        for (int i = _allItems.Count - 1; i >= 0; i--)
        {
            if (!seen.Contains(_allItems[i].ExePath))
                _allItems.RemoveAt(i);
        }

        ApplyFilterAndSort();
        _txtLastUpdated.Text = $"Updated {DateTime.Now:HH:mm:ss}";
    }

    private void ApplyFilterAndSort()
    {
        string query = _txtSearch.Text.Trim();
        IEnumerable<AppEntry> filtered = _allItems;

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(i =>
                i.AppName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                i.ExePath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        filtered = _activeFilter switch
        {
            "Vram" => filtered.Where(i => i.VramBytes >= 1048576L),
            "Desktop" => filtered.Where(i => i.IsDesktopCandidate),
            "IGpu" => filtered.Where(i => i.Preference == 1),
            "DGpu" => filtered.Where(i => i.Preference == 2),
            "Checked" => filtered.Where(i => i.IsSelected),
            _ => filtered
        };

        filtered = _activeSort switch
        {
            "NameAsc" => filtered.OrderBy(i => i.AppName, StringComparer.OrdinalIgnoreCase),
            "PrefIGpu" => filtered
                .OrderBy(i => i.Preference == 1 ? 0 : i.Preference == 2 ? 1 : 2)
                .ThenByDescending(i => i.VramBytes),
            _ => filtered
                .OrderByDescending(i => i.VramBytes)
                .ThenByDescending(i => i.IsRunning)
                .ThenBy(i => i.AppName, StringComparer.OrdinalIgnoreCase)
        };

        _filteredItems.Clear();
        foreach (AppEntry item in filtered)
            _filteredItems.Add(item);

        _txtEmptyState.Visibility = _filteredItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateSummaryMetrics();
    }

    private void UpdateSummaryMetrics()
    {
        int igpuCount = 0;
        long reclaimBytes = 0;
        int reclaimCount = 0;
        int restartChangedCount = 0;
        int checkedCount = 0;
        int checkedRunningCount = 0;

        foreach (AppEntry item in _allItems)
        {
            if (item.Preference == 1) igpuCount++;
            if (item.IsDesktopCandidate && item.IsRunning && item.Preference != 1)
            {
                reclaimBytes += item.VramBytes;
                reclaimCount++;
            }
            if (item.NeedsRestart) restartChangedCount++;
            if (item.IsSelected)
            {
                checkedCount++;
                if (item.IsRunning) checkedRunningCount++;
            }
        }

        _txtIGpuCount.Text = $"{igpuCount} apps assigned to iGPU";
        _txtReclaimable.Text = FormatBytes(reclaimBytes);
        _txtReclaimableHint.Text = reclaimCount switch
        {
            0 => "all desktop apps on iGPU",
            1 => "across 1 desktop app",
            _ => $"across {reclaimCount} desktop apps"
        };

        _btnRestartChanged.Content = $"Restart Changed ({restartChangedCount})";
        _btnRestartChanged.IsEnabled = restartChangedCount > 0;
        _btnUndoSession.IsEnabled = _registry.SessionChangeCount > 0;

        bool hasChecked = checkedCount > 0;
        _txtSelectedCount.Text = checkedCount == 1 ? "1 app checked" : $"{checkedCount} apps checked";
        _btnBulkIGpu.Content = hasChecked ? $"Switch to iGPU ({checkedCount})" : "Switch to iGPU";
        _btnBulkDGpu.Content = hasChecked ? $"Switch to dGPU ({checkedCount})" : "Switch to dGPU";
        _btnBulkDefault.Content = hasChecked ? $"Default ({checkedCount})" : "Default";
        _btnRestartChecked.Content = checkedRunningCount > 0 ? $"Restart Checked ({checkedRunningCount})" : "Restart Checked";

        _btnBulkIGpu.IsEnabled = hasChecked;
        _btnBulkDGpu.IsEnabled = hasChecked;
        _btnBulkDefault.IsEnabled = hasChecked;
        _btnClearChecks.IsEnabled = hasChecked;
        _btnRestartChecked.IsEnabled = checkedRunningCount > 0;

        _multiBarBorder.BorderBrush = BrushFromHex(hasChecked ? "#3B82F6" : "#243047");
        _pillChecked.Content = hasChecked ? $"Checked ({checkedCount})" : "Checked";

        _chkSelectAll.IsChecked = _filteredItems.Count > 0 && _filteredItems.All(i => i.IsSelected);
    }

    private void SetStatus(string message) => _txtStatus.Text = message;

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "0 MB";
        double mb = bytes / 1048576.0;
        return mb >= 1024.0 ? $"{mb / 1024.0:0.00} GB" : $"{Math.Round(mb):N0} MB";
    }

    private static Brush BrushFromHex(string hex) =>
        (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}

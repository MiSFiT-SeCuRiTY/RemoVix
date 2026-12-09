using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using Microsoft.Win32;
using RemoVix.Helpers;
using RemoVix.Models;
using RemoVix.Services;

namespace RemoVix.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private CancellationTokenSource? _scanCts;

    public ObservableCollection<InstalledApplication> Applications { get; } = new();
    public ICollectionView ApplicationsView { get; }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value) return;
            _searchText = value ?? string.Empty;
            OnPropertyChanged(nameof(SearchText));
            ApplicationsView.Refresh();
        }
    }

    private InstalledApplication? _selectedApplication;
    public InstalledApplication? SelectedApplication
    {
        get => _selectedApplication;
        set
        {
            if (_selectedApplication == value) return;
            _selectedApplication = value;
            OnPropertyChanged(nameof(SelectedApplication));
            OnPropertyChanged(nameof(HasSelection));
        }
    }

    public bool HasSelection => SelectedApplication != null;

    private bool _isScanning;
    public bool IsScanning
    {
        get => _isScanning;
        set
        {
            if (_isScanning == value) return;
            _isScanning = value;
            OnPropertyChanged(nameof(IsScanning));
        }
    }

    private string _statusText = "Ready";
    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText == value) return;
            _statusText = value;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public int ApplicationCount => Applications.Count;

    public RelayCommand RefreshCommand { get; }
    public RelayCommand UninstallCommand { get; }
    public RelayCommand OpenInstallFolderCommand { get; }
    public RelayCommand OpenRegistryCommand { get; }
    public RelayCommand SearchOnlineCommand { get; }
    public RelayCommand CopyNameCommand { get; }
    public RelayCommand ExportCsvCommand { get; }
    public RelayCommand ExportTxtCommand { get; }
    public RelayCommand SettingsCommand { get; }
    public RelayCommand AboutCommand { get; }
    public RelayCommand CleanupCommand { get; }

    public MainViewModel()
    {
        ApplicationsView = CollectionViewSource.GetDefaultView(Applications);
        ApplicationsView.Filter = FilterApplication;

        RefreshCommand = new RelayCommand(async _ => await RefreshAsync());
        UninstallCommand = new RelayCommand(async _ => await UninstallSelectedAsync(), _ => HasSelection);
        OpenInstallFolderCommand = new RelayCommand(_ => OpenInstallFolder(), _ => HasSelection);
        OpenRegistryCommand = new RelayCommand(_ => OpenRegistry(), _ => HasSelection);
        SearchOnlineCommand = new RelayCommand(_ => SearchOnline(), _ => HasSelection);
        CopyNameCommand = new RelayCommand(_ => CopyName(), _ => HasSelection);
        ExportCsvCommand = new RelayCommand(_ => Export("csv"));
        ExportTxtCommand = new RelayCommand(_ => Export("txt"));
        SettingsCommand = new RelayCommand(_ => ShowSettings());
        AboutCommand = new RelayCommand(_ => ShowAbout());
        CleanupCommand = new RelayCommand(async _ => await ScanLeftoversAsync(), _ => HasSelection);
    }

    public async Task RefreshAsync()
    {
        if (IsScanning) return;

        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();
        var ct = _scanCts.Token;

        IsScanning = true;
        StatusText = "Scanning installed applications...";

        try
        {
            var apps = await ApplicationScanner.ScanAsync(ct);
            if (ct.IsCancellationRequested) return;

            Applications.Clear();
            foreach (var a in apps) Applications.Add(a);
            ApplicationsView.Refresh();

            StatusText = $"Loaded {Applications.Count} application{(Applications.Count == 1 ? "" : "s")}.";
            OnPropertyChanged(nameof(ApplicationCount));
            LoggingService.Info("Application list refreshed", new { Count = Applications.Count });
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            LoggingService.Error("Refresh failed", ex);
            StatusText = $"Scan failed: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    private bool FilterApplication(object obj)
    {
        if (obj is not InstalledApplication app) return false;
        if (string.IsNullOrWhiteSpace(SearchText)) return true;

        var q = SearchText.Trim();
        return Contains(app.DisplayName, q)
            || Contains(app.Publisher, q)
            || Contains(app.InstallLocation, q)
            || Contains(app.DisplayVersion, q);
    }

    private static bool Contains(string? source, string query)
        => !string.IsNullOrEmpty(source) &&
           source.Contains(query, StringComparison.OrdinalIgnoreCase);

    private async Task UninstallSelectedAsync()
    {
        var app = SelectedApplication;
        if (app == null) return;

        if (SettingsService.Current.ConfirmBeforeUninstall)
        {
            var answer = MessageBox.Show(
                $"Uninstall \"{app.DisplayName}\"?\n\nCommand:\n{app.UninstallString}",
                "Confirm uninstall",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
        }

        StatusText = $"Uninstalling {app.DisplayName}...";
        var result = await Task.Run(() => UninstallerService.Uninstall(app));

        if (result.Success)
        {
            StatusText = "Uninstall completed.";
            MessageBox.Show(
                $"\"{app.DisplayName}\" was uninstalled successfully.",
                "RemoVix", MessageBoxButton.OK, MessageBoxImage.Information);

            if (SettingsService.Current.AutoRefreshAfterUninstall)
                await RefreshAsync();

            if (SettingsService.Current.ScanLeftoversAfterUninstall)
                await ScanLeftoversAsync(app);
        }
        else
        {
            StatusText = "Uninstall did not complete.";
            MessageBox.Show(
                $"Uninstall of \"{app.DisplayName}\" did not complete.\n\n{result.Message}",
                "RemoVix", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ScanLeftoversAsync(InstalledApplication? target = null)
    {
        var app = target ?? SelectedApplication;
        if (app == null) return;

        StatusText = "Scanning for leftovers...";
        try
        {
            var items = await LeftoverScanner.ScanAsync(app);
            LoggingService.Info("Leftover scan completed", new { app.DisplayName, Count = items.Count });

            if (items.Count == 0)
            {
                MessageBox.Show(
                    $"No leftover items detected for \"{app.DisplayName}\".",
                    "RemoVix", MessageBoxButton.OK, MessageBoxImage.Information);
                StatusText = "No leftovers detected.";
                return;
            }

            var win = new Views.CleanupWindow(app, items)
            {
                Owner = Application.Current.MainWindow
            };
            win.ShowDialog();

            StatusText = "Leftover review closed.";
        }
        catch (Exception ex)
        {
            LoggingService.Error("Leftover scan failed", ex, new { app.DisplayName });
            MessageBox.Show($"Leftover scan failed: {ex.Message}", "RemoVix");
        }
    }

    private void OpenInstallFolder()
    {
        var app = SelectedApplication;
        if (app == null) return;

        var path = app.InstallLocation;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            MessageBox.Show("Installation folder is not known or does not exist.",
                "RemoVix", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LoggingService.Error("Open install folder failed", ex, new { path });
            MessageBox.Show($"Could not open folder: {ex.Message}", "RemoVix");
        }
    }

    private void OpenRegistry()
    {
        var app = SelectedApplication;
        if (app == null) return;

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "regedit.exe",
                Arguments = $"\"{app.RegistryHive}\\{app.RegistryKeyPath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LoggingService.Error("Open registry failed", ex, new { app.RegistryKeyPath });
            MessageBox.Show($"Could not open Registry Editor: {ex.Message}", "RemoVix");
        }
    }

    private void SearchOnline()
    {
        var app = SelectedApplication;
        if (app == null) return;

        var url = "https://www.google.com/search?q=" + Uri.EscapeDataString(app.DisplayName + " uninstall");
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LoggingService.Error("Search online failed", ex);
        }
    }

    private void CopyName()
    {
        var app = SelectedApplication;
        if (app == null) return;
        try { Clipboard.SetText(app.DisplayName); } catch { }
    }

    private void Export(string format)
    {
        var dlg = new SaveFileDialog
        {
            Filter = format == "csv" ? "CSV files (*.csv)|*.csv" : "Text files (*.txt)|*.txt",
            FileName = $"RemoVix-applications-{DateTime.Now:yyyyMMdd}.{format}"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var apps = ApplicationsView.Cast<InstalledApplication>().ToList();
            using var w = new StreamWriter(dlg.FileName, false, System.Text.Encoding.UTF8);

            if (format == "csv")
            {
                w.WriteLine("Name,Publisher,Version,InstallDate,SizeBytes,InstallLocation");
                foreach (var a in apps)
                {
                    w.WriteLine(string.Join(",",
                        Csv(a.DisplayName), Csv(a.Publisher), Csv(a.DisplayVersion),
                        Csv(a.InstallDate), a.EstimatedSizeBytes, Csv(a.InstallLocation)));
                }
            }
            else
            {
                foreach (var a in apps)
                    w.WriteLine($"{a.DisplayName}\t{a.Publisher}\t{a.DisplayVersion}\t{a.InstallDate}");
            }

            StatusText = $"Exported {apps.Count} entries.";
            LoggingService.Info("Export completed", new { format, Count = apps.Count, File = dlg.FileName });
        }
        catch (Exception ex)
        {
            LoggingService.Error("Export failed", ex);
            MessageBox.Show($"Export failed: {ex.Message}", "RemoVix");
        }
    }

    private static string Csv(string? s)
    {
        s ??= string.Empty;
        if (s.Contains('"') || s.Contains(',') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private void ShowSettings()
    {
        var win = new Views.SettingsWindow
        {
            Owner = Application.Current.MainWindow
        };
        win.ShowDialog();
    }

    private void ShowAbout()
    {
        var win = new Views.AboutWindow
        {
            Owner = Application.Current.MainWindow
        };
        win.ShowDialog();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
using System.Windows;
using RemoVix.Services;

namespace RemoVix.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        LoadSettings();
    }

    private void LoadSettings()
    {
        var s = SettingsService.Current;
        ChkStartMinimized.IsChecked = s.StartMinimized;
        ChkRememberPosition.IsChecked = s.RememberWindowPosition;
        ChkConfirmUninstall.IsChecked = s.ConfirmBeforeUninstall;
        ChkAutoRefresh.IsChecked = s.AutoRefreshAfterUninstall;
        ChkEnableIcons.IsChecked = s.EnableIcons;
        ChkScanLeftovers.IsChecked = s.ScanLeftoversAfterUninstall;
        ChkAutoSelectLeftovers.IsChecked = s.AutoSelectLeftovers;
        ChkRegistryBackups.IsChecked = s.CreateRegistryBackups;
        ChkShowHidden.IsChecked = s.ShowHiddenCleanupItems;
        TxtAccent.Text = s.AccentColor;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var s = SettingsService.Current;
        s.StartMinimized = ChkStartMinimized.IsChecked == true;
        s.RememberWindowPosition = ChkRememberPosition.IsChecked == true;
        s.ConfirmBeforeUninstall = ChkConfirmUninstall.IsChecked == true;
        s.AutoRefreshAfterUninstall = ChkAutoRefresh.IsChecked == true;
        s.EnableIcons = ChkEnableIcons.IsChecked == true;
        s.ScanLeftoversAfterUninstall = ChkScanLeftovers.IsChecked == true;
        s.AutoSelectLeftovers = ChkAutoSelectLeftovers.IsChecked == true;
        s.CreateRegistryBackups = ChkRegistryBackups.IsChecked == true;
        s.ShowHiddenCleanupItems = ChkShowHidden.IsChecked == true;
        if (!string.IsNullOrWhiteSpace(TxtAccent.Text))
            s.AccentColor = TxtAccent.Text.Trim();

        SettingsService.Save();
        LoggingService.Info("Settings saved");
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
using System;
using System.IO;
using System.Text.Json;

namespace RemoVix.Services;

public class AppSettings
{
    // General
    public bool StartMinimized { get; set; } = false;
    public bool RememberWindowPosition { get; set; } = true;
    public bool ConfirmBeforeUninstall { get; set; } = true;
    public bool AutoRefreshAfterUninstall { get; set; } = true;
    public bool EnableIcons { get; set; } = true;

    // Cleanup
    public bool ScanLeftoversAfterUninstall { get; set; } = true;
    public bool AutoSelectLeftovers { get; set; } = false; // 默认 OFF(安全)
    public bool CreateRegistryBackups { get; set; } = true;
    public bool ShowHiddenCleanupItems { get; set; } = false;

    // Appearance
    public string Theme { get; set; } = "Dark"; // Dark / Light
    public string AccentColor { get; set; } = "#FF8A35";

    // Window state
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = 760;
    public double WindowHeight { get; set; } = 480;
}

public static class SettingsService
{
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RemoVix");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to load settings", ex);
            Current = new AppSettings();
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var json = JsonSerializer.Serialize(Current, JsonOpts);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to save settings", ex);
        }
    }
}
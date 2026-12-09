using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Win32;
using RemoVix.Models;

namespace RemoVix.Services;

public class CleanupResult
{
    public int Total { get; set; }
    public int Removed { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public List<string> Errors { get; } = new();
    public List<string> RemovedPaths { get; } = new();
    public List<string> BackupFiles { get; } = new();
}

public static class CleanupService
{
    // Remove the given items. Only items with IsSelected == true are processed.
    public static CleanupResult Remove(IEnumerable<LeftoverItem> items, string label, CancellationToken ct = default)
    {
        var result = new CleanupResult();
        var list = new List<LeftoverItem>();
        foreach (var i in items)
            if (i.IsSelected) list.Add(i);

        result.Total = list.Count;

        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var ok = item.Type switch
                {
                    LeftoverType.RegistryKey => RemoveRegistryKey(item, label, result),
                    LeftoverType.RegistryValue => RemoveRegistryValue(item, label, result),
                    LeftoverType.Folder => RemoveFolder(item, label, result),
                    LeftoverType.File => RemoveFile(item, label, result),
                    _ => false
                };

                if (ok)
                {
                    result.Removed++;
                    result.RemovedPaths.Add(item.Path);
                }
                else
                {
                    result.Skipped++;
                }
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Errors.Add($"{item.Path}: {ex.Message}");
                LoggingService.Error("Cleanup item failed", ex, new { item.Path, item.Type });
            }
        }

        LoggingService.Info("Cleanup finished", new
        {
            label,
            result.Total,
            result.Removed,
            result.Skipped,
            result.Failed
        });

        return result;
    }

    // ---------- Registry key ----------
    private static bool RemoveRegistryKey(LeftoverItem item, string label, CleanupResult result)
    {
        var parsed = ParseRegistryPath(item.Path);
        if (parsed == null)
        {
            result.Errors.Add($"Unsupported registry path: {item.Path}");
            return false;
        }

        // Backup first; skip deletion if backup fails.
        if (SettingsService.Current.CreateRegistryBackups)
        {
            var backup = BackupService.BackupRegistryKey(parsed.Value.HivePrefix, parsed.Value.SubPath, label);
            if (backup == null)
            {
                result.Errors.Add($"Backup failed, skipping: {item.Path}");
                return false;
            }
            result.BackupFiles.Add(backup);
        }

        using var baseKey = RegistryKey.OpenBaseKey(parsed.Value.Hive, parsed.Value.View);
        baseKey.DeleteSubKeyTree(parsed.Value.SubPath, throwOnMissingSubKey: false);
        return true;
    }

    // ---------- Registry value ----------
    private static bool RemoveRegistryValue(LeftoverItem item, string label, CleanupResult result)
    {
        // Format: "HKCU\Software\Foo\Bar|ValueName"
        var sep = item.Path.LastIndexOf('|');
        if (sep <= 0) return false;

        var keyPath = item.Path.Substring(0, sep);
        var valueName = item.Path.Substring(sep + 1);

        var parsed = ParseRegistryPath(keyPath);
        if (parsed == null) return false;

        if (SettingsService.Current.CreateRegistryBackups)
        {
            var backup = BackupService.BackupRegistryKey(parsed.Value.HivePrefix, parsed.Value.SubPath, label);
            if (backup == null)
            {
                result.Errors.Add($"Backup failed, skipping: {item.Path}");
                return false;
            }
            result.BackupFiles.Add(backup);
        }

        using var baseKey = RegistryKey.OpenBaseKey(parsed.Value.Hive, parsed.Value.View);
        using var key = baseKey.OpenSubKey(parsed.Value.SubPath, writable: true);
        if (key == null) return false;
        key.DeleteValue(valueName, throwOnMissingValue: false);
        return true;
    }

    // ---------- Folder ----------
    private static bool RemoveFolder(LeftoverItem item, string label, CleanupResult result)
    {
        if (!Directory.Exists(item.Path)) return false;

        // Always move to backup instead of permanent delete (undo support).
        var moved = BackupService.BackupFileSystemEntry(item.Path, label);
        if (!moved)
        {
            result.Errors.Add($"Could not back up folder, skipping: {item.Path}");
            return false;
        }
        return true;
    }

    // ---------- File ----------
    private static bool RemoveFile(LeftoverItem item, string label, CleanupResult result)
    {
        if (!File.Exists(item.Path)) return false;

        var moved = BackupService.BackupFileSystemEntry(item.Path, label);
        if (!moved)
        {
            result.Errors.Add($"Could not back up file, skipping: {item.Path}");
            return false;
        }
        return true;
    }

    // ---------- Registry path parsing ----------
    // Accepts: HKCU\Software\..., HKLM\Software\..., HKLM-WOW64\..., HKEY_CURRENT_USER\...
    private static (RegistryHive Hive, RegistryView View, string HivePrefix, string SubPath)? ParseRegistryPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var parts = path.Split('\\', 2);
        if (parts.Length != 2) return null;

        var head = parts[0].ToUpperInvariant();
        var sub = parts[1];

        return head switch
        {
            "HKCU" or "HKEY_CURRENT_USER" =>
                (RegistryHive.CurrentUser, RegistryView.Default, "HKCU", sub),
            "HKLM" or "HKEY_LOCAL_MACHINE" =>
                (RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM", sub),
            "HKLM-WOW64" =>
                (RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM-WOW64", sub),
            _ => null
        };
    }
}
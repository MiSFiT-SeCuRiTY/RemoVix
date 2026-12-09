using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using RemoVix.Models;

namespace RemoVix.Services;

public static class LeftoverScanner
{
    private static readonly string[] FolderRoots = BuildFolderRoots();
    private static readonly string[] TempRoots = BuildTempRoots();

    public static Task<List<LeftoverItem>> ScanAsync(
        InstalledApplication app,
        CancellationToken ct = default)
        => Task.Run(() => Scan(app, ct), ct);

    public static List<LeftoverItem> Scan(InstalledApplication app, CancellationToken ct = default)
    {
        var results = new List<LeftoverItem>();
        if (app == null) return results;

        var keywords = ExtractKeywords(app);
        if (keywords.Count == 0)
        {
            LoggingService.Warn("No usable keywords for leftover scan", new { app.DisplayName });
            return results;
        }

        // 1. Exact InstallLocation (High confidence)
        AddExactInstallLocation(results, app);

        // 2. Folder scan (Low confidence)
        ScanFolders(results, keywords, app, ct);

        // 3. Temp file scan (Low confidence)
        ScanTemp(results, keywords, ct);

        // 4. Registry scan (Low/Medium confidence)
        ScanRegistry(results, keywords, app, ct);

        // De-duplicate by path
        return results
            .GroupBy(r => r.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    // ---------- 1. Exact install location ----------
    private static void AddExactInstallLocation(List<LeftoverItem> results, InstalledApplication app)
    {
        if (string.IsNullOrWhiteSpace(app.InstallLocation)) return;
        try
        {
            if (!Directory.Exists(app.InstallLocation)) return;
            results.Add(new LeftoverItem
            {
                Path = app.InstallLocation,
                Type = LeftoverType.Folder,
                Reason = "Exact InstallLocation from the uninstall registry entry.",
                Confidence = "High",
                IsSelected = false
            });
        }
        catch (Exception ex)
        {
            LoggingService.Warn("InstallLocation check failed", new { app.InstallLocation, ex.Message });
        }
    }

    // ---------- 2. Folder scan (existing logic) ----------
    private static void ScanFolders(List<LeftoverItem> results, List<string> keywords,
        InstalledApplication app, CancellationToken ct)
    {
        foreach (var root in FolderRoots)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.EnumerateDirectories(root))
                {
                    ct.ThrowIfCancellationRequested();
                    var name = Path.GetFileName(dir);
                    if (IsProtectedName(name)) continue;
                    if (!keywords.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;
                    if (!string.IsNullOrWhiteSpace(app.InstallLocation) &&
                        string.Equals(dir, app.InstallLocation, StringComparison.OrdinalIgnoreCase))
                        continue;

                    results.Add(new LeftoverItem
                    {
                        Path = dir,
                        Type = LeftoverType.Folder,
                        Reason = "Folder name matches application keyword.",
                        Confidence = "Low",
                        IsSelected = false
                    });
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (Exception ex)
            {
                LoggingService.Warn("Folder scan root failed", new { root, ex.Message });
            }
        }
    }

    // ---------- 3. Temp file scan ----------
    private static void ScanTemp(List<LeftoverItem> results, List<string> keywords, CancellationToken ct)
    {
        foreach (var root in TempRoots)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!Directory.Exists(root)) continue;

                // Match files and directories directly under Temp root
                foreach (var entry in Directory.EnumerateFileSystemEntries(root))
                {
                    ct.ThrowIfCancellationRequested();
                    var name = Path.GetFileName(entry);
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (!keywords.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;

                    var isDir = Directory.Exists(entry);
                    results.Add(new LeftoverItem
                    {
                        Path = entry,
                        Type = isDir ? LeftoverType.Folder : LeftoverType.File,
                        Reason = $"Temp entry name matches application keyword.",
                        Confidence = "Low",
                        IsSelected = false
                    });
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (Exception ex)
            {
                LoggingService.Warn("Temp scan root failed", new { root, ex.Message });
            }
        }
    }

    // ---------- 4. Registry scan ----------
    private static void ScanRegistry(List<LeftoverItem> results, List<string> keywords,
        InstalledApplication app, CancellationToken ct)
    {
        // Registry locations where app-specific keys usually live.
        var locations = new (RegistryHive Hive, RegistryView View, string Path)[]
        {
            (RegistryHive.CurrentUser, RegistryView.Default, @"Software"),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software"),
            (RegistryHive.LocalMachine, RegistryView.Registry32, @"Software\WOW6432Node")
        };

        foreach (var loc in locations)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
                using var softwareKey = baseKey.OpenSubKey(loc.Path);
                if (softwareKey == null) continue;

                foreach (var subKeyName in softwareKey.GetSubKeyNames())
                {
                    ct.ThrowIfCancellationRequested();

                    // Skip known-shared vendor roots (Microsoft, Windows, etc.)
                    if (IsProtectedRegistryName(subKeyName)) continue;

                    if (!keywords.Any(k => subKeyName.Contains(k, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    var fullPath = $@"{loc.Hive}\{loc.Path}\{subKeyName}";

                    // Never propose a key that is the same as the app's own uninstall entry
                    if (!string.IsNullOrWhiteSpace(app.RegistryKeyPath) &&
                        fullPath.EndsWith(app.RegistryKeyPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    results.Add(new LeftoverItem
                    {
                        Path = fullPath,
                        Type = LeftoverType.RegistryKey,
                        Reason = "Registry subkey name matches application keyword.",
                        Confidence = "Low",
                        IsSelected = false
                    });
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (Exception ex)
            {
                LoggingService.Warn("Registry scan failed", new { loc.Hive, loc.Path, ex.Message });
            }
        }
    }

    // ---------- helpers ----------
    private static string[] BuildFolderRoots()
    {
        var roots = new List<string>();
        void Add(string? p)
        {
            if (!string.IsNullOrWhiteSpace(p) && !roots.Contains(p, StringComparer.OrdinalIgnoreCase))
                roots.Add(p);
        }
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        return roots.ToArray();
    }

    private static string[] BuildTempRoots()
    {
        var roots = new List<string>();
        var userTemp = Path.GetTempPath();
        if (!string.IsNullOrWhiteSpace(userTemp)) roots.Add(userTemp.TrimEnd('\\'));

        var winTemp = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        if (Directory.Exists(winTemp)) roots.Add(winTemp);

        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static List<string> ExtractKeywords(InstalledApplication app)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddWord(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            s = s.Trim();
            if (s.Length < 3) return;
            if (IsGenericWord(s)) return;
            set.Add(s);
        }

        if (!string.IsNullOrWhiteSpace(app.InstallLocation))
        {
            try
            {
                var trimmed = app.InstallLocation.TrimEnd('\\', '/');
                AddWord(Path.GetFileName(trimmed));
                var parent = Path.GetDirectoryName(trimmed);
                if (parent != null) AddWord(Path.GetFileName(parent));
            }
            catch { }
        }

        if (!string.IsNullOrWhiteSpace(app.DisplayName))
        {
            var tokens = app.DisplayName
                .Split(new[] { ' ', '-', '_', '(', ')', '[', ']', '.', ',' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 3)
                .ToList();
            foreach (var t in tokens.Take(2)) AddWord(t);
        }

        if (!string.IsNullOrWhiteSpace(app.Publisher))
        {
            var tokens = app.Publisher
                .Split(new[] { ' ', '-', '_', '(', ')', '[', ']', '.', ',' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 3 && !IsGenericWord(t))
                .Take(1);
            foreach (var t in tokens) AddWord(t);
        }

        return set.ToList();
    }

    private static bool IsGenericWord(string s)
    {
        var lower = s.ToLowerInvariant();
        return lower is "program" or "files" or "common" or "data"
            or "roaming" or "local" or "temp" or "cache"
            or "microsoft" or "windows" or "system"
            or "update" or "setup" or "installer"
            or "software" or "version" or "edition";
    }

    private static bool IsProtectedName(string name)
    {
        var lower = name.ToLowerInvariant();
        return lower is "common files" or "windowsapps" or "microsoft"
            or "windows" or "temp" or "cache" or "packages"
            or "programdata" or "appdata" or "system32";
    }

    private static bool IsProtectedRegistryName(string name)
    {
        var lower = name.ToLowerInvariant();
        return lower is "microsoft" or "windows" or "policies"
            or "classes" or "clients" or "registeredapplications";
    }
}
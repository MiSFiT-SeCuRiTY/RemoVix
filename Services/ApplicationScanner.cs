using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using RemoVix.Models;

namespace RemoVix.Services;

public static class ApplicationScanner
{
    private static readonly (RegistryHive Hive, string SubPath, RegistryView View, string HiveLabel)[] Locations =
    {
        (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            RegistryView.Registry64, "HKLM"),
        (RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            RegistryView.Registry32, "HKLM-WOW64"),
        (RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            RegistryView.Default, "HKCU")
    };

    public static Task<List<InstalledApplication>> ScanAsync(CancellationToken ct = default)
        => Task.Run(() => Scan(ct), ct);

    public static List<InstalledApplication> Scan(CancellationToken ct = default)
    {
        var results = new List<InstalledApplication>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var loc in Locations)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
                using var uninstallKey = baseKey.OpenSubKey(loc.SubPath);
                if (uninstallKey == null) continue;

                foreach (var subKeyName in uninstallKey.GetSubKeyNames())
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        using var subKey = uninstallKey.OpenSubKey(subKeyName);
                        if (subKey == null) continue;

                        var displayName = subKey.GetValue("DisplayName") as string;
                        if (string.IsNullOrWhiteSpace(displayName)) continue;

                        // Filter out system components.
                        var systemComponent = subKey.GetValue("SystemComponent");
                        if (systemComponent is int sc && sc == 1) continue;

                        // Filter out updates / patches.
                        var releaseType = subKey.GetValue("ReleaseType") as string;
                        if (!string.IsNullOrEmpty(releaseType)) continue;

                        // Filter out child components.
                        var parentKeyName = subKey.GetValue("ParentKeyName") as string;
                        if (!string.IsNullOrEmpty(parentKeyName)) continue;

                        // Filter out KB patches.
                        if (displayName.StartsWith("KB", StringComparison.OrdinalIgnoreCase) &&
                            displayName.Length > 2 && char.IsDigit(displayName[2]))
                            continue;

                        var uninstallString = subKey.GetValue("UninstallString") as string ?? string.Empty;
                        var quietUninstall = subKey.GetValue("QuietUninstallString") as string ?? string.Empty;
                        var windowsInstaller = subKey.GetValue("WindowsInstaller");

                        var isMsi = (windowsInstaller is int wi && wi == 1)
                                    || uninstallString.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase)
                                    || uninstallString.Contains("MsiExec.exe", StringComparison.OrdinalIgnoreCase);

                        var publisher = subKey.GetValue("Publisher") as string ?? string.Empty;
                        var version = subKey.GetValue("DisplayVersion") as string ?? string.Empty;

                        // Deduplicate: same name + version + publisher.
                        var dedupeKey = $"{displayName}|{version}|{publisher}";
                        if (!seen.Add(dedupeKey)) continue;

                        var sizeKb = subKey.GetValue("EstimatedSize");
                        long sizeBytes = 0;
                        if (sizeKb is int kb) sizeBytes = kb * 1024L;
                        else if (sizeKb is long lkb) sizeBytes = lkb * 1024L;

                        results.Add(new InstalledApplication
                        {
                            DisplayName = displayName.Trim(),
                            Publisher = publisher.Trim(),
                            DisplayVersion = version.Trim(),
                            InstallDate = FormatInstallDate(subKey.GetValue("InstallDate") as string),
                            EstimatedSizeBytes = sizeBytes,
                            InstallLocation = (subKey.GetValue("InstallLocation") as string ?? string.Empty).Trim(),
                            UninstallString = string.IsNullOrWhiteSpace(quietUninstall) ? uninstallString : quietUninstall,
                            IsMsi = isMsi,
                            RegistryKeyPath = $@"{loc.SubPath}\{subKeyName}",
                            RegistryHive = loc.HiveLabel
                        });
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        return results
            .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string FormatInstallDate(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length != 8) return string.Empty;
        if (!int.TryParse(raw.AsSpan(0, 4), out _)) return string.Empty;
        return $"{raw.Substring(0, 4)}-{raw.Substring(4, 2)}-{raw.Substring(6, 2)}";
    }
}
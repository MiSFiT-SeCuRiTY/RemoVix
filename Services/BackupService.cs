using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Microsoft.Win32;
using RemoVix.Models;

namespace RemoVix.Services;

public static class BackupService
{
    private static readonly string BackupRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RemoVix", "backups");

    // ---------- Registry backup ----------
    // Export a registry key to a .reg file using "reg export".
    public static string? BackupRegistryKey(string hivePrefix, string subKeyPath, string label)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(BackupRoot, "registry"));

            var safeLabel = Sanitize(label);
            var file = Path.Combine(BackupRoot, "registry",
                $"{safeLabel}-{DateTime.Now:yyyyMMdd-HHmmss}.reg");

            // Convert "HKCU\Software\..." / "HKLM\..." into the format reg.exe expects.
            var regKey = ToRegExePath(hivePrefix, subKeyPath);
            if (regKey == null)
            {
                LoggingService.Warn("Unsupported hive for registry backup", new { hivePrefix, subKeyPath });
                return null;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = $"export \"{regKey}\" \"{file}\" /y",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var p = Process.Start(psi);
            if (p == null) return null;
            p.WaitForExit(30_000);

            if (p.ExitCode == 0 && File.Exists(file))
            {
                LoggingService.Info("Registry key backed up", new { regKey, file });
                return file;
            }

            LoggingService.Warn("Registry backup failed", new
            {
                regKey,
                p.ExitCode,
                stderr = p.StandardError.ReadToEnd()
            });
            return null;
        }
        catch (Exception ex)
        {
            LoggingService.Error("Registry backup exception", ex, new { hivePrefix, subKeyPath });
            return null;
        }
    }

    // ---------- File/folder backup (move instead of delete) ----------
    // Move a file or directory into the backup folder, preserving its timestamp.
    public static bool BackupFileSystemEntry(string sourcePath, string label)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) return false;
            var isDir = Directory.Exists(sourcePath);
            var isFile = File.Exists(sourcePath);
            if (!isDir && !isFile) return false;

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var safeLabel = Sanitize(label);
            var targetRoot = Path.Combine(BackupRoot, "files", $"{stamp}_{safeLabel}");
            Directory.CreateDirectory(targetRoot);

            var name = Path.GetFileName(sourcePath.TrimEnd('\\', '/'));
            var target = Path.Combine(targetRoot, name);

            if (isDir)
                MoveDirectory(sourcePath, target);
            else
                File.Move(sourcePath, target);

            LoggingService.Info("File system entry backed up", new { sourcePath, target });
            return true;
        }
        catch (Exception ex)
        {
            LoggingService.Error("File system backup failed", ex, new { sourcePath });
            return false;
        }
    }

    // ---------- Undo (restore a backed-up file system entry) ----------
    public static bool RestoreFileSystemEntry(string backupPath, string originalPath)
    {
        try
        {
            if (Directory.Exists(backupPath))
                MoveDirectory(backupPath, originalPath);
            else if (File.Exists(backupPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
                File.Move(backupPath, originalPath);
            }
            else return false;

            LoggingService.Info("File system entry restored", new { backupPath, originalPath });
            return true;
        }
        catch (Exception ex)
        {
            LoggingService.Error("Restore failed", ex, new { backupPath, originalPath });
            return false;
        }
    }

    // ---------- Helpers ----------
    private static void MoveDirectory(string source, string target)
    {
        try
        {
            // Try direct move first (fastest, keeps same volume).
            Directory.Move(source, target);
        }
        catch (IOException)
        {
            // Cross-volume: copy then delete.
            CopyDirectory(source, target);
            Directory.Delete(source, recursive: true);
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
    }

    private static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        return s.Length > 60 ? s.Substring(0, 60) : s;
    }

    // Convert hive prefix + subkey path into the "HKEY_..." form reg.exe accepts.
    private static string? ToRegExePath(string hivePrefix, string subKeyPath)
    {
        var prefix = hivePrefix.ToUpperInvariant();
        string root = prefix switch
        {
            "HKCU" => "HKEY_CURRENT_USER",
            "HKLM" => "HKEY_LOCAL_MACHINE",
            "HKLM-WOW64" => "HKEY_LOCAL_MACHINE",
            "HKCR" => "HKEY_CLASSES_ROOT",
            "HKU" => "HKEY_USERS",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(root)) return null;
        return $"{root}\\{subKeyPath.TrimStart('\\')}";
    }
}
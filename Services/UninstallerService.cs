using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using RemoVix.Models;

namespace RemoVix.Services;

public static class UninstallerService
{
    private const int TimeoutMs = 5 * 60 * 1000; // 5 minutes

    public static UninstallResult Uninstall(InstalledApplication app, bool silent = false)
    {
        if (app == null)
            return Fail("No application specified.");

        if (string.IsNullOrWhiteSpace(app.UninstallString))
            return Fail("This application has no uninstall command registered.");

        try
        {
            LoggingService.Info("Uninstall requested", new
            {
                app.DisplayName,
                app.UninstallString,
                app.IsMsi,
                silent
            });

            var result = app.IsMsi
                ? UninstallMsi(app.UninstallString, silent)
                : UninstallExe(app.UninstallString);

            LoggingService.Info("Uninstall finished", new
            {
                app.DisplayName,
                result.Success,
                result.ExitCode,
                result.Message
            });

            return result;
        }
        catch (Exception ex)
        {
            LoggingService.Error("Uninstall threw exception", ex, new { app.DisplayName });
            return Fail($"Uninstall failed: {ex.Message}");
        }
    }

    // MSI: extract the product GUID and run "msiexec /x {GUID}".
    private static UninstallResult UninstallMsi(string uninstallString, bool silent)
    {
        var guid = ExtractProductCode(uninstallString);
        if (string.IsNullOrEmpty(guid))
            return Fail("Could not extract product code from MSI uninstall string.");

        var args = $"/x {guid}";
        if (silent) args += " /qn";

        return RunProcess("msiexec.exe", args);
    }

    // EXE: split the command into file name and arguments, honoring quotes.
    private static UninstallResult UninstallExe(string uninstallString)
    {
        var (fileName, arguments) = SplitCommand(uninstallString);

        if (string.IsNullOrWhiteSpace(fileName))
            return Fail("Could not parse uninstall command.");

        if (!File.Exists(fileName))
            return Fail($"Uninstaller not found: {fileName}");

        return RunProcess(fileName, arguments);
    }

    private static (string fileName, string arguments) SplitCommand(string command)
    {
        command = command.Trim();

        // Quoted path: "C:\Program Files\App\uninst.exe" /S
        if (command.Length > 0 && command[0] == '"')
        {
            var end = command.IndexOf('"', 1);
            if (end > 0)
            {
                var file = command.Substring(1, end - 1);
                var args = command.Substring(end + 1).Trim();
                return (file, args);
            }
            return (command.Trim('"'), string.Empty);
        }

        // Unquoted: split right after the ".exe" token.
        var exeIndex = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
        {
            var boundary = exeIndex + 4;
            var file = command.Substring(0, boundary).Trim();
            var args = command.Length > boundary ? command.Substring(boundary).Trim() : string.Empty;
            return (file, args);
        }

        return (command, string.Empty);
    }

    private static string ExtractProductCode(string uninstallString)
    {
        var match = Regex.Match(uninstallString, @"\{[A-Fa-f0-9\-]{36}\}");
        return match.Success ? match.Value : string.Empty;
    }

    private static UninstallResult RunProcess(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        if (process == null)
            return Fail("Failed to start uninstall process.");

        if (!process.WaitForExit(TimeoutMs))
        {
            // Do NOT kill the process; the user may still be interacting with it.
            return new UninstallResult
            {
                Success = false,
                ExitCode = -1,
                Message = "Uninstall process timed out after 5 minutes. It may still be running."
            };
        }

        // MSI exit codes: 0 = success, 3010 = success but reboot required.
        var code = process.ExitCode;
        var ok = code == 0 || code == 3010;

        return new UninstallResult
        {
            Success = ok,
            ExitCode = code,
            Message = ok
                ? (code == 3010 ? "Uninstall succeeded; a reboot is required." : "Uninstall completed successfully.")
                : $"Uninstall failed with exit code {code}."
        };
    }

    private static UninstallResult Fail(string message)
        => new() { Success = false, ExitCode = -1, Message = message };
}
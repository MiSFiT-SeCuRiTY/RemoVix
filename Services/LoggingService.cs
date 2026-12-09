using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace RemoVix.Services;

public static class LoggingService
{
    private static readonly object _lock = new();
    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RemoVix", "logs");

    static LoggingService()
    {
        Directory.CreateDirectory(LogDir);
    }

    public static void Info(string message, object? data = null)
        => Write("INFO", message, data);

    public static void Warn(string message, object? data = null)
        => Write("WARN", message, data);

    public static void Error(string message, Exception? ex = null, object? data = null)
        => Write("ERROR", message, data, ex);

    private static void Write(string level, string message, object? data, Exception? ex = null)
    {
        try
        {
            var entry = new
            {
                ts = DateTime.Now.ToString("O"),
                level,
                message,
                data,
                exception = ex == null ? null : new { ex.GetType().FullName, ex.Message, ex.StackTrace }
            };

            var json = JsonSerializer.Serialize(entry);
            var file = Path.Combine(LogDir, $"removix-{DateTime.Now:yyyy-MM-dd}.log");

            lock (_lock)
            {
                File.AppendAllText(file, json + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // 日志自身绝不能再抛异常
        }
    }
}
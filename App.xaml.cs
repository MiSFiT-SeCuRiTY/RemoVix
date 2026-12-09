using System;
using System.Windows;
using RemoVix.Services;

namespace RemoVix;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 全局异常兜底,防止进程闪退且无日志
        DispatcherUnhandledException += (_, args) =>
        {
            LoggingService.Error("Unhandled UI exception", args.Exception);
            MessageBox.Show($"Unexpected error: {args.Exception.Message}",
                "RemoVix", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                LoggingService.Error("Unhandled domain exception", ex);
        };

        SettingsService.Load();
        LoggingService.Info("RemoVix started");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SettingsService.Save();
        LoggingService.Info("RemoVix exited");
        base.OnExit(e);
    }
}
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using BulkCrapUninstaller.Wpf.Views;
using Klocman;
using UninstallTools;

namespace BulkCrapUninstaller.Wpf
{
    public partial class App : Application
    {
        private const string SingleInstanceMutexName = @"Global\BCU-singleinstance";
        private Mutex? _mutex;
        private LogWriter? _logWriter;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            }
            catch
            {
                // Ignore working directory lock
            }

            _logWriter = LogWriter.StartLogging();

            _mutex = new Mutex(true, SingleInstanceMutexName, out var createdNew);
            if (!createdNew)
            {
                _mutex.Dispose();
                _mutex = null;
                FocusExistingInstance();
                Shutdown(0);
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                MessageBox.Show(
                    $"程序发生未处理异常：{args.Exception.Message}",
                    "Bulk Crap Uninstaller",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            var settings = ModernSettings.Load();
            ApplyGlobalConfig(settings);
            WpfThemeManager.Initialize(settings.ThemeMode);

            var args = e.Args ?? Array.Empty<string>();
            var startupManagerOnly = args.Any(a =>
                a.Equals("/startupmanager", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/sm", StringComparison.OrdinalIgnoreCase));

            if (startupManagerOnly)
            {
                var smWindow = new StartupManagerDialog();
                MainWindow = smWindow;
                smWindow.Show();
                return;
            }

            var uiService = new WpfUIService(settings);
            var scanner = new AppScannerService();
            var mainVm = new MainViewModel(scanner, settings, uiService);
            var mainWindow = new MainWindow(mainVm);
            uiService.OwnerWindow = mainWindow;

            MainWindow = mainWindow;
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                if (_mutex != null)
                {
                    if (!_mutex.SafeWaitHandle.IsClosed)
                        _mutex.ReleaseMutex();
                    _mutex.Dispose();
                }
            }
            catch
            {
                // Ignore mutex shutdown races
            }

            try
            {
                _logWriter?.Dispose();
            }
            catch
            {
                // Ignore logger shutdown failure
            }

            base.OnExit(e);
        }

        private static void ApplyGlobalConfig(ModernSettings settings)
        {
            UninstallToolsGlobalConfig.EnableAppInfoCache = true;
            UninstallToolsGlobalConfig.QuietAutomatization = settings.EnableQuietAutomatization;
            UninstallToolsGlobalConfig.QuietAutomatizationKillStuck = settings.KillStuckQuietAutomatization;
            UninstallToolsGlobalConfig.UseQuietUninstallDaemon = settings.EnableQuietAutomatization;
            UninstallToolsGlobalConfig.ScanStoreApps = settings.BackgroundScanStoreApps;
            UninstallToolsGlobalConfig.ScanSteam = settings.BackgroundScanGamingAndPackages;
            UninstallToolsGlobalConfig.ScanScoop = settings.BackgroundScanGamingAndPackages;
            UninstallToolsGlobalConfig.ScanChocolatey = settings.BackgroundScanGamingAndPackages;
            UninstallToolsGlobalConfig.ScanOculus = settings.BackgroundScanGamingAndPackages;
            UninstallToolsGlobalConfig.ScanWinFeatures = true;
            UninstallToolsGlobalConfig.ScanWinUpdates = settings.DeepScanWindowsUpdates;
        }

        private static void FocusExistingInstance()
        {
            try
            {
                var currentPath = Environment.ProcessPath;
                var existing = Process.GetProcessesByName("BCUninstaller")
                    .FirstOrDefault(p =>
                    {
                        try
                        {
                            return p.Id != Environment.ProcessId &&
                                   !string.IsNullOrEmpty(currentPath) &&
                                   string.Equals(p.MainModule?.FileName, currentPath, StringComparison.OrdinalIgnoreCase);
                        }
                        catch
                        {
                            return false;
                        }
                    });

                if (existing != null && existing.MainWindowHandle != IntPtr.Zero)
                {
                    NativeMethods.SetForegroundWindow(existing.MainWindowHandle);
                }
                else
                {
                    MessageBox.Show(
                        "Bulk Crap Uninstaller 已在运行中。如果看不到主窗口，请检查系统任务管理器。",
                        "BCUninstaller",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch
            {
                // Ignore process lookup errors
            }
        }

        private static class NativeMethods
        {
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetForegroundWindow(IntPtr hWnd);
        }
    }
}

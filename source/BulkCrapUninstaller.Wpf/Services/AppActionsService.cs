using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Klocman.IO;
using Klocman.Tools;
using UninstallTools;
using UninstallTools.Factory;
using UninstallTools.Uninstaller;

namespace BulkCrapUninstaller.Wpf.Services
{
    public static class AppActionsService
    {
        public static void OpenPathInExplorer(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                if (File.Exists(path))
                {
                    WindowsTools.OpenExplorerFocusedOnObject(path);
                }
                else if (Directory.Exists(path))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
                }
            }
            catch
            {
                // Ignored when path is inaccessible
            }
        }

        public static void OpenUrlSafely(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                // Ignore malformed URLs or missing default browser
            }
        }

        public static void OpenInRegedit(ApplicationUninstallerEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.RegistryPath))
                return;

            RegistryTools.OpenRegKeyInRegedit(entry.RegistryPath);
        }

        public static bool ExportRegistryKeys(string outputFileName, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            var paths = entries
                .Where(x => !string.IsNullOrWhiteSpace(x.RegistryPath))
                .Select(x => x.RegistryPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (paths.Count == 0)
                return false;

            return RegistryTools.ExportRegistry(outputFileName, paths);
        }

        public static void ExportListToCsv(string filename, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("DisplayName,Publisher,DisplayVersion,InstallDate,EstimatedSizeKb,UninstallerKind,IsStoreApp,IsProtected,IsValid,InstallLocation,RegistryPath,UninstallString,QuietUninstallString");
            foreach (var e in entries)
            {
                sb.AppendLine(string.Join(",",
                    CsvEscape(e.DisplayName),
                    CsvEscape(e.Publisher),
                    CsvEscape(e.DisplayVersion),
                    CsvEscape(e.InstallDate == DateTime.MinValue ? string.Empty : e.InstallDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    e.EstimatedSize.GetKbSize().ToString(CultureInfo.InvariantCulture),
                    CsvEscape(e.UninstallerKind.ToString()),
                    CsvEscape((e.UninstallerKind == UninstallerType.StoreApp).ToString()),
                    CsvEscape(e.IsProtected.ToString()),
                    CsvEscape(e.IsValid.ToString()),
                    CsvEscape(e.InstallLocation),
                    CsvEscape(e.RegistryPath),
                    CsvEscape(e.UninstallString),
                    CsvEscape(e.QuietUninstallString)));
            }

            File.WriteAllText(filename, sb.ToString(), new UTF8Encoding(true));
        }

        public static void ExportListToXml(string filename, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            ApplicationEntrySerializer.SerializeApplicationEntries(filename, entries);
        }

        public static void ExportListToJson(string filename, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            ApplicationEntrySerializer.SerializeApplicationEntriesToJson(filename, entries);
        }

        public static int ExportBatchScript(string filename, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            var commands = entries
                .Select(x => x.QuietUninstallPossible && !string.IsNullOrEmpty(x.QuietUninstallString)
                    ? x.QuietUninstallString
                    : x.UninstallString)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            var lines = new List<string>
            {
                "@echo off",
                "chcp 65001 >nul",
                "echo Bulk Crap Uninstaller Batch Script"
            };
            lines.AddRange(commands);
            lines.Add("pause");
            lines.Add("exit /b");

            File.WriteAllLines(filename, lines, new UTF8Encoding(false));
            return commands.Count;
        }

        public static int ExportStorePowerShellScript(string filename, IEnumerable<ApplicationUninstallerEntry> entries)
        {
            var commands = StoreAppFactory.ToPowerShellRemoveCommands(entries).ToList();
            File.WriteAllLines(filename, commands, new UTF8Encoding(true));
            return commands.Count;
        }

        public static bool LaunchUniversalUninstaller(string? initialTargetPath = null)
        {
            var exePath = Path.Combine(UninstallToolsGlobalConfig.AssemblyLocation, "UniversalUninstaller.exe");
            if (!File.Exists(exePath))
                return false;

            var args = string.IsNullOrWhiteSpace(initialTargetPath) ? string.Empty : $"\"{initialTargetPath}\"";
            Process.Start(new ProcessStartInfo(exePath, args)
            {
                UseShellExecute = true,
                WorkingDirectory = UninstallToolsGlobalConfig.AssemblyLocation
            });
            return true;
        }

        public static bool LaunchSystemRestoreDialog()
        {
            try
            {
                Process.Start(new ProcessStartInfo("rstrui.exe") { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool CreateRestorePoint(int appCount, out long restoreSequenceNumber, out string? errorMessage)
        {
            restoreSequenceNumber = long.MinValue;
            errorMessage = null;

            try
            {
                if (!SysRestore.SysRestoreAvailable())
                {
                    errorMessage = "当前系统未启用系统保护或还原功能不可用。";
                    return false;
                }

                var description = $"Bulk Crap Uninstaller 卸载前备份 ({appCount} 个应用)";
                var result = SysRestore.StartRestore(description, out restoreSequenceNumber, 3);
                if (result < 0)
                {
                    errorMessage = $"创建系统还原点失败 (错误码 {result})。";
                    return false;
                }

                SysRestore.EndRestore(restoreSequenceNumber);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public static void RunSingleMsiAction(ApplicationUninstallerEntry entry, MsiUninstallModes mode, bool simulate)
        {
            entry.UninstallUsingMsi(mode, simulate);
        }

        public static string FormatKilobytes(long kilobytes)
        {
            if (kilobytes <= 0)
                return "—";

            const double mb = 1024.0;
            const double gb = mb * 1024.0;

            if (kilobytes >= gb)
                return $"{kilobytes / gb:0.##} GB";
            if (kilobytes >= mb)
                return $"{kilobytes / mb:0.#} MB";
            return $"{kilobytes} KB";
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
                return "—";

            const double kb = 1024.0;
            const double mb = kb * 1024.0;
            const double gb = mb * 1024.0;

            if (bytes >= gb)
                return $"{bytes / gb:0.##} GB";
            if (bytes >= mb)
                return $"{bytes / mb:0.#} MB";
            if (bytes >= kb)
                return $"{bytes / kb:0} KB";
            return $"{bytes} B";
        }

        public static string FormatUninstallerKind(UninstallerType kind) => kind switch
        {
            UninstallerType.Msiexec => "Windows Installer (MSI)",
            UninstallerType.InnoSetup => "Inno Setup",
            UninstallerType.Nsis => "NSIS",
            UninstallerType.StoreApp => "Microsoft Store",
            UninstallerType.Steam => "Steam",
            UninstallerType.Chocolatey => "Chocolatey",
            UninstallerType.Oculus => "Oculus",
            UninstallerType.WindowsFeature => "Windows 可选功能",
            UninstallerType.WindowsUpdate => "Windows 更新",
            UninstallerType.PowerShell => "PowerShell",
            UninstallerType.InstallShield => "InstallShield",
            UninstallerType.SdbInst => "SdbInst 兼容性修复",
            UninstallerType.SimpleDelete => "绿色版直接清理",
            _ => "标准卸载器"
        };

        private static string CsvEscape(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return "\"\"";
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
    }
}

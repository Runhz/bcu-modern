using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BulkCrapUninstaller.Wpf.Services
{
    public enum ThemeModePreference
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    public sealed class ColumnVisibilitySettings
    {
        public bool ShowPublisher { get; set; }
        public bool ShowInstallLocation { get; set; }
        public bool ShowUninstallerKind { get; set; }
        public bool ShowArchitecture { get; set; }
        public bool ShowCertificate { get; set; }
        public bool ShowUninstallString { get; set; }
        public bool ShowQuietUninstallString { get; set; }
        public bool ShowProductCode { get; set; }
        public bool ShowRegistryPath { get; set; }
        public bool ShowStartups { get; set; }
        public bool ShowCustomNote { get; set; }
    }

    public sealed class ModernSettings
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public ThemeModePreference ThemeMode { get; set; } = ThemeModePreference.System;

        public bool ShowSystemComponents { get; set; }
        public bool ShowUpdates { get; set; }
        public bool ShowProtectedItems { get; set; }
        public bool GroupAlphabetically { get; set; }

        public bool BackgroundScanStoreApps { get; set; } = true;
        public bool BackgroundScanGamingAndPackages { get; set; } = true;
        public bool BackgroundCalculateMissingSizes { get; set; } = true;

        public bool DeepScanDrivesOnStartup { get; set; }
        public bool DeepScanWindowsFeatures { get; set; }
        public bool DeepScanWindowsUpdates { get; set; }
        public bool DeepScanCertificates { get; set; }

        public bool PreferQuietUninstall { get; set; } = true;
        public bool CreateRestorePointByDefault { get; set; } = true;
        public bool AutoCleanJunkAfterUninstall { get; set; }
        public bool EnableQuietAutomatization { get; set; } = true;
        public bool KillStuckQuietAutomatization { get; set; } = true;
        public bool SimulateUninstallByDefault { get; set; }
        public string BackupDirectory { get; set; } = string.Empty;

        public ColumnVisibilitySettings Columns { get; set; } = new();

        public static string ResolveSettingsPath()
        {
            var baseDir = AppContext.BaseDirectory;
            var portablePath = Path.Combine(baseDir, "BCUninstaller.modern.json");
            try
            {
                if (File.Exists(portablePath))
                    return portablePath;

                // Probe whether app directory is writable (portable mode)
                var probeFile = Path.Combine(baseDir, $".write-probe-{Environment.ProcessId}.tmp");
                File.WriteAllText(probeFile, string.Empty);
                File.Delete(probeFile);
                return portablePath;
            }
            catch
            {
                var localAppData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BCUninstallerModern");
                Directory.CreateDirectory(localAppData);
                return Path.Combine(localAppData, "BCUninstaller.modern.json");
            }
        }

        public static ModernSettings Load(string? overridePath = null)
        {
            var path = overridePath ?? ResolveSettingsPath();
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    var loaded = JsonSerializer.Deserialize<ModernSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        loaded.Columns ??= new ColumnVisibilitySettings();
                        return loaded;
                    }
                }
            }
            catch
            {
                // Fall back cleanly to defaults if settings file is corrupted
            }

            return new ModernSettings();
        }

        public void Save(string? overridePath = null)
        {
            var path = overridePath ?? ResolveSettingsPath();
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
            }
            catch
            {
                // Ignore non-fatal settings persistence failure
            }
        }
    }
}

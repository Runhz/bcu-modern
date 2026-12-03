using System;
using System.Windows;
using System.Windows.Controls;
using BulkCrapUninstaller.Wpf.Services;
using UninstallTools;

namespace BulkCrapUninstaller.Wpf.Views
{
    public partial class SettingsDialog : Window
    {
        private readonly ModernSettings _settings;

        public SettingsDialog(ModernSettings settings)
        {
            InitializeComponent();
            _settings = settings;
            WpfThemeManager.AttachWindow(this);

            ThemeCombo.SelectedIndex = _settings.ThemeMode switch
            {
                ThemeModePreference.Light => 1,
                ThemeModePreference.Dark => 2,
                _ => 0
            };

            GroupAlphaCheck.IsChecked = _settings.GroupAlphabetically;
            BgStoreCheck.IsChecked = _settings.BackgroundScanStoreApps;
            BgPackagesCheck.IsChecked = _settings.BackgroundScanGamingAndPackages;
            BgSizeCheck.IsChecked = _settings.BackgroundCalculateMissingSizes;
            StartupDeepDriveCheck.IsChecked = _settings.DeepScanDrivesOnStartup;
            DeepWinUpdatesCheck.IsChecked = _settings.DeepScanWindowsUpdates;

            PreferQuietCheck.IsChecked = _settings.PreferQuietUninstall;
            RestorePointCheck.IsChecked = _settings.CreateRestorePointByDefault;
            AutomatizeCheck.IsChecked = _settings.EnableQuietAutomatization;
            SimulateDefaultCheck.IsChecked = _settings.SimulateUninstallByDefault;
        }

        public bool RescanSuggested { get; private set; }

        private void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            UninstallToolsGlobalConfig.ClearChache();
            UninstallToolsGlobalConfig.EnableAppInfoCache = true;
            RescanSuggested = true;
            MessageBox.Show(this, "缓存已清理，将在关闭设置后重新扫描。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var tag = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            var mode = tag switch
            {
                "Light" => ThemeModePreference.Light,
                "Dark" => ThemeModePreference.Dark,
                _ => ThemeModePreference.System
            };

            var scanChanged =
                _settings.BackgroundScanStoreApps != (BgStoreCheck.IsChecked == true) ||
                _settings.BackgroundScanGamingAndPackages != (BgPackagesCheck.IsChecked == true) ||
                _settings.BackgroundCalculateMissingSizes != (BgSizeCheck.IsChecked == true) ||
                _settings.DeepScanDrivesOnStartup != (StartupDeepDriveCheck.IsChecked == true) ||
                _settings.DeepScanWindowsUpdates != (DeepWinUpdatesCheck.IsChecked == true);

            if (scanChanged)
                RescanSuggested = true;

            _settings.ThemeMode = mode;
            _settings.GroupAlphabetically = GroupAlphaCheck.IsChecked == true;
            _settings.BackgroundScanStoreApps = BgStoreCheck.IsChecked == true;
            _settings.BackgroundScanGamingAndPackages = BgPackagesCheck.IsChecked == true;
            _settings.BackgroundCalculateMissingSizes = BgSizeCheck.IsChecked == true;
            _settings.DeepScanDrivesOnStartup = StartupDeepDriveCheck.IsChecked == true;
            _settings.DeepScanWindowsUpdates = DeepWinUpdatesCheck.IsChecked == true;

            _settings.PreferQuietUninstall = PreferQuietCheck.IsChecked == true;
            _settings.CreateRestorePointByDefault = RestorePointCheck.IsChecked == true;
            _settings.EnableQuietAutomatization = AutomatizeCheck.IsChecked == true;
            _settings.SimulateUninstallByDefault = SimulateDefaultCheck.IsChecked == true;

            _settings.Save();
            WpfThemeManager.SetThemeMode(mode);
            UninstallToolsGlobalConfig.QuietAutomatization = _settings.EnableQuietAutomatization;

            DialogResult = true;
            Close();
        }
    }
}

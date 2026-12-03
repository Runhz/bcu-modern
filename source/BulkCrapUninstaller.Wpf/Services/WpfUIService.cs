using System;
using System.Collections.Generic;
using System.Windows;
using BulkCrapUninstaller.Wpf.ViewModels;
using BulkCrapUninstaller.Wpf.Views;
using Microsoft.Win32;
using UninstallTools;
using UninstallTools.Startup;

namespace BulkCrapUninstaller.Wpf.Services
{
    public sealed class WpfUIService : IUIService
    {
        private readonly ModernSettings _settings;

        public WpfUIService(ModernSettings settings)
        {
            _settings = settings;
        }

        public Window? OwnerWindow { get; set; }

        public void InvokeOnUi(Action action)
        {
            var dispatcher = OwnerWindow?.Dispatcher ?? Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.BeginInvoke(action);
        }

        public void ShowInfo(string title, string message)
        {
            if (OwnerWindow != null)
                MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            else
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void ShowWarning(string title, string message)
        {
            if (OwnerWindow != null)
                MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public bool Confirm(string title, string message)
        {
            var result = OwnerWindow != null
                ? MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
                : MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
            return result == MessageBoxResult.Yes;
        }

        public string? PromptText(string title, string label, string initialValue)
        {
            var dlg = new TextInputDialog(title, label, initialValue) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true ? dlg.ResultText : null;
        }

        public string? PickSaveFile(string title, string filter, string defaultExt, string initialFileName)
        {
            var dlg = new SaveFileDialog
            {
                Title = title,
                Filter = filter,
                DefaultExt = defaultExt,
                FileName = initialFileName,
                AddExtension = true,
                OverwritePrompt = true,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };

            return dlg.ShowDialog(OwnerWindow) == true ? dlg.FileName : null;
        }

        public string? PickFolder(string description)
        {
            var dlg = new OpenFolderDialog
            {
                Title = description
            };

            return dlg.ShowDialog(OwnerWindow) == true ? dlg.FolderName : null;
        }

        public void CopyText(string text)
        {
            try
            {
                Clipboard.SetText(text);
            }
            catch
            {
                // Ignore clipboard lock contention
            }
        }

        public void ShowProperties(AppEntryViewModel entry)
        {
            var dlg = new AppPropertiesDialog(entry) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public bool ShowUninstallConfirm(
            IReadOnlyList<AppEntryViewModel> targets,
            IReadOnlyList<ApplicationUninstallerEntry> allApps,
            bool preferQuiet)
        {
            var dlg = new UninstallConfirmDialog(targets, allApps, _settings, preferQuiet) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true;
        }

        public void ShowJunkScan(
            IReadOnlyList<ApplicationUninstallerEntry> targets,
            IReadOnlyList<ApplicationUninstallerEntry> allApps,
            bool programFilesOrphansOnly)
        {
            var dlg = new JunkCleanupDialog(targets, allApps, _settings, programFilesOrphansOnly) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public void ShowStartupManager(IReadOnlyList<StartupEntryBase>? preloadedStartups)
        {
            var dlg = new StartupManagerDialog(preloadedStartups) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public bool ShowSettings()
        {
            var dlg = new SettingsDialog(_settings) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true && dlg.RescanSuggested;
        }

        public void ShowAbout()
        {
            var dlg = new AboutDialog { Owner = OwnerWindow };
            dlg.ShowDialog();
        }
    }
}

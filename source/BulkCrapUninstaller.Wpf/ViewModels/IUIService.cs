using System;
using System.Collections.Generic;
using UninstallTools;
using UninstallTools.Startup;

namespace BulkCrapUninstaller.Wpf.ViewModels
{
    public interface IUIService
    {
        void InvokeOnUi(Action action);
        void ShowInfo(string title, string message);
        void ShowWarning(string title, string message);
        bool Confirm(string title, string message);
        string? PromptText(string title, string label, string initialValue);
        string? PickSaveFile(string title, string filter, string defaultExt, string initialFileName);
        string? PickFolder(string description);
        void CopyText(string text);
        void ShowProperties(AppEntryViewModel entry);
        bool ShowUninstallConfirm(IReadOnlyList<AppEntryViewModel> targets, IReadOnlyList<ApplicationUninstallerEntry> allApps, bool preferQuiet);
        void ShowJunkScan(IReadOnlyList<ApplicationUninstallerEntry> targets, IReadOnlyList<ApplicationUninstallerEntry> allApps, bool programFilesOrphansOnly);
        void ShowStartupManager(IReadOnlyList<StartupEntryBase>? preloadedStartups);
        bool ShowSettings();
        void ShowAbout();
    }
}

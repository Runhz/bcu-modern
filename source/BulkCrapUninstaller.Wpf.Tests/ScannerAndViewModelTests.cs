using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using Klocman.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UninstallTools;
using UninstallTools.Startup;
using UninstallTools.Uninstaller;

namespace BulkCrapUninstaller.Wpf.Tests
{
    internal sealed class HeadlessTestUIService : IUIService
    {
        public void InvokeOnUi(Action action) => action();
        public void ShowInfo(string title, string message) { }
        public void ShowWarning(string title, string message) { }
        public bool Confirm(string title, string message) => false;
        public string? PromptText(string title, string label, string initialValue) => null;
        public string? PickSaveFile(string title, string filter, string defaultExt, string initialFileName) => null;
        public string? PickFolder(string description) => null;
        public void CopyText(string text) { }
        public void ShowProperties(AppEntryViewModel entry) { }
        public bool ShowUninstallConfirm(IReadOnlyList<AppEntryViewModel> targets, IReadOnlyList<ApplicationUninstallerEntry> allApps, bool preferQuiet) => false;
        public void ShowJunkScan(IReadOnlyList<ApplicationUninstallerEntry> targets, IReadOnlyList<ApplicationUninstallerEntry> allApps, bool programFilesOrphansOnly) { }
        public void ShowStartupManager(IReadOnlyList<StartupEntryBase>? preloadedStartups) { }
        public bool ShowSettings() => false;
        public void ShowAbout() { }
    }

    [TestClass]
    public sealed class ScannerAndViewModelTests
    {
        [TestMethod]
        public async Task FastRegistryScan_CompletesQuicklyReadOnly()
        {
            var scanner = new AppScannerService();
            var result = await scanner.ScanFastAsync();

            Console.WriteLine($"Phase 1 FastScan: {result.Entries.Count} entries in {result.ElapsedMilliseconds}ms");
            Assert.IsTrue(result.Entries.Count > 0, "Expected at least 1 installed entry in local Windows Registry.");
            Assert.IsTrue(result.ElapsedMilliseconds < 1500, $"Expected Geek-fast startup scan < 1500ms, took {result.ElapsedMilliseconds}ms");
        }

        [TestMethod]
        public void MainViewModel_FilteringCountsAndColumns_WorkCorrectly()
        {
            var settings = new ModernSettings();
            var vm = new MainViewModel(new AppScannerService(), settings, new HeadlessTestUIService());

            var entries = new[]
            {
                new ApplicationUninstallerEntry
                {
                    RawDisplayName = "7-Zip 24.08 (x64)",
                    Publisher = "Igor Pavlov",
                    DisplayVersion = "24.08",
                    EstimatedSize = FileSize.FromKilobytes(5200),
                    InstallDate = DateTime.Now.AddDays(-5),
                    UninstallerKind = UninstallerType.Nsis,
                    QuietUninstallString = "\"C:\\Program Files\\7-Zip\\Uninstall.exe\" /S",
                    UninstallString = "\"C:\\Program Files\\7-Zip\\Uninstall.exe\"",
                    IsValid = true
                },
                new ApplicationUninstallerEntry
                {
                    RawDisplayName = "Microsoft Clipchamp",
                    Publisher = "Microsoft Corporation",
                    DisplayVersion = "3.1.0",
                    EstimatedSize = FileSize.FromKilobytes(650000),
                    InstallDate = DateTime.Now.AddDays(-90),
                    UninstallerKind = UninstallerType.StoreApp,
                    IsValid = true
                },
                new ApplicationUninstallerEntry
                {
                    RawDisplayName = "Protected System Runtime",
                    Publisher = "Vendor Inc.",
                    DisplayVersion = "1.0.0",
                    EstimatedSize = FileSize.FromKilobytes(100000),
                    IsProtected = true,
                    IsValid = false
                }
            };

            vm.LoadEntries(entries, elapsedMs: 120);

            Assert.AreEqual(2, vm.AllCount, "Protected item hidden by default");
            Assert.AreEqual(1, vm.DesktopCount);
            Assert.AreEqual(1, vm.StoreCount);
            Assert.AreEqual(1, vm.LargeCount);
            Assert.AreEqual(1, vm.RecentCount);
            Assert.AreEqual(0, vm.AttentionCount);

            vm.ShowProtectedItems = true;
            Assert.AreEqual(3, vm.AllCount);
            Assert.AreEqual(1, vm.AttentionCount);

            vm.SearchText = "7-Zip";
            Assert.AreEqual(1, vm.VisibleCount);
            vm.AllApps[0].IsChecked = true;
            Assert.AreEqual(1, vm.CheckedCount);
            Assert.AreEqual(5200L, vm.CheckedSizeKb);

            vm.ColumnVisibility.ShowPublisher = true;
            Assert.IsTrue(vm.ColumnVisibility.ShowPublisher);
            vm.ColumnVisibility.ResetToCleanDefaults();
            Assert.IsFalse(vm.ColumnVisibility.ShowPublisher);
        }

        [TestMethod]
        public void ModernSettings_SaveAndLoad_RoundTrips()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"bcu-wpf-test-{Guid.NewGuid():N}.json");
            try
            {
                var s = new ModernSettings
                {
                    ThemeMode = ThemeModePreference.Dark,
                    ShowSystemComponents = true,
                    PreferQuietUninstall = false
                };
                s.Columns.ShowInstallLocation = true;
                s.Save(tempFile);

                var loaded = ModernSettings.Load(tempFile);
                Assert.AreEqual(ThemeModePreference.Dark, loaded.ThemeMode);
                Assert.IsTrue(loaded.ShowSystemComponents);
                Assert.IsFalse(loaded.PreferQuietUninstall);
                Assert.IsTrue(loaded.Columns.ShowInstallLocation);
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void BulkUninstallTask_SimulateDryRun_NeverRunsExternalProcess()
        {
            var dummyEntry = new ApplicationUninstallerEntry
            {
                RawDisplayName = "DryRun Simulated App",
                UninstallString = "\"C:\\DoesNotExist\\unins000.exe\" /SILENT",
                QuietUninstallString = "\"C:\\DoesNotExist\\unins000.exe\" /VERYSILENT",
                UninstallerKind = UninstallerType.InnoSetup,
                IsRegistered = false,
                IsValid = true
            };

            var bulkEntry = new BulkUninstallEntry(dummyEntry, true, UninstallStatus.Waiting);
            var config = new BulkUninstallConfiguration(
                ignoreProtection: false,
                preferQuiet: true,
                simulate: true,
                autoKillStuckQuiet: false,
                retryFailedQuiet: false);

            using var task = UninstallManager.CreateBulkUninstallTask(new[] { bulkEntry }, config);
            using var doneEvent = new ManualResetEventSlim(false);
            task.OnStatusChanged += (_, _) =>
            {
                if (task.Finished)
                    doneEvent.Set();
            };

            task.Start();
            Assert.IsTrue(doneEvent.Wait(TimeSpan.FromSeconds(15)), "Simulated BulkUninstallTask timed out.");
            Assert.AreEqual(UninstallStatus.Completed, bulkEntry.CurrentStatus);
            Assert.IsNull(bulkEntry.CurrentError);
        }
    }
}

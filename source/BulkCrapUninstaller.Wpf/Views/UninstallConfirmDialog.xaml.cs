using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using UninstallTools;
using UninstallTools.Uninstaller;

namespace BulkCrapUninstaller.Wpf.Views
{
    public sealed class UninstallTargetRow : ObservableObject
    {
        private bool _includeInUninstall = true;
        private bool _canToggleInclude = true;
        private string _statusText = "等待确认";
        private BulkUninstallEntry? _taskEntry;

        public UninstallTargetRow(AppEntryViewModel vm)
        {
            Entry = vm.Entry;
            DisplayName = vm.DisplayName;
            SizeText = vm.SizeText;
            SizeKb = vm.SizeKb;
            ModeText = Entry.QuietUninstallPossible ? "支持静默" : "标准向导";
            if (!Entry.UninstallPossible && !Entry.QuietUninstallPossible)
                _statusText = "缺少卸载命令";
            else if (Entry.IsProtected)
                _statusText = "受保护 (NoRemove)";
        }

        public ApplicationUninstallerEntry Entry { get; }
        public string DisplayName { get; }
        public string ModeText { get; }
        public string SizeText { get; }
        public long SizeKb { get; }

        public bool IncludeInUninstall
        {
            get => _includeInUninstall;
            set => SetProperty(ref _includeInUninstall, value);
        }

        public bool CanToggleInclude
        {
            get => _canToggleInclude;
            set => SetProperty(ref _canToggleInclude, value);
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public BulkUninstallEntry? TaskEntry
        {
            get => _taskEntry;
            set => _taskEntry = value;
        }

        public void SyncFromTaskEntry()
        {
            if (_taskEntry == null)
                return;

            var statusLabel = _taskEntry.CurrentStatus switch
            {
                UninstallStatus.Waiting => "排队等待中",
                UninstallStatus.Uninstalling => "正在卸载...",
                UninstallStatus.Completed => "卸载完成",
                UninstallStatus.Failed => "卸载失败",
                UninstallStatus.Skipped => "已跳过",
                UninstallStatus.Protected => "受保护已跳过",
                UninstallStatus.Invalid => "无效卸载条目",
                UninstallStatus.Paused => "已暂停",
                _ => _taskEntry.CurrentStatus.ToString()
            };

            if (_taskEntry.CurrentError != null)
                statusLabel = $"{statusLabel}: {_taskEntry.CurrentError.Message}";

            StatusText = statusLabel;
        }
    }

    public partial class UninstallConfirmDialog : Window
    {
        private readonly IReadOnlyList<ApplicationUninstallerEntry> _allApps;
        private readonly ModernSettings _settings;
        private readonly List<UninstallTargetRow> _rows;
        private BulkUninstallTask? _task;
        private bool _isRunning;
        private bool _isFinished;

        public UninstallConfirmDialog(
            IReadOnlyList<AppEntryViewModel> targets,
            IReadOnlyList<ApplicationUninstallerEntry> allApps,
            ModernSettings settings,
            bool preferQuiet)
        {
            InitializeComponent();
            _allApps = allApps;
            _settings = settings;
            WpfThemeManager.AttachWindow(this);

            _rows = targets.Select(x => new UninstallTargetRow(x)).ToList();
            TargetsGrid.ItemsSource = _rows;

            PreferQuietCheck.IsChecked = preferQuiet;
            RestorePointCheck.IsChecked = settings.CreateRestorePointByDefault;
            AutomatizeCheck.IsChecked = settings.EnableQuietAutomatization;
            SimulateCheck.IsChecked = settings.SimulateUninstallByDefault;

            var totalKb = _rows.Sum(x => x.SizeKb);
            HeaderSubtitle.Text = $"已选择 {_rows.Count} 个应用，总占用空间 {AppActionsService.FormatKilobytes(totalKb)}";
        }

        public bool ShouldRefreshMainList { get; private set; }

        private async void StartUninstall_Click(object sender, RoutedEventArgs e)
        {
            var selectedRows = _rows.Where(x => x.IncludeInUninstall).ToList();
            if (selectedRows.Count == 0)
            {
                MessageBox.Show(this, "请至少保留一个要卸载的应用程序。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var simulate = SimulateCheck.IsChecked == true;
            var ignoreProtected = IgnoreProtectedCheck.IsChecked == true;
            var preferQuiet = PreferQuietCheck.IsChecked == true;
            var automatize = AutomatizeCheck.IsChecked == true;

            _isRunning = true;
            OptionsPanel.IsEnabled = false;
            StartUninstallBtn.Visibility = Visibility.Collapsed;
            CancelOrAbortBtn.Content = "中止任务";
            foreach (var row in _rows)
                row.CanToggleInclude = false;

            if (!simulate && RestorePointCheck.IsChecked == true)
            {
                HeaderTitle.Text = "正在创建系统还原点...";
                ProgressSummaryText.Text = "准备备份";
                var created = await Task.Run(() => AppActionsService.CreateRestorePoint(selectedRows.Count, out _, out var err) ? null : err);
                if (!string.IsNullOrEmpty(created))
                {
                    var res = MessageBox.Show(
                        this,
                        $"无法创建系统还原点：{created}\n是否仍继续卸载？",
                        "系统还原点提示",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (res != MessageBoxResult.Yes)
                    {
                        _isRunning = false;
                        DialogResult = false;
                        Close();
                        return;
                    }
                }
            }

            HeaderTitle.Text = simulate ? "Dry-Run 模拟卸载演练进行中..." : "正在批量执行卸载...";

            UninstallToolsGlobalConfig.QuietAutomatization = automatize;
            UninstallToolsGlobalConfig.QuietAutomatizationKillStuck = _settings.KillStuckQuietAutomatization;
            UninstallToolsGlobalConfig.UseQuietUninstallDaemon = automatize;

            var bulkEntries = new List<BulkUninstallEntry>(selectedRows.Count);
            foreach (var row in selectedRows)
            {
                var status = UninstallStatus.Waiting;
                if (!row.Entry.UninstallPossible && !row.Entry.QuietUninstallPossible)
                    status = UninstallStatus.Invalid;
                else if (!ignoreProtected && row.Entry.IsProtected)
                    status = UninstallStatus.Protected;

                var bulkEntry = new BulkUninstallEntry(row.Entry, row.Entry.QuietUninstallPossible, status);
                row.TaskEntry = bulkEntry;
                row.SyncFromTaskEntry();
                bulkEntries.Add(bulkEntry);
            }

            var config = new BulkUninstallConfiguration(
                ignoreProtected,
                preferQuiet,
                simulate,
                _settings.KillStuckQuietAutomatization,
                retryFailedQuiet: true);

            _task = UninstallManager.CreateBulkUninstallTask(bulkEntries, config);
            _task.OnStatusChanged += Task_OnStatusChanged;
            _task.Start();
            SyncProgressUi();
        }

        private void Task_OnStatusChanged(object? sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(SyncProgressUi);
        }

        private void SyncProgressUi()
        {
            foreach (var row in _rows)
                row.SyncFromTaskEntry();

            if (_task == null)
                return;

            var total = _task.AllUninstallersList.Count;
            var done = _task.AllUninstallersList.Count(x => x.Finished);
            ProgressSummaryText.Text = $"{done} / {total}";

            if (_task.Finished && !_isFinished)
            {
                _isFinished = true;
                _isRunning = false;
                ShouldRefreshMainList = !(_task.Configuration.Simulate);

                HeaderTitle.Text = _task.Aborted ? "卸载任务已中止" : (_task.Configuration.Simulate ? "Dry-Run 模拟演练完成" : "批量卸载任务已完成");
                CancelOrAbortBtn.Visibility = Visibility.Collapsed;
                CloseAfterFinishBtn.Visibility = Visibility.Visible;

                if (!_task.Configuration.Simulate &&
                    _rows.Any(r => r.TaskEntry?.CurrentStatus == UninstallStatus.Completed))
                {
                    ScanJunkAfterBtn.Visibility = Visibility.Visible;
                }
            }
        }

        private void CancelOrAbort_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning && _task != null)
            {
                _task.Aborted = true;
                ProgressSummaryText.Text = "正在中止...";
                return;
            }

            DialogResult = false;
            Close();
        }

        private void ScanJunkAfter_Click(object sender, RoutedEventArgs e)
        {
            var completedApps = _rows
                .Where(r => r.TaskEntry?.CurrentStatus == UninstallStatus.Completed)
                .Select(r => r.Entry)
                .ToList();

            var dlg = new JunkCleanupDialog(completedApps, _allApps, _settings, programFilesOrphansOnly: false)
            {
                Owner = this
            };
            dlg.ShowDialog();
        }

        private void CloseAfterFinish_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = ShouldRefreshMainList;
            Close();
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            if (_isRunning && _task != null && !_task.Finished)
            {
                _task.Aborted = true;
            }

            if (_task != null)
            {
                _task.OnStatusChanged -= Task_OnStatusChanged;
                _task.Dispose();
                _task = null;
            }
        }
    }
}

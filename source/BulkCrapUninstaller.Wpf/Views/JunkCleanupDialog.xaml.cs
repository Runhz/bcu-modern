using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using Microsoft.Win32;
using UninstallTools;
using UninstallTools.Junk;
using UninstallTools.Junk.Confidence;
using UninstallTools.Junk.Containers;

namespace BulkCrapUninstaller.Wpf.Views
{
    public sealed class JunkItemViewModel : ObservableObject
    {
        private bool _isChecked;

        public JunkItemViewModel(IJunkResult result)
        {
            Result = result;
            Confidence = result.Confidence.GetConfidence();
            IsChecked = Confidence is ConfidenceLevel.VeryGood or ConfidenceLevel.Good;
            CategoryName = result.Source?.CategoryName ?? "残留项";
            DisplayName = result.GetDisplayName();
            AppName = result.Application?.DisplayName ?? "孤立项";
            ConfidenceLabel = Confidence switch
            {
                ConfidenceLevel.VeryGood => "非常安全",
                ConfidenceLevel.Good => "安全",
                ConfidenceLevel.Questionable => "谨慎",
                ConfidenceLevel.Bad => "高危",
                _ => "未知"
            };
        }

        public IJunkResult Result { get; }
        public ConfidenceLevel Confidence { get; }
        public string CategoryName { get; }
        public string ConfidenceLabel { get; }
        public string DisplayName { get; }
        public string AppName { get; }

        public bool IsChecked
        {
            get => _isChecked;
            set => SetProperty(ref _isChecked, value);
        }
    }

    public partial class JunkCleanupDialog : Window
    {
        private readonly IReadOnlyList<ApplicationUninstallerEntry> _targets;
        private readonly IReadOnlyList<ApplicationUninstallerEntry> _allApps;
        private readonly ModernSettings _settings;
        private readonly bool _programFilesOrphansOnly;
        private List<JunkItemViewModel> _items = new();

        public JunkCleanupDialog(
            IReadOnlyList<ApplicationUninstallerEntry> targets,
            IReadOnlyList<ApplicationUninstallerEntry> allApps,
            ModernSettings settings,
            bool programFilesOrphansOnly)
        {
            InitializeComponent();
            _targets = targets;
            _allApps = allApps;
            _settings = settings;
            _programFilesOrphansOnly = programFilesOrphansOnly;
            WpfThemeManager.AttachWindow(this);

            BackupDirBox.Text = string.IsNullOrWhiteSpace(settings.BackupDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BCU_Backups")
                : settings.BackupDirectory;

            Loaded += JunkCleanupDialog_Loaded;
        }

        private async void JunkCleanupDialog_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var found = await Task.Run(() =>
                {
                    if (_programFilesOrphansOnly)
                    {
                        var validEntries = _allApps.Where(y => y.RegKeyStillExists()).ToList();
                        return JunkManager.FindProgramFilesJunk(validEntries).ToList();
                    }

                    return JunkManager.FindJunk(
                        _targets,
                        _allApps.ToList(),
                        p => Dispatcher.BeginInvoke(() =>
                        {
                            var detail = p.Inner?.Message ?? p.Message;
                            if (!string.IsNullOrWhiteSpace(detail))
                                StatusText.Text = detail;
                        })).ToList();
                });

                _items = found.Select(x => new JunkItemViewModel(x)).ToList();
                JunkGrid.ItemsSource = _items;

                var hasAny = _items.Count > 0;
                SelectSafeBtn.IsEnabled = hasAny;
                SelectAllBtn.IsEnabled = hasAny;
                ClearAllBtn.IsEnabled = hasAny;
                PreviewBtn.IsEnabled = hasAny;
                DeleteBtn.IsEnabled = hasAny;

                HeaderTitle.Text = hasAny ? $"发现 {_items.Count} 项潜在残留" : "未发现残留项目";
                StatusText.Text = hasAny
                    ? $"已默认勾选安全级别项目，删除前建议保留备份目录。双击条目可直接定位。"
                    : "所选作用域下非常干净，无需清理。";
            }
            catch (Exception ex)
            {
                HeaderTitle.Text = "扫描残留失败";
                StatusText.Text = ex.Message;
            }
        }

        private void SelectSafe_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items)
                item.IsChecked = item.Confidence is ConfidenceLevel.VeryGood or ConfidenceLevel.Good;
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items)
                item.IsChecked = true;
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items)
                item.IsChecked = false;
        }

        private void BrowseBackup_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "选择残留清理备份保存目录",
                InitialDirectory = Directory.Exists(BackupDirBox.Text) ? BackupDirBox.Text : AppContext.BaseDirectory
            };

            if (dlg.ShowDialog(this) == true)
            {
                BackupDirBox.Text = dlg.FolderName;
                _settings.BackupDirectory = dlg.FolderName;
                _settings.Save();
            }
        }

        private void PreviewSelected_Click(object sender, RoutedEventArgs e)
        {
            if (JunkGrid.SelectedItem is JunkItemViewModel vm)
            {
                try { vm.Result.Open(); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "预览失败", MessageBoxButton.OK, MessageBoxImage.Warning); }
            }
        }

        private void JunkGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            PreviewSelected_Click(sender, e);
        }

        private async void DeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            var toDelete = _items.Where(x => x.IsChecked).ToList();
            if (toDelete.Count == 0)
            {
                MessageBox.Show(this, "请至少勾选一个需要清理的残留项。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show(
                    this,
                    $"确定要永久清理这 {toDelete.Count} 项残留吗？\n（可在下方先开启清理前备份）",
                    "确认清理残留",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            var createBackup = BackupBeforeDeleteCheck.IsChecked == true;
            var backupDir = string.Empty;
            if (createBackup)
            {
                var root = string.IsNullOrWhiteSpace(BackupDirBox.Text)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BCU_Backups")
                    : BackupDirBox.Text.Trim();
                backupDir = Path.Combine(root, $"Junk_{DateTime.Now:yyyyMMdd_HHmmss}");
                Directory.CreateDirectory(backupDir);
            }

            DeleteBtn.IsEnabled = false;
            HeaderTitle.Text = "正在清理所选残留...";

            var ordered = toDelete
                .OrderByDescending(x => x.Result is RunProcessJunk)
                .ThenByDescending(x => x.Result is StartupJunkNode)
                .ToList();

            var removed = await Task.Run(() =>
            {
                var count = 0;
                foreach (var item in ordered)
                {
                    try
                    {
                        if (createBackup)
                            item.Result.Backup(backupDir);
                        item.Result.Delete();
                        count++;
                    }
                    catch
                    {
                        // Skip locked entries gracefully
                    }
                }
                return count;
            });

            _items = _items.Except(toDelete).ToList();
            JunkGrid.ItemsSource = _items;
            HeaderTitle.Text = $"清理完成：已移除 {removed} / {toDelete.Count} 项";
            StatusText.Text = createBackup ? $"已备份至 {backupDir}" : "清理完成。";
            DeleteBtn.IsEnabled = _items.Count > 0;
        }
    }
}

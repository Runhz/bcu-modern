using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using Microsoft.Win32;
using UninstallTools.Startup;

namespace BulkCrapUninstaller.Wpf.Views
{
    public sealed class StartupItemRow : ObservableObject
    {
        public StartupItemRow(StartupEntryBase entry)
        {
            Entry = entry;
        }

        public StartupEntryBase Entry { get; }
        public string ProgramName => string.IsNullOrWhiteSpace(Entry.ProgramName) ? "(未命名启动项)" : Entry.ProgramName;
        public string Company => string.IsNullOrWhiteSpace(Entry.Company) ? "—" : Entry.Company;
        public string ParentShortName => Entry.ParentShortName ?? "—";
        public string Command => Entry.Command ?? string.Empty;

        public bool IsDisabled => Entry.Disabled;

        public bool IsEnabled
        {
            get => !Entry.Disabled;
            set
            {
                try
                {
                    var desiredDisabled = !value;
                    if (Entry.Disabled != desiredDisabled)
                    {
                        Entry.Disabled = desiredDisabled;
                        OnPropertyChanged();
                        OnPropertyChanged(nameof(IsDisabled));
                        OnPropertyChanged(nameof(StatusText));
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"修改启动项状态失败：{ex.Message}", "启动项管理", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        public string StatusText => Entry.Disabled ? "已禁用" : "已启用";
    }

    public partial class StartupManagerDialog : Window
    {
        private readonly List<StartupItemRow> _rows = new();
        private ICollectionView? _view;

        public StartupManagerDialog(IReadOnlyList<StartupEntryBase>? preloaded = null)
        {
            InitializeComponent();
            WpfThemeManager.AttachWindow(this);

            if (preloaded != null && preloaded.Count > 0)
            {
                BindItems(preloaded);
            }
            else
            {
                Loaded += async (_, _) => await ReloadFromSystemAsync();
            }
        }

        private async Task ReloadFromSystemAsync()
        {
            CountText.Text = "正在扫描系统启动项...";
            var loaded = await Task.Run(() => StartupManager.GetAllStartupItems().ToList());
            BindItems(loaded);
        }

        private void BindItems(IEnumerable<StartupEntryBase> items)
        {
            _rows.Clear();
            foreach (var item in items)
                _rows.Add(new StartupItemRow(item));

            _view = CollectionViewSource.GetDefaultView(_rows);
            _view.Filter = FilterRow;
            StartupsGrid.ItemsSource = _view;
            UpdateCountText();
        }

        private bool FilterRow(object obj)
        {
            if (obj is not StartupItemRow row)
                return false;

            var q = SearchBox.Text?.Trim();
            if (string.IsNullOrEmpty(q))
                return true;

            return row.ProgramName.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || row.Company.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || row.ParentShortName.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || row.Command.Contains(q, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateCountText()
        {
            var visible = _view?.Cast<object>().Count() ?? _rows.Count;
            CountText.Text = $"共 {visible} / {_rows.Count} 项";
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _view?.Refresh();
            UpdateCountText();
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await ReloadFromSystemAsync();
        }

        private void ToggleSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = StartupsGrid.SelectedItems.OfType<StartupItemRow>().ToList();
            foreach (var row in selected)
                row.IsEnabled = !row.IsEnabled;
        }

        private void OpenLocation_Click(object sender, RoutedEventArgs e)
        {
            var selected = StartupsGrid.SelectedItems.OfType<StartupItemRow>().Select(r => r.Entry).ToList();
            if (selected.Count > 0)
            {
                try { StartupManager.OpenStartupEntryLocations(selected); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开位置失败", MessageBoxButton.OK, MessageBoxImage.Warning); }
            }
        }

        private void BackupSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = StartupsGrid.SelectedItems.OfType<StartupItemRow>().Select(r => r.Entry).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "请先在列表中选择至少一个启动项。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new OpenFolderDialog { Title = "选择启动项备份保存目录" };
            if (dlg.ShowDialog(this) != true)
                return;

            foreach (var entry in selected)
            {
                try { entry.CreateBackup(dlg.FolderName); }
                catch { }
            }

            MessageBox.Show(this, $"已完成 {selected.Count} 项启动项备份。", "备份成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = StartupsGrid.SelectedItems.OfType<StartupItemRow>().ToList();
            if (selected.Count == 0)
                return;

            if (MessageBox.Show(
                    this,
                    $"确定永久删除所选 {selected.Count} 项启动项吗？建议先点击左下角备份。",
                    "删除启动项",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            foreach (var row in selected)
            {
                try
                {
                    row.Entry.Delete();
                    _rows.Remove(row);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"删除 {row.ProgramName} 失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            _view?.Refresh();
            UpdateCountText();
        }
    }
}

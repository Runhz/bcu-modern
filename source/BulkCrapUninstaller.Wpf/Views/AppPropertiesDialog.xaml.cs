using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;

namespace BulkCrapUninstaller.Wpf.Views
{
    public sealed record PropertyRow(string Name, string Value);

    public partial class AppPropertiesDialog : Window
    {
        private readonly AppEntryViewModel _vm;
        private readonly List<PropertyRow> _rows;

        public AppPropertiesDialog(AppEntryViewModel vm)
        {
            InitializeComponent();
            _vm = vm;
            WpfThemeManager.AttachWindow(this);

            AppIconImage.Source = vm.Icon;
            TitleText.Text = vm.DisplayName;
            SubTitleText.Text = $"{vm.PublisherDisplay} · {vm.VersionText} · {vm.SizeText}";

            OpenFolderBtn.IsEnabled = vm.HasInstallLocation;
            OpenRegBtn.IsEnabled = vm.HasRegistryKey;
            OpenUrlBtn.IsEnabled = vm.HasAboutUrl;
            NoteBox.Text = vm.CustomNote;

            var entry = vm.Entry;
            _rows = new List<PropertyRow>
            {
                new("显示名称", vm.DisplayName),
                new("原始名称 (Raw)", OrDash(entry.DisplayName)),
                new("发布商", vm.PublisherDisplay),
                new("版本号", vm.VersionText),
                new("安装日期", vm.InstallDateText),
                new("占用大小", vm.SizeText),
                new("卸载器类型", vm.UninstallerKindText),
                new("程序架构", vm.ArchitectureText),
                new("支持静默卸载", entry.QuietUninstallPossible ? "是" : "否"),
                new("完整性校验", vm.IntegrityText),
                new("数字签名", vm.CertificateStatusText),
                new("安装目录", OrDash(entry.InstallLocation)),
                new("卸载目录", OrDash(entry.UninstallerLocation)),
                new("安装包来源目录", OrDash(entry.InstallSource)),
                new("标准卸载命令", OrDash(entry.UninstallString)),
                new("静默卸载命令", OrDash(entry.QuietUninstallString)),
                new("修改/修复命令", OrDash(entry.ModifyPath)),
                new("DisplayIcon 路径", OrDash(entry.DisplayIcon)),
                new("注册表主键名", OrDash(entry.RegistryKeyName)),
                new("注册表完整路径", OrDash(entry.RegistryPath)),
                new("MSI 产品代码 (GUID)", OrDash(vm.BundleProviderKeyText)),
                new("关联启动项", vm.HasStartupsText),
                new("系统组件 / 更新 / 受保护", $"{(entry.SystemComponent ? "系统组件" : "否")} / {(entry.IsUpdate ? "更新" : "否")} / {(entry.IsProtected ? "受保护" : "否")}"),
                new("Rating / Cache ID", OrDash(entry.GetCacheId())),
                new("备注说明", OrDash(entry.Comment)),
                new("官网链接", OrDash(entry.AboutUrl))
            };

            PropsGrid.ItemsSource = _rows;
        }

        private static string OrDash(string? s) => string.IsNullOrWhiteSpace(s) ? "—" : s;

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            AppActionsService.OpenPathInExplorer(_vm.InstallLocation);
        }

        private void OpenReg_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AppActionsService.OpenInRegedit(_vm.Entry);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "打开注册表失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OpenUrl_Click(object sender, RoutedEventArgs e)
        {
            var uri = _vm.Entry.GetAboutUri();
            if (uri != null)
                AppActionsService.OpenUrlSafely(uri.ToString());
        }

        private void SaveNote_Click(object sender, RoutedEventArgs e)
        {
            _vm.Entry.CustomNote = NoteBox.Text?.Trim() ?? string.Empty;
            _vm.RefreshFromModel();
            MessageBox.Show(this, "已保存自定义备注。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void CopyAll_Click(object sender, RoutedEventArgs e)
        {
            var text = string.Join(Environment.NewLine, _rows.Select(r => $"{r.Name}: {r.Value}"));
            Clipboard.SetText(text);
        }
    }
}

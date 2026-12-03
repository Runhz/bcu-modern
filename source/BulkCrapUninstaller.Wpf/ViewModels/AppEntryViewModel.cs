using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using BulkCrapUninstaller.Wpf.Services;
using Klocman.IO;
using Klocman.Tools;
using UninstallTools;

namespace BulkCrapUninstaller.Wpf.ViewModels
{
    public enum BadgeTone
    {
        Ok,
        Info,
        Warn,
        Danger,
        Neutral
    }

    public sealed record BadgeModel(string Label, BadgeTone Tone);

    public sealed class AppEntryViewModel : ObservableObject
    {
        private bool _isChecked;
        private ImageSource? _icon;

        public AppEntryViewModel(ApplicationUninstallerEntry entry)
        {
            Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        }

        public ApplicationUninstallerEntry Entry { get; }

        public event EventHandler? CheckedChanged;

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value))
                    CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public ImageSource? Icon
        {
            get => _icon;
            set => SetProperty(ref _icon, value);
        }

        public string DisplayName => string.IsNullOrWhiteSpace(Entry.DisplayName) ? "(未命名程序)" : Entry.DisplayName;

        public string Publisher => Entry.Publisher ?? string.Empty;

        public string PublisherDisplay => string.IsNullOrWhiteSpace(Entry.Publisher) ? "未知发布商" : Entry.Publisher;

        public string VersionText => string.IsNullOrWhiteSpace(Entry.DisplayVersion) ? "—" : Entry.DisplayVersion;

        public DateTime InstallDate => Entry.InstallDate;

        public string InstallDateText => Entry.InstallDate <= DateTime.MinValue.AddYears(1)
            ? "—"
            : Entry.InstallDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public long SizeKb => Math.Max(0L, Entry.EstimatedSize.GetKbSize());

        public string SizeText => AppActionsService.FormatKilobytes(SizeKb);

        public string InstallLocation => Entry.InstallLocation ?? string.Empty;

        public string UninstallerKindText => AppActionsService.FormatUninstallerKind(Entry.UninstallerKind);

        public string ArchitectureText => Entry.Is64Bit switch
        {
            MachineType.X64 => "x64",
            MachineType.X86 => "x86",
            _ => "—"
        };

        public string CertificateStatusText => Entry.IsCertificateValid(true) switch
        {
            true => "已验证签名",
            false => "签名无效",
            null => "未检查/无签名"
        };

        public string IntegrityText => Entry.IsValid ? "正常" : "卸载程序缺失";

        public string UninstallString => Entry.UninstallString ?? string.Empty;

        public string QuietUninstallString => Entry.QuietUninstallString ?? string.Empty;

        public string BundleProviderKeyText => Entry.BundleProviderKey == Guid.Empty
            ? string.Empty
            : Entry.BundleProviderKey.ToString("B").ToUpperInvariant();

        public string RegistryPath => Entry.RegistryPath ?? string.Empty;

        public string HasStartupsText => Entry.HasStartups
            ? $"{Entry.StartupEntries?.Count() ?? 0} 项自启"
            : "无";

        public string CustomNote => Entry.CustomNote ?? string.Empty;

        public string AboutUrl => Entry.AboutUrl ?? string.Empty;

        public bool IsSystemComponent => Entry.SystemComponent;
        public bool IsUpdate => Entry.IsUpdate;
        public bool IsProtected => Entry.IsProtected;
        public bool IsOrphaned => Entry.IsOrphaned;
        public bool IsValid => Entry.IsValid;
        public bool IsStoreApp => Entry.UninstallerKind == UninstallerType.StoreApp;
        public bool IsDesktopApp => !IsStoreApp
                                    && !IsSystemComponent
                                    && !IsUpdate
                                    && Entry.UninstallerKind != UninstallerType.WindowsFeature
                                    && Entry.UninstallerKind != UninstallerType.WindowsUpdate;
        public bool IsLargeApp => SizeKb >= 500L * 1024L;
        public bool IsRecentApp => Entry.InstallDate > DateTime.Now.AddDays(-30)
                                   && Entry.InstallDate <= DateTime.Now.AddDays(1);
        public bool NeedsAttention => !Entry.IsValid
                                      || Entry.IsOrphaned
                                      || Entry.IsProtected
                                      || Entry.IsCertificateValid(true) == false;

        public bool CanModify => !string.IsNullOrWhiteSpace(Entry.ModifyPath);
        public bool HasMsiGuid => Entry.BundleProviderKey != Guid.Empty;
        public bool HasRegistryKey => !string.IsNullOrWhiteSpace(Entry.RegistryPath);
        public bool HasInstallLocation => !string.IsNullOrWhiteSpace(Entry.InstallLocation);
        public bool HasAboutUrl => Entry.GetAboutUri() != null;

        public string GroupLetter
        {
            get
            {
                var name = DisplayName.Trim();
                if (name.Length == 0)
                    return "#";

                var first = char.ToUpperInvariant(name[0]);
                return char.IsLetter(first) ? first.ToString() : "#";
            }
        }

        public IReadOnlyList<BadgeModel> Badges
        {
            get
            {
                var list = new List<BadgeModel>(4);

                if (Entry.QuietUninstallPossible)
                    list.Add(new BadgeModel("静默", BadgeTone.Ok));

                switch (Entry.UninstallerKind)
                {
                    case UninstallerType.StoreApp:
                        list.Add(new BadgeModel("Store", BadgeTone.Info));
                        break;
                    case UninstallerType.Steam:
                        list.Add(new BadgeModel("Steam", BadgeTone.Neutral));
                        break;
                    case UninstallerType.Chocolatey:
                        list.Add(new BadgeModel("Choco", BadgeTone.Neutral));
                        break;
                    case UninstallerType.Oculus:
                        list.Add(new BadgeModel("Oculus", BadgeTone.Neutral));
                        break;
                    case UninstallerType.PowerShell:
                        list.Add(new BadgeModel("PowerShell", BadgeTone.Neutral));
                        break;
                    case UninstallerType.WindowsFeature:
                        list.Add(new BadgeModel("系统功能", BadgeTone.Neutral));
                        break;
                    case UninstallerType.WindowsUpdate:
                        list.Add(new BadgeModel("系统更新", BadgeTone.Neutral));
                        break;
                }

                if (!Entry.IsValid)
                    list.Add(new BadgeModel("程序缺失", BadgeTone.Danger));
                else if (Entry.IsOrphaned)
                    list.Add(new BadgeModel("孤立残留", BadgeTone.Danger));
                else if (Entry.IsCertificateValid(true) == false)
                    list.Add(new BadgeModel("证书异常", BadgeTone.Danger));
                else if (Entry.IsProtected)
                    list.Add(new BadgeModel("受保护", BadgeTone.Warn));

                if (Entry.HasStartups && list.Count < 3)
                    list.Add(new BadgeModel("自启", BadgeTone.Warn));

                return list.Take(3).ToList();
            }
        }

        public string BadgeTooltip
        {
            get
            {
                var details = new List<string>
                {
                    $"卸载方式: {UninstallerKindText}",
                    $"完整性: {IntegrityText}",
                    $"数字签名: {CertificateStatusText}"
                };

                if (Entry.QuietUninstallPossible) details.Add("支持静默卸载");
                if (Entry.IsProtected) details.Add("受保护项目 (NoRemove)");
                if (Entry.IsOrphaned) details.Add("孤立目录应用");
                if (Entry.HasStartups) details.Add($"关联启动项: {HasStartupsText}");
                if (!string.IsNullOrWhiteSpace(CustomNote)) details.Add($"备注: {CustomNote}");

                return string.Join(Environment.NewLine, details);
            }
        }

        public bool MatchesSearch(string? searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText))
                return true;

            var q = searchText.Trim();
            return DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || VersionText.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || InstallLocation.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || (Entry.RegistryKeyName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || CustomNote.Contains(q, StringComparison.OrdinalIgnoreCase);
        }

        public void RefreshFromModel()
        {
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(Publisher));
            OnPropertyChanged(nameof(PublisherDisplay));
            OnPropertyChanged(nameof(VersionText));
            OnPropertyChanged(nameof(InstallDate));
            OnPropertyChanged(nameof(InstallDateText));
            OnPropertyChanged(nameof(SizeKb));
            OnPropertyChanged(nameof(SizeText));
            OnPropertyChanged(nameof(InstallLocation));
            OnPropertyChanged(nameof(UninstallerKindText));
            OnPropertyChanged(nameof(ArchitectureText));
            OnPropertyChanged(nameof(CertificateStatusText));
            OnPropertyChanged(nameof(IntegrityText));
            OnPropertyChanged(nameof(UninstallString));
            OnPropertyChanged(nameof(QuietUninstallString));
            OnPropertyChanged(nameof(BundleProviderKeyText));
            OnPropertyChanged(nameof(RegistryPath));
            OnPropertyChanged(nameof(HasStartupsText));
            OnPropertyChanged(nameof(CustomNote));
            OnPropertyChanged(nameof(AboutUrl));
            OnPropertyChanged(nameof(Badges));
            OnPropertyChanged(nameof(BadgeTooltip));
            OnPropertyChanged(nameof(NeedsAttention));
            OnPropertyChanged(nameof(IsLargeApp));
            OnPropertyChanged(nameof(IsStoreApp));
            OnPropertyChanged(nameof(IsDesktopApp));
        }
    }
}

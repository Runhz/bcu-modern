using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using BulkCrapUninstaller.Wpf.Services;
using UninstallTools;
using UninstallTools.Factory;
using UninstallTools.Startup;
using UninstallTools.Uninstaller;

namespace BulkCrapUninstaller.Wpf.ViewModels
{
    public enum AppCategoryFilter
    {
        All = 0,
        Desktop = 1,
        Store = 2,
        Large = 3,
        Recent = 4,
        Attention = 5
    }

    public sealed class MainViewModel : ObservableObject
    {
        private readonly AppScannerService _scanner;
        private readonly ModernSettings _settings;
        private readonly IUIService _ui;
        private readonly Dictionary<ApplicationUninstallerEntry, AppEntryViewModel> _entryMap = new();

        private IReadOnlyCollection<Guid> _msiProducts = Array.Empty<Guid>();
        private IReadOnlyList<StartupEntryBase>? _cachedStartups;
        private CancellationTokenSource? _scanCts;
        private CancellationTokenSource? _iconCts;

        private string _searchText = string.Empty;
        private AppCategoryFilter _selectedCategory = AppCategoryFilter.All;
        private bool _isScanning;
        private bool _isBackgroundEnriching;
        private bool _isDeepScanning;
        private string _statusMessage = "就绪";
        private long _fastScanElapsedMs;
        private AppEntryViewModel? _selectedRow;

        private int _allCount;
        private int _desktopCount;
        private int _storeCount;
        private int _largeCount;
        private int _recentCount;
        private int _attentionCount;
        private int _visibleCount;
        private long _visibleSizeKb;
        private int _checkedCount;
        private long _checkedSizeKb;

        public MainViewModel(AppScannerService scanner, ModernSettings settings, IUIService ui)
        {
            _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));

            ColumnVisibility = new ColumnVisibilityViewModel(_settings);

            var view = CollectionViewSource.GetDefaultView(AllApps);
            view.Filter = FilterPredicate;
            view.SortDescriptions.Add(new SortDescription(nameof(AppEntryViewModel.DisplayName), ListSortDirection.Ascending));
            FilteredView = view;

            ApplyGroupingSetting();

            RefreshFastCommand = new AsyncRelayCommand(RefreshFastAsync);
            DeepScanCommand = new AsyncRelayCommand(RunDeepScanAsync, () => !IsScanning && !IsDeepScanning);
            UninstallSelectedCommand = new RelayCommand(() => StartUninstall(preferQuiet: false), () => HasActionTargets);
            QuietUninstallSelectedCommand = new RelayCommand(() => StartUninstall(preferQuiet: true), () => HasActionTargets);
            ScanJunkSelectedCommand = new RelayCommand(ScanSelectedJunk, () => HasActionTargets);
            ScanProgramFilesOrphansCommand = new RelayCommand(ScanProgramFilesOrphans);
            ClearSelectionCommand = new RelayCommand(ClearChecks, () => CheckedCount > 0);
            ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty, () => !string.IsNullOrEmpty(SearchText));
            SelectAllVisibleCommand = new RelayCommand(SelectAllVisible);
            InvertSelectionVisibleCommand = new RelayCommand(InvertSelectionVisible);
            CycleThemeCommand = new RelayCommand(CycleTheme);
            ResetColumnsCommand = new RelayCommand(() => ColumnVisibility.ResetToCleanDefaults());

            OpenPropertiesCommand = new RelayCommand(OpenSelectedProperties, () => PrimaryTarget != null);
            ModifySelectedCommand = new RelayCommand(ModifySelected, () => PrimaryTarget?.CanModify == true);
            OpenInstallFolderCommand = new RelayCommand(OpenInstallFolder, () => PrimaryTarget?.HasInstallLocation == true);
            OpenUninstallerFolderCommand = new RelayCommand(OpenUninstallerFolder, () => !string.IsNullOrEmpty(PrimaryTarget?.Entry.UninstallerLocation));
            OpenInRegeditCommand = new RelayCommand(OpenInRegedit, () => PrimaryTarget?.HasRegistryKey == true);
            ExportRegistryBackupCommand = new RelayCommand(ExportRegistryBackup, () => GetTargetEntries().Any(x => x.HasRegistryKey));
            OpenAboutUrlCommand = new RelayCommand(OpenAboutUrl, () => PrimaryTarget?.HasAboutUrl == true);
            SearchOnlineCommand = new RelayCommand(SearchOnline, () => PrimaryTarget != null);
            RenameEntryCommand = new RelayCommand(RenameSelected, () => PrimaryTarget?.HasRegistryKey == true);
            EditCustomNoteCommand = new RelayCommand(EditCustomNote, () => PrimaryTarget != null);
            CopyNamesCommand = new RelayCommand(() => CopyFromTargets(x => x.DisplayName), () => HasActionTargets);
            CopyFullInfoCommand = new RelayCommand(() => CopyFromTargets(x => x.Entry.ToLongString()), () => HasActionTargets);
            CopyUninstallStringsCommand = new RelayCommand(() => CopyFromTargets(x => x.UninstallString), () => HasActionTargets);
            CopyRegPathsCommand = new RelayCommand(() => CopyFromTargets(x => x.RegistryPath), () => HasActionTargets);
            CopyGuidsCommand = new RelayCommand(() => CopyFromTargets(x => x.BundleProviderKeyText), () => HasActionTargets);

            MsiModifyCommand = new RelayCommand(() => RunMsiAction(MsiUninstallModes.InstallModify), () => PrimaryTarget?.HasMsiGuid == true);
            MsiUninstallCommand = new RelayCommand(() => RunMsiAction(MsiUninstallModes.Uninstall), () => PrimaryTarget?.HasMsiGuid == true);
            MsiQuietUninstallCommand = new RelayCommand(() => RunMsiAction(MsiUninstallModes.QuietUninstall), () => PrimaryTarget?.HasMsiGuid == true);

            OpenStartupManagerCommand = new RelayCommand(() => _ui.ShowStartupManager(_cachedStartups));
            ManualUninstallCommand = new RelayCommand(LaunchManualUninstaller);
            UninstallFromDirectoryCommand = new RelayCommand(UninstallFromDirectory);
            ExportCsvCommand = new RelayCommand(ExportCsv);
            ExportXmlCommand = new RelayCommand(ExportXml);
            ExportJsonCommand = new RelayCommand(ExportJson);
            ExportBatchScriptCommand = new RelayCommand(ExportBatchScript, () => HasActionTargets);
            ExportStorePs1Command = new RelayCommand(ExportStorePs1);
            OpenSettingsCommand = new RelayCommand(OpenSettings);
            OpenAboutCommand = new RelayCommand(() => _ui.ShowAbout());
            CreateSystemRestoreCommand = new RelayCommand(CreateSystemRestore);
            LaunchSystemRestoreUiCommand = new RelayCommand(() => AppActionsService.LaunchSystemRestoreDialog());
            LaunchDiskCleanupCommand = new RelayCommand(() => LaunchExternalTool("cleanmgr.exe"));
            LaunchWinFeaturesCommand = new RelayCommand(() => LaunchExternalTool("optionalfeatures.exe"));
            LaunchAppWizCommand = new RelayCommand(() => LaunchExternalTool("appwiz.cpl"));
        }

        public ObservableCollection<AppEntryViewModel> AllApps { get; } = new();

        public ICollectionView FilteredView { get; }

        public ModernSettings Settings => _settings;

        public ColumnVisibilityViewModel ColumnVisibility { get; }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    RefreshFilterOnly();
                    ClearSearchCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public AppCategoryFilter SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (SetProperty(ref _selectedCategory, value))
                {
                    OnPropertyChanged(nameof(IsCategoryAll));
                    OnPropertyChanged(nameof(IsCategoryDesktop));
                    OnPropertyChanged(nameof(IsCategoryStore));
                    OnPropertyChanged(nameof(IsCategoryLarge));
                    OnPropertyChanged(nameof(IsCategoryRecent));
                    OnPropertyChanged(nameof(IsCategoryAttention));
                    RefreshFilterOnly();
                }
            }
        }

        public bool IsCategoryAll { get => SelectedCategory == AppCategoryFilter.All; set { if (value) SelectedCategory = AppCategoryFilter.All; } }
        public bool IsCategoryDesktop { get => SelectedCategory == AppCategoryFilter.Desktop; set { if (value) SelectedCategory = AppCategoryFilter.Desktop; } }
        public bool IsCategoryStore { get => SelectedCategory == AppCategoryFilter.Store; set { if (value) SelectedCategory = AppCategoryFilter.Store; } }
        public bool IsCategoryLarge { get => SelectedCategory == AppCategoryFilter.Large; set { if (value) SelectedCategory = AppCategoryFilter.Large; } }
        public bool IsCategoryRecent { get => SelectedCategory == AppCategoryFilter.Recent; set { if (value) SelectedCategory = AppCategoryFilter.Recent; } }
        public bool IsCategoryAttention { get => SelectedCategory == AppCategoryFilter.Attention; set { if (value) SelectedCategory = AppCategoryFilter.Attention; } }

        public bool ShowSystemComponents
        {
            get => _settings.ShowSystemComponents;
            set
            {
                if (_settings.ShowSystemComponents != value)
                {
                    _settings.ShowSystemComponents = value;
                    _settings.Save();
                    OnPropertyChanged();
                    UpdateCountsAndFilter();
                }
            }
        }

        public bool ShowUpdates
        {
            get => _settings.ShowUpdates;
            set
            {
                if (_settings.ShowUpdates != value)
                {
                    _settings.ShowUpdates = value;
                    _settings.Save();
                    OnPropertyChanged();
                    UpdateCountsAndFilter();
                }
            }
        }

        public bool ShowProtectedItems
        {
            get => _settings.ShowProtectedItems;
            set
            {
                if (_settings.ShowProtectedItems != value)
                {
                    _settings.ShowProtectedItems = value;
                    _settings.Save();
                    OnPropertyChanged();
                    UpdateCountsAndFilter();
                }
            }
        }

        public bool GroupAlphabetically
        {
            get => _settings.GroupAlphabetically;
            set
            {
                if (_settings.GroupAlphabetically != value)
                {
                    _settings.GroupAlphabetically = value;
                    _settings.Save();
                    OnPropertyChanged();
                    ApplyGroupingSetting();
                }
            }
        }

        public bool IsScanning
        {
            get => _isScanning;
            private set
            {
                if (SetProperty(ref _isScanning, value))
                {
                    OnPropertyChanged(nameof(IsBusy));
                    DeepScanCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsBackgroundEnriching
        {
            get => _isBackgroundEnriching;
            private set
            {
                if (SetProperty(ref _isBackgroundEnriching, value))
                    OnPropertyChanged(nameof(IsBusy));
            }
        }

        public bool IsDeepScanning
        {
            get => _isDeepScanning;
            private set
            {
                if (SetProperty(ref _isDeepScanning, value))
                {
                    OnPropertyChanged(nameof(IsBusy));
                    DeepScanCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsBusy => IsScanning || IsBackgroundEnriching || IsDeepScanning;

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }

        public long FastScanElapsedMs
        {
            get => _fastScanElapsedMs;
            private set => SetProperty(ref _fastScanElapsedMs, value);
        }

        public AppEntryViewModel? SelectedRow
        {
            get => _selectedRow;
            set
            {
                if (SetProperty(ref _selectedRow, value))
                    RaiseSelectionCommands();
            }
        }

        public int AllCount { get => _allCount; private set => SetProperty(ref _allCount, value); }
        public int DesktopCount { get => _desktopCount; private set => SetProperty(ref _desktopCount, value); }
        public int StoreCount { get => _storeCount; private set => SetProperty(ref _storeCount, value); }
        public int LargeCount { get => _largeCount; private set => SetProperty(ref _largeCount, value); }
        public int RecentCount { get => _recentCount; private set => SetProperty(ref _recentCount, value); }
        public int AttentionCount { get => _attentionCount; private set => SetProperty(ref _attentionCount, value); }

        public int VisibleCount { get => _visibleCount; private set { if (SetProperty(ref _visibleCount, value)) OnPropertyChanged(nameof(SummaryText)); } }
        public long VisibleSizeKb { get => _visibleSizeKb; private set { if (SetProperty(ref _visibleSizeKb, value)) OnPropertyChanged(nameof(SummaryText)); } }

        public string SummaryText => $"共 {VisibleCount} 项 · 总占用 {AppActionsService.FormatKilobytes(VisibleSizeKb)}";

        public int CheckedCount
        {
            get => _checkedCount;
            private set
            {
                if (SetProperty(ref _checkedCount, value))
                {
                    OnPropertyChanged(nameof(HasChecked));
                    OnPropertyChanged(nameof(SelectedReclaimableText));
                    OnPropertyChanged(nameof(HasActionTargets));
                    RaiseSelectionCommands();
                }
            }
        }

        public long CheckedSizeKb
        {
            get => _checkedSizeKb;
            private set
            {
                if (SetProperty(ref _checkedSizeKb, value))
                    OnPropertyChanged(nameof(SelectedReclaimableText));
            }
        }

        public bool HasChecked => CheckedCount > 0;

        public bool HasActionTargets => CheckedCount > 0 || SelectedRow != null;

        public AppEntryViewModel? PrimaryTarget => AllApps.FirstOrDefault(x => x.IsChecked) ?? SelectedRow;

        public string SelectedReclaimableText => CheckedCount > 0
            ? $"已勾选 {CheckedCount} 项 · 预计释放 {AppActionsService.FormatKilobytes(CheckedSizeKb)}"
            : (SelectedRow != null ? $"当前高亮：{SelectedRow.DisplayName}" : "未勾选应用（勾选多项可批量卸载，或点击行直接操作）");

        public string ThemeModeLabel => WpfThemeManager.GetThemeDisplayLabel(WpfThemeManager.CurrentPreference);

        public void NotifyThemeChanged() => OnPropertyChanged(nameof(ThemeModeLabel));

        // Commands
        public AsyncRelayCommand RefreshFastCommand { get; }
        public AsyncRelayCommand DeepScanCommand { get; }
        public RelayCommand UninstallSelectedCommand { get; }
        public RelayCommand QuietUninstallSelectedCommand { get; }
        public RelayCommand ScanJunkSelectedCommand { get; }
        public RelayCommand ScanProgramFilesOrphansCommand { get; }
        public RelayCommand ClearSelectionCommand { get; }
        public RelayCommand ClearSearchCommand { get; }
        public RelayCommand SelectAllVisibleCommand { get; }
        public RelayCommand InvertSelectionVisibleCommand { get; }
        public RelayCommand CycleThemeCommand { get; }
        public RelayCommand ResetColumnsCommand { get; }

        public RelayCommand OpenPropertiesCommand { get; }
        public RelayCommand ModifySelectedCommand { get; }
        public RelayCommand OpenInstallFolderCommand { get; }
        public RelayCommand OpenUninstallerFolderCommand { get; }
        public RelayCommand OpenInRegeditCommand { get; }
        public RelayCommand ExportRegistryBackupCommand { get; }
        public RelayCommand OpenAboutUrlCommand { get; }
        public RelayCommand SearchOnlineCommand { get; }
        public RelayCommand RenameEntryCommand { get; }
        public RelayCommand EditCustomNoteCommand { get; }
        public RelayCommand CopyNamesCommand { get; }
        public RelayCommand CopyFullInfoCommand { get; }
        public RelayCommand CopyUninstallStringsCommand { get; }
        public RelayCommand CopyRegPathsCommand { get; }
        public RelayCommand CopyGuidsCommand { get; }

        public RelayCommand MsiModifyCommand { get; }
        public RelayCommand MsiUninstallCommand { get; }
        public RelayCommand MsiQuietUninstallCommand { get; }

        public RelayCommand OpenStartupManagerCommand { get; }
        public RelayCommand ManualUninstallCommand { get; }
        public RelayCommand UninstallFromDirectoryCommand { get; }
        public RelayCommand ExportCsvCommand { get; }
        public RelayCommand ExportXmlCommand { get; }
        public RelayCommand ExportJsonCommand { get; }
        public RelayCommand ExportBatchScriptCommand { get; }
        public RelayCommand ExportStorePs1Command { get; }
        public RelayCommand OpenSettingsCommand { get; }
        public RelayCommand OpenAboutCommand { get; }
        public RelayCommand CreateSystemRestoreCommand { get; }
        public RelayCommand LaunchSystemRestoreUiCommand { get; }
        public RelayCommand LaunchDiskCleanupCommand { get; }
        public RelayCommand LaunchWinFeaturesCommand { get; }
        public RelayCommand LaunchAppWizCommand { get; }

        public async Task StartInitialScanAsync()
        {
            await RefreshFastAsync();

            if (_settings.DeepScanDrivesOnStartup || _settings.DeepScanWindowsFeatures || _settings.DeepScanWindowsUpdates)
            {
                await RunDeepScanAsync();
            }
        }

        public async Task RefreshFastAsync()
        {
            _scanCts?.Cancel();
            _iconCts?.Cancel();
            _scanCts = new CancellationTokenSource();
            var ct = _scanCts.Token;

            IsScanning = true;
            IsBackgroundEnriching = false;
            StatusMessage = "正在极速扫描本地安装记录...";

            try
            {
                var fast = await _scanner.ScanFastAsync(ct);
                if (ct.IsCancellationRequested)
                    return;

                _msiProducts = fast.MsiProducts;
                LoadEntries(fast.Entries, fast.ElapsedMilliseconds, extractIconsAsync: true);
                StatusMessage = $"快速扫描完成 ({fast.ElapsedMilliseconds / 1000.0:0.2}s) · 后台正在补充商店应用与精确大小...";

                IsScanning = false;
                IsBackgroundEnriching = true;

                var baseSnapshot = fast.Entries;
                var enrich = await _scanner.EnrichInBackgroundAsync(
                    baseSnapshot,
                    _msiProducts,
                    _settings,
                    msg => _ui.InvokeOnUi(() => StatusMessage = msg),
                    ct);

                if (ct.IsCancellationRequested)
                    return;

                _cachedStartups = enrich.StartupEntries;
                MergeDeltaEntries(enrich.AddedEntries);
                RefreshExistingViewModels();
                StartLazyIconExtraction(ct);
                UpdateCountsAndFilter();
                StatusMessage = $"已就绪 · 首屏耗时 {fast.ElapsedMilliseconds / 1000.0:0.2}s · 共扫描 {AllApps.Count} 项应用";
            }
            catch (OperationCanceledException)
            {
                // Replaced by newer scan
            }
            catch (Exception ex)
            {
                StatusMessage = $"扫描异常: {ex.Message}";
            }
            finally
            {
                IsScanning = false;
                IsBackgroundEnriching = false;
            }
        }

        public async Task RunDeepScanAsync()
        {
            if (IsScanning || IsDeepScanning)
                return;

            _scanCts?.Cancel();
            _scanCts = new CancellationTokenSource();
            var ct = _scanCts.Token;

            IsDeepScanning = true;
            StatusMessage = "正在执行深度扫描 (安装目录、Windows 功能、证书校验)...";

            try
            {
                var currentEntries = AllApps.Select(x => x.Entry).ToList();
                var result = await _scanner.RunDeepScanAsync(
                    currentEntries,
                    _msiProducts,
                    scanDrives: true,
                    scanWinFeatures: true,
                    scanWinUpdates: _settings.DeepScanWindowsUpdates,
                    verifyCertificates: true,
                    statusCallback: msg => _ui.InvokeOnUi(() => StatusMessage = msg),
                    cancellationToken: ct);

                if (ct.IsCancellationRequested)
                    return;

                MergeDeltaEntries(result.AddedEntries);
                RefreshExistingViewModels();
                StartLazyIconExtraction(ct);
                UpdateCountsAndFilter();
                StatusMessage = $"深度扫描完成 ({result.ElapsedMilliseconds / 1000.0:0.1}s) · 共 {AllApps.Count} 项应用";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                StatusMessage = $"深度扫描失败: {ex.Message}";
            }
            finally
            {
                IsDeepScanning = false;
            }
        }

        public void LoadEntries(IReadOnlyList<ApplicationUninstallerEntry> entries, long elapsedMs = 0, bool extractIconsAsync = false)
        {
            _iconCts?.Cancel();

            foreach (var vm in AllApps)
                vm.CheckedChanged -= OnEntryCheckedChanged;

            AllApps.Clear();
            _entryMap.Clear();

            foreach (var entry in entries)
            {
                var vm = CreateViewModel(entry);
                AllApps.Add(vm);
                _entryMap[entry] = vm;
            }

            FastScanElapsedMs = elapsedMs;
            UpdateCountsAndFilter();

            if (extractIconsAsync)
            {
                _iconCts = new CancellationTokenSource();
                StartLazyIconExtraction(_iconCts.Token);
            }
        }

        private void MergeDeltaEntries(IReadOnlyList<ApplicationUninstallerEntry> addedEntries)
        {
            foreach (var entry in addedEntries)
            {
                if (_entryMap.ContainsKey(entry))
                    continue;

                var vm = CreateViewModel(entry);
                AllApps.Add(vm);
                _entryMap[entry] = vm;
            }
        }

        private void RefreshExistingViewModels()
        {
            foreach (var vm in AllApps)
                vm.RefreshFromModel();
        }

        private AppEntryViewModel CreateViewModel(ApplicationUninstallerEntry entry)
        {
            var vm = new AppEntryViewModel(entry);
            vm.CheckedChanged += OnEntryCheckedChanged;
            return vm;
        }

        private void StartLazyIconExtraction(CancellationToken ct)
        {
            var targets = AllApps.Where(x => x.Icon == null).ToList();
            if (targets.Count == 0)
                return;

            Task.Run(() =>
            {
                const int batchSize = 18;
                var batch = new List<(AppEntryViewModel Vm, System.Windows.Media.ImageSource Icon)>(batchSize);

                foreach (var vm in targets)
                {
                    if (ct.IsCancellationRequested)
                        return;

                    var icon = IconConverter.GetOrExtractIcon(vm.Entry);
                    if (icon != null)
                        batch.Add((vm, icon));

                    if (batch.Count >= batchSize)
                    {
                        var commit = batch.ToArray();
                        batch.Clear();
                        _ui.InvokeOnUi(() =>
                        {
                            foreach (var item in commit)
                                item.Vm.Icon = item.Icon;
                        });
                    }
                }

                if (batch.Count > 0 && !ct.IsCancellationRequested)
                {
                    var commit = batch.ToArray();
                    _ui.InvokeOnUi(() =>
                    {
                        foreach (var item in commit)
                            item.Vm.Icon = item.Icon;
                    });
                }
            }, ct);
        }

        private void OnEntryCheckedChanged(object? sender, EventArgs e)
        {
            RecalculateCheckedSummary();
        }

        private void RecalculateCheckedSummary()
        {
            var count = 0;
            long sizeKb = 0;
            foreach (var vm in AllApps)
            {
                if (!vm.IsChecked) continue;
                count++;
                sizeKb += vm.SizeKb;
            }

            CheckedCount = count;
            CheckedSizeKb = sizeKb;
        }

        public void UpdateCountsAndFilter()
        {
            var all = 0;
            var desktop = 0;
            var store = 0;
            var large = 0;
            var recent = 0;
            var attention = 0;

            foreach (var vm in AllApps)
            {
                if (!PassesGlobalVisibility(vm))
                    continue;

                all++;
                if (vm.IsDesktopApp) desktop++;
                if (vm.IsStoreApp) store++;
                if (vm.IsLargeApp) large++;
                if (vm.IsRecentApp) recent++;
                if (vm.NeedsAttention) attention++;
            }

            AllCount = all;
            DesktopCount = desktop;
            StoreCount = store;
            LargeCount = large;
            RecentCount = recent;
            AttentionCount = attention;

            RefreshFilterOnly();
            RecalculateCheckedSummary();
        }

        private void RefreshFilterOnly()
        {
            FilteredView.Refresh();

            var visCount = 0;
            long visSizeKb = 0;
            foreach (var item in FilteredView)
            {
                if (item is AppEntryViewModel vm)
                {
                    visCount++;
                    visSizeKb += vm.SizeKb;
                }
            }

            VisibleCount = visCount;
            VisibleSizeKb = visSizeKb;
        }

        private bool FilterPredicate(object obj)
        {
            if (obj is not AppEntryViewModel vm)
                return false;

            if (!PassesGlobalVisibility(vm))
                return false;

            var categoryOk = SelectedCategory switch
            {
                AppCategoryFilter.Desktop => vm.IsDesktopApp,
                AppCategoryFilter.Store => vm.IsStoreApp,
                AppCategoryFilter.Large => vm.IsLargeApp,
                AppCategoryFilter.Recent => vm.IsRecentApp,
                AppCategoryFilter.Attention => vm.NeedsAttention,
                _ => true
            };

            return categoryOk && vm.MatchesSearch(SearchText);
        }

        private bool PassesGlobalVisibility(AppEntryViewModel vm)
        {
            if (!ShowSystemComponents && vm.IsSystemComponent)
                return false;
            if (!ShowUpdates && vm.IsUpdate)
                return false;
            if (!ShowProtectedItems && vm.IsProtected)
                return false;
            return true;
        }

        private void ApplyGroupingSetting()
        {
            FilteredView.GroupDescriptions.Clear();
            if (GroupAlphabetically)
                FilteredView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppEntryViewModel.GroupLetter)));
        }

        private IReadOnlyList<AppEntryViewModel> GetTargetEntries()
        {
            var checkedItems = AllApps.Where(x => x.IsChecked).ToList();
            if (checkedItems.Count > 0)
                return checkedItems;
            return SelectedRow != null ? new[] { SelectedRow } : Array.Empty<AppEntryViewModel>();
        }

        private void RaiseSelectionCommands()
        {
            OnPropertyChanged(nameof(HasActionTargets));
            OnPropertyChanged(nameof(PrimaryTarget));
            OnPropertyChanged(nameof(SelectedReclaimableText));

            UninstallSelectedCommand.RaiseCanExecuteChanged();
            QuietUninstallSelectedCommand.RaiseCanExecuteChanged();
            ScanJunkSelectedCommand.RaiseCanExecuteChanged();
            ClearSelectionCommand.RaiseCanExecuteChanged();
            OpenPropertiesCommand.RaiseCanExecuteChanged();
            ModifySelectedCommand.RaiseCanExecuteChanged();
            OpenInstallFolderCommand.RaiseCanExecuteChanged();
            OpenUninstallerFolderCommand.RaiseCanExecuteChanged();
            OpenInRegeditCommand.RaiseCanExecuteChanged();
            ExportRegistryBackupCommand.RaiseCanExecuteChanged();
            OpenAboutUrlCommand.RaiseCanExecuteChanged();
            SearchOnlineCommand.RaiseCanExecuteChanged();
            RenameEntryCommand.RaiseCanExecuteChanged();
            EditCustomNoteCommand.RaiseCanExecuteChanged();
            CopyNamesCommand.RaiseCanExecuteChanged();
            CopyFullInfoCommand.RaiseCanExecuteChanged();
            CopyUninstallStringsCommand.RaiseCanExecuteChanged();
            CopyRegPathsCommand.RaiseCanExecuteChanged();
            CopyGuidsCommand.RaiseCanExecuteChanged();
            MsiModifyCommand.RaiseCanExecuteChanged();
            MsiUninstallCommand.RaiseCanExecuteChanged();
            MsiQuietUninstallCommand.RaiseCanExecuteChanged();
            ExportBatchScriptCommand.RaiseCanExecuteChanged();
        }

        private void ClearChecks()
        {
            foreach (var vm in AllApps)
                vm.IsChecked = false;
        }

        private void SelectAllVisible()
        {
            foreach (var item in FilteredView)
            {
                if (item is AppEntryViewModel vm)
                    vm.IsChecked = true;
            }
        }

        private void InvertSelectionVisible()
        {
            foreach (var item in FilteredView)
            {
                if (item is AppEntryViewModel vm)
                    vm.IsChecked = !vm.IsChecked;
            }
        }

        private void CycleTheme()
        {
            var next = WpfThemeManager.CycleThemeMode();
            _settings.ThemeMode = next;
            _settings.Save();
            OnPropertyChanged(nameof(ThemeModeLabel));
        }

        private void StartUninstall(bool preferQuiet)
        {
            var targets = GetTargetEntries();
            if (targets.Count == 0)
                return;

            var allModels = AllApps.Select(x => x.Entry).ToList();
            if (_ui.ShowUninstallConfirm(targets, allModels, preferQuiet))
            {
                _ = RefreshFastAsync();
            }
        }

        private void ScanSelectedJunk()
        {
            var targets = GetTargetEntries().Select(x => x.Entry).ToList();
            if (targets.Count == 0)
                return;

            _ui.ShowJunkScan(targets, AllApps.Select(x => x.Entry).ToList(), programFilesOrphansOnly: false);
        }

        private void ScanProgramFilesOrphans()
        {
            _ui.ShowJunkScan(Array.Empty<ApplicationUninstallerEntry>(), AllApps.Select(x => x.Entry).ToList(), programFilesOrphansOnly: true);
        }

        private void OpenSelectedProperties()
        {
            if (PrimaryTarget != null)
                _ui.ShowProperties(PrimaryTarget);
        }

        private void ModifySelected()
        {
            var target = PrimaryTarget;
            if (target == null || !target.CanModify)
                return;

            if (target.IsProtected && !_ui.Confirm("受保护条目", $"{target.DisplayName} 已标记为受保护 (NoRemove)。仍要尝试运行修改向导吗？"))
                return;

            try
            {
                target.Entry.Modify(_settings.SimulateUninstallByDefault);
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("无法执行修改", ex.Message);
            }
        }

        private void OpenInstallFolder()
        {
            AppActionsService.OpenPathInExplorer(PrimaryTarget?.InstallLocation);
        }

        private void OpenUninstallerFolder()
        {
            AppActionsService.OpenPathInExplorer(PrimaryTarget?.Entry.UninstallerLocation);
        }

        private void OpenInRegedit()
        {
            if (PrimaryTarget == null)
                return;

            try
            {
                AppActionsService.OpenInRegedit(PrimaryTarget.Entry);
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("打开注册表失败", ex.Message);
            }
        }

        private void ExportRegistryBackup()
        {
            var targets = GetTargetEntries().Where(x => x.HasRegistryKey).Select(x => x.Entry).ToList();
            if (targets.Count == 0)
                return;

            var defaultName = targets.Count == 1 ? $"{SanitizeFilename(targets[0].DisplayName)}.reg" : "BCU_RegistryBackup.reg";
            var file = _ui.PickSaveFile("导出注册表备份", "注册表脚本 (*.reg)|*.reg", ".reg", defaultName);
            if (string.IsNullOrEmpty(file))
                return;

            try
            {
                if (AppActionsService.ExportRegistryKeys(file, targets))
                    _ui.ShowInfo("导出完成", $"已成功备份 {targets.Count} 条注册表项至：\n{file}");
                else
                    _ui.ShowWarning("导出提示", "未能导出任何有效的注册表项。");
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("导出注册表失败", ex.Message);
            }
        }

        private void OpenAboutUrl()
        {
            var uri = PrimaryTarget?.Entry.GetAboutUri();
            if (uri != null)
                AppActionsService.OpenUrlSafely(uri.ToString());
        }

        private void SearchOnline()
        {
            var target = PrimaryTarget;
            if (target == null)
                return;

            var query = Uri.EscapeDataString($"{target.DisplayName} {target.Publisher}".Trim());
            AppActionsService.OpenUrlSafely($"https://www.bing.com/search?q={query}");
        }

        private void RenameSelected()
        {
            var target = PrimaryTarget;
            if (target == null || !target.HasRegistryKey)
                return;

            var newName = _ui.PromptText("重命名应用条目", "输入新的显示名称（将同步更新卸载注册表 DisplayName）：", target.DisplayName);
            if (string.IsNullOrWhiteSpace(newName) || newName == target.DisplayName)
                return;

            try
            {
                if (target.Entry.Rename(newName))
                {
                    target.RefreshFromModel();
                }
                else
                {
                    _ui.ShowWarning("重命名失败", "名称为空或包含非法路径字符。");
                }
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("重命名失败", ex.Message);
            }
        }

        private void EditCustomNote()
        {
            var target = PrimaryTarget;
            if (target == null)
                return;

            var newNote = _ui.PromptText("编辑自定义备注", $"为「{target.DisplayName}」设置备注：", target.CustomNote);
            if (newNote == null)
                return;

            target.Entry.CustomNote = newNote;
            target.RefreshFromModel();
        }

        private void CopyFromTargets(Func<AppEntryViewModel, string> selector)
        {
            var lines = GetTargetEntries()
                .Select(selector)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (lines.Count == 0)
            {
                _ui.ShowInfo("提示", "所选项目没有可复制的内容。");
                return;
            }

            _ui.CopyText(string.Join(Environment.NewLine, lines));
            StatusMessage = $"已复制 {lines.Count} 条信息到剪贴板";
        }

        private void RunMsiAction(MsiUninstallModes mode)
        {
            var target = PrimaryTarget;
            if (target == null || !target.HasMsiGuid)
                return;

            try
            {
                AppActionsService.RunSingleMsiAction(target.Entry, mode, _settings.SimulateUninstallByDefault);
                _ = RefreshFastAsync();
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("MSI 操作失败", ex.Message);
            }
        }

        private void LaunchManualUninstaller()
        {
            var hint = PrimaryTarget?.InstallLocation;
            if (!AppActionsService.LaunchUniversalUninstaller(hint))
                _ui.ShowWarning("未找到手动强力卸载组件", "未能在程序目录中找到 UniversalUninstaller.exe。");
        }

        private void UninstallFromDirectory()
        {
            var folder = _ui.PickFolder("选择要强力分析并卸载的程序安装文件夹");
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return;

            try
            {
                var detected = DirectoryFactory.TryCreateFromDirectory(new DirectoryInfo(folder), Array.Empty<string>()).ToList();
                if (detected.Count == 0)
                {
                    if (_ui.Confirm("未检测到已知安装包结构", $"目录「{folder}」中未匹配标准可执行程序，是否调用手动强力删除器 UniversalUninstaller 处理？"))
                        LaunchManualUninstaller();
                    return;
                }

                var vms = detected.Select(x => new AppEntryViewModel(x)).ToList();
                if (_ui.ShowUninstallConfirm(vms, AllApps.Select(x => x.Entry).ToList(), _settings.PreferQuietUninstall))
                    _ = RefreshFastAsync();
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("目录卸载分析失败", ex.Message);
            }
        }

        private void ExportCsv()
        {
            var file = _ui.PickSaveFile("导出应用清单为 CSV", "CSV 表格 (*.csv)|*.csv", ".csv", "BCU_Applications.csv");
            if (string.IsNullOrEmpty(file)) return;
            AppActionsService.ExportListToCsv(file, FilteredView.Cast<AppEntryViewModel>().Select(x => x.Entry));
            StatusMessage = $"已导出 CSV 清单: {Path.GetFileName(file)}";
        }

        private void ExportXml()
        {
            var file = _ui.PickSaveFile("导出应用清单为 XML", "BCU XML 列表 (*.xml)|*.xml", ".xml", "BCU_Applications.xml");
            if (string.IsNullOrEmpty(file)) return;
            AppActionsService.ExportListToXml(file, FilteredView.Cast<AppEntryViewModel>().Select(x => x.Entry));
            StatusMessage = $"已导出 XML 清单: {Path.GetFileName(file)}";
        }

        private void ExportJson()
        {
            var file = _ui.PickSaveFile("导出应用清单为 JSON", "JSON 数据 (*.json)|*.json", ".json", "BCU_Applications.json");
            if (string.IsNullOrEmpty(file)) return;
            AppActionsService.ExportListToJson(file, FilteredView.Cast<AppEntryViewModel>().Select(x => x.Entry));
            StatusMessage = $"已导出 JSON 清单: {Path.GetFileName(file)}";
        }

        private void ExportBatchScript()
        {
            var file = _ui.PickSaveFile("导出批处理卸载脚本", "批处理脚本 (*.bat)|*.bat", ".bat", "BCU_UninstallBatch.bat");
            if (string.IsNullOrEmpty(file)) return;
            var count = AppActionsService.ExportBatchScript(file, GetTargetEntries().Select(x => x.Entry));
            _ui.ShowInfo("脚本已生成", $"已写入 {count} 条卸载命令到：\n{file}");
        }

        private void ExportStorePs1()
        {
            var targets = GetTargetEntries().Where(x => x.IsStoreApp).Select(x => x.Entry).ToList();
            if (targets.Count == 0)
            {
                targets = AllApps.Where(x => x.IsChecked && x.IsStoreApp).Select(x => x.Entry).ToList();
                if (targets.Count == 0 && SelectedRow?.IsStoreApp == true)
                    targets.Add(SelectedRow.Entry);
            }

            if (targets.Count == 0)
            {
                _ui.ShowInfo("提示", "请先选择或勾选至少一个 Microsoft Store 商店应用。");
                return;
            }

            var file = _ui.PickSaveFile("导出商店应用 PowerShell 移除脚本", "PowerShell 脚本 (*.ps1)|*.ps1", ".ps1", "BCU_RemoveStoreApps.ps1");
            if (string.IsNullOrEmpty(file)) return;
            var count = AppActionsService.ExportStorePowerShellScript(file, targets);
            _ui.ShowInfo("脚本已生成", $"已导出 {count} 条 Remove-AppxPackage 命令到：\n{file}");
        }

        private void OpenSettings()
        {
            var previousGroup = _settings.GroupAlphabetically;
            if (_ui.ShowSettings())
            {
                OnPropertyChanged(nameof(ThemeModeLabel));
                _ = RefreshFastAsync();
            }
            else
            {
                OnPropertyChanged(nameof(ThemeModeLabel));
                if (previousGroup != _settings.GroupAlphabetically)
                {
                    OnPropertyChanged(nameof(GroupAlphabetically));
                    ApplyGroupingSetting();
                }
            }
        }

        private void CreateSystemRestore()
        {
            if (AppActionsService.CreateRestorePoint(CheckedCount > 0 ? CheckedCount : 1, out _, out var err))
                _ui.ShowInfo("系统还原点创建成功", "已在系统中创建新的还原点。");
            else
                _ui.ShowWarning("创建还原点失败", err ?? "未知错误");
        }

        private void LaunchExternalTool(string fileName)
        {
            try
            {
                Process.Start(new ProcessStartInfo(fileName) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("启动工具失败", ex.Message);
            }
        }

        private static string SanitizeFilename(string input)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(input.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Klocman.Extensions;
using Klocman.IO;
using Klocman.Tools;
using Microsoft.Win32;
using UninstallTools;
using UninstallTools.Factory;
using UninstallTools.Factory.InfoAdders;
using UninstallTools.Startup;

namespace BulkCrapUninstaller.Wpf.Services
{
    public sealed class FastScanResult
    {
        public IReadOnlyList<ApplicationUninstallerEntry> Entries { get; init; } = Array.Empty<ApplicationUninstallerEntry>();
        public IReadOnlyCollection<Guid> MsiProducts { get; init; } = Array.Empty<Guid>();
        public long ElapsedMilliseconds { get; init; }
    }

    public sealed class BackgroundEnrichResult
    {
        public IReadOnlyList<ApplicationUninstallerEntry> AddedEntries { get; init; } = Array.Empty<ApplicationUninstallerEntry>();
        public IReadOnlyList<ApplicationUninstallerEntry> AllEntries { get; init; } = Array.Empty<ApplicationUninstallerEntry>();
        public IReadOnlyList<StartupEntryBase> StartupEntries { get; init; } = Array.Empty<StartupEntryBase>();
        public long ElapsedMilliseconds { get; init; }
    }

    public sealed class DeepScanResult
    {
        public IReadOnlyList<ApplicationUninstallerEntry> AddedEntries { get; init; } = Array.Empty<ApplicationUninstallerEntry>();
        public IReadOnlyList<ApplicationUninstallerEntry> AllEntries { get; init; } = Array.Empty<ApplicationUninstallerEntry>();
        public long ElapsedMilliseconds { get; init; }
    }

    public sealed class AppScannerService
    {
        // Lazy so Phase 1 never triggers InfoAdderManager / FastSizeGenerator (es.exe probe)
        private static readonly Lazy<InfoAdderManager> LazyInfoAdder = new(() => new InfoAdderManager());

        private static readonly IMissingInfoAdder[] FastLightAdders =
        {
            new MsiUninstallStringGenerator(),
            new QuietUninstallStringCopier(),
            new PredefinedAppQuietUninstallStringGenerator(),
            new InnoSetupQuietUninstallStringGenerator(),
            new Is64BitGetter()
        };

        /// <summary>
        /// Phase 1: Pure Registry read without exe binary reads or disk crawls for Geek-like startup (&lt; 1s).
        /// Defers binary NSIS detection, MSI enumeration, XmlSerializer cache, es.exe, Store apps, and disk size walks to Phase 2.
        /// </summary>
        public Task<FastScanResult> ScanFastAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                cancellationToken.ThrowIfCancellationRequested();

                var registryResults = ReadRegistryEntriesFast(cancellationToken);

                foreach (var entry in registryResults)
                {
                    foreach (var adder in FastLightAdders)
                    {
                        try
                        {
                            adder.AddMissingInformation(entry);
                        }
                        catch
                        {
                            // Keep partial entry rather than aborting scan
                        }
                    }
                }

                sw.Stop();
                Trace.WriteLine($"[Perf] Phase 1 FastScan finished {registryResults.Count} entries in {sw.ElapsedMilliseconds}ms");

                return new FastScanResult
                {
                    Entries = registryResults,
                    MsiProducts = Array.Empty<Guid>(),
                    ElapsedMilliseconds = sw.ElapsedMilliseconds
                };
            }, cancellationToken);
        }

        private static List<ApplicationUninstallerEntry> ReadRegistryEntriesFast(CancellationToken cancellationToken)
        {
            const string regKey64 = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            const string regKey32 = @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

            var sources = ProcessTools.Is64BitProcess
                ? new[]
                {
                    (Root: Registry.LocalMachine, SubKey: regKey64, Is64Bit: true),
                    (Root: Registry.CurrentUser, SubKey: regKey64, Is64Bit: true),
                    (Root: Registry.LocalMachine, SubKey: regKey32, Is64Bit: false),
                    (Root: Registry.CurrentUser, SubKey: regKey32, Is64Bit: false)
                }
                : new[]
                {
                    (Root: Registry.LocalMachine, SubKey: regKey64, Is64Bit: false),
                    (Root: Registry.CurrentUser, SubKey: regKey64, Is64Bit: false)
                };

            var results = new List<ApplicationUninstallerEntry>(384);

            foreach (var src in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var parent = OpenSubKeySafe(src.Root, src.SubKey);
                if (parent == null)
                    continue;

                string[] subKeyNames;
                try
                {
                    subKeyNames = parent.GetSubKeyNames();
                }
                catch
                {
                    continue;
                }

                foreach (var subName in subKeyNames)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var subKey = OpenSubKeySafe(parent, subName);
                    if (subKey == null)
                        continue;

                    var entry = TryReadRegistryEntryFast(subKey, src.Is64Bit);
                    if (entry != null)
                        results.Add(entry);
                }
            }

            return results;
        }

        private static RegistryKey? OpenSubKeySafe(RegistryKey parent, string name)
        {
            try
            {
                return parent.OpenSubKey(name, writable: false);
            }
            catch
            {
                return null;
            }
        }

        private static ApplicationUninstallerEntry? TryReadRegistryEntryFast(RegistryKey key, bool is64Bit)
        {
            var rawDisplayName = key.GetStringSafe(RegistryFactory.RegistryNameDisplayName);
            var publisher = key.GetStringSafe(RegistryFactory.RegistryNamePublisher);
            var uninstallString = key.GetStringSafe(RegistryFactory.RegistryNameUninstallString);
            if (string.IsNullOrEmpty(uninstallString))
                uninstallString = key.GetStringSafe("UninstallPath");
            var quietUninstallString = key.GetStringSafe(RegistryFactory.RegistryNameQuietUninstallString);
            var isWindowsInstaller = Convert.ToInt32(key.GetValue(RegistryFactory.RegistryNameWindowsInstaller, 0), CultureInfo.InvariantCulture) != 0;

            if (rawDisplayName == null && publisher == null && string.IsNullOrEmpty(uninstallString) &&
                string.IsNullOrEmpty(quietUninstallString) && !isWindowsInstaller)
            {
                return null;
            }

            var keyName = key.GetKeyName();
            var bundleGuid = Guid.Empty;
            var bundleVal = key.GetStringSafe(RegistryFactory.RegistryNameBundleProviderKey);
            if (!string.IsNullOrEmpty(bundleVal) && Guid.TryParse(bundleVal, out var g1))
                bundleGuid = g1;
            else if (Guid.TryParse(keyName, out var g2))
                bundleGuid = g2;

            var kind = DetectKindFast(key, keyName, uninstallString, isWindowsInstaller);

            var estimatedKb = 0L;
            try
            {
                var sizeObj = key.GetValue(RegistryFactory.RegistryNameEstimatedSize);
                if (sizeObj != null)
                    estimatedKb = Math.Max(0L, Convert.ToInt64(sizeObj, CultureInfo.InvariantCulture));
            }
            catch
            {
                estimatedKb = 0L;
            }

            var installDate = DateTime.MinValue;
            var dateStr = key.GetStringSafe(RegistryFactory.RegistryNameInstallDate);
            if (!string.IsNullOrEmpty(dateStr) && dateStr.Length == 8 &&
                DateTime.TryParseExact(dateStr, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                installDate = parsedDate;
            }

            var parentKeyName = key.GetStringSafe(RegistryFactory.RegistryNameParentKeyName);
            var releaseType = key.GetStringSafe("ReleaseType");
            var defaultVal = key.GetStringSafe(null);
            var isUpdate = !string.IsNullOrEmpty(parentKeyName)
                           || (!string.IsNullOrEmpty(releaseType) && releaseType.ContainsAny(new[] { "Update", "Hotfix" }, StringComparison.OrdinalIgnoreCase))
                           || (!string.IsNullOrEmpty(defaultVal) && defaultVal.Length > 6 && defaultVal.StartsWith("KB", StringComparison.Ordinal) && char.IsDigit(defaultVal[2]) && char.IsDigit(defaultVal[^1]));

            var aboutUrl = RegistryFactory.RegistryNamesOfUrlSources
                .Select(key.GetStringSafe)
                .FirstOrDefault(s => !string.IsNullOrEmpty(s) && s.Contains('.'));

            var modifyPath = key.GetStringSafe(RegistryFactory.RegistryNameModifyPath);
            if (string.IsNullOrEmpty(modifyPath))
                modifyPath = key.GetStringSafe("ModifyPath_Hidden");

            var entry = new ApplicationUninstallerEntry
            {
                RegistryPath = key.Name,
                RegistryKeyName = keyName,
                RawDisplayName = rawDisplayName ?? string.Empty,
                DisplayVersion = ApplicationEntryTools.CleanupDisplayVersion(key.GetStringSafe(RegistryFactory.RegistryNameDisplayVersion)),
                Publisher = publisher,
                Comment = key.GetStringSafe(RegistryFactory.RegistryNameComment),
                ParentKeyName = parentKeyName,
                UninstallString = uninstallString,
                QuietUninstallString = quietUninstallString,
                DisplayIcon = key.GetStringSafe(RegistryFactory.RegistryNameDisplayIcon),
                InstallLocation = key.GetStringSafe(RegistryFactory.RegistryNameInstallLocation),
                InstallSource = key.GetStringSafe(RegistryFactory.RegistryNameInstallSource),
                ModifyPath = modifyPath,
                SystemComponent = Convert.ToInt32(key.GetValue(RegistryFactory.RegistryNameSystemComponent, 0), CultureInfo.InvariantCulture) != 0,
                IsProtected = Convert.ToInt32(key.GetValue("NoRemove", 0), CultureInfo.InvariantCulture) != 0,
                InstallDate = installDate,
                EstimatedSize = FileSize.FromKilobytes(estimatedKb),
                AboutUrl = aboutUrl,
                Is64Bit = is64Bit ? MachineType.X64 : MachineType.X86,
                IsUpdate = isUpdate,
                BundleProviderKey = bundleGuid,
                UninstallerKind = kind,
                IsRegistered = true,
                IsValid = true
            };

            return entry;
        }

        private static UninstallerType DetectKindFast(RegistryKey key, string keyName, string? uninstallString, bool isWindowsInstaller)
        {
            if (isWindowsInstaller)
                return UninstallerType.Msiexec;

            try
            {
                if (key.GetValueNames().Any(x => x.Contains("Inno Setup:", StringComparison.Ordinal)))
                    return UninstallerType.InnoSetup;
            }
            catch
            {
            }

            if (keyName.StartsWith("Steam App ", StringComparison.Ordinal))
                return UninstallerType.Steam;

            if (string.IsNullOrEmpty(uninstallString))
                return UninstallerType.Unknown;

            if (ApplicationEntryTools.PathPointsToMsiExec(uninstallString) ||
                uninstallString.ContainsAll(new[] { @"\Package Cache\{", @"}\", ".exe" }, StringComparison.OrdinalIgnoreCase))
                return UninstallerType.Msiexec;

            if (uninstallString.Contains("sdbinst", StringComparison.OrdinalIgnoreCase) &&
                uninstallString.Contains(".sdb", StringComparison.OrdinalIgnoreCase))
                return UninstallerType.SdbInst;

            if (uninstallString.Contains(@"InstallShield Installation Information\{", StringComparison.OrdinalIgnoreCase))
                return UninstallerType.InstallShield;

            if (uninstallString.Contains("powershell.exe", StringComparison.OrdinalIgnoreCase) ||
                uninstallString.Contains(".ps1", StringComparison.OrdinalIgnoreCase))
                return UninstallerType.PowerShell;

            if (uninstallString.Contains("unins0", StringComparison.OrdinalIgnoreCase))
                return UninstallerType.InnoSetup;

            return UninstallerType.Unknown;
        }

        /// <summary>
        /// Phase 2: Background enrichment (MSI validation / InfoCache / Store / Gaming / Sizes / Startups).
        /// </summary>
        public Task<BackgroundEnrichResult> EnrichInBackgroundAsync(
            IReadOnlyList<ApplicationUninstallerEntry> baseEntries,
            IReadOnlyCollection<Guid> msiProducts,
            ModernSettings settings,
            Action<string>? statusCallback = null,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                var merged = new List<ApplicationUninstallerEntry>(baseEntries);
                var miscEntries = new List<ApplicationUninstallerEntry>();
                var existingSet = new HashSet<ApplicationUninstallerEntry>(merged);
                var infoAdder = LazyInfoAdder.Value;

                cancellationToken.ThrowIfCancellationRequested();
                UninstallToolsGlobalConfig.EnableAppInfoCache = true;

                HashSet<Guid> msiSet;
                try
                {
                    msiSet = msiProducts.Count > 0 ? msiProducts.ToHashSet() : MsiTools.MsiEnumProducts().ToHashSet();
                }
                catch
                {
                    msiSet = new HashSet<Guid>();
                }

                // Populate MSI lookups on background thread
                try
                {
                    MsiTools.InitLookups();
                }
                catch
                {
                    // Ignore non-critical MSI lookup errors
                }

                if (settings.BackgroundScanStoreApps)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    statusCallback?.Invoke("正在后台补充 Microsoft Store 应用...");
                    try
                    {
                        var storeFactory = new StoreAppFactory();
                        if (storeFactory.IsEnabled())
                            miscEntries.AddRange(storeFactory.GetUninstallerEntries(_ => { }));
                    }
                    catch
                    {
                        // Helper may be unavailable or disabled
                    }
                }

                if (settings.BackgroundScanGamingAndPackages)
                {
                    statusCallback?.Invoke("正在后台补充游戏平台与包管理器应用...");
                    IIndependantUninstallerFactory[] extraFactories =
                    {
                        new SteamFactory(),
                        new ScoopFactory(),
                        new ChocolateyFactory(),
                        new OculusFactory(),
                        new ScriptFactory(),
                        new PredefinedFactory()
                    };

                    foreach (var factory in extraFactories)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            if (factory.IsEnabled())
                                miscEntries.AddRange(factory.GetUninstallerEntries(_ => { }));
                        }
                        catch
                        {
                            // Continue on non-fatal helper error
                        }
                    }
                }

                if (miscEntries.Count > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ApplicationUninstallerFactory.MergeResults(merged, miscEntries, null);
                }

                cancellationToken.ThrowIfCancellationRequested();

                var msiList = msiSet.ToList();
                var cache = UninstallToolsGlobalConfig.UninstallerFactoryCache;
                if (cache != null)
                {
                    foreach (var entry in merged)
                    {
                        var cached = cache.TryGetCachedItem(entry);
                        if (cached != null)
                            infoAdder.CopyMissingInformation(entry, cached);
                    }
                }

                if (settings.BackgroundCalculateMissingSizes)
                {
                    statusCallback?.Invoke("正在后台计算应用安装体积与详情...");
                    FactoryThreadedHelpers.GenerateMissingInformation(merged, infoAdder, msiList, skipRunLast: false, _ => { });

                    if (cache != null)
                    {
                        foreach (var entry in merged)
                            cache.TryCacheItem(entry);
                        try
                        {
                            cache.Save();
                        }
                        catch
                        {
                            // Ignore cache write errors
                        }
                    }
                }
                else
                {
                    Parallel.ForEach(merged, new ParallelOptions { CancellationToken = cancellationToken }, entry =>
                    {
                        entry.IsValid = FactoryTools.CheckIsValid(entry, msiList);
                    });
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Attach startup items
                statusCallback?.Invoke("正在关联系统启动项...");
                var startups = new List<StartupEntryBase>();
                foreach (var factory in StartupManager.Factories.Values)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        startups.AddRange(factory());
                    }
                    catch
                    {
                        // Continue if an individual startup provider fails
                    }
                }

                try
                {
                    StartupManager.AssignStartupEntries(merged, startups);
                }
                catch
                {
                    // Ignore attachment edge errors
                }

                // Optionally inspect certificates if configured
                if (settings.DeepScanCertificates)
                {
                    Parallel.ForEach(merged, new ParallelOptions { CancellationToken = cancellationToken }, entry =>
                    {
                        try
                        {
                            entry.GetCertificate();
                        }
                        catch
                        {
                            // Ignore signature failures
                        }
                    });
                }

                var added = merged.Where(x => !existingSet.Contains(x)).ToList();
                sw.Stop();
                Trace.WriteLine($"[Perf] Phase 2 BackgroundEnrich finished in {sw.ElapsedMilliseconds}ms (+{added.Count} apps)");

                return new BackgroundEnrichResult
                {
                    AddedEntries = added,
                    AllEntries = merged,
                    StartupEntries = startups,
                    ElapsedMilliseconds = sw.ElapsedMilliseconds
                };
            }, cancellationToken);
        }

        /// <summary>
        /// On-demand Deep Scan: Disk directory scan for portable/orphan apps, Windows Features, Windows Updates, Digital Certificates.
        /// </summary>
        public Task<DeepScanResult> RunDeepScanAsync(
            IReadOnlyList<ApplicationUninstallerEntry> existingEntries,
            IReadOnlyCollection<Guid> msiProducts,
            bool scanDrives = true,
            bool scanWinFeatures = true,
            bool scanWinUpdates = true,
            bool verifyCertificates = true,
            Action<string>? statusCallback = null,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                var merged = new List<ApplicationUninstallerEntry>(existingEntries);
                var existingSet = new HashSet<ApplicationUninstallerEntry>(merged);
                var misc = new List<ApplicationUninstallerEntry>();

                if (scanWinFeatures)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    statusCallback?.Invoke("深度扫描: Windows 可选功能...");
                    try
                    {
                        var wf = new WindowsFeatureFactory();
                        if (wf.IsEnabled())
                            misc.AddRange(wf.GetUninstallerEntries(_ => { }));
                    }
                    catch
                    {
                    }
                }

                if (scanWinUpdates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    statusCallback?.Invoke("深度扫描: Windows 更新记录...");
                    try
                    {
                        var wu = new WindowsUpdateFactory();
                        if (wu.IsEnabled())
                            misc.AddRange(wu.GetUninstallerEntries(_ => { }));
                    }
                    catch
                    {
                    }
                }

                if (misc.Count > 0)
                    ApplicationUninstallerFactory.MergeResults(merged, misc, null);

                if (scanDrives)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    statusCallback?.Invoke("深度扫描: Program Files 与孤立绿色软件...");
                    try
                    {
                        var dirFactory = new DirectoryFactory(merged);
                        var driveResults = dirFactory.GetUninstallerEntries(_ => { });
                        ApplicationUninstallerFactory.MergeResults(merged, driveResults, null);
                    }
                    catch
                    {
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                statusCallback?.Invoke("深度扫描: 补全信息与体积...");
                var msiList = msiProducts.Count > 0 ? msiProducts.ToList() : MsiTools.MsiEnumProducts().ToList();
                FactoryThreadedHelpers.GenerateMissingInformation(merged, LazyInfoAdder.Value, msiList, skipRunLast: false, _ => { });

                if (verifyCertificates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    statusCallback?.Invoke("深度扫描: 校验数字签名证书...");
                    Parallel.ForEach(merged, new ParallelOptions { CancellationToken = cancellationToken }, entry =>
                    {
                        try
                        {
                            entry.GetCertificate();
                        }
                        catch
                        {
                        }
                    });
                }

                var added = merged.Where(x => !existingSet.Contains(x)).ToList();
                sw.Stop();
                Trace.WriteLine($"[Perf] DeepScan finished in {sw.ElapsedMilliseconds}ms (+{added.Count} apps)");

                return new DeepScanResult
                {
                    AddedEntries = added,
                    AllEntries = merged,
                    ElapsedMilliseconds = sw.ElapsedMilliseconds
                };
            }, cancellationToken);
        }
    }
}

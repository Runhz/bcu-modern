# Bulk Crap Uninstaller (BCU) UI 重构任务追踪与验收台账

## 阶段进展
- [x] 回滚放弃的 WinForms 换肤实验代码并保留 6 个 .NET 8 COM 滞后绑定兼容修复（[UninstallTools.csproj](file:///d:/antigravity/bcu-modern/source/UninstallTools/UninstallTools.csproj) 等）
- [x] 新建独立 .NET 8 WPF 前端项目 [BulkCrapUninstaller.Wpf.csproj](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/BulkCrapUninstaller.Wpf.csproj) 与测试项目 [BulkCrapUninstaller.Wpf.Tests.csproj](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf.Tests/BulkCrapUninstaller.Wpf.Tests.csproj)
- [x] 构建 Style B 极简线性工作室风设计系统（[StyleBLight.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Themes/StyleBLight.xaml)、[StyleBDark.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Themes/StyleBDark.xaml)、[Controls.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Themes/Controls.xaml)、[Icons.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Themes/Icons.xaml)、[WpfThemeManager.cs](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Services/WpfThemeManager.cs)）
- [x] 实现两阶段 Geek 级极速扫描引擎（[AppScannerService.cs](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Services/AppScannerService.cs)）：Phase 1 纯内存读取注册表，Phase 2 后台补充 Store/Steam/Package/大小/启动项，支持按需「深度扫描」
- [x] 实现 100% 功能映射主工作台与全套 WPF 对话框（[MainShellView.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/MainShellView.xaml)、[MainWindow.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/MainWindow.xaml)、[UninstallConfirmDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/UninstallConfirmDialog.xaml)、[JunkCleanupDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/JunkCleanupDialog.xaml)、[AppPropertiesDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/AppPropertiesDialog.xaml)、[StartupManagerDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/StartupManagerDialog.xaml)、[SettingsDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/SettingsDialog.xaml)、[AboutDialog.xaml](file:///d:/antigravity/bcu-modern/source/BulkCrapUninstaller.Wpf/Views/AboutDialog.xaml)）
- [x] 更新项目设计与验收文档（[DESIGN.md](file:///d:/antigravity/bcu-modern/DESIGN.md)、[TASKS.md](file:///d:/antigravity/bcu-modern/TASKS.md)）

## 已验证结果
- **Helper + 主程序构建（Release x64 & Debug x64）**：
  - 7 个辅助工具（`StoreAppHelper.exe`、`SteamHelper.exe`、`OculusHelper.exe`、`ScriptHelper.exe`、`WinUpdateHelper.exe`、`UniversalUninstaller.exe`、`UninstallerAutomatizer.exe`）与 `BCUninstaller.exe` 均已 0 错误生成于 `bin/Modern/Release/x64/`，同目录含 `es.exe`、`Licence.txt`、`NOTICE`、`PrivacyPolicy.txt`。
- **WPF 新前端自动化测试（`BulkCrapUninstaller.Wpf.Tests`, Release x64）**：**7/7 通过**
  - `FastRegistryScan_CompletesQuicklyReadOnly`：实测本地 Windows 注册表 **555 条应用记录耗时 176ms**（渲染测试复测 **139ms**，相比初始未优化版 `5816ms` 提速约 33 倍）。
  - `StyleB_LightPalette_MeetsWcagAaContrast` / `StyleB_DarkPalette_MeetsWcagAaContrast`：Light/Dark 主文本、副文本、主操作与危险按钮对比度均达 WCAG AA (>= 4.5:1)。
  - `MainViewModel_FilteringCountsAndColumns_WorkCorrectly`：分类计数、搜索筛选、列显示切换及勾选体积统计通过。
  - `ModernSettings_SaveAndLoad_RoundTrips`：便携 JSON 配置读写往返通过。
  - `BulkUninstallTask_SimulateDryRun_NeverRunsExternalProcess`：Dry-Run (`Simulate = true`) 批量卸载管线通过（未启动任何真实卸载进程）。
  - `RenderMainShellView_LightAndDark_SavesCrispPngSnapshots`：离屏渲染真实扫描结果至 Light/Dark SVG/PNG 截图（`bcu_wpf_light.png`、`bcu_wpf_dark.png`）并通过视觉检查。
- **原版基准安全测试（`BulkCrapUninstallerTests`, 排除远端评分请求 `UninstallerRatingManagerTests`）**：
  - **51/52 通过**，仅 1 项原版在简体中文系统下的固有本地化资源差异断言未通过（`GetApplicationIntegrityText_ReturnsGoodWhenEntryIsRegisteredAndValid` 预期 `"好"` 实际 `"正常"`），未修改其源码逻辑。

## 待人工验证项（需桌面 UAC 与沙盒实机检查）
> 注：因主程序保留 `requireAdministrator` 清单且不越权/不在宿主机执行破坏性测试，以下项目需人工实机确认：
- [ ] 双击运行 `bin/Modern/Release/x64/BCUninstaller.exe` 通过 UAC 后检查真实桌面 DPI（100%/125%/150%）、Windows 标题栏深浅跟随与图标渐进加载流畅度。
- [ ] 在 Windows Sandbox / 测试机中对测试应用验证标准卸载、`静默卸载`、卸载后弹窗扫描残留、`Dry-Run 模拟演练`、启动项启停、以及「更多」菜单导出的真实运行效果。
- [ ] 确认 BCU WPF 体验满意后，再开启第二阶段：**NanaZip**（Style B 重构 + 原创自制图标）。

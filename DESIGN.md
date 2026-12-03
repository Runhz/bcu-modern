# Bulk Crap Uninstaller (BCU) 现代化 UI 重构设计文档

## 1. 架构决策与 Fork 定位
- **定位**：独立衍生版本，不主动追踪上游更新；完整保留 `Licence.txt` (Apache-2.0) 与 `NOTICE` 及 `baseline-upstream` 回滚基线标签。
- **功能范围**：**100% 保留 BCU 原生核心能力与扫描/卸载引擎（不裁剪功能）**，全面升级 UI 交互与启动体验。
- **核心架构演进**：
  - 放弃受限且存在 DPI/绘制/布局历史包袱的 WinForms + ObjectListView 换肤路线；
  - 新建 .NET 8 WPF 现代化桌面前端 `source/BulkCrapUninstaller.Wpf/`（编译产物 `bin/Modern/<Config>/x64/BCUninstaller.exe`）；
  - 直接复用并尊重原始 `UninstallTools`、`KlocTools` 及外部 Helper 工具链（`StoreAppHelper`、`SteamHelper`、`OculusHelper`、`ScriptHelper`、`WinUpdateHelper`、`UniversalUninstaller`、`UninstallerAutomatizer`）。

## 2. 视觉设计系统 · Style B (极简线性工作室风)
- **审美基调**：Linear / Raycast 级紧凑精致工作台，1px 锐利边框、5–8px 真抗锯齿圆角、无冗余渐变与水印、1.5px 单色几何矢量图标。
- **双极性主题与系统跟随 (`Themes/StyleBLight.xaml`, `Themes/StyleBDark.xaml`, `Services/WpfThemeManager.cs`)**：
  - 默认跟随 Windows `AppsUseLightTheme` (`System`)，支持实时监听系统切换及顶部一键切换 `跟随系统 / 浅色 / 深色`。
  - 通过 Win11 DWM API (`DWMWA_USE_IMMERSIVE_DARK_MODE`, `DWMWA_WINDOW_CORNER_PREFERENCE`, `DWMWA_CAPTION_COLOR`, `DWMWA_BORDER_COLOR`) 同步原生标题栏与窗口圆角边框。
  - **Light 调色板**：Frame `#FAFAFA`、Surface `#FFFFFF`、Selected `#ECEEFB`、Border `#E4E4E7`、TextPrimary `#18181B`、TextMuted `#71717A`、Accent `#18181B` (fg `#FFFFFF`)、FocusAccent `#5E6AD2`、Danger `#DC2626`。
  - **Dark 调色板**：Frame `#0D0E11`、Surface `#14151A`、Selected `#23263B`、Border `#262830`、TextPrimary `#F4F4F5`、TextMuted `#9396A5`、Accent `#5E6AD2` (fg `#FFFFFF`, WCAG AA >= 4.5:1)、Danger `#DC2626` (fg `#FFFFFF`) / Text `#F87171`。

## 3. Geek 级两阶段极速启动架构 (`Services/AppScannerService.cs`)
针对原版冷启动慢的根因（同步遍历目录、`AppExecutablesSearcher`、`FastSizeGenerator` 探测 `es.exe`、`UninstallerTypeAdder` 全盘二进制扫描 `.exe` 判断 NSIS 等），拆分为两阶段异步引擎：
1. **Phase 1 · 极速首屏注册表扫描 (`ScanFastAsync`)**：
   - 纯内存读取 64/32 位 `Uninstall` 注册表项并执行轻量字符串解析（不触发全盘遍历、`es.exe` 或 EXE 二进制扫描），实测约 **139–176ms** 完成全量列表渲染。
2. **Phase 2 · 后台非阻塞补充 (`EnrichInBackgroundAsync`)**：
   - 后台异步提取矢量/软件图标；
   - 并发补充 Microsoft Store / Steam / Scoop / Chocolatey / Oculus 等来源，并与 `InfoCache.xml` 及精确文件夹体积计算 (`FastSizeGenerator`)、`StartupManager` 启动项关联，自动合并更新到实时视图。
3. **按需深度扫描 (`RunDeepScanAsync`)**：
   - 顶部提供 `深度扫描` 按钮，按需触发绿色软件目录扫描 (`DirectoryFactory`)、Windows 可选功能、Windows 更新及数字签名证书校验 (`CertificateGetter`)。

## 4. 界面布局与 100% 功能映射
- **左侧极简分类栏**：应用分类（所有应用 / 桌面程序 / 商店应用 / 大体积 / 近期安装 / 异常与受保护）+ 3 个轻量级显示过滤开关（系统组件 / 系统更新 / 受保护项）+ 底部占用摘要与「启动项管理」快捷入口。移除原版冗杂复选框墙、字母零碎分组（可从更多菜单按需开启）、左下角水印与底部 Treemap 色块图。
- **顶部操作栏**：即时搜索框 (`Ctrl+F`)、高频操作胶囊按钮（卸载 / 静默卸载 / 扫描残留 / 深度扫描 / 刷新）+ 右侧「列设置」弹窗、主题切换与「更多 ⋯」全功能菜单（全选/反选、手工强力卸载 `UniversalUninstaller`、按目录卸载、导出 CSV/XML/JSON/`.bat`/`.ps1`、系统还原点、磁盘清理、Windows 功能、控制面板、偏好设置与关于）。
- **核心列表 (`DataGrid`)**：默认仅显示 **5 个高可读核心列**（勾选、应用程序与发布商、版本、安装日期、占用大小、属性标签徽章），零表头/内容截断；11 个高级专业列可通过「列设置」随时展开。
- **独立 WPF 对话框**：`UninstallConfirmDialog`（含 Dry-Run 模拟演练开关、还原点、静默优先、实时任务进度、卸载后立即扫残留）、`JunkCleanupDialog`（可信度分组与删除前自动备份）、`AppPropertiesDialog`（全属性与备注编辑）、`StartupManagerDialog`、`SettingsDialog`、`AboutDialog`。

## 5. 环境与构建命令
- 运行/构建需使用本地免安装 .NET 8 SDK (`d:\antigravity\.dotnet-sdk\dotnet.exe`)：
```powershell
$env:DOTNET_ROOT = 'd:\antigravity\.dotnet-sdk'
d:\antigravity\.dotnet-sdk\dotnet.exe build d:\antigravity\bcu-modern\source\BulkCrapUninstaller.Wpf\BulkCrapUninstaller.Wpf.csproj -c Release -p:Platform=x64
d:\antigravity\.dotnet-sdk\dotnet.exe test d:\antigravity\bcu-modern\source\BulkCrapUninstaller.Wpf.Tests\BulkCrapUninstaller.Wpf.Tests.csproj -c Release -p:Platform=x64
```
- 构建前还保留了面向原生 .NET 8 SDK 兼容的 6 个滞后绑定 COM 修复文件（移除 VS COMReference 依赖）。

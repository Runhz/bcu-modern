using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;
using BulkCrapUninstaller.Wpf.Views;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BulkCrapUninstaller.Wpf.Tests
{
    [TestClass]
    public sealed class VisualRenderSnapshotTests
    {
        private static readonly string OutputDir =
            Environment.GetEnvironmentVariable("SNAPSHOT_OUT_DIR")
            ?? Path.Combine(Path.GetTempPath(), "BCUModernSnapshots");

        [TestMethod]
        public void RenderMainShellView_LightAndDark_SavesCrispPngSnapshots()
        {
            Exception? staException = null;
            var thread = new Thread(() =>
            {
                try
                {
                    RenderBothThemesOnSta();
                }
                catch (Exception ex)
                {
                    staException = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (staException != null)
                throw new AggregateException("STA visual snapshot rendering failed", staException);

            var lightPath = Path.Combine(OutputDir, "bcu_wpf_light.png");
            var darkPath = Path.Combine(OutputDir, "bcu_wpf_dark.png");
            Assert.IsTrue(File.Exists(lightPath) && new FileInfo(lightPath).Length > 10_000, "Light PNG missing or too small");
            Assert.IsTrue(File.Exists(darkPath) && new FileInfo(darkPath).Length > 10_000, "Dark PNG missing or too small");
        }

        private static void RenderBothThemesOnSta()
        {
            Directory.CreateDirectory(OutputDir);

            EnsureApplicationResources();

            var scanner = new AppScannerService();
            var fast = scanner.ScanFastAsync().GetAwaiter().GetResult();

            var settings = new ModernSettings
            {
                ThemeMode = ThemeModePreference.Light
            };

            var vm = new MainViewModel(scanner, settings, new HeadlessTestUIService());
            vm.LoadEntries(fast.Entries, fast.ElapsedMilliseconds, extractIconsAsync: false);

            // Populate icons for top 24 visible entries synchronously for crisp snapshot
            foreach (var row in vm.FilteredView.Cast<AppEntryViewModel>().Take(24))
            {
                row.Icon = IconConverter.GetOrExtractIcon(row.Entry);
            }

            // Realistic selection & footer state (check first 2 items if present)
            var topRows = vm.FilteredView.Cast<AppEntryViewModel>().Take(2).ToList();
            foreach (var r in topRows)
                r.IsChecked = true;
            if (topRows.Count > 0)
                vm.SelectedRow = topRows[0];

            // Render Light Mode
            WpfThemeManager.SetThemeMode(ThemeModePreference.Light);
            vm.NotifyThemeChanged();
            RenderShellToPng(vm, Path.Combine(OutputDir, "bcu_wpf_light.png"));

            // Render Dark Mode
            WpfThemeManager.SetThemeMode(ThemeModePreference.Dark);
            vm.NotifyThemeChanged();
            RenderShellToPng(vm, Path.Combine(OutputDir, "bcu_wpf_dark.png"));
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current == null)
            {
                _ = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
            }

            var merged = Application.Current!.Resources.MergedDictionaries;
            merged.Clear();
            merged.Add(new ResourceDictionary { Source = new Uri("/BCUninstaller;component/Themes/StyleBLight.xaml", UriKind.RelativeOrAbsolute) });
            merged.Add(new ResourceDictionary { Source = new Uri("/BCUninstaller;component/Themes/Icons.xaml", UriKind.RelativeOrAbsolute) });
            merged.Add(new ResourceDictionary { Source = new Uri("/BCUninstaller;component/Themes/Controls.xaml", UriKind.RelativeOrAbsolute) });
        }

        private static void RenderShellToPng(MainViewModel vm, string outputPath)
        {
            const int width = 1360;
            const int height = 840;

            var view = new MainShellView
            {
                DataContext = vm,
                Width = width,
                Height = height
            };

            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();

            // Flush Dispatcher priority Loaded/Render callbacks so DataGrid rows materialize completely
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            view.UpdateLayout();

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(view);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            encoder.Save(fs);
        }
    }
}

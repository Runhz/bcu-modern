using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UninstallTools;

namespace BulkCrapUninstaller.Wpf.Services
{
    public static class IconConverter
    {
        private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

        public static ImageSource? ToFrozenBitmapSource(Icon? icon)
        {
            if (icon == null)
                return null;

            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(32, 32));
                source.Freeze();
                return source;
            }
            catch
            {
                return null;
            }
        }

        public static ImageSource? GetOrExtractIcon(ApplicationUninstallerEntry entry)
        {
            if (entry == null)
                return null;

            var existingIcon = entry.GetIcon();
            if (existingIcon != null)
            {
                var key = entry.GetCacheId() ?? entry.DisplayIcon ?? entry.UninstallerFullFilename;
                if (!string.IsNullOrEmpty(key) && Cache.TryGetValue(key, out var cached))
                    return cached;

                var converted = ToFrozenBitmapSource(existingIcon);
                if (!string.IsNullOrEmpty(key) && converted != null)
                    Cache.TryAdd(key, converted);
                return converted;
            }

            string? candidate = null;
            if (!string.IsNullOrEmpty(entry.DisplayIcon) && File.Exists(entry.DisplayIcon))
                candidate = entry.DisplayIcon;
            else if (!string.IsNullOrEmpty(entry.UninstallerFullFilename) &&
                     !entry.UninstallerFullFilename.EndsWith("msiexec.exe", StringComparison.OrdinalIgnoreCase) &&
                     !entry.UninstallerFullFilename.EndsWith("UniversalUninstaller.exe", StringComparison.OrdinalIgnoreCase) &&
                     File.Exists(entry.UninstallerFullFilename))
                candidate = entry.UninstallerFullFilename;

            if (string.IsNullOrEmpty(candidate))
                return null;

            return Cache.GetOrAdd(candidate, path =>
            {
                try
                {
                    using var extracted = UninstallToolsGlobalConfig.TryExtractAssociatedIcon(path);
                    return ToFrozenBitmapSource(extracted);
                }
                catch
                {
                    return null;
                }
            });
        }
    }
}

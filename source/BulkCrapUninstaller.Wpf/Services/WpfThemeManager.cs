using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace BulkCrapUninstaller.Wpf.Services
{
    public static class WpfThemeManager
    {
        private const string PersonalizeSubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AppsUseLightThemeValue = "AppsUseLightTheme";

        private static readonly Uri LightThemeUri = new("/BCUninstaller;component/Themes/StyleBLight.xaml", UriKind.RelativeOrAbsolute);
        private static readonly Uri DarkThemeUri = new("/BCUninstaller;component/Themes/StyleBDark.xaml", UriKind.RelativeOrAbsolute);

        private static bool _listeningToSystemEvents;
        private static ThemeModePreference _currentPreference = ThemeModePreference.System;
        private static readonly HashSet<Window> TrackedWindows = new();

        public static bool IsDarkActive { get; private set; }
        public static ThemeModePreference CurrentPreference => _currentPreference;

        public static event EventHandler<bool>? ThemeChanged;

        public static void Initialize(ThemeModePreference preference)
        {
            _currentPreference = preference;
            EnsureSystemListener();
            ApplyTheme(ResolveIsDark(preference));
        }

        public static void SetThemeMode(ThemeModePreference preference)
        {
            _currentPreference = preference;
            EnsureSystemListener();
            ApplyTheme(ResolveIsDark(preference));
        }

        public static ThemeModePreference CycleThemeMode()
        {
            var next = _currentPreference switch
            {
                ThemeModePreference.System => ThemeModePreference.Light,
                ThemeModePreference.Light => ThemeModePreference.Dark,
                _ => ThemeModePreference.System
            };
            SetThemeMode(next);
            return next;
        }

        public static string GetThemeDisplayLabel(ThemeModePreference preference) => preference switch
        {
            ThemeModePreference.Light => "浅色",
            ThemeModePreference.Dark => "深色",
            _ => "跟随系统"
        };

        public static bool IsWindowsDarkMode()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizeSubKey);
                var val = key?.GetValue(AppsUseLightThemeValue);
                if (val is int intVal)
                    return intVal == 0;
            }
            catch
            {
                // Default to light if registry read fails
            }

            return false;
        }

        public static bool ResolveIsDark(ThemeModePreference preference) => preference switch
        {
            ThemeModePreference.Dark => true,
            ThemeModePreference.Light => false,
            _ => IsWindowsDarkMode()
        };

        public static void AttachWindow(Window window)
        {
            if (window == null)
                return;

            TrackedWindows.Add(window);
            window.Closed += (_, _) => TrackedWindows.Remove(window);

            if (window.IsLoaded)
            {
                ApplyWindowChrome(window, IsDarkActive);
            }
            else
            {
                window.SourceInitialized += (_, _) => ApplyWindowChrome(window, IsDarkActive);
            }
        }

        /// <summary>
        /// Swap Light/Dark ResourceDictionary in any ResourceDictionary (Application.Resources or FrameworkElement.Resources).
        /// </summary>
        public static void ApplyToResourceDictionary(ResourceDictionary target, bool isDark)
        {
            var dictionaries = target.MergedDictionaries;
            var desiredUri = isDark ? DarkThemeUri : LightThemeUri;

            var existingIndex = -1;
            for (var i = 0; i < dictionaries.Count; i++)
            {
                var src = dictionaries[i].Source?.OriginalString;
                if (!string.IsNullOrEmpty(src) &&
                    (src.Contains("StyleBLight.xaml", StringComparison.OrdinalIgnoreCase) ||
                     src.Contains("StyleBDark.xaml", StringComparison.OrdinalIgnoreCase)))
                {
                    existingIndex = i;
                    break;
                }
            }

            var newDict = new ResourceDictionary { Source = desiredUri };
            if (existingIndex >= 0)
            {
                dictionaries[existingIndex] = newDict;
            }
            else
            {
                dictionaries.Insert(0, newDict);
            }
        }

        private static void ApplyTheme(bool isDark)
        {
            IsDarkActive = isDark;

            if (Application.Current?.Resources != null)
            {
                ApplyToResourceDictionary(Application.Current.Resources, isDark);
            }

            foreach (var window in TrackedWindows)
            {
                ApplyWindowChrome(window, isDark);
            }

            ThemeChanged?.Invoke(null, isDark);
        }

        private static void EnsureSystemListener()
        {
            if (_listeningToSystemEvents)
                return;

            _listeningToSystemEvents = true;
            SystemEvents.UserPreferenceChanged += (_, args) =>
            {
                if (args.Category != UserPreferenceCategory.General || _currentPreference != ThemeModePreference.System)
                    return;

                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher == null)
                    return;

                dispatcher.BeginInvoke(() => ApplyTheme(IsWindowsDarkMode()));
            };
        }

        private static void ApplyWindowChrome(Window window, bool isDark)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            var palette = StyleBThemeTokens.GetPalette(isDark);
            var darkVal = isDark ? 1 : 0;
            TryDwmSetAttribute(hwnd, DwmWindowAttribute.UseImmersiveDarkMode, ref darkVal);

            var cornerPref = (int)DwmWindowCornerPreference.Round;
            TryDwmSetAttribute(hwnd, DwmWindowAttribute.WindowCornerPreference, ref cornerPref);

            var captionColor = StyleBThemeTokens.ToColorRef(palette.Frame);
            TryDwmSetAttribute(hwnd, DwmWindowAttribute.CaptionColor, ref captionColor);

            var borderColor = StyleBThemeTokens.ToColorRef(palette.Border);
            TryDwmSetAttribute(hwnd, DwmWindowAttribute.BorderColor, ref borderColor);
        }

        private static void TryDwmSetAttribute(IntPtr hwnd, DwmWindowAttribute attribute, ref int value)
        {
            try
            {
                _ = DwmSetWindowAttribute(hwnd, (int)attribute, ref value, sizeof(int));
            }
            catch
            {
                // Silently ignore on older Windows builds that lack DWM attribute support
            }
        }

        private enum DwmWindowAttribute
        {
            UseImmersiveDarkMode = 20,
            WindowCornerPreference = 33,
            BorderColor = 34,
            CaptionColor = 35
        }

        private enum DwmWindowCornerPreference
        {
            Round = 2
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }
}

using BulkCrapUninstaller.Wpf.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BulkCrapUninstaller.Wpf.Tests
{
    [TestClass]
    public sealed class ThemeContrastTests
    {
        [TestMethod]
        public void StyleB_LightPalette_MeetsWcagAaContrast()
        {
            var p = StyleBThemeTokens.Light;
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Surface) >= 4.5, "Light TextPrimary/Surface");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Frame) >= 4.5, "Light TextPrimary/Frame");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Selected) >= 4.5, "Light TextPrimary/Selected");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextMuted, p.Surface) >= 4.5, "Light TextMuted/Surface");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.AccentFg, p.Accent) >= 4.5, "Light AccentFg/Accent");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.DangerFg, p.Danger) >= 4.5, "Light DangerFg/Danger");
        }

        [TestMethod]
        public void StyleB_DarkPalette_MeetsWcagAaContrast()
        {
            var p = StyleBThemeTokens.Dark;
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Surface) >= 4.5, "Dark TextPrimary/Surface");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Frame) >= 4.5, "Dark TextPrimary/Frame");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextPrimary, p.Selected) >= 4.5, "Dark TextPrimary/Selected");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.TextMuted, p.Surface) >= 4.5, "Dark TextMuted/Surface");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.AccentFg, p.Accent) >= 4.5, "Dark AccentFg/Accent");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.DangerFg, p.Danger) >= 4.5, "Dark DangerFg/Danger");
            Assert.IsTrue(StyleBThemeTokens.ComputeContrastRatio(p.DangerText, p.Surface) >= 4.5, "Dark DangerText/Surface");
        }
    }
}

using System;
using System.IO;
using System.Windows;
using BulkCrapUninstaller.Wpf.Services;

namespace BulkCrapUninstaller.Wpf.Views
{
    public partial class AboutDialog : Window
    {
        public AboutDialog()
        {
            InitializeComponent();
            WpfThemeManager.AttachWindow(this);
        }

        private void OpenLicence_Click(object sender, RoutedEventArgs e)
        {
            OpenLocalDoc("Licence.txt");
        }

        private void OpenNotice_Click(object sender, RoutedEventArgs e)
        {
            OpenLocalDoc("NOTICE");
        }

        private static void OpenLocalDoc(string name)
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            if (File.Exists(path))
                AppActionsService.OpenUrlSafely(path);
        }
    }
}

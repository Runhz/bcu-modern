using System.Windows;
using BulkCrapUninstaller.Wpf.Services;

namespace BulkCrapUninstaller.Wpf.Views
{
    public partial class TextInputDialog : Window
    {
        public TextInputDialog(string title, string label, string initialValue)
        {
            InitializeComponent();
            Title = title;
            PromptLabel.Text = label;
            InputBox.Text = initialValue;
            WpfThemeManager.AttachWindow(this);
            Loaded += (_, _) =>
            {
                InputBox.Focus();
                InputBox.SelectAll();
            };
        }

        public string ResultText => InputBox.Text;

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}

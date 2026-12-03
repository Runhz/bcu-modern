using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BulkCrapUninstaller.Wpf.Services;
using BulkCrapUninstaller.Wpf.ViewModels;

namespace BulkCrapUninstaller.Wpf.Views
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private bool _scanStarted;

        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = _viewModel;
            WpfThemeManager.AttachWindow(this);
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_scanStarted)
                return;
            _scanStarted = true;
            await _viewModel.StartInitialScanAsync();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ShellView.FocusSearchBox();
                e.Handled = true;
            }
            else if (e.Key == Key.F5)
            {
                if (_viewModel.RefreshFastCommand.CanExecute(null))
                {
                    _viewModel.RefreshFastCommand.Execute(null);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Delete && Keyboard.FocusedElement is not TextBox)
            {
                if (_viewModel.UninstallSelectedCommand.CanExecute(null))
                {
                    _viewModel.UninstallSelectedCommand.Execute(null);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter && Keyboard.FocusedElement is not TextBox && Keyboard.FocusedElement is not Button)
            {
                if (_viewModel.OpenPropertiesCommand.CanExecute(null))
                {
                    _viewModel.OpenPropertiesCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }
    }
}

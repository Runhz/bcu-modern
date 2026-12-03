using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BulkCrapUninstaller.Wpf.ViewModels;

namespace BulkCrapUninstaller.Wpf.Views
{
    public partial class MainShellView : UserControl
    {
        public MainShellView()
        {
            InitializeComponent();
        }

        public void FocusSearchBox()
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        private void ColumnsButton_Click(object sender, RoutedEventArgs e)
        {
            ColumnsPopup.IsOpen = !ColumnsPopup.IsOpen;
        }

        private void MoreMenuButton_Click(object sender, RoutedEventArgs e)
        {
            if (MoreMenuButton.ContextMenu != null)
            {
                MoreMenuButton.ContextMenu.PlacementTarget = MoreMenuButton;
                MoreMenuButton.ContextMenu.IsOpen = true;
            }
        }

        private void SelectAllCheckBox_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not MainViewModel vm)
                return;

            if (SelectAllCheckBox.IsChecked == true)
                vm.SelectAllVisibleCommand.Execute(null);
            else
                vm.ClearSelectionCommand.Execute(null);
        }

        private void AppsDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainViewModel vm && vm.OpenPropertiesCommand.CanExecute(null))
            {
                // Ignore double clicks directly on CheckBox column
                if (e.OriginalSource is DependencyObject dep && FindParentCheckBox(dep) != null)
                    return;

                vm.OpenPropertiesCommand.Execute(null);
            }
        }

        private static CheckBox? FindParentCheckBox(DependencyObject current)
        {
            var cur = current;
            while (cur != null)
            {
                if (cur is CheckBox cb)
                    return cb;
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur);
            }
            return null;
        }
    }
}

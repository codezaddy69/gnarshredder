using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.ViewModels.Options;

namespace GnarShredder.Views.Options;

public partial class ModelsTabView : System.Windows.Controls.UserControl
{
    public ModelsTabView()
    {
        InitializeComponent();
    }

    private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is DataGridRow row && row.DataContext is ModelInfo model)
        {
            if (DataContext is ModelsTabViewModel vm)
            {
                vm.SelectModelCommand.Execute(model);
            }
        }
    }

    private void FreeFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.ComboBox combo && combo.SelectedItem is System.Windows.Controls.ComboBoxItem item)
        {
            if (DataContext is ModelsTabViewModel vm)
            {
                vm.FreeFilter = item.Tag as bool?;
            }
        }
    }
}
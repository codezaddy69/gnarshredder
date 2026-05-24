using System.Windows;
using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;

namespace GnarShredder.Views.Tools;

public partial class ToolsView : UserControl
{
    public ToolsView()
    {
        InitializeComponent();
        Loaded += ToolsView_Loaded;
    }

    private void ToolsView_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.MainViewModel mainVm)
        {
            DataContext = mainVm.ToolsViewModel;
        }
    }
}

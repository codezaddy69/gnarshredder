using System.Windows;
using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using GnarShredder.ViewModels;

namespace GnarShredder.Views
{
    public partial class ProjectView : UserControl
    {
        public ProjectView()
        {
            InitializeComponent();
            Loaded += ProjectView_Loaded;
            DataContextChanged += ProjectView_DataContextChanged;
        }

        private void ProjectView_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext == null)
            {
                var mainVM = Window.GetWindow(this)?.DataContext as MainViewModel;
                if (mainVM?.ProjectViewModel != null)
                {
                    DataContext = mainVM.ProjectViewModel;
                }
            }
        }

        private void ProjectView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is MainViewModel mainVM && mainVM.ProjectViewModel != null)
            {
                DataContext = mainVM.ProjectViewModel;
            }
        }

        private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
#pragma warning disable CS8602 // Dereference of a possibly null reference.
            var item = e.NewValue as dynamic;
            if (item != null && item.IsDirectory == false)
            {
                (DataContext as ProjectViewModel)?.OpenFileCommand.Execute(item);
            }
#pragma warning restore CS8602
        }
    }
}
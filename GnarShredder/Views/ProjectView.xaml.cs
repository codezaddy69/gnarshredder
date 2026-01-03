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
            System.Console.WriteLine($"[DEBUG] ProjectView loaded, DataContext type: {DataContext?.GetType().Name}, FileTree count: {(DataContext as ProjectViewModel)?.FileTree.Count ?? -1}");
            if (DataContext == null)
            {
                var mainVM = Window.GetWindow(this)?.DataContext as MainViewModel;
                if (mainVM?.ProjectViewModel != null)
                {
                    DataContext = mainVM.ProjectViewModel;
                    System.Console.WriteLine($"[DEBUG] DataContext set via fallback in Loaded, FileTree count: {(DataContext as ProjectViewModel)?.FileTree.Count ?? -1}");
                }
            }
        }

        private void ProjectView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            System.Console.WriteLine($"[DEBUG] ProjectView DataContext changed from {e.OldValue?.GetType().Name} to {e.NewValue?.GetType().Name}");
            if (e.NewValue is MainViewModel mainVM && mainVM.ProjectViewModel != null)
            {
                System.Console.WriteLine("[DEBUG] Setting DataContext to ProjectViewModel");
                DataContext = mainVM.ProjectViewModel;
            }
            System.Console.WriteLine($"[DEBUG] ProjectView DataContext is now type: {DataContext?.GetType().Name}, FileTree count: {(DataContext as ProjectViewModel)?.FileTree.Count ?? -1}");
        }

        private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
#pragma warning disable CS8602 // Dereference of a possibly null reference.
            System.Console.WriteLine($"[DEBUG] TreeView_SelectedItemChanged fired, NewValue: {e.NewValue}");
            var item = e.NewValue as dynamic;
            if (item != null && item.IsDirectory == false)
            {
                System.Console.WriteLine($"[DEBUG] Executing OpenFileCommand for {item.Name}");
                (DataContext as ProjectViewModel)?.OpenFileCommand.Execute(item);
            }
            else
            {
                System.Console.WriteLine("[DEBUG] OpenFileCommand not executed: item null or directory");
            }
#pragma warning restore CS8602
        }
    }
}
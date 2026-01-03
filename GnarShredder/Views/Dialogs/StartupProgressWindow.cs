using System.Windows;

namespace GnarShredder.Views.Dialogs
{
    public partial class StartupProgressWindow : Window
    {
        public StartupProgressWindow()
        {
            InitializeComponent();
            Title = "Starting GnarShredder...";
            Width = 400;
            Height = 150;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
        }

        private void InitializeComponent()
        {
            // Simple progress UI
            var grid = new System.Windows.Controls.Grid();
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });

            var text = new System.Windows.Controls.TextBlock
            {
                Text = "Initializing GnarShredder...",
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(10)
            };
            System.Windows.Controls.Grid.SetRow(text, 0);

            var progress = new System.Windows.Controls.ProgressBar
            {
                IsIndeterminate = true,
                Height = 20,
                Margin = new Thickness(10)
            };
            System.Windows.Controls.Grid.SetRow(progress, 1);

            grid.Children.Add(text);
            grid.Children.Add(progress);
            Content = grid;
        }
    }
}
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GnarShredder.ViewModels.ImageGen;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace GnarShredder.Views.ImageGen;

public partial class ImageGenView : UserControl
{
    private System.Windows.Point _dragStart;
    private bool _isDragging;
    private double _dragStartHOffset;
    private double _dragStartVOffset;

    public ImageGenView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Style Setter DataContext="{Binding ImageGenViewModel}" doesn't always resolve
        if (DataContext == null)
        {
            // Walk up visual tree to find MainWindow -> grab its MainViewModel -> use ImageGenViewModel
            var dp = Parent;
            while (dp != null)
            {
                if (dp is System.Windows.FrameworkElement fe && fe.DataContext is ViewModels.MainViewModel vm)
                {
                    DataContext = vm.ImageGenViewModel;
                    break;
                }
                dp = System.Windows.Media.VisualTreeHelper.GetParent(dp);
            }
        }

        if (DataContext is ImageGenViewModel vm2 && !vm2.IsGenerating)
        {
            vm2.EnsureOverlayHidden();
        }
    }

    private void PromptTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            if (DataContext is ImageGenViewModel vm && vm.GenerateCommand.CanExecute(null))
            {
                vm.GenerateCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private void ImageScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (DataContext is not ImageGenViewModel vm) return;

        vm.ZoomLevel += e.Delta > 0 ? 0.25 : -0.25;
        e.Handled = true;
    }

    private void ImageScrollViewer_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _isDragging = true;
        _dragStart = e.GetPosition(ImageScrollViewer);
        _dragStartHOffset = ImageScrollViewer.HorizontalOffset;
        _dragStartVOffset = ImageScrollViewer.VerticalOffset;
        ImageScrollViewer.Cursor = System.Windows.Input.Cursors.SizeAll;
        ImageScrollViewer.CaptureMouse();
        e.Handled = true;
    }

    private void ImageScrollViewer_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        var current = e.GetPosition(ImageScrollViewer);
        var dx = _dragStart.X - current.X;
        var dy = _dragStart.Y - current.Y;
        ImageScrollViewer.ScrollToHorizontalOffset(_dragStartHOffset + dx);
        ImageScrollViewer.ScrollToVerticalOffset(_dragStartVOffset + dy);
    }

    private void ImageScrollViewer_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _isDragging = false;
        ImageScrollViewer.Cursor = System.Windows.Input.Cursors.Hand;
        ImageScrollViewer.ReleaseMouseCapture();
    }
}

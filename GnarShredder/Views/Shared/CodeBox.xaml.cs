using System.Windows;
using System.Windows.Controls;

namespace GnarShredder.Views.Shared;

public partial class CodeBox : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty FilePathProperty =
        DependencyProperty.Register(nameof(FilePath), typeof(string), typeof(CodeBox), new PropertyMetadata(string.Empty));

    public static new readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(nameof(Content), typeof(string), typeof(CodeBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty MaxLinesProperty =
        DependencyProperty.Register(nameof(MaxLines), typeof(int), typeof(CodeBox), new PropertyMetadata(10));

    public string FilePath
    {
        get => (string)GetValue(FilePathProperty);
        set => SetValue(FilePathProperty, value);
    }

    public new string Content
    {
        get => (string)GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public int MaxLines
    {
        get => (int)GetValue(MaxLinesProperty);
        set => SetValue(MaxLinesProperty, value);
    }

    public CodeBox()
    {
        InitializeComponent();
    }
}

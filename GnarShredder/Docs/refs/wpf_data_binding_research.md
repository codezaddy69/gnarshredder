## WPF Data Binding Research

### Query: data binding not updating UI elements when property changes

From Context7 /dotnet/wpf library:

#### WPF Two-Way TextBox Binding with PropertyChanged
Binds a TextBox to a 'Category' property using TwoWay mode and updates the source immediately when the property changes. This ensures real-time synchronization between the UI and the data model. It uses the 'PropertyChanged' UpdateSourceTrigger.

```xaml
<TextBox Text="{Binding Category, UpdateSourceTrigger=PropertyChanged}"
         Margin="0,0,0,10"/>
```

#### WPF C# ViewModel with Data Binding
Implements the data context for the WPF window, enabling data binding. It defines properties for user input, implements INotifyPropertyChanged to notify the UI of changes, and includes event handlers for button clicks. Basic validation and message boxes are used for user feedback.

```csharp
using System.ComponentModel;
using System.Windows;

namespace MyWpfApp
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private string _firstName;
        private string _lastName;
        private string _email;
        private bool _isSubscribed;

        public string FirstName
        {
            get => _firstName;
            set { _firstName = value; OnPropertyChanged(nameof(FirstName)); }
        }

        // ... other properties with OnPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this; // Enable data binding to this instance
        }
    }
}
```

#### WPF Binding with DataErrorValidationRule for TextBoxes
This XAML demonstrates how to bind a TextBox's Text property to a ViewModel property ('Email') in WPF. It utilizes 'UpdateSourceTrigger=PropertyChanged' for real-time updates and includes a 'DataErrorValidationRule' to enforce validation rules defined in the ViewModel. This setup provides immediate visual feedback for input errors.

```xaml
<TextBox.Text>
    <Binding Path="Email" UpdateSourceTrigger="PropertyChanged">
        <Binding.ValidationRules>
            <DataErrorValidationRule/>
        </Binding.ValidationRules>
    </Binding>
</TextBox.Text>
```

#### WPF XAML UI Definition
Defines the structure and appearance of a WPF window using XAML. It includes window properties, styles for UI elements, layout definitions using Grid and StackPanel, and elements like TextBlock, Label, TextBox, and Button. Data binding is configured for input fields.

```xml
<TextBox Name="FirstNameTextBox"
         Text="{Binding FirstName, UpdateSourceTrigger=PropertyChanged}"
         Margin="0,0,0,10"/>
```

#### WPF MainWindow UI Definition in XAML
This XAML code defines the main window of a WPF application using the MVVM pattern. It sets up the DataContext to a ProductViewModel and includes UI elements like a TextBox for searching, a DataGrid for displaying a list of products, and a details panel for editing selected product information. It demonstrates various data binding techniques, including one-way, two-way, and update source triggers.

```xml
<TextBox Grid.Row="0" Grid.Column="0"
         Text="{Binding SearchText, UpdateSourceTrigger=PropertyChanged}"
         Margin="0,0,0,10"
         VerticalContentAlignment="Center"
         Height="30">
```

### Key Insights
- Use `UpdateSourceTrigger=PropertyChanged` for immediate updates
- Implement `INotifyPropertyChanged` with `OnPropertyChanged(nameof(Property))`
- Nested bindings like `Config.Property` work if the nested object notifies
- For complex cases, explicit `Mode=TwoWay` may be needed</content>
<parameter name="filePath">Docs/refs/wpf_data_binding_research.md
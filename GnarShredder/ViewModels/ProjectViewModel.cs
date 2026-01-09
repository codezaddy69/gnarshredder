using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GnarShredder.ViewModels.Shared;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Document;

namespace GnarShredder.ViewModels
{
    public class ProjectViewModel : ViewModelBase
    {
        private readonly Models.Core.AppConfig _config;
        private string _selectedPath = string.Empty;
        private TextDocument _textDocument;
        private bool _isFileLoading;

        public ObservableCollection<FileSystemItem> FileTree { get; } = new();
        public ObservableCollection<FileSystemItem> FolderContents { get; } = new();

        public string SelectedPath
        {
            get => _selectedPath;
            set
            {
                System.Console.WriteLine($"[DEBUG] SelectedPath changing from '{_selectedPath}' to '{value}'");
                _selectedPath = value;
                OnPropertyChanged();
                LoadFolderContents();
            }
        }

    public TextDocument TextDocument
    {
        get => _textDocument;
        set => SetProperty(ref _textDocument, value);
    }

    public IHighlightingDefinition? SyntaxHighlighting { get; private set; }

        public bool IsFileLoading
        {
            get => _isFileLoading;
            set { _isFileLoading = value; OnPropertyChanged(); }
        }

        public ICommand OpenFileCommand { get; }
        public ICommand EditFileCommand { get; }
        public ICommand BackupFileCommand { get; }
        public ICommand GitCommitCommand { get; }

        public ProjectViewModel(Models.Core.AppConfig config)
        {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        System.Console.WriteLine("[DEBUG] ProjectViewModel constructor called");
        _textDocument = new TextDocument();
        OpenFileCommand = new RelayCommand<FileSystemItem>(OpenFile, CanOpenFile);
        EditFileCommand = new RelayCommand(EditFile, () => !string.IsNullOrEmpty(SelectedPath));
        BackupFileCommand = new RelayCommand(BackupFile, () => !string.IsNullOrEmpty(SelectedPath));
        GitCommitCommand = new RelayCommand(GitCommit, () => !string.IsNullOrEmpty(SelectedPath));

        LoadFileTree();
        }

        private void LoadFileTree()
        {
            try
            {
                var rootPath = _config.ProjectDirectory;
                System.Console.WriteLine($"[DEBUG] Loading file tree for project directory: '{rootPath}'");

                if (string.IsNullOrWhiteSpace(rootPath))
                {
                    System.Console.WriteLine("[DEBUG] Project directory is null or empty");
                    return;
                }

                if (!Directory.Exists(rootPath))
                {
                    System.Console.WriteLine($"[DEBUG] Project directory does not exist: '{rootPath}'");
                    return;
                }

                System.Console.WriteLine($"[DEBUG] Loading file tree from: '{rootPath}'");
                FileTree.Clear();
                var rootItem = new FileSystemItem(rootPath, true);
                LoadDirectory(rootItem);
                foreach (var child in rootItem.Children)
                {
                    FileTree.Add(child);
                }
                System.Console.WriteLine($"[DEBUG] File tree loaded with {FileTree.Count} items from root");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[DEBUG] Exception in LoadFileTree: {ex.Message}");
                System.Windows.MessageBox.Show($"Error loading file tree: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void LoadDirectory(FileSystemItem directoryItem)
        {
            try
            {
                var directories = Directory.GetDirectories(directoryItem.Path);
                System.Console.WriteLine($"[DEBUG] Found {directories.Length} directories in {directoryItem.Path}");
                foreach (var dir in directories)
                {
                    var dirItem = new FileSystemItem(dir, true);
                    directoryItem.Children.Add(dirItem);
                    System.Console.WriteLine($"[DEBUG] Added directory: {dirItem.Name}");
                }

                var files = Directory.GetFiles(directoryItem.Path);
                System.Console.WriteLine($"[DEBUG] Found {files.Length} files in {directoryItem.Path}");
                foreach (var file in files)
                {
                    var fileItem = new FileSystemItem(file, false);
                    directoryItem.Children.Add(fileItem);
                    System.Console.WriteLine($"[DEBUG] Added file: {fileItem.Name}");
                }
                System.Console.WriteLine($"[DEBUG] Total children added to {directoryItem.Name}: {directoryItem.Children.Count}");
            }
            catch (UnauthorizedAccessException ex)
            {
                System.Console.WriteLine($"[DEBUG] Access denied for {directoryItem.Path}: {ex.Message}");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[DEBUG] Error loading directory {directoryItem.Path}: {ex.Message}");
            }
        }

        private void LoadFolderContents()
        {
            System.Console.WriteLine($"[DEBUG] LoadFolderContents called with SelectedPath: '{SelectedPath}'");
            try
            {
                FolderContents.Clear();
                if (string.IsNullOrWhiteSpace(SelectedPath) || !Directory.Exists(SelectedPath))
                {
                    System.Console.WriteLine($"[DEBUG] SelectedPath invalid or does not exist: '{SelectedPath}'");
                    return;
                }

                var directories = Directory.GetDirectories(SelectedPath);
                System.Console.WriteLine($"[DEBUG] Found {directories.Length} subdirectories in {SelectedPath}");
                foreach (var dir in directories)
                {
                    FolderContents.Add(new FileSystemItem(dir, true));
                }

                var files = Directory.GetFiles(SelectedPath);
                System.Console.WriteLine($"[DEBUG] Found {files.Length} files in {SelectedPath}");
                foreach (var file in files)
                {
                    FolderContents.Add(new FileSystemItem(file, false));
                }
                System.Console.WriteLine($"[DEBUG] FolderContents populated with {FolderContents.Count} items");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[DEBUG] Exception in LoadFolderContents: {ex.Message}");
                System.Windows.MessageBox.Show($"Error loading folder contents: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private bool CanOpenFile(FileSystemItem item)
        {
            return item != null && !item.IsDirectory;
        }

        private void OpenFile(FileSystemItem item)
        {
            System.Console.WriteLine($"[DEBUG] OpenFile called with item: {item?.Name}, IsDirectory: {item?.IsDirectory}");
            if (item == null || item.IsDirectory)
            {
                System.Console.WriteLine("[DEBUG] OpenFile aborted: item null or directory");
                return;
            }

            try
            {
                IsFileLoading = true;
                System.Console.WriteLine($"[DEBUG] Reading file: {item.Path}");
                TextDocument = new TextDocument(File.ReadAllText(item.Path));
                var ext = Path.GetExtension(item.Path);
                var definition = HighlightingManager.Instance.GetDefinitionByExtension(ext);
                System.Console.WriteLine($"[DEBUG] Extension: {ext}, Definition: {definition?.Name ?? "null"}");
                SyntaxHighlighting = definition;
                SelectedPath = item.Path;
                System.Console.WriteLine($"[DEBUG] File loaded, content length: {TextDocument.TextLength}, SelectedPath set to: {item.Path}");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[DEBUG] Exception in OpenFile: {ex.Message}");
                System.Windows.MessageBox.Show($"Error opening file: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                IsFileLoading = false;
                System.Console.WriteLine("[DEBUG] OpenFile completed, IsFileLoading set to false");
            }
        }

        private void EditFile()
        {
            if (string.IsNullOrEmpty(SelectedPath)) return;

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = SelectedPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error launching editor: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void BackupFile()
        {
            if (string.IsNullOrEmpty(SelectedPath)) return;

            try
            {
                var fileName = Path.GetFileName(SelectedPath);
                var backupDir = Path.Combine(_config.ProjectDirectory, "backups");
                Directory.CreateDirectory(backupDir);
                var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var backupPath = Path.Combine(backupDir, $"{Path.GetFileNameWithoutExtension(fileName)}_backup_{timestamp}{Path.GetExtension(fileName)}");
                File.Copy(SelectedPath, backupPath);
                System.Windows.MessageBox.Show($"Backup created: {backupPath}", "Backup Complete", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error creating backup: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void GitCommit()
        {
            if (string.IsNullOrEmpty(SelectedPath)) return;

            try
            {
                var commitMessage = Microsoft.VisualBasic.Interaction.InputBox("Enter commit message:", "Git Commit", "Updated file");
                if (!string.IsNullOrEmpty(commitMessage))
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "git",
                        Arguments = $"add \"{SelectedPath}\" && git commit -m \"{commitMessage}\"",
                        WorkingDirectory = _config.ProjectDirectory,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    };
                    var process = System.Diagnostics.Process.Start(psi);
                    if (process != null)
                    {
                        process.WaitForExit();
                        if (process.ExitCode == 0)
                        {
                            System.Windows.MessageBox.Show("File committed to git.", "Success", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                        }
                        else
                        {
                            System.Windows.MessageBox.Show("Git commit failed.", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                        }
                    }
                    else
                    {
                        System.Windows.MessageBox.Show("Failed to start git process.", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error with git commit: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
    }

    public class FileSystemItem : INotifyPropertyChanged
    {
        private bool _isExpanded;

        public string Path { get; }
        public string Name => System.IO.Path.GetFileName(Path);
        public bool IsDirectory { get; }
        public ObservableCollection<FileSystemItem> Children { get; } = new();

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                System.Console.WriteLine($"[DEBUG] IsExpanded changing for {Name} from {_isExpanded} to {value}");
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    OnPropertyChanged();
                    if (value && IsDirectory && Children.Count == 0)
                    {
                        // Lazy load children
                        System.Console.WriteLine($"[DEBUG] Lazy loading children for {Name}");
                        LoadChildren();
                    }
                }
            }
        }

        public FileSystemItem(string path, bool isDirectory)
        {
            Path = path;
            IsDirectory = isDirectory;
        }

        private void LoadChildren()
        {
            System.Console.WriteLine($"[DEBUG] LoadChildren called for {Name} (IsDirectory: {IsDirectory})");
            try
            {
                if (IsDirectory)
                {
                    var directories = Directory.GetDirectories(Path);
                    System.Console.WriteLine($"[DEBUG] LoadChildren found {directories.Length} subdirs for {Name}");
                    foreach (var dir in directories)
                    {
                        Children.Add(new FileSystemItem(dir, true));
                    }

                    var files = Directory.GetFiles(Path);
                    System.Console.WriteLine($"[DEBUG] LoadChildren found {files.Length} files for {Name}");
                    foreach (var file in files)
                    {
                        Children.Add(new FileSystemItem(file, false));
                    }
                }
                System.Console.WriteLine($"[DEBUG] LoadChildren completed for {Name}, Children count: {Children.Count}");
            }
            catch (UnauthorizedAccessException ex)
            {
                System.Console.WriteLine($"[DEBUG] Access denied in LoadChildren for {Name}: {ex.Message}");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[DEBUG] Error in LoadChildren for {Name}: {ex.Message}");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
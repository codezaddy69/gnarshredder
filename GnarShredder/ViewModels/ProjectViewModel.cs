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

                if (string.IsNullOrWhiteSpace(rootPath))
                {
                    return;
                }

                if (!Directory.Exists(rootPath))
                {
                    return;
                }

                FileTree.Clear();
                var rootItem = new FileSystemItem(rootPath, true);
                LoadDirectory(rootItem);
                foreach (var child in rootItem.Children)
                {
                    FileTree.Add(child);
                }
            }
            catch (Exception)
            {
            }
        }

        private void LoadDirectory(FileSystemItem directoryItem)
        {
            try
            {
                var directories = Directory.GetDirectories(directoryItem.Path);
                foreach (var dir in directories)
                {
                    var dirItem = new FileSystemItem(dir, true);
                    directoryItem.Children.Add(dirItem);
                }

                var files = Directory.GetFiles(directoryItem.Path);
                foreach (var file in files)
                {
                    var fileItem = new FileSystemItem(file, false);
                    directoryItem.Children.Add(fileItem);
                }
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (Exception)
            {
            }
        }

        private void LoadFolderContents()
        {
            try
            {
                FolderContents.Clear();
                if (string.IsNullOrWhiteSpace(SelectedPath) || !Directory.Exists(SelectedPath))
                {
                    return;
                }

                var directories = Directory.GetDirectories(SelectedPath);
                foreach (var dir in directories)
                {
                    FolderContents.Add(new FileSystemItem(dir, true));
                }

                var files = Directory.GetFiles(SelectedPath);
                foreach (var file in files)
                {
                    FolderContents.Add(new FileSystemItem(file, false));
                }
            }
            catch (Exception)
            {
            }
        }

        private bool CanOpenFile(FileSystemItem item)
        {
            return item != null && !item.IsDirectory;
        }

        private void OpenFile(FileSystemItem item)
        {
            if (item == null || item.IsDirectory)
            {
                return;
            }

            try
            {
                IsFileLoading = true;
                TextDocument = new TextDocument(File.ReadAllText(item.Path));
                var ext = Path.GetExtension(item.Path);
                var definition = HighlightingManager.Instance.GetDefinitionByExtension(ext);
                SyntaxHighlighting = definition;
                SelectedPath = item.Path;
            }
            catch (Exception)
            {
            }
            finally
            {
                IsFileLoading = false;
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
            catch (Exception)
            {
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
            }
            catch (Exception)
            {
            }
        }

        private void GitCommit()
        {
            if (string.IsNullOrEmpty(SelectedPath)) return;

            try
            {
                var commitMessage = Microsoft.VisualBasic.Interaction.InputBox("Enter commit message:", "Git Commit", "Updated file");
                if (string.IsNullOrEmpty(commitMessage)) return;

                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "git",
                    WorkingDirectory = _config.ProjectDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                psi.ArgumentList.Add("add");
                psi.ArgumentList.Add(SelectedPath);
                var process = System.Diagnostics.Process.Start(psi);
                if (process != null)
                {
                    process.WaitForExit();
                    if (process.ExitCode != 0) return;
                }

                psi.ArgumentList.Clear();
                psi.ArgumentList.Add("commit");
                psi.ArgumentList.Add("-m");
                psi.ArgumentList.Add(commitMessage);
                process = System.Diagnostics.Process.Start(psi);
                if (process != null)
                {
                    process.WaitForExit();
                }
            }
            catch (Exception)
            {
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
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    OnPropertyChanged();
                    if (value && IsDirectory && Children.Count == 0)
                    {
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
            try
            {
                if (IsDirectory)
                {
                    var directories = Directory.GetDirectories(Path);
                    foreach (var dir in directories)
                    {
                        Children.Add(new FileSystemItem(dir, true));
                    }

                    var files = Directory.GetFiles(Path);
                    foreach (var file in files)
                    {
                        Children.Add(new FileSystemItem(file, false));
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (Exception)
            {
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
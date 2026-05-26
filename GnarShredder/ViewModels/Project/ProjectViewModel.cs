using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels.Project;

public class ProjectViewModel : ViewModelBase
{
    private readonly AppConfig _config;
    private string _currentPath = string.Empty;
    private ProjectFile? _selectedFolder;
    private ProjectFile? _selectedFile;
    private string _fileContent = string.Empty;

    public ObservableCollection<ProjectFile> ProjectFiles { get; } = new();
    public ObservableCollection<ProjectFile> FileTree { get; } = new();
    public ObservableCollection<ProjectFile> FolderContents { get; } = new();

    public ProjectFile? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            if (SetProperty(ref _selectedFolder, value))
            {
                UpdateFolderContents();
            }
        }
    }

    public ProjectFile? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (SetProperty(ref _selectedFile, value))
            {
                LoadFileContent();
            }
        }
    }

    public string FileContent
    {
        get => _fileContent;
        set => SetProperty(ref _fileContent, value);
    }

    public string CurrentPath
    {
        get => _currentPath;
        set
        {
            if (SetProperty(ref _currentPath, value))
            {
                LoadProjectFiles();
            }
        }
    }

    public ICommand RefreshCommand { get; }

    public ProjectViewModel(AppConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _currentPath = config.ProjectDirectory;

        RefreshCommand = new RelayCommand(LoadProjectFiles);
        LoadProjectFiles();
    }

    private void LoadProjectFiles()
    {
        FileTree.Clear();
        ProjectFiles.Clear();

        if (string.IsNullOrEmpty(_config.ProjectDirectory))
        {
            return;
        }

        try
        {
            var rootDirectory = new DirectoryInfo(_config.ProjectDirectory);
            var rootProjectFile = CreateProjectFileFromDirectory(rootDirectory);
            FileTree.Add(rootProjectFile);

            // Initially select the root folder
            SelectedFolder = rootProjectFile;

            // Also populate the flat ProjectFiles collection for backward compatibility
            PopulateFlatFiles(rootDirectory);
        }
        catch (Exception ex)
        {
            // TODO: Add logging
            System.Diagnostics.Debug.WriteLine($"Error loading project files: {ex.Message}");
        }
    }

    private ProjectFile CreateProjectFileFromDirectory(DirectoryInfo directory)
    {
        var projectFile = new ProjectFile
        {
            Name = directory.Name,
            FullPath = directory.FullName,
            IsDirectory = true,
            LastModified = directory.LastWriteTimeUtc,
            Type = FileType.Other
        };

        try
        {
            // Add subdirectories
            foreach (var subDir in directory.GetDirectories())
            {
                var child = CreateProjectFileFromDirectory(subDir);
                projectFile.Children.Add(child);
            }

            // Add files in this directory
            foreach (var file in directory.GetFiles())
            {
                var fileProjectFile = new ProjectFile
                {
                    Name = file.Name,
                    FullPath = file.FullName,
                    Extension = file.Extension,
                    Size = file.Length,
                    LastModified = file.LastWriteTimeUtc,
                    IsDirectory = false,
                    Type = GetFileType(file.Extension)
                };
                projectFile.Children.Add(fileProjectFile);
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Skip directories we can't access
        }

        return projectFile;
    }

    private void PopulateFlatFiles(DirectoryInfo directory)
    {
        try
        {
            foreach (var dir in directory.GetDirectories())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = dir.Name,
                    FullPath = dir.FullName,
                    IsDirectory = true,
                    LastModified = dir.LastWriteTimeUtc,
                    Type = FileType.Other
                });
            }

            foreach (var file in directory.GetFiles())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = file.Name,
                    FullPath = file.FullName,
                    Extension = file.Extension,
                    Size = file.Length,
                    LastModified = file.LastWriteTimeUtc,
                    IsDirectory = false,
                    Type = GetFileType(file.Extension)
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error populating flat files: {ex.Message}");
        }
    }

    private void UpdateFolderContents()
    {
        FolderContents.Clear();
        if (SelectedFolder != null)
        {
            foreach (var child in SelectedFolder.Children)
            {
                FolderContents.Add(child);
            }
        }
    }

    private void LoadFileContent()
    {
        if (SelectedFile != null && !SelectedFile.IsDirectory && File.Exists(SelectedFile.FullPath))
        {
            try
            {
                FileContent = File.ReadAllText(SelectedFile.FullPath);
            }
            catch (Exception ex)
            {
                FileContent = $"Error loading file: {ex.Message}";
            }
        }
        else
        {
            FileContent = string.Empty;
        }
    }

    private static FileType GetFileType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".cs" => FileType.Code,
            ".xaml" => FileType.Code,
            ".csproj" => FileType.Config,
            ".md" => FileType.Markdown,
            ".json" => FileType.Config,
            ".yaml" or ".yml" => FileType.Config,
            ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" => FileType.Image,
            _ => FileType.Other
        };
    }
}

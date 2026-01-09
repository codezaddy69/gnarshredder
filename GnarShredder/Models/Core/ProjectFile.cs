using System.Collections.ObjectModel;

namespace GnarShredder.Models.Core;

public class ProjectFile
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime LastModified { get; set; }
    public bool IsDirectory { get; set; }
    public FileType Type { get; set; } = FileType.Unknown;
    public ObservableCollection<ProjectFile> Children { get; set; } = new();

    public string FormattedSize => Size > 0 
        ? Size < 1024 ? $"{Size} B" 
        : Size < 1024 * 1024 ? $"{Size / 1024:F1} KB" 
        : $"{Size / (1024.0 * 1024.0):F1} MB"
        : string.Empty;
}

public enum FileType
{
    Unknown,
    Code,
    Markdown,
    Image,
    Config,
    Other
}

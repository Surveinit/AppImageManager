namespace AppImageManager.Models;

public class AppImageInfo
{
    public string FilePath { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string Format { get; set; } = string.Empty;

    public bool IsValid { get; set; }

    public string Status { get; set; } = string.Empty;
}

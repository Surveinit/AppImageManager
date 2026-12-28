namespace AppImageManager.Models;

public class AppImageMetadata
{
    public string Name { get; set; } = string.Empty;
    public string GenericName { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;

    public string Exec { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;

    public List<string> Categories { get; set; } = [];
    public List<string> MimeTypes { get; set; } = [];

    public string StartupWMClass { get; set; } = string.Empty;

    public string DesktopFilePath { get; set; } = string.Empty;
    public string IconPath { get; set; } = string.Empty;
}

namespace AppImageManager.Models;

public class InstallResult
{
    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? InstalledPath { get; set; }

    public string? DesktopEntryPath { get; set; }
}

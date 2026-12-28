namespace AppImageManager.Models;

public class InstalledApp
{
    public string Name { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string InstalledPath { get; set; } = string.Empty;

    public string DesktopEntryPath { get; set; } = string.Empty;

    public string IconPath { get; set; } = string.Empty;

    public DateTime InstalledAt { get; set; }

    public bool IsManagedAppImage { get; set; }

    public bool CanRemove { get; set; }
}

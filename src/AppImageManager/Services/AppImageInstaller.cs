using System.Text;
using AppImageManager.Models;

namespace AppImageManager.Services;

public class AppImageInstaller
{
    private readonly AppImageInspector _inspector = new();

    private readonly string _installDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Applications",
        "AppImages"
    );

    private readonly string _desktopDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".local",
        "share",
        "applications"
    );

    public InstallResult Install(string sourcePath, AppImageMetadata metadata, string appName)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        appName = appName.Trim();

        if (string.IsNullOrWhiteSpace(appName) || appName.Any(char.IsControl))
        {
            return new InstallResult { Message = "Please enter a valid application name." };
        }

        var inspection = _inspector.Inspect(sourcePath);

        if (!inspection.IsValid)
        {
            return new InstallResult { Message = inspection.Status };
        }

        Directory.CreateDirectory(_installDirectory);
        Directory.CreateDirectory(_desktopDirectory);

        var fileName = Path.GetFileName(sourcePath);
        var installedPath = Path.Combine(_installDirectory, fileName);

        var desktopFileName = $"{CreateSlug(appName)}.desktop";
        var desktopPath = Path.Combine(_desktopDirectory, desktopFileName);

        if (File.Exists(installedPath) || File.Exists(desktopPath))
        {
            return new InstallResult
            {
                Message = "An application with this name or AppImage file is already installed.",
            };
        }

        var temporaryPath = installedPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var temporaryDesktopPath = desktopPath + "." + Guid.NewGuid().ToString("N") + ".tmp";

        bool installedFileCreated = false;
        bool desktopFileCreated = false;

        try
        {
            // Copy the AppImage to a temporary location.
            File.Copy(sourcePath, temporaryPath);

            // Make the AppImage executable.
            File.SetUnixFileMode(
                temporaryPath,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead
                    | UnixFileMode.OtherExecute
            );

            // Move it into its final location without overwriting.
            File.Move(temporaryPath, installedPath);
            installedFileCreated = true;

            // Generate the desktop launcher using the selected name
            // and metadata extracted from the AppImage.
            var desktopContent = GenerateDesktopEntry(appName, installedPath, metadata);

            File.WriteAllText(temporaryDesktopPath, desktopContent, new UTF8Encoding(false));

            File.SetUnixFileMode(
                temporaryDesktopPath,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.GroupRead
                    | UnixFileMode.OtherRead
            );

            File.Move(temporaryDesktopPath, desktopPath);
            desktopFileCreated = true;

            return new InstallResult
            {
                Success = true,
                Message = $"{appName} installed successfully!",
                InstalledPath = installedPath,
                DesktopEntryPath = desktopPath,
            };
        }
        catch (Exception ex)
        {
            // Remove only files created by this installation.
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);

            if (File.Exists(temporaryDesktopPath))
                File.Delete(temporaryDesktopPath);

            if (installedFileCreated && File.Exists(installedPath))
                File.Delete(installedPath);

            if (desktopFileCreated && File.Exists(desktopPath))
                File.Delete(desktopPath);

            return new InstallResult { Message = $"Installation failed: {ex.Message}" };
        }
    }

    private static string GenerateDesktopEntry(
        string appName,
        string executablePath,
        AppImageMetadata metadata
    )
    {
        var content = new StringBuilder();

        content.AppendLine("[Desktop Entry]");
        content.AppendLine("Type=Application");
        content.AppendLine($"Name={EscapeDesktopValue(appName)}");

        if (!string.IsNullOrWhiteSpace(metadata.GenericName))
            content.AppendLine($"GenericName={EscapeDesktopValue(metadata.GenericName)}");

        if (!string.IsNullOrWhiteSpace(metadata.Comment))
            content.AppendLine($"Comment={EscapeDesktopValue(metadata.Comment)}");

        // Launch the installed AppImage itself, not its embedded executable.
        content.AppendLine($"Exec={EscapeExecArgument(executablePath)}");

        // Use the extracted icon when it is available.
        if (!string.IsNullOrWhiteSpace(metadata.IconPath) && File.Exists(metadata.IconPath))
        {
            content.AppendLine($"Icon={EscapeDesktopValue(Path.GetFullPath(metadata.IconPath))}");
        }

        var categories =
            metadata.Categories.Count > 0
                ? string.Join(';', metadata.Categories) + ";"
                : "Utility;";

        content.AppendLine($"Categories={EscapeDesktopValue(categories)}");

        if (metadata.MimeTypes.Count > 0)
        {
            var mimeTypes = string.Join(';', metadata.MimeTypes) + ";";
            content.AppendLine($"MimeType={EscapeDesktopValue(mimeTypes)}");
        }

        if (!string.IsNullOrWhiteSpace(metadata.StartupWMClass))
        {
            content.AppendLine($"StartupWMClass={EscapeDesktopValue(metadata.StartupWMClass)}");
        }

        content.AppendLine("Terminal=false");
        content.AppendLine("StartupNotify=true");

        return content.ToString();
    }

    private static string EscapeDesktopValue(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\n", "\\n")
            .Replace("\t", "\\t")
            .Replace("\r", "\\r");
    }

    private static string EscapeExecArgument(string path)
    {
        return "\""
            + path.Replace("%", "%%")
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("`", "\\`")
                .Replace("$", "\\$")
            + "\"";
    }

    private static string CreateSlug(string name)
    {
        var slug = new string(
            name.ToLowerInvariant()
                .Select(c => char.IsAsciiLetterOrDigit(c) || c == '-' ? c : '-')
                .ToArray()
        ).Trim('-');

        return string.IsNullOrWhiteSpace(slug) ? $"appimage-{Guid.NewGuid():N}" : slug;
    }
}

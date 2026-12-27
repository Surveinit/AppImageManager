using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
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

    public InstallResult Install(string sourcePath)
    {
        var inspection = _inspector.Inspect(sourcePath);

        if (!inspection.IsValid)
        {
            return new InstallResult { Message = inspection.Status };
        }

        Directory.CreateDirectory(_installDirectory);
        Directory.CreateDirectory(_desktopDirectory);

        var fileName = Path.GetFileName(sourcePath);

        var rawName = Path.GetFileNameWithoutExtension(fileName);

        var appName = Regex
            .Replace(rawName, @"[_-]v?\d+(\.\d+)*([_-].*)?$", "", RegexOptions.IgnoreCase)
            .Trim('-', '_', ' ');

        var installedPath = Path.Combine(_installDirectory, fileName);

        var desktopFileName = $"{CreateSlug(appName)}.desktop";

        var desktopPath = Path.Combine(_desktopDirectory, desktopFileName);

        if (File.Exists(installedPath) || File.Exists(desktopPath))
        {
            return new InstallResult
            {
                Message = "An application with this name is already installed.",
            };
        }

        var temporaryPath = installedPath + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            // Copy AppImage
            File.Copy(sourcePath, temporaryPath);

            // Set executable permissions: owner=rwx, group=rx, others=rx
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

            // Move into final location without overwriting.
            File.Move(temporaryPath, installedPath);

            // Create desktop entry.
            var desktopContent = GenerateDesktopEntry(appName, installedPath);

            File.WriteAllText(desktopPath, desktopContent, new UTF8Encoding(false));

            File.SetUnixFileMode(
                desktopPath,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.GroupRead
                    | UnixFileMode.OtherRead
            );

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
            // Roll back incomplete installation.
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);

            if (File.Exists(installedPath))
                File.Delete(installedPath);

            if (File.Exists(desktopPath))
                File.Delete(desktopPath);

            return new InstallResult { Message = $"Installation failed: {ex.Message}" };
        }
    }

    private static string GenerateDesktopEntry(string appName, string executablePath)
    {
        return $"""
            [Desktop Entry]
            Type=Application
            Name={EscapeDesktopValue(appName)}
            Exec={EscapeExecArgument(executablePath)}
            Terminal=false
            Categories=Utility;
            StartupNotify=true
            """;
    }

    private static string EscapeDesktopValue(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");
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

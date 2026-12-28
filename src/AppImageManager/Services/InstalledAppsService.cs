using AppImageManager.Models;

namespace AppImageManager.Services;

public class InstalledAppsService
{
    private readonly string _homeDirectory = Environment.GetFolderPath(
        Environment.SpecialFolder.UserProfile
    );

    private readonly string _userDataDirectory;

    private readonly string _userDesktopDirectory;

    private readonly string _installDirectory;

    private readonly string _iconDirectory;

    public InstalledAppsService()
    {
        var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");

        _userDataDirectory = string.IsNullOrWhiteSpace(xdgDataHome)
            ? Path.Combine(_homeDirectory, ".local", "share")
            : xdgDataHome;

        _userDesktopDirectory = Path.Combine(_userDataDirectory, "applications");

        _installDirectory = Path.Combine(_homeDirectory, "Applications", "AppImages");

        _iconDirectory = Path.Combine(_userDataDirectory, "appimagemanager", "icons");
    }

    public List<InstalledApp> GetInstalledApps()
    {
        var apps = new List<InstalledApp>();

        foreach (var directory in GetDesktopDirectories())
        {
            if (!Directory.Exists(directory))
                continue;

            IEnumerable<string> desktopFiles;

            try
            {
                desktopFiles = Directory.GetFiles(
                    directory,
                    "*.desktop",
                    SearchOption.TopDirectoryOnly
                );
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var desktopPath in desktopFiles)
            {
                try
                {
                    var values = ReadDesktopEntry(desktopPath);

                    if (values.Count == 0)
                        continue;

                    string name = GetValue(values, "Name");
                    string icon = GetValue(values, "Icon");
                    string exec = GetValue(values, "Exec");
                    string type = GetValue(values, "Type");

                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    if (type.Length > 0 && type != "Application")
                        continue;

                    if (GetValue(values, "NoDisplay") == "true")
                        continue;

                    if (GetValue(values, "Hidden") == "true")
                        continue;

                    var executablePath = ExtractExecutablePath(exec);

                    bool isManagedAppImage = false;

                    if (!string.IsNullOrWhiteSpace(executablePath))
                    {
                        executablePath = Path.GetFullPath(executablePath);

                        isManagedAppImage = IsInsideDirectory(executablePath, _installDirectory);
                    }

                    bool canRemove = IsInsideDirectory(desktopPath, _userDesktopDirectory);

                    apps.Add(
                        new InstalledApp
                        {
                            Name = name,
                            FileName = isManagedAppImage
                                ? Path.GetFileName(executablePath)
                                : Path.GetFileName(desktopPath),

                            InstalledPath = isManagedAppImage ? executablePath : string.Empty,

                            DesktopEntryPath = desktopPath,
                            IconPath = icon,
                            InstalledAt = File.GetCreationTime(desktopPath),
                            IsManagedAppImage = isManagedAppImage,
                            CanRemove = canRemove,
                        }
                    );
                }
                catch (Exception ex)
                    when (ex is IOException
                        || ex is UnauthorizedAccessException
                        || ex is ArgumentException
                        || ex is NotSupportedException
                    )
                {
                    // Ignore malformed or inaccessible desktop entries.
                }
            }
        }

        return apps.OrderBy(app => app.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public bool Remove(InstalledApp app)
    {
        var desktopPath = Path.GetFullPath(app.DesktopEntryPath);

        // Only remove launchers from the user's applications directory.
        if (!IsInsideDirectory(desktopPath, _userDesktopDirectory))
            return false;

        // AppImages installed by our manager can be removed too.
        if (app.IsManagedAppImage)
        {
            var installedPath = Path.GetFullPath(app.InstalledPath);

            if (!IsInsideDirectory(installedPath, _installDirectory))
                return false;

            if (File.Exists(installedPath))
                File.Delete(installedPath);
        }

        if (File.Exists(desktopPath))
            File.Delete(desktopPath);

        // Only remove icons belonging to our manager.
        if (
            app.IsManagedAppImage
            && !string.IsNullOrWhiteSpace(app.IconPath)
            && Path.IsPathRooted(app.IconPath)
        )
        {
            var iconPath = Path.GetFullPath(app.IconPath);

            if (IsInsideDirectory(iconPath, _iconDirectory) && File.Exists(iconPath))
            {
                File.Delete(iconPath);
            }
        }

        return true;
    }

    private IEnumerable<string> GetDesktopDirectories()
    {
        yield return _userDesktopDirectory;

        var xdgDataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");

        if (string.IsNullOrWhiteSpace(xdgDataDirs))
            xdgDataDirs = "/usr/local/share:/usr/share";

        foreach (
            var dataDirectory in xdgDataDirs.Split(
                Path.PathSeparator,
                StringSplitOptions.RemoveEmptyEntries
            )
        )
        {
            yield return Path.Combine(dataDirectory, "applications");
        }

        yield return Path.Combine(
            _homeDirectory,
            ".local",
            "share",
            "flatpak",
            "exports",
            "share",
            "applications"
        );

        yield return "/var/lib/flatpak/exports/share/applications";
        yield return "/var/lib/snapd/desktop/applications";
    }

    private static Dictionary<string, string> ReadDesktopEntry(string desktopPath)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        bool insideDesktopEntry = false;

        foreach (var rawLine in File.ReadLines(desktopPath))
        {
            var line = rawLine.Trim();

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                insideDesktopEntry = line == "[Desktop Entry]";
                continue;
            }

            if (!insideDesktopEntry || line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            int separator = line.IndexOf('=');

            if (separator <= 0)
                continue;

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();

            values[key] = value;
        }

        return values;
    }

    private static string GetValue(Dictionary<string, string> values, string key)
    {
        return values.TryGetValue(key, out var value) ? value : string.Empty;
    }

    private static string ExtractExecutablePath(string exec)
    {
        if (string.IsNullOrWhiteSpace(exec))
            return string.Empty;

        exec = exec.Trim();

        // Our AppImage installer writes the executable path quoted.
        if (!exec.StartsWith('"'))
            return string.Empty;

        var result = new System.Text.StringBuilder();
        bool escaped = false;

        for (int i = 1; i < exec.Length; i++)
        {
            char c = exec[i];

            if (escaped)
            {
                result.Append(c);
                escaped = false;
                continue;
            }

            if (c == '\\')
            {
                escaped = true;
                continue;
            }

            if (c == '"')
            {
                return result.ToString().Replace("%%", "%");
            }

            result.Append(c);
        }

        return string.Empty;
    }

    private static bool IsInsideDirectory(string path, string directory)
    {
        var fullPath = Path.GetFullPath(path);
        var fullDirectory = Path.GetFullPath(directory);

        var relativePath = Path.GetRelativePath(fullDirectory, fullPath);

        return relativePath != ".."
            && !relativePath.StartsWith(
                ".." + Path.DirectorySeparatorChar,
                StringComparison.Ordinal
            )
            && !Path.IsPathRooted(relativePath);
    }
}

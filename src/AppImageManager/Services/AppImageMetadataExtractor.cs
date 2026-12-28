using System.Diagnostics;
using System.Text;
using AppImageManager.Models;

namespace AppImageManager.Services;

public class AppImageMetadataExtractor
{
    private const string SquashFsMagic = "hsqs";

    public AppImageMetadata Extract(string appImagePath)
    {
        if (!File.Exists(appImagePath))
            throw new FileNotFoundException("AppImage not found.", appImagePath);

        var offsets = FindSquashFsOffsets(appImagePath);

        if (offsets.Count == 0)
            throw new InvalidOperationException("No SquashFS filesystem found.");

        long? validOffset = null;

        foreach (var offset in offsets)
        {
            var result = RunUnsquashFs("-s", "-o", offset.ToString(), appImagePath);

            if (
                result.ExitCode == 0
                && result.Output.Contains("valid SQUASHFS", StringComparison.OrdinalIgnoreCase)
            )
            {
                validOffset = offset;
                break;
            }
        }

        if (validOffset is null)
            throw new InvalidOperationException("Could not find a valid SquashFS filesystem.");

        // Simple listing: used to locate desktop files.
        var listing = RunUnsquashFs("-l", "-o", validOffset.Value.ToString(), appImagePath);

        // Detailed listing: used to identify regular icon files.
        var detailedListing = RunUnsquashFs(
            "-ll",
            "-o",
            validOffset.Value.ToString(),
            appImagePath
        );

        if (listing.ExitCode != 0)
            throw new InvalidOperationException(
                $"Could not list AppImage contents: {listing.Error}"
            );

        var desktopPaths = listing
            .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Select(line =>
                line.StartsWith("squashfs-root/") ? line["squashfs-root/".Length..] : line
            )
            .Where(path => path.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(path => path.StartsWith("usr/share/applications/"))
            .ToList();

        foreach (var desktopPath in desktopPaths)
        {
            var desktop = RunUnsquashFs(
                "-cat",
                "-o",
                validOffset.Value.ToString(),
                appImagePath,
                desktopPath
            );

            if (desktop.ExitCode != 0)
                continue;

            var metadata = ParseDesktopEntry(desktop.Output);

            if (string.IsNullOrWhiteSpace(metadata.Name))
                continue;

            metadata.DesktopFilePath = desktopPath;

            metadata.IconPath = ExtractIcon(
                detailedListing.Output,
                validOffset.Value,
                appImagePath,
                metadata
            );

            return metadata;
        }

        throw new InvalidOperationException("No usable application desktop entry was found.");
    }

    private static List<long> FindSquashFsOffsets(string filePath)
    {
        var offsets = new List<long>();

        using var stream = File.OpenRead(filePath);

        var buffer = new byte[65536];
        long position = 0;

        while (position < stream.Length)
        {
            stream.Position = position;

            int bytesRead = stream.Read(buffer, 0, buffer.Length);

            if (bytesRead == 0)
                break;

            for (int i = 0; i <= bytesRead - 4; i++)
            {
                if (
                    buffer[i] == 0x68
                    && buffer[i + 1] == 0x73
                    && buffer[i + 2] == 0x71
                    && buffer[i + 3] == 0x73
                )
                {
                    offsets.Add(position + i);
                }
            }

            if (bytesRead < buffer.Length)
                break;

            // Preserve the final three bytes so a magic value
            // spanning two chunks is not missed.
            position += bytesRead - 3;
        }

        return offsets;
    }

    private static (int ExitCode, string Output, string Error) RunUnsquashFs(
        params string[] arguments
    )
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "unsquashfs",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };

        process.Start();

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(30000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("unsquashfs took too long to respond.");
        }

        return (
            process.ExitCode,
            outputTask.GetAwaiter().GetResult(),
            errorTask.GetAwaiter().GetResult()
        );
    }

    private static AppImageMetadata ParseDesktopEntry(string content)
    {
        var metadata = new AppImageMetadata();

        bool insideDesktopEntry = false;

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                insideDesktopEntry = line == "[Desktop Entry]";
                continue;
            }

            if (!insideDesktopEntry || line.Length == 0 || line.StartsWith('#'))
                continue;

            int separator = line.IndexOf('=');

            if (separator <= 0)
                continue;

            string key = line[..separator].Trim();
            string value = UnescapeDesktopValue(line[(separator + 1)..]);

            switch (key)
            {
                case "Name":
                    metadata.Name = value;
                    break;

                case "GenericName":
                    metadata.GenericName = value;
                    break;

                case "Comment":
                    metadata.Comment = value;
                    break;

                case "Exec":
                    metadata.Exec = value;
                    break;

                case "Icon":
                    metadata.Icon = value;
                    break;

                case "Categories":
                    metadata.Categories = ParseSemicolonList(value);
                    break;

                case "MimeType":
                    metadata.MimeTypes = ParseSemicolonList(value);
                    break;

                case "StartupWMClass":
                    metadata.StartupWMClass = value;
                    break;
            }
        }

        return metadata;
    }

    private static List<string> ParseSemicolonList(string value)
    {
        return value.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static string ExtractIcon(
        string listing,
        long offset,
        string appImagePath,
        AppImageMetadata metadata
    )
    {
        if (string.IsNullOrWhiteSpace(metadata.Icon))
            return string.Empty;

        // Desktop entry Icon values normally contain no extension.
        var iconName = metadata.Icon;

        if (iconName.Contains('/'))
            iconName = iconName.Split('/').Last();

        iconName = Path.GetFileNameWithoutExtension(iconName);

        var candidates = new List<string>();

        foreach (var line in listing.Split('\n'))
        {
            var trimmed = line.TrimStart();

            // Only select regular files, not symbolic links.
            if (!trimmed.StartsWith('-'))
                continue;

            int pathIndex = line.IndexOf("squashfs-root/", StringComparison.Ordinal);

            if (pathIndex < 0)
                continue;

            var path = line[pathIndex..].Trim();

            // Remove the listing prefix.
            path = path["squashfs-root/".Length..];

            var fileName = Path.GetFileName(path);

            if (fileName.Equals(iconName + ".png", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(path);
            }
        }

        var selectedIcon = candidates.OrderByDescending(GetIconResolution).FirstOrDefault();

        if (selectedIcon is null)
            return string.Empty;

        var iconDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local",
            "share",
            "appimagemanager",
            "icons"
        );

        Directory.CreateDirectory(iconDirectory);

        var safeName = new string(
            metadata
                .Name.ToLowerInvariant()
                .Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')
                .ToArray()
        ).Trim('-');

        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "appimage-icon";

        var destination = Path.Combine(iconDirectory, safeName + ".png");

        var result = ExtractBinaryFile(appImagePath, offset, selectedIcon, destination);

        return result ? destination : string.Empty;
    }

    private static int GetIconResolution(string path)
    {
        foreach (var segment in path.Split('/'))
        {
            var separator = segment.IndexOf('x');

            if (separator <= 0)
                continue;

            if (int.TryParse(segment[..separator], out int size))
                return size;
        }

        return 0;
    }

    private static bool ExtractBinaryFile(
        string appImagePath,
        long offset,
        string internalPath,
        string destination
    )
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "unsquashfs",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        startInfo.ArgumentList.Add("-cat");
        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(offset.ToString());
        startInfo.ArgumentList.Add(appImagePath);
        startInfo.ArgumentList.Add(internalPath);

        using var process = new Process { StartInfo = startInfo };

        process.Start();

        var errorTask = process.StandardError.ReadToEndAsync();

        try
        {
            using (var output = File.Create(destination))
            {
                // Copy raw bytes. Do not convert image data to text.
                process.StandardOutput.BaseStream.CopyTo(output);
            }

            if (!process.WaitForExit(30000))
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException("Icon extraction timed out.");
            }

            var error = errorTask.GetAwaiter().GetResult();

            if (process.ExitCode != 0)
            {
                File.Delete(destination);
                return false;
            }

            return true;
        }
        catch
        {
            if (File.Exists(destination))
                File.Delete(destination);

            throw;
        }
    }

    private static string UnescapeDesktopValue(string value)
    {
        return value
            .Replace("\\s", " ")
            .Replace("\\n", "\n")
            .Replace("\\t", "\t")
            .Replace("\\r", "\r")
            .Replace("\\\\", "\\");
    }
}

using AppImageManager.Models;

namespace AppImageManager.Services;

public class AppImageInspector
{
    public AppImageInfo Inspect(string filePath)
    {
        var info = new AppImageInfo { FilePath = filePath, FileName = Path.GetFileName(filePath) };

        if (!File.Exists(filePath))
        {
            info.Status = "File does not exist.";
            return info;
        }

        if ((File.GetAttributes(filePath) & FileAttributes.Directory) != 0)
        {
            info.Status = "Selected path is a directory.";
            return info;
        }

        using var stream = File.OpenRead(filePath);

        if (stream.Length < 10)
        {
            info.Status = "File is too small to be an AppImage.";
            return info;
        }

        Span<byte> header = stackalloc byte[10];

        stream.ReadExactly(header);

        // ELF magic: 7F 45 4C 46
        bool isElf =
            header[0] == 0x7F && header[1] == 0x45 && header[2] == 0x4C && header[3] == 0x46;

        if (!isElf)
        {
            info.Status = "Invalid ELF signature.";
            return info;
        }

        // AppImage Type 2 marker: AI at offsets 8 and 9
        if (header[8] == 0x41 && header[9] == 0x49)
        {
            info.Format = "AppImage Type 2";
            info.IsValid = true;
            info.Status = "Valid AppImage detected.";
            return info;
        }

        info.Status = "Not a recognized Type 2 AppImage.";
        return info;
    }
}

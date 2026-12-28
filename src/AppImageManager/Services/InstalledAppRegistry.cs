using System.Text.Json;
using AppImageManager.Models;

namespace AppImageManager.Services;

public class InstalledAppRegistry
{
    private readonly string _registryDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".local",
        "share",
        "appimagemanager"
    );

    private string RegistryPath => Path.Combine(_registryDirectory, "installed-apps.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public List<InstalledApp> GetAll()
    {
        if (!File.Exists(RegistryPath))
            return [];

        var json = File.ReadAllText(RegistryPath);

        return JsonSerializer.Deserialize<List<InstalledApp>>(json, JsonOptions) ?? [];
    }

    public void Save(InstalledApp app)
    {
        var apps = GetAll();

        apps.RemoveAll(existing =>
            string.Equals(existing.InstalledPath, app.InstalledPath, StringComparison.Ordinal)
        );

        apps.Add(app);

        WriteRegistry(apps);
    }

    public void Remove(string installedPath)
    {
        var apps = GetAll();

        apps.RemoveAll(app =>
            string.Equals(app.InstalledPath, installedPath, StringComparison.Ordinal)
        );

        WriteRegistry(apps);
    }

    private void WriteRegistry(List<InstalledApp> apps)
    {
        Directory.CreateDirectory(_registryDirectory);

        var json = JsonSerializer.Serialize(apps, JsonOptions);

        var temporaryPath = RegistryPath + ".tmp";

        File.WriteAllText(temporaryPath, json);

        File.Move(temporaryPath, RegistryPath, overwrite: true);
    }
}

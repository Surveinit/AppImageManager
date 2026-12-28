using AppImageManager.Models;
using AppImageManager.Services;
using Gio;

namespace AppImageManager.Pages;

public class InstallPage
{
    public Gtk.Box Root { get; }

    private readonly AppImageInspector _inspector;
    private readonly AppImageInstaller _installer;
    private readonly AppImageMetadataExtractor _metadataExtractor;

    private string? _selectedFilePath;
    private AppImageMetadata? _selectedMetadata;

    private Gtk.Image _appIcon = null!;
    private Gtk.Entry _appNameEntry = null!;
    private Gtk.Label _genericNameLabel = null!;
    private Gtk.Label _descriptionLabel = null!;
    private Gtk.Label _formatLabel = null!;
    private Gtk.Label _statusLabel = null!;
    private Gtk.Button _selectButton = null!;
    private Gtk.Button _installButton = null!;

    public InstallPage(
        AppImageInspector inspector,
        AppImageInstaller installer,
        AppImageMetadataExtractor metadataExtractor
    )
    {
        _inspector = inspector;
        _installer = installer;
        _metadataExtractor = metadataExtractor;

        Root = Build();
    }

    private Gtk.Box Build()
    {
        var content = Gtk.Box.New(Gtk.Orientation.Vertical, 16);

        var heading = Gtk.Label.New("Install an application");
        heading.AddCssClass("title-1");
        heading.SetHalign(Gtk.Align.Start);

        var description = Gtk.Label.New("Select an AppImage to install it on your system.");

        description.SetHalign(Gtk.Align.Start);
        description.AddCssClass("dim-label");

        _selectButton = Gtk.Button.NewWithLabel("Select AppImage");
        _selectButton.SetHalign(Gtk.Align.Start);
        _selectButton.OnClicked += SelectAppImage;

        var previewBox = Gtk.Box.New(Gtk.Orientation.Horizontal, 16);
        previewBox.SetHalign(Gtk.Align.Start);

        _appIcon = Gtk.Image.New();
        _appIcon.SetPixelSize(96);

        var appInfoBox = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        appInfoBox.SetValign(Gtk.Align.Center);

        _appNameEntry = Gtk.Entry.New();
        _appNameEntry.SetPlaceholderText("Application name");
        _appNameEntry.SetWidthChars(30);
        _appNameEntry.SetSensitive(false);

        _genericNameLabel = Gtk.Label.New("");
        _genericNameLabel.SetHalign(Gtk.Align.Start);
        _genericNameLabel.AddCssClass("dim-label");

        _descriptionLabel = Gtk.Label.New("");
        _descriptionLabel.SetHalign(Gtk.Align.Start);
        _descriptionLabel.SetWrap(true);

        _formatLabel = Gtk.Label.New("");
        _formatLabel.SetHalign(Gtk.Align.Start);
        _formatLabel.AddCssClass("dim-label");

        appInfoBox.Append(_appNameEntry);
        appInfoBox.Append(_genericNameLabel);
        appInfoBox.Append(_descriptionLabel);
        appInfoBox.Append(_formatLabel);

        previewBox.Append(_appIcon);
        previewBox.Append(appInfoBox);

        _installButton = Gtk.Button.NewWithLabel("Install");
        _installButton.AddCssClass("suggested-action");
        _installButton.SetHalign(Gtk.Align.Start);
        _installButton.SetSensitive(false);
        _installButton.OnClicked += InstallAppImage;

        _statusLabel = Gtk.Label.New("");
        _statusLabel.SetHalign(Gtk.Align.Start);
        _statusLabel.SetWrap(true);

        content.Append(heading);
        content.Append(description);
        content.Append(_selectButton);
        content.Append(previewBox);
        content.Append(_installButton);
        content.Append(_statusLabel);

        return content;
    }

    private async void SelectAppImage(object? sender, EventArgs args)
    {
        var dialog = Gtk.FileDialog.New();
        dialog.SetTitle("Select an AppImage");
        dialog.SetAcceptLabel("Select");

        var filter = Gtk.FileFilter.New();
        filter.SetName("AppImage files");
        filter.AddPattern("*.AppImage");
        filter.AddPattern("*.appimage");
        filter.AddPattern("*.APPIMAGE");

        var filters = Gio.ListStore.New(Gtk.FileFilter.GetGType());
        filters.Append(filter);

        dialog.SetFilters(filters);
        dialog.SetDefaultFilter(filter);

        try
        {
            var file = await dialog.OpenAsync(GetParentWindow());

            if (file is null)
                return;

            var path = file.GetPath();

            if (string.IsNullOrWhiteSpace(path))
                return;

            ResetSelection();

            var result = _inspector.Inspect(path);

            if (!result.IsValid)
            {
                _appNameEntry.SetText(result.FileName);
                _formatLabel.SetText(result.Status);
                _statusLabel.SetText("This file is not a supported AppImage.");

                return;
            }

            var metadata = _metadataExtractor.Extract(path);

            _selectedFilePath = path;
            _selectedMetadata = metadata;

            _appNameEntry.SetText(metadata.Name);
            _appNameEntry.SetSensitive(true);

            _genericNameLabel.SetText(metadata.GenericName);
            _descriptionLabel.SetText(metadata.Comment);
            _formatLabel.SetText(result.Format);

            if (!string.IsNullOrWhiteSpace(metadata.IconPath))
                _appIcon.SetFromFile(metadata.IconPath);

            _installButton.SetSensitive(true);
            _statusLabel.SetText("Ready to install.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            ResetSelection();

            _statusLabel.SetText($"Could not inspect AppImage: {ex.Message}");
        }
    }

    private void InstallAppImage(object? sender, EventArgs args)
    {
        if (_selectedFilePath is null || _selectedMetadata is null)
            return;

        var appName = _appNameEntry.GetText().Trim();

        if (string.IsNullOrWhiteSpace(appName))
        {
            _statusLabel.SetText("Please enter an application name.");
            return;
        }

        _installButton.SetSensitive(false);
        _selectButton.SetSensitive(false);

        try
        {
            var result = _installer.Install(_selectedFilePath, _selectedMetadata, appName);

            _statusLabel.SetText(result.Message);

            if (result.Success)
                _formatLabel.SetText("Installation completed successfully.");
            else
                _installButton.SetSensitive(true);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            _statusLabel.SetText($"Installation failed: {ex.Message}");
            _installButton.SetSensitive(true);
        }
        finally
        {
            _selectButton.SetSensitive(true);
        }
    }

    private void ResetSelection()
    {
        _selectedFilePath = null;
        _selectedMetadata = null;

        _appNameEntry.SetText("");
        _appNameEntry.SetSensitive(false);

        _genericNameLabel.SetText("");
        _descriptionLabel.SetText("");
        _formatLabel.SetText("");

        _appIcon.Clear();
        _installButton.SetSensitive(false);
    }

    private Gtk.Window GetParentWindow()
    {
        return Root.GetRoot() as Gtk.Window
            ?? throw new InvalidOperationException("Install page is not attached to a window.");
    }
}

using System.IO;
using AppImageManager.Models;
using AppImageManager.Services;
using Gio;
using Gtk;

var inspector = new AppImageInspector();
var installer = new AppImageInstaller();
var metadataExtractor = new AppImageMetadataExtractor();

var metadata = metadataExtractor.Extract("/home/surve/Downloads/Donut_0.38.0_amd64.AppImage");

Console.WriteLine($"Name: {metadata.Name}");
Console.WriteLine($"Generic name: {metadata.GenericName}");
Console.WriteLine($"Description: {metadata.Comment}");
Console.WriteLine($"Executable: {metadata.Exec}");
Console.WriteLine($"Icon: {metadata.Icon}");
Console.WriteLine($"Icon path: {metadata.IconPath}");
Console.WriteLine($"Categories: {string.Join(", ", metadata.Categories)}");
Console.WriteLine($"MIME types: {string.Join(", ", metadata.MimeTypes)}");
Console.WriteLine($"Startup WM Class: {metadata.StartupWMClass}");
Console.WriteLine($"Desktop file: {metadata.DesktopFilePath}");

var app = Adw.Application.New("com.surveinit.appimagemanager", ApplicationFlags.FlagsNone);

app.OnActivate += (sender, args) =>
{
    var application = (Adw.Application)sender;

    string? selectedFilePath = null;
    AppImageMetadata? selectedMetadata = null;

    var window = Adw.ApplicationWindow.New(application);
    window.SetTitle("AppImage Manager");
    window.SetDefaultSize(900, 600);

    // Header
    var header = Adw.HeaderBar.New();

    var title = Gtk.Label.New("AppImage Manager");
    title.AddCssClass("title");
    header.SetTitleWidget(title);

    // Content
    var content = Gtk.Box.New(Gtk.Orientation.Vertical, 16);
    content.SetMarginTop(32);
    content.SetMarginBottom(32);
    content.SetMarginStart(32);
    content.SetMarginEnd(32);

    var heading = Gtk.Label.New("Install an application");
    heading.AddCssClass("title-1");
    heading.SetHalign(Gtk.Align.Start);

    var description = Gtk.Label.New("Select an AppImage to install it on your system.");
    description.SetHalign(Gtk.Align.Start);
    description.AddCssClass("dim-label");

    // Select button
    var selectButton = Gtk.Button.NewWithLabel("Select AppImage");
    selectButton.SetHalign(Gtk.Align.Start);

    // Application preview
    var previewBox = Gtk.Box.New(Gtk.Orientation.Horizontal, 16);
    previewBox.SetHalign(Gtk.Align.Start);

    var appIcon = Gtk.Image.New();
    appIcon.SetPixelSize(96);

    var appInfoBox = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
    appInfoBox.SetValign(Gtk.Align.Center);

    var appNameEntry = Gtk.Entry.New();
    appNameEntry.SetPlaceholderText("Application name");
    appNameEntry.SetWidthChars(30);
    appNameEntry.SetSensitive(false);

    var genericNameLabel = Gtk.Label.New("");
    genericNameLabel.SetHalign(Gtk.Align.Start);
    genericNameLabel.AddCssClass("dim-label");

    var appDescriptionLabel = Gtk.Label.New("");
    appDescriptionLabel.SetHalign(Gtk.Align.Start);
    appDescriptionLabel.SetWrap(true);

    var formatLabel = Gtk.Label.New("");
    formatLabel.SetHalign(Gtk.Align.Start);
    formatLabel.AddCssClass("dim-label");

    appInfoBox.Append(appNameEntry);
    appInfoBox.Append(genericNameLabel);
    appInfoBox.Append(appDescriptionLabel);
    appInfoBox.Append(formatLabel);

    previewBox.Append(appIcon);
    previewBox.Append(appInfoBox);

    // Install button
    var installButton = Gtk.Button.NewWithLabel("Install");
    installButton.AddCssClass("suggested-action");
    installButton.SetHalign(Gtk.Align.Start);
    installButton.SetSensitive(false);

    // Status
    var statusLabel = Gtk.Label.New("");
    statusLabel.SetHalign(Gtk.Align.Start);
    statusLabel.SetWrap(true);

    // File picker
    selectButton.OnClicked += async (_, _) =>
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
            var file = await dialog.OpenAsync(window);

            if (file is null)
                return;

            var path = file.GetPath();

            if (string.IsNullOrWhiteSpace(path))
                return;

            // Reset previous selection
            selectedFilePath = null;
            selectedMetadata = null;

            installButton.SetSensitive(false);
            appIcon.Clear();

            var result = inspector.Inspect(path);

            if (!result.IsValid)
            {
                appNameEntry.SetText(result.FileName);
                genericNameLabel.SetText("");
                appDescriptionLabel.SetText("");
                formatLabel.SetText(result.Status);

                statusLabel.SetText("This file is not a supported AppImage.");

                return;
            }

            // Extract embedded application metadata
            var metadata = metadataExtractor.Extract(path);

            selectedFilePath = path;
            selectedMetadata = metadata;

            // Update preview
            appNameEntry.SetText(metadata.Name);
            appNameEntry.SetSensitive(true);
            genericNameLabel.SetText(metadata.GenericName);
            appDescriptionLabel.SetText(metadata.Comment);
            formatLabel.SetText(result.Format);

            if (!string.IsNullOrWhiteSpace(metadata.IconPath))
                appIcon.SetFromFile(metadata.IconPath);

            installButton.SetSensitive(true);
            statusLabel.SetText("Ready to install.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);

            selectedFilePath = null;
            selectedMetadata = null;

            installButton.SetSensitive(false);
            appIcon.Clear();

            statusLabel.SetText($"Could not inspect AppImage: {ex.Message}");
        }
    };

    // Installation
    installButton.OnClicked += (_, _) =>
    {
        if (selectedFilePath is null || selectedMetadata is null)
            return;

        var appName = appNameEntry.GetText().Trim();

        if (string.IsNullOrWhiteSpace(appName))
        {
            statusLabel.SetText("Please enter an application name.");
            return;
        }

        installButton.SetSensitive(false);
        selectButton.SetSensitive(false);

        var result = installer.Install(selectedFilePath, selectedMetadata, appName);

        statusLabel.SetText(result.Message);

        if (result.Success)
        {
            formatLabel.SetText("Installation completed successfully.");
        }
        else
        {
            installButton.SetSensitive(true);
        }

        selectButton.SetSensitive(true);
    };

    // Assemble
    content.Append(heading);
    content.Append(description);
    content.Append(selectButton);
    content.Append(previewBox);
    content.Append(installButton);
    content.Append(statusLabel);

    var page = Adw.ToolbarView.New();
    page.AddTopBar(header);
    page.SetContent(content);

    window.SetContent(page);
    window.Present();
};

return app.RunWithSynchronizationContext(null);

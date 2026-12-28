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

    // Application information
    var selectedFileLabel = Gtk.Label.New("No AppImage selected");
    selectedFileLabel.SetHalign(Gtk.Align.Start);
    selectedFileLabel.SetWrap(true);

    var formatLabel = Gtk.Label.New("");
    formatLabel.SetHalign(Gtk.Align.Start);
    formatLabel.AddCssClass("dim-label");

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

            var result = inspector.Inspect(path);

            selectedFilePath = result.IsValid ? path : null;

            selectedFileLabel.SetText(result.FileName);
            formatLabel.SetText(result.Status);

            installButton.SetSensitive(result.IsValid);

            statusLabel.SetText(
                result.IsValid ? "Ready to install." : "This file is not a supported AppImage."
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            statusLabel.SetText("File selection cancelled or failed.");
        }
    };

    // Installation
    installButton.OnClicked += (_, _) =>
    {
        if (selectedFilePath is null)
            return;

        installButton.SetSensitive(false);
        selectButton.SetSensitive(false);

        var result = installer.Install(selectedFilePath);

        statusLabel.SetText(result.Message);

        if (result.Success)
        {
            selectedFileLabel.SetText(Path.GetFileName(result.InstalledPath));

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
    content.Append(selectedFileLabel);
    content.Append(formatLabel);
    content.Append(installButton);
    content.Append(statusLabel);

    var page = Adw.ToolbarView.New();
    page.AddTopBar(header);
    page.SetContent(content);

    window.SetContent(page);
    window.Present();
};

return app.RunWithSynchronizationContext(null);

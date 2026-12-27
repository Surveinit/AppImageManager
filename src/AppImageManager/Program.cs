using AppImageManager.Services;
using Gio;
using Gtk;

var app = Adw.Application.New("com.surveinit.appimagemanager", ApplicationFlags.FlagsNone);

var inspector = new AppImageInspector();

app.OnActivate += (sender, args) =>
{
    var application = (Adw.Application)sender;

    var window = Adw.ApplicationWindow.New(application);
    window.SetTitle("AppImage Manager");
    window.SetDefaultSize(900, 600);

    // Header
    var header = Adw.HeaderBar.New();

    var title = Gtk.Label.New("AppImage Manager");
    title.AddCssClass("title");
    header.SetTitleWidget(title);

    // Content
    var content = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
    content.SetMarginTop(24);
    content.SetMarginBottom(24);
    content.SetMarginStart(24);
    content.SetMarginEnd(24);

    var heading = Gtk.Label.New("Your applications");
    heading.AddCssClass("title-1");
    heading.SetHalign(Gtk.Align.Start);

    var description = Gtk.Label.New("Install and manage AppImages without the manual setup.");
    description.SetHalign(Gtk.Align.Start);
    description.AddCssClass("dim-label");

    var installButton = Gtk.Button.NewWithLabel("Install AppImage");
    installButton.AddCssClass("suggested-action");
    installButton.SetHalign(Gtk.Align.Start);

    var selectedFileLabel = Gtk.Label.New("No file selected");
    selectedFileLabel.SetHalign(Gtk.Align.Start);
    selectedFileLabel.AddCssClass("dim-label");

    // File picker
    installButton.OnClicked += async (_, _) =>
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

            var filePath = file.GetPath();

            if (string.IsNullOrEmpty(filePath))
                return;

            var result = inspector.Inspect(filePath);

            selectedFileLabel.SetText($"{result.FileName}\n{result.Status}");

            Console.WriteLine($"File: {result.FilePath}");
            Console.WriteLine($"Format: {result.Format}");
            Console.WriteLine($"Valid: {result.IsValid}");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            selectedFileLabel.SetText("Unable to inspect selected file.");
        }
    };

    // Assemble
    content.Append(heading);
    content.Append(description);
    content.Append(installButton);
    content.Append(selectedFileLabel);

    var page = Adw.ToolbarView.New();
    page.AddTopBar(header);
    page.SetContent(content);

    window.SetContent(page);
    window.Present();
};

return app.RunWithSynchronizationContext(null);

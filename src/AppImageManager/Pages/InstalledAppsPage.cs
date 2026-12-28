using AppImageManager.Models;
using AppImageManager.Services;

namespace AppImageManager.Pages;

public class InstalledAppsPage
{
    private readonly Adw.Application _application;
    private readonly Gtk.Window _parent;
    private readonly InstalledAppsService _service;

    private Adw.ApplicationWindow _window = null!;

    public InstalledAppsPage(
        Adw.Application application,
        Gtk.Window parent,
        InstalledAppsService service
    )
    {
        _application = application;
        _parent = parent;
        _service = service;
    }

    public void Present()
    {
        _window = Adw.ApplicationWindow.New(_application);
        _window.SetTitle("Installed Applications");
        _window.SetDefaultSize(650, 500);

        // Make this a popup belonging to the main window.
        _window.SetTransientFor(_parent);
        _window.SetModal(true);
        _window.SetDestroyWithParent(true);

        var header = Adw.HeaderBar.New();

        var title = Gtk.Label.New("Installed Applications");
        title.AddCssClass("title");
        header.SetTitleWidget(title);

        var content = Gtk.Box.New(Gtk.Orientation.Vertical, 16);
        content.SetMarginTop(20);
        content.SetMarginBottom(20);
        content.SetMarginStart(20);
        content.SetMarginEnd(20);

        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(16);
        grid.SetRowSpacing(16);
        grid.SetColumnHomogeneous(true);

        var apps = _service.GetInstalledApps();

        if (apps.Count == 0)
        {
            var emptyLabel = Gtk.Label.New("No installed applications found.");

            emptyLabel.AddCssClass("dim-label");
            content.Append(emptyLabel);
        }
        else
        {
            for (int i = 0; i < apps.Count; i++)
            {
                var app = apps[i];

                int column = i % 3;
                int row = i / 3;

                var card = CreateAppCard(app, grid);

                grid.Attach(card, column, row, 1, 1);
            }

            var scroll = Gtk.ScrolledWindow.New();
            scroll.SetVexpand(true);
            scroll.SetChild(grid);

            content.Append(scroll);
        }

        var toolbarView = Adw.ToolbarView.New();
        toolbarView.AddTopBar(header);
        toolbarView.SetContent(content);

        _window.SetContent(toolbarView);
        _window.Present();
    }

    private Gtk.Box CreateAppCard(InstalledApp app, Gtk.Grid grid)
    {
        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 12);

        card.AddCssClass("card");
        card.SetMarginTop(8);
        card.SetMarginBottom(8);
        card.SetMarginStart(8);
        card.SetMarginEnd(8);
        card.SetSizeRequest(160, 190);
        card.SetHalign(Gtk.Align.Fill);
        card.SetValign(Gtk.Align.Start);

        // Application name
        var name = Gtk.Label.New(app.Name);
        name.SetHalign(Gtk.Align.Center);
        name.SetJustify(Gtk.Justification.Center);
        name.SetWrap(true);
        name.AddCssClass("heading");

        // Application icon
        var icon = Gtk.Image.New();
        icon.SetPixelSize(64);

        if (!string.IsNullOrWhiteSpace(app.IconPath))
        {
            if (Path.IsPathRooted(app.IconPath) && File.Exists(app.IconPath))
            {
                icon.SetFromFile(app.IconPath);
            }
            else
            {
                icon.SetFromIconName(app.IconPath);
            }
        }
        else
        {
            icon.SetFromIconName("application-x-executable");
        }

        icon.SetHalign(Gtk.Align.Center);
        icon.SetValign(Gtk.Align.Center);
        icon.SetVexpand(true);

        // Remove / uninstall button
        var removeButton = Gtk.Button.NewWithLabel(
            app.IsManagedAppImage ? "Uninstall" : "Remove launcher"
        );

        removeButton.SetHalign(Gtk.Align.Fill);

        if (!app.CanRemove)
        {
            removeButton.SetLabel("System application");
            removeButton.SetSensitive(false);
        }
        else
        {
            removeButton.AddCssClass("destructive-action");

            bool confirming = false;

            removeButton.OnClicked += (_, _) =>
            {
                if (!confirming)
                {
                    confirming = true;
                    removeButton.SetLabel("Confirm?");
                    return;
                }

                try
                {
                    bool removed = _service.Remove(app);

                    if (removed)
                    {
                        grid.Remove(card);
                    }
                    else
                    {
                        confirming = false;
                        removeButton.SetLabel(
                            app.IsManagedAppImage ? "Uninstall" : "Remove launcher"
                        );
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);

                    confirming = false;
                    removeButton.SetLabel(app.IsManagedAppImage ? "Uninstall" : "Remove launcher");
                }
            };
        }

        // Name -> icon -> button
        card.Append(name);
        card.Append(icon);
        card.Append(removeButton);

        return card;
    }
}

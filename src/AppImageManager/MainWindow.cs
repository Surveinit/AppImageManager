using AppImageManager.Pages;
using AppImageManager.Services;

namespace AppImageManager;

public class MainWindow
{
    private readonly Adw.ApplicationWindow _window;

    public MainWindow(Adw.Application application)
    {
        var inspector = new AppImageInspector();
        var installer = new AppImageInstaller();
        var metadataExtractor = new AppImageMetadataExtractor();
        var installedAppsService = new InstalledAppsService();

        _window = Adw.ApplicationWindow.New(application);
        _window.SetTitle("AppImage Manager");
        _window.SetDefaultSize(900, 600);

        var header = Adw.HeaderBar.New();

        var title = Gtk.Label.New("AppImage Manager");
        title.AddCssClass("title");
        header.SetTitleWidget(title);

        var content = Gtk.Box.New(Gtk.Orientation.Vertical, 16);
        content.SetMarginTop(24);
        content.SetMarginBottom(24);
        content.SetMarginStart(32);
        content.SetMarginEnd(32);

        var installedAppsButton = Gtk.Button.NewWithLabel("Installed Applications");

        installedAppsButton.SetHalign(Gtk.Align.Start);

        installedAppsButton.OnClicked += (_, _) =>
        {
            var page = new InstalledAppsPage(application, _window, installedAppsService);

            page.Present();
        };

        var installPage = new InstallPage(inspector, installer, metadataExtractor);

        content.Append(installedAppsButton);
        content.Append(installPage.Root);

        var toolbarView = Adw.ToolbarView.New();
        toolbarView.AddTopBar(header);
        toolbarView.SetContent(content);

        _window.SetContent(toolbarView);
    }

    public void Present()
    {
        _window.Present();
    }
}

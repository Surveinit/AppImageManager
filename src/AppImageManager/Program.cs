using AppImageManager;

var app = Adw.Application.New("com.surveinit.appimagemanager", Gio.ApplicationFlags.FlagsNone);

app.OnActivate += (sender, args) =>
{
    var application = (Adw.Application)sender;
    var mainWindow = new MainWindow(application);
    mainWindow.Present();
};

return app.RunWithSynchronizationContext(null);

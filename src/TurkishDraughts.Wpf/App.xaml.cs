namespace TurkishDraughts.Wpf;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        // The mode picker is the first window. Prevent WPF from shutting the
        // application down when that dialog closes before MainWindow is shown.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var selection = new ModeSelectionWindow();
        if (selection.ShowDialog() != true)
        {
            Shutdown();
            return;
        }

        var mainWindow = new MainWindow(selection.SelectedMode);
        MainWindow = mainWindow;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        mainWindow.Show();
    }
}

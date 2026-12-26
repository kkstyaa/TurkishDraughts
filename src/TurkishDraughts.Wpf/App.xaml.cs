namespace TurkishDraughts.Wpf;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        var selection = new ModeSelectionWindow();
        if (selection.ShowDialog() != true)
        {
            Shutdown();
            return;
        }

        var mainWindow = new MainWindow(selection.SelectedMode);
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}

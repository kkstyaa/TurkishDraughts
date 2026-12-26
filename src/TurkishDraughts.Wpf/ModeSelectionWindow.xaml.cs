using System.Windows;

namespace TurkishDraughts.Wpf;

public partial class ModeSelectionWindow : Window
{
    public int SelectedMode { get; private set; }

    public ModeSelectionWindow(int selectedMode = 0)
    {
        InitializeComponent();
        SelectedMode = Math.Clamp(selectedMode, 0, 2);
        PlayerVsPlayerRadio.IsChecked = SelectedMode == 0;
        PlayerVsBotRadio.IsChecked = SelectedMode == 1;
        BotVsBotRadio.IsChecked = SelectedMode == 2;
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        SelectedMode = BotVsBotRadio.IsChecked == true ? 2 :
            PlayerVsBotRadio.IsChecked == true ? 1 : 0;
        DialogResult = true;
    }
}

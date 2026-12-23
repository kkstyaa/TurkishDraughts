using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TurkishDraughts.Core;

namespace TurkishDraughts.Wpf;

public partial class MainWindow : Window
{
    private readonly Game _game = new();

    public MainWindow()
    {
        InitializeComponent();
        RenderBoard();
        _game.StateChanged += (_, _) => RenderBoard();
    }

    private void RenderBoard()
    {
        BoardGrid.Children.Clear();
        for (var row = 0; row < Board.Size; row++)
        for (var column = 0; column < Board.Size; column++)
        {
            var position = new Position(row, column);
            var piece = _game.Board[position];
            var button = new Button
            {
                Background = new SolidColorBrush((row + column) % 2 == 0
                    ? Color.FromRgb(224, 207, 177)
                    : Color.FromRgb(139, 103, 75)),
                BorderThickness = new Thickness(0),
                FontSize = 30,
                Content = piece is null ? string.Empty :
                    piece.Color == PieceColor.White ? "●" : "●",
                Foreground = piece is null ? Brushes.Transparent :
                    piece.Color == PieceColor.White ? Brushes.White : Brushes.Black,
                Tag = position
            };
            button.Click += Cell_Click;
            BoardGrid.Children.Add(button);
        }

        StatusText.Text = $"Ход: {(_game.CurrentPlayer == PieceColor.White ? "белые" : "чёрные")}";
    }

    private Position? _selected;

    private void Cell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Position position }) return;

        if (_selected is null)
        {
            if (_game.Board[position]?.Color == _game.CurrentPlayer)
                _selected = position;
            return;
        }

        if (_game.TryMove(_selected.Value, position, out _))
            _selected = null;
        else if (_game.Board[position]?.Color == _game.CurrentPlayer)
            _selected = position;
    }

    private void NewGame_Click(object sender, RoutedEventArgs e)
    {
        _selected = null;
        _game.Reset();
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.F1)
        {
            MessageBox.Show("Выберите свою шашку, затем клетку назначения. Взятие обязательно.\nCtrl+S — сохранить партию; Ctrl+O — загрузить партию.",
                "Справка", MessageBoxButton.OK, MessageBoxImage.Information);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}

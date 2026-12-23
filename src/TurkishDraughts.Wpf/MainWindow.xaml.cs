using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TurkishDraughts.Core;

namespace TurkishDraughts.Wpf;

public partial class MainWindow : Window
{
    private readonly Game _game = new();
    private Position? _selected;
    private IReadOnlyList<Position> _legalMoves = [];

    public MainWindow()
    {
        InitializeComponent();
        _game.StateChanged += (_, _) => RenderBoard();
        RenderBoard();
    }

    private void RenderBoard()
    {
        BoardGrid.Children.Clear();
        for (var row = 0; row < Board.Size; row++)
        for (var column = 0; column < Board.Size; column++)
        {
            var position = new Position(row, column);
            var piece = _game.Board[position];
            var background = (row + column) % 2 == 0
                ? Color.FromRgb(224, 207, 177)
                : Color.FromRgb(139, 103, 75);

            if (_selected == position)
                background = Color.FromRgb(219, 170, 72);
            else if (_legalMoves.Contains(position))
                background = Color.FromRgb(112, 166, 120);

            var button = new Button
            {
                Background = new SolidColorBrush(background),
                BorderThickness = new Thickness(0),
                FontSize = piece?.IsKing == true ? 25 : 30,
                Content = piece is null ? string.Empty : piece.IsKing ? "♛" : "●",
                Foreground = piece is null ? Brushes.Transparent :
                    piece.Color == PieceColor.White ? Brushes.White : Brushes.Black,
                Tag = position,
                ToolTip = _legalMoves.Contains(position) ? "Допустимый ход" : null
            };
            button.Click += Cell_Click;
            BoardGrid.Children.Add(button);
        }

        StatusText.Text = $"Ход: {(_game.CurrentPlayer == PieceColor.White ? "белые" : "чёрные")} · Ходов: {_game.History.Count}";
    }

    private void Cell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Position position })
            return;

        if (_selected is null)
        {
            SelectPiece(position);
            return;
        }

        if (_legalMoves.Contains(position))
        {
            var from = _selected.Value;
            _selected = null;
            _legalMoves = [];
            if (!_game.TryMove(from, position, out var error))
                MessageBox.Show(error ?? "Не удалось выполнить ход.", "Ход",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            RenderBoard();
            return;
        }

        SelectPiece(position);
    }

    private void SelectPiece(Position position)
    {
        if (_game.Board[position]?.Color == _game.CurrentPlayer)
        {
            _selected = position;
            _legalMoves = _game.GetLegalMoves(position);
        }
        else
        {
            _selected = null;
            _legalMoves = [];
        }

        RenderBoard();
    }

    private void NewGame_Click(object sender, RoutedEventArgs e)
    {
        _selected = null;
        _legalMoves = [];
        _game.Reset();
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.F1)
        {
            MessageBox.Show(
                "Выберите свою шашку, затем подсвеченную клетку назначения.\n" +
                "Взятие обязательно. F1 — эта справка.",
                "Справка", MessageBoxButton.OK, MessageBoxImage.Information);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }
}

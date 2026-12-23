using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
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
        var movablePieces = _game.Board.Pieces
            .Where(item => item.Piece.Color == _game.CurrentPlayer &&
                           _game.GetLegalMoves(item.Position).Count > 0)
            .Select(item => item.Position)
            .ToHashSet();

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
                BorderBrush = movablePieces.Contains(position)
                    ? new SolidColorBrush(Color.FromRgb(255, 215, 105))
                    : new SolidColorBrush(Color.FromRgb(55, 45, 37)),
                BorderThickness = movablePieces.Contains(position)
                    ? new Thickness(2.5) : new Thickness(0.5),
                Padding = new Thickness(0),
                Tag = position,
                ToolTip = piece is null
                    ? (_legalMoves.Contains(position) ? "Сюда можно сходить" : null)
                    : $"{(piece.Color == PieceColor.White ? "Белая" : "Чёрная")} шашка" +
                      (piece.IsKing ? " — дамка" : "")
            };

            if (piece is not null)
            {
                var pieceVisual = new Grid { Width = 56, Height = 56 };
                var disc = new Ellipse
                {
                    Width = 52,
                    Height = 52,
                    Fill = piece.Color == PieceColor.White
                        ? new LinearGradientBrush(Color.FromRgb(255, 255, 250), Color.FromRgb(190, 195, 199), 45)
                        : new LinearGradientBrush(Color.FromRgb(85, 91, 101), Color.FromRgb(25, 29, 36), 45),
                    Stroke = piece.Color == PieceColor.White
                        ? new SolidColorBrush(Color.FromRgb(120, 124, 128))
                        : new SolidColorBrush(Color.FromRgb(10, 12, 16)),
                    StrokeThickness = 2
                };
                pieceVisual.Children.Add(disc);
                if (piece.IsKing)
                {
                    pieceVisual.Children.Add(new TextBlock
                    {
                        Text = "♛",
                        FontSize = 29,
                        FontWeight = FontWeights.Bold,
                        Foreground = piece.Color == PieceColor.White
                            ? new SolidColorBrush(Color.FromRgb(75, 58, 35))
                            : Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                button.Content = pieceVisual;
            }
            button.Click += Cell_Click;
            BoardGrid.Children.Add(button);
        }

        var playerName = _game.CurrentPlayer == PieceColor.White ? "белые" : "чёрные";
        StatusText.Text = _game.IsGameOver
            ? $"Победили {(_game.Winner == PieceColor.White ? "белые" : "чёрные")}!"
            : _game.ForcedCapturePosition is not null
                ? "Продолжай взятие этой же шашкой!"
                : _selected is not null && _legalMoves.Count == 0
                    ? "У этой шашки нет доступных ходов — выбери другую"
                    : $"Ход: {playerName} · Ходов: {_game.History.Count}";
        HistoryList.ItemsSource = _game.History.Select(move =>
            $"{move.Number}. {(move.Player == PieceColor.White ? "Белые" : "Чёрные")}: " +
            $"{CellName(move.From)} → {CellName(move.To)}" +
            (move.Captured is null ? "" : " (взятие)")).ToList();
        if (HistoryList.Items.Count > 0) HistoryList.ScrollIntoView(HistoryList.Items[^1]);
    }

    private void Cell_Click(object sender, RoutedEventArgs e)
    {
        if (_game.IsGameOver)
            return;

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
            if (_game.ForcedCapturePosition is { } forcedPosition)
            {
                _selected = forcedPosition;
                _legalMoves = _game.GetLegalMoves(forcedPosition);
            }
            RenderBoard();
            if (_game.IsGameOver)
                MessageBox.Show(
                    $"Игра окончена! Победили {(_game.Winner == PieceColor.White ? "белые" : "чёрные")}!",
                    "Победа", MessageBoxButton.OK, MessageBoxImage.Information);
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

    private static string CellName(Position position) =>
        $"{(char)('A' + position.Column)}{Board.Size - position.Row}";

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "Сохранение игры (*.json)|*.json", FileName = "turkish-draughts.json" };
        if (dialog.ShowDialog() == true)
        {
            try { _game.SaveToFile(dialog.FileName); }
            catch (Exception ex) { MessageBox.Show($"Не удалось сохранить игру: {ex.Message}"); }
        }
    }

    private void Load_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Сохранение игры (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                _game.LoadFromFile(dialog.FileName);
                _selected = null;
                _legalMoves = [];
                RenderBoard();
            }
            catch (Exception ex) { MessageBox.Show($"Не удалось загрузить игру: {ex.Message}"); }
        }
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control &&
            e.Key == System.Windows.Input.Key.S)
        {
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control &&
                 e.Key == System.Windows.Input.Key.O)
        {
            Load_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.F1)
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

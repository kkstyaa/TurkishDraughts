using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Text.Json;
using Microsoft.Win32;
using TurkishDraughts.Core;

namespace TurkishDraughts.Wpf;

public partial class MainWindow : Window
{
    private readonly Game _game = new();
    private Position? _selected;
    private IReadOnlyList<Position> _legalMoves = [];
    private int? _reviewIndex;
    private bool _showHints = true;
    private bool _lightTheme;
    private bool _settingsLoaded;
    private static readonly string SettingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TurkishDraughts", "settings.json");

    public MainWindow()
    {
        InitializeComponent();
        _game.StateChanged += (_, _) => RenderBoard();
        LoadSettings();
        HintsCheckBox.IsChecked = _showHints;
        ThemeComboBox.SelectedIndex = _lightTheme ? 1 : 0;
        _settingsLoaded = true;
        ApplyTheme();
        RenderBoard();
    }

    private void RenderBoard()
    {
        BoardGrid.Children.Clear();
        var displayBoard = _reviewIndex is int reviewIndex
            ? _game.GetBoardAtHistoryIndex(reviewIndex)
            : _game.Board;
        HashSet<Position> movablePieces = _reviewIndex is null ? _game.Board.Pieces
            .Where(item => item.Piece.Color == _game.CurrentPlayer &&
                           _game.GetLegalMoves(item.Position).Count > 0)
            .Select(item => item.Position)
            .ToHashSet() : [];

        for (var row = 0; row < Board.Size; row++)
        for (var column = 0; column < Board.Size; column++)
        {
            var position = new Position(row, column);
            var piece = displayBoard[position];
            var background = _lightTheme
                ? (row + column) % 2 == 0
                    ? Color.FromRgb(246, 235, 211)
                    : Color.FromRgb(171, 126, 87)
                : (row + column) % 2 == 0
                    ? Color.FromRgb(224, 207, 177)
                    : Color.FromRgb(139, 103, 75);

            if (_selected == position)
                background = Color.FromRgb(219, 170, 72);
            else if (_showHints && _reviewIndex is null && _legalMoves.Contains(position))
                background = Color.FromRgb(112, 166, 120);

            var button = new Button
            {
                Background = new SolidColorBrush(background),
                BorderBrush = _showHints && _reviewIndex is null && movablePieces.Contains(position)
                    ? new SolidColorBrush(Color.FromRgb(255, 215, 105))
                    : new SolidColorBrush(Color.FromRgb(55, 45, 37)),
                BorderThickness = _showHints && _reviewIndex is null && movablePieces.Contains(position)
                    ? new Thickness(2.5) : new Thickness(0.5),
                Padding = new Thickness(0),
                Tag = position,
                ToolTip = piece is null
                    ? (_showHints && _reviewIndex is null && _legalMoves.Contains(position) ? "Сюда можно сходить" : null)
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
        StatusText.Text = _reviewIndex is int positionIndex
            ? $"Просмотр истории · {positionIndex} из {_game.History.Count}"
            : _game.IsGameOver
            ? $"Победили {(_game.Winner == PieceColor.White ? "белые" : "чёрные")}!"
            : _game.ForcedCapturePosition is not null
                ? "Продолжай взятие этой же шашкой!"
                : _selected is not null && _legalMoves.Count == 0
                    ? "У этой шашки нет доступных ходов — выбери другую"
                    : $"Ход: {playerName} · Ходов: {_game.History.Count}";
        HistoryList.ItemsSource = BuildHistoryEntries(_game.History);
        HistoryPositionText.Text = _reviewIndex is int currentIndex
            ? currentIndex == 0 ? "Начальная позиция" : $"После хода {currentIndex}"
            : "Текущая партия";
        if (HistoryList.Items.Count > 0 && _reviewIndex is null)
            HistoryList.ScrollIntoView(HistoryList.Items[^1]);
    }

    private void Cell_Click(object sender, RoutedEventArgs e)
    {
        if (_reviewIndex is not null || _game.IsGameOver)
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
        _reviewIndex = null;
        _selected = null;
        _legalMoves = [];
        _game.Reset();
    }

    private void PreviousHistory_Click(object sender, RoutedEventArgs e)
    {
        var current = _reviewIndex ?? _game.History.Count;
        _reviewIndex = Math.Max(0, current - 1);
        _selected = null;
        _legalMoves = [];
        RenderBoard();
    }

    private void NextHistory_Click(object sender, RoutedEventArgs e)
    {
        var current = _reviewIndex ?? _game.History.Count;
        _reviewIndex = Math.Min(_game.History.Count, current + 1);
        if (_reviewIndex == _game.History.Count)
            _reviewIndex = null;
        _selected = null;
        _legalMoves = [];
        RenderBoard();
    }

    private void ReturnToGame_Click(object sender, RoutedEventArgs e)
    {
        _reviewIndex = null;
        _selected = null;
        _legalMoves = [];
        RenderBoard();
    }

    private void Settings_Changed(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded)
            return;

        _showHints = HintsCheckBox.IsChecked == true;
        _lightTheme = ThemeComboBox.SelectedIndex == 1;
        SaveSettings();
        ApplyTheme();
        RenderBoard();
    }

    private void ApplyTheme()
    {
        var background = _lightTheme
            ? Color.FromRgb(235, 238, 242)
            : Color.FromRgb(25, 29, 36);
        var panel = _lightTheme
            ? Color.FromRgb(218, 224, 231)
            : Color.FromRgb(48, 55, 65);
        var text = _lightTheme
            ? Color.FromRgb(35, 42, 52)
            : Color.FromRgb(245, 241, 232);
        var secondary = _lightTheme
            ? Color.FromRgb(75, 84, 96)
            : Color.FromRgb(197, 204, 213);

        RootGrid.Background = new SolidColorBrush(background);
        BoardFrame.Background = new SolidColorBrush(panel);
        SidebarFrame.Background = new SolidColorBrush(panel);
        HistoryList.Background = new SolidColorBrush(
            _lightTheme ? Color.FromRgb(242, 244, 247) : Color.FromRgb(37, 43, 51));
        HistoryList.Foreground = new SolidColorBrush(text);
        var statusBrush = new SolidColorBrush(
            _lightTheme ? Color.FromRgb(130, 88, 25) : Color.FromRgb(232, 196, 119));
        StatusText.Foreground = statusBrush;
        HistoryPositionText.Foreground = statusBrush;
        HintsCheckBox.Foreground = new SolidColorBrush(text);
        foreach (var item in FindVisualTextBlocks(this))
            item.Foreground = new SolidColorBrush(item.Name == nameof(StatusText) || item.Name == nameof(HistoryPositionText)
                ? statusBrush.Color
                : item.Text == "TURKISH DRAUGHTS" || item.Text == "ИСТОРИЯ ХОДОВ" ||
                  item.Text == "НАСТРОЙКИ"
                    ? text
                    : secondary);
    }

    private static IEnumerable<TextBlock> FindVisualTextBlocks(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is TextBlock textBlock)
                yield return textBlock;
            foreach (var descendant in FindVisualTextBlocks(child))
                yield return descendant;
        }
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;
            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath));
            if (settings is null)
                return;
            _showHints = settings.ShowHints;
            _lightTheme = settings.LightTheme;
        }
        catch
        {
            _showHints = true;
            _lightTheme = false;
        }
    }

    private void SaveSettings()
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(
                new UserSettings(_showHints, _lightTheme),
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось сохранить настройки: {ex.Message}",
                "Настройки", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record UserSettings(bool ShowHints, bool LightTheme);

    private static List<string> BuildHistoryEntries(IReadOnlyList<MoveRecord> history)
    {
        var entries = new List<string>();
        var index = 0;
        var turnNumber = 1;

        while (index < history.Count)
        {
            var first = history[index];
            var player = first.Player;
            var destinations = new List<Position> { first.From, first.To };
            var captures = first.Captured is null ? 0 : 1;
            index++;

            // Несколько записей одного игрока подряд означают продолжение
            // обязательного цепного взятия одной и той же шашкой.
            while (index < history.Count &&
                   history[index].Player == player &&
                   history[index - 1].To == history[index].From &&
                   history[index - 1].Captured is not null)
            {
                destinations.Add(history[index].To);
                if (history[index].Captured is not null)
                    captures++;
                index++;
            }

            var route = string.Join(" → ", destinations.Select(CellName));
            var description = captures > 0
                ? $" (взятий: {captures})"
                : "";
            entries.Add($"{turnNumber}. {(player == PieceColor.White ? "Белые" : "Чёрные")}: {route}{description}");
            turnNumber++;
        }

        return entries;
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
                _reviewIndex = null;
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

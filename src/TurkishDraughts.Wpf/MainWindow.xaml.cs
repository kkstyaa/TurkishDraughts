using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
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
    private bool _isAnimating;
    private int _gameMode;
    private int _gameSessionVersion;
    private bool _botMatchPaused = true;
    private bool _botTurnInProgress;
    private bool _isSelectingNewGame;
    private static readonly string SettingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TurkishDraughts", "settings.json");

    public MainWindow(int gameMode)
    {
        _gameMode = gameMode;
        InitializeComponent();
        _game.StateChanged += (_, _) =>
        {
            if (!_isAnimating)
                RenderBoard();
        };
        LoadSettings();
        HintsCheckBox.IsChecked = _showHints;
        ThemeComboBox.SelectedIndex = _lightTheme ? 1 : 0;
        _settingsLoaded = true;
        ApplyTheme();
        BotPauseButton.Visibility = _gameMode == 2 ? Visibility.Visible : Visibility.Collapsed;
        BotPauseButton.Content = "Пауза роботов";
        Title = $"Turkish Draughts — {GetModeName()}";
        RenderBoard();
        Loaded += async (_, _) =>
        {
            if (_gameMode == 2)
            {
                _botMatchPaused = false;
                await RunBotTurnsAsync();
            }
        };
    }

    private readonly string?[] _renderedCellStates = new string?[Board.Size * Board.Size];

    private void RenderBoard()
    {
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
            var index = row * Board.Size + column;
            var piece = displayBoard[position];
            var isSelectedPiece = _selected == position;
            var cellState = piece is null
                ? "empty"
                : $"{piece.Color}:{piece.IsKing}:{isSelectedPiece}";

            // Создаём кнопки клеток только один раз: повторное создание всех 64
            // элементов при каждом ходе вызывало заметное мерцание доски.
            var isNewButton = index >= BoardGrid.Children.Count;
            var button = isNewButton
                ? new Button { Padding = new Thickness(0), Tag = position }
                : (Button)BoardGrid.Children[index];

            var background = _lightTheme
                ? (row + column) % 2 == 0
                    ? Color.FromRgb(246, 235, 211)
                    : Color.FromRgb(171, 126, 87)
                : (row + column) % 2 == 0
                    ? Color.FromRgb(224, 207, 177)
                    : Color.FromRgb(139, 103, 75);

            if (isSelectedPiece)
                background = Color.FromRgb(219, 170, 72);
            else if (_showHints && _reviewIndex is null && _legalMoves.Contains(position))
                background = Color.FromRgb(112, 166, 120);

            button.Background = new SolidColorBrush(background);
            button.BorderBrush = _showHints && _reviewIndex is null && movablePieces.Contains(position)
                ? new SolidColorBrush(Color.FromRgb(255, 215, 105))
                : new SolidColorBrush(Color.FromRgb(55, 45, 37));
            button.BorderThickness = _showHints && _reviewIndex is null && movablePieces.Contains(position)
                ? new Thickness(2.5) : new Thickness(0.5);
            button.ToolTip = piece is null
                ? (_showHints && _reviewIndex is null && _legalMoves.Contains(position) ? "Сюда можно сходить" : null)
                : $"{(piece.Color == PieceColor.White ? "Белая" : "Чёрная")} шашка" +
                  (piece.IsKing ? " — дамка" : "");

            if (isNewButton)
            {
                button.Click += Cell_Click;
                button.MouseEnter += (_, _) =>
                {
                    if (button.Content is FrameworkElement visual)
                        AnimatePiece(visual, 1.07);
                };
                button.MouseLeave += (_, _) =>
                {
                    if (button.Content is FrameworkElement visual)
                        AnimatePiece(visual, 1.0);
                };
                BoardGrid.Children.Add(button);
            }

            // Не пересоздаём визуал шашки, если её состояние в этой клетке
            // не изменилось. Это сохраняет стабильную отрисовку остальных фигур.
            if (_renderedCellStates[index] != cellState)
            {
                button.Content = null;
                if (piece is not null)
                {
                    var pieceVisual = new Grid
                    {
                        Width = 56,
                        Height = 56,
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        RenderTransform = new ScaleTransform(1, 1)
                    };
                    var disc = new Ellipse
                    {
                        Width = 52,
                        Height = 52,
                        Fill = piece.Color == PieceColor.White
                            ? new LinearGradientBrush(Color.FromRgb(255, 255, 250), Color.FromRgb(190, 195, 199), 45)
                            : new LinearGradientBrush(Color.FromRgb(85, 91, 101), Color.FromRgb(25, 29, 36), 45),
                        Stroke = isSelectedPiece
                            ? new SolidColorBrush(Color.FromRgb(255, 218, 125))
                            : piece.Color == PieceColor.White
                                ? new SolidColorBrush(Color.FromRgb(120, 124, 128))
                                : new SolidColorBrush(Color.FromRgb(10, 12, 16)),
                        StrokeThickness = isSelectedPiece ? 3 : 2,
                        Effect = new DropShadowEffect
                        {
                            Color = isSelectedPiece
                                ? Color.FromRgb(255, 196, 75)
                                : Color.FromRgb(0, 0, 0),
                            BlurRadius = isSelectedPiece ? 20 : 9,
                            ShadowDepth = isSelectedPiece ? 0 : 3,
                            Opacity = isSelectedPiece ? 0.9 : 0.42
                        }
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

                _renderedCellStates[index] = cellState;
            }
        }

        var playerName = _game.CurrentPlayer == PieceColor.White ? "белые" : "чёрные";
        var turnLabel = IsComputerTurn() ? $"Ход робота ({playerName})" : $"Ход: {playerName}";
        StatusText.Text = _reviewIndex is int positionIndex
            ? $"Просмотр истории · {positionIndex} из {_game.History.Count}"
            : _game.IsGameOver
            ? GetGameOverMessage()
            : _game.ForcedCapturePosition is not null
                ? "Продолжай взятие этой же шашкой!"
                : _selected is not null && _legalMoves.Count == 0
                    ? "У этой шашки нет доступных ходов — выбери другую"
                    : $"{turnLabel} · Ходов: {_game.History.Count}";
        HistoryList.ItemsSource = BuildHistoryEntries(_game.History);
        HistoryPositionText.Text = _reviewIndex is int currentIndex
            ? currentIndex == 0 ? "Начальная позиция" : $"После хода {currentIndex}"
            : "Текущая партия";
        UpdateStatistics();
        if (HistoryList.Items.Count > 0 && _reviewIndex is null)
            HistoryList.ScrollIntoView(HistoryList.Items[^1]);
    }

    private void UpdateStatistics()
    {
        var captures = _game.History.Count(move => move.Captured is not null);
        var promotions = 0;

        for (var i = 0; i < _game.History.Count; i++)
        {
            var move = _game.History[i];
            var boardBeforeMove = _game.GetBoardAtHistoryIndex(i);
            var piece = boardBeforeMove[move.From];
            if (piece is { IsKing: false } &&
                ((piece.Color == PieceColor.White && move.To.Row == 0) ||
                 (piece.Color == PieceColor.Black && move.To.Row == Board.Size - 1)))
                promotions++;
        }

        StatisticsText.Text =
            $"Ходы: {_game.History.Count} · Взятия: {captures} · Превращения в дамку: {promotions}";
    }

    private async Task AnimateMoveAsync(Position from, Position to)
    {
        var sourceIndex = from.Row * Board.Size + from.Column;
        var targetIndex = to.Row * Board.Size + to.Column;
        if (sourceIndex < 0 || sourceIndex >= BoardGrid.Children.Count ||
            targetIndex < 0 || targetIndex >= BoardGrid.Children.Count ||
            BoardGrid.Children[sourceIndex] is not Button sourceButton ||
            BoardGrid.Children[targetIndex] is not Button targetButton ||
            sourceButton.Content is not Grid pieceVisual)
            return;

        // A cell clips its content, so translating the piece inside the source
        // button makes it disappear as soon as it leaves that cell. Move the
        // actual visual into an adorner spanning the whole board instead.
        var layer = AdornerLayer.GetAdornerLayer(BoardGrid);
        if (layer is null)
            return;

        var origin = sourceButton.TransformToAncestor(BoardGrid).Transform(new Point(0, 0));
        var destination = targetButton.TransformToAncestor(BoardGrid).Transform(new Point(0, 0));
        var bounds = new Rect(origin, new Size(sourceButton.ActualWidth, sourceButton.ActualHeight));
        sourceButton.Content = null;

        var adorner = new MovingPieceAdorner(BoardGrid, pieceVisual, bounds);
        layer.Add(adorner);

        try
        {
            var translation = new TranslateTransform();
            pieceVisual.RenderTransform = translation;
            pieceVisual.RenderTransformOrigin = new Point(0.5, 0.5);
            var completion = new TaskCompletionSource();
            var xAnimation = new DoubleAnimation(destination.X - origin.X,
                TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            var yAnimation = new DoubleAnimation(destination.Y - origin.Y,
                TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            yAnimation.Completed += (_, _) => completion.TrySetResult();
            translation.BeginAnimation(TranslateTransform.XProperty, xAnimation);
            translation.BeginAnimation(TranslateTransform.YProperty, yAnimation);
            await completion.Task;
        }
        finally
        {
            layer.Remove(adorner);
            pieceVisual.BeginAnimation(OpacityProperty, null);
            pieceVisual.RenderTransform = new ScaleTransform(1, 1);
            targetButton.Content = pieceVisual;
        }
    }

    private sealed class MovingPieceAdorner : Adorner
    {
        private readonly VisualCollection _visuals;
        private readonly Grid _piece;
        private readonly Rect _bounds;

        public MovingPieceAdorner(UIElement adornedElement, Grid piece, Rect bounds)
            : base(adornedElement)
        {
            _piece = piece;
            _bounds = bounds;
            IsHitTestVisible = false;
            _visuals = new VisualCollection(this) { piece };
        }

        protected override int VisualChildrenCount => _visuals.Count;
        protected override Visual GetVisualChild(int index) => _visuals[index];

        protected override Size MeasureOverride(Size constraint)
        {
            _piece.Measure(_bounds.Size);
            return _bounds.Size;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _piece.Arrange(_bounds);
            return finalSize;
        }
    }

    private async Task AnimateCaptureAsync(Position capturedPosition)
    {
        var index = capturedPosition.Row * Board.Size + capturedPosition.Column;
        if (index < 0 || index >= BoardGrid.Children.Count ||
            BoardGrid.Children[index] is not Button button ||
            button.Content is not FrameworkElement victimVisual)
            return;

        var completion = new TaskCompletionSource();
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(170))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        var shrink = new DoubleAnimation(1, 0.55, TimeSpan.FromMilliseconds(170))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        fade.Completed += (_, _) => completion.TrySetResult();
        victimVisual.BeginAnimation(OpacityProperty, fade);
        victimVisual.RenderTransformOrigin = new Point(0.5, 0.5);
        victimVisual.RenderTransform = new ScaleTransform(1, 1);
        victimVisual.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
        victimVisual.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
        await completion.Task;
    }

    private async Task AnimatePromotionAsync(Position from)
    {
        var index = from.Row * Board.Size + from.Column;
        if (index < 0 || index >= BoardGrid.Children.Count ||
            BoardGrid.Children[index] is not Button button ||
            button.Content is not Grid pieceVisual)
            return;

        // Один мягкий импульс свечения вместо резкого мигания.
        var halo = new Ellipse
        {
            Width = 58,
            Height = 58,
            Fill = new SolidColorBrush(Color.FromArgb(38, 255, 205, 105)),
            Stroke = new SolidColorBrush(Color.FromRgb(255, 211, 125)),
            StrokeThickness = 2.5,
            Opacity = 0,
            IsHitTestVisible = false
        };
        pieceVisual.Children.Add(halo);

        var completion = new TaskCompletionSource();
        var fade = new DoubleAnimation
        {
            From = 0,
            To = 0.85,
            Duration = TimeSpan.FromMilliseconds(320),
            AutoReverse = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        fade.Completed += (_, _) => completion.TrySetResult();
        halo.BeginAnimation(OpacityProperty, fade);
        await completion.Task;

        halo.BeginAnimation(OpacityProperty, null);
        pieceVisual.Children.Remove(halo);
    }

    private Position? FindCapturedPositionForAnimation(Position from, Position to)
    {
        var dr = Math.Sign(to.Row - from.Row);
        var dc = Math.Sign(to.Column - from.Column);
        var row = from.Row + dr;
        var column = from.Column + dc;
        while (row != to.Row || column != to.Column)
        {
            var position = new Position(row, column);
            if (_game.Board[position] is { } piece && piece.Color != _game.CurrentPlayer)
                return position;
            row += dr;
            column += dc;
        }
        return null;
    }

    private static void AnimatePiece(FrameworkElement pieceVisual, double targetScale)
    {
        if (pieceVisual.RenderTransform is not ScaleTransform scale)
            return;

        var animation = new DoubleAnimation
        {
            To = targetScale,
            Duration = TimeSpan.FromMilliseconds(140),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private async void Cell_Click(object sender, RoutedEventArgs e)
    {
        if (_isAnimating || _reviewIndex is not null || _game.IsGameOver || IsComputerTurn())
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

            _isAnimating = true;
            try
            {
                var capturedPosition = FindCapturedPositionForAnimation(from, position);
                // Сначала шашка плавно перемещается через поле взятия.
                // Соперник остаётся видимым до прибытия атакующей шашки.
                await AnimateMoveAsync(from, position);
                if (capturedPosition is { } captured)
                    await AnimateCaptureAsync(captured);
                var movingPiece = _game.Board[from];
                var wasKing = movingPiece?.IsKing ?? true;
                if (!_game.TryMove(from, position, out var error))
                {
                    MessageBox.Show(error ?? "Не удалось выполнить ход.", "Ход",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else if (!wasKing && movingPiece?.IsKing == true)
                {
                    // Подсветка превращения появляется только после завершения
                    // всей цепочки взятий, когда движок действительно повысил шашку.
                    await AnimatePromotionAsync(position);
                }
            }
            finally
            {
                _isAnimating = false;
                RenderBoard();
            }
            if (_game.ForcedCapturePosition is { } forcedPosition)
            {
                _selected = forcedPosition;
                _legalMoves = _game.GetLegalMoves(forcedPosition);
            }
            RenderBoard();
            if (_game.IsGameOver)
                MessageBox.Show(GetGameOverMessage(),
                    _game.IsDraw ? "Ничья" : "Победа",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            else
                await RunBotTurnsAsync();
            return;
        }

        SelectPiece(position);
    }


    private string GetGameOverMessage() =>
        _game.IsDraw
            ? "Партия завершилась вничью."
            : $"Победили {(_game.Winner == PieceColor.White ? "белые" : "чёрные")}!";

    private void AgreeToDraw_Click(object sender, RoutedEventArgs e)
    {
        if (_game.IsGameOver) return;

        var result = MessageBox.Show(
            "Оба игрока согласны завершить партию вничью?",
            "Предложение ничьей",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;

        _game.AgreeToDraw();
        _selected = null;
        _legalMoves = [];
        RenderBoard();
        MessageBox.Show(GetGameOverMessage(), "Ничья",
            MessageBoxButton.OK, MessageBoxImage.Information);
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

    private async void NewGame_Click(object sender, RoutedEventArgs e)
    {
        // Останавливаем текущую автоматическую партию, пока открыто окно выбора.
        _gameSessionVersion++;
        _isSelectingNewGame = true;
        var wasBotMatchRunning = _gameMode == 2 && !_botMatchPaused;
        _botMatchPaused = true;

        var selection = new ModeSelectionWindow(_gameMode) { Owner = this };
        var accepted = selection.ShowDialog() == true;
        _isSelectingNewGame = false;
        if (!accepted)
        {
            _botMatchPaused = !wasBotMatchRunning;
            if (!_game.IsGameOver && IsComputerTurn() &&
                (_gameMode != 2 || !_botMatchPaused))
                await RunBotTurnsAsync();
            return;
        }

        _gameMode = selection.SelectedMode;
        _reviewIndex = null;
        _selected = null;
        _legalMoves = [];
        _botMatchPaused = _gameMode != 2;
        BotPauseButton.Visibility = _gameMode == 2 ? Visibility.Visible : Visibility.Collapsed;
        BotPauseButton.Content = "Пауза роботов";
        Title = $"Turkish Draughts — {GetModeName()}";
        _game.Reset();
        RenderBoard();

        if (_gameMode == 2)
        {
            _botMatchPaused = false;
            await RunBotTurnsAsync();
        }
    }

    private string GetModeName() => _gameMode switch
    {
        1 => "Игрок против робота",
        2 => "Робот против робота",
        _ => "Игрок против игрока"
    };

    private async void BotPause_Click(object sender, RoutedEventArgs e)
    {
        if (_gameMode != 2 || _game.IsGameOver)
            return;

        _botMatchPaused = !_botMatchPaused;
        BotPauseButton.Content = _botMatchPaused ? "Продолжить роботов" : "Пауза роботов";
        if (!_botMatchPaused)
            await RunBotTurnsAsync();
    }

    private bool IsComputerTurn() =>
        _gameMode == 2 || (_gameMode == 1 && _game.CurrentPlayer == PieceColor.Black);

    private async Task RunBotTurnsAsync()
    {
        if (_botTurnInProgress)
            return;

        _botTurnInProgress = true;
        var session = _gameSessionVersion;
        try
        {
            while (session == _gameSessionVersion &&
                   _reviewIndex is null &&
                   !_game.IsGameOver &&
                   IsComputerTurn() &&
                   (_gameMode != 2 || !_botMatchPaused))
            {
                await Task.Delay(450);
                if (session != _gameSessionVersion || _reviewIndex is not null ||
                    _game.IsGameOver || !IsComputerTurn() ||
                    (_gameMode == 2 && _botMatchPaused))
                    break;

                await PerformRandomBotMoveAsync();
            }
        }
        finally
        {
            _botTurnInProgress = false;
            // Если во время ожидания был выбран другой режим или начата новая
            // партия, запускаем робота уже для актуального состояния игры.
            if (!_isSelectingNewGame && _reviewIndex is null && !_game.IsGameOver &&
                IsComputerTurn() && (_gameMode != 2 || !_botMatchPaused))
                await RunBotTurnsAsync();
        }
    }

    private async Task PerformRandomBotMoveAsync()
    {
        // Робот использует только допустимые ходы, рассчитанные игровым движком.
        // Если началось цепное взятие, следующий сегмент выбирается для той же шашки.
        while (!_game.IsGameOver && IsComputerTurn())
        {
            var possibleMoves = _game.Board.Pieces
                .Where(item => item.Piece.Color == _game.CurrentPlayer)
                .SelectMany(item => _game.GetLegalMoves(item.Position)
                    .Select(to => (From: item.Position, To: to)))
                .ToList();

            if (possibleMoves.Count == 0)
                break;

            var move = possibleMoves[Random.Shared.Next(possibleMoves.Count)];
            _isAnimating = true;
            try
            {
                var capturedPosition = FindCapturedPositionForAnimation(move.From, move.To);
                await AnimateMoveAsync(move.From, move.To);
                if (capturedPosition is { } captured)
                    await AnimateCaptureAsync(captured);

                var movingPiece = _game.Board[move.From];
                var wasKing = movingPiece?.IsKing ?? true;
                if (_game.TryMove(move.From, move.To, out _) &&
                    !wasKing && movingPiece?.IsKing == true)
                    await AnimatePromotionAsync(move.To);
            }
            finally
            {
                _isAnimating = false;
                RenderBoard();
            }

            if (_game.IsGameOver)
            {
                MessageBox.Show(GetGameOverMessage(),
                    _game.IsDraw ? "Ничья" : "Победа",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            }

            if (_game.ForcedCapturePosition is null)
                break;
        }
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

    private async void ReturnToGame_Click(object sender, RoutedEventArgs e)
    {
        _reviewIndex = null;
        _selected = null;
        _legalMoves = [];
        RenderBoard();
        await RunBotTurnsAsync();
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
        SetThemeBrush("AppBackgroundBrush", _lightTheme ? "#EEF1F5" : "#171B24");
        SetThemeBrush("PanelBrush", _lightTheme ? "#FFFFFF" : "#222936");
        SetThemeBrush("PanelAltBrush", _lightTheme ? "#F5F7FA" : "#1C232E");
        SetThemeBrush("PrimaryTextBrush", _lightTheme ? "#202938" : "#F4F6FA");
        SetThemeBrush("SecondaryTextBrush", _lightTheme ? "#657184" : "#AAB4C3");
        SetThemeBrush("AccentBrush", _lightTheme ? "#9A672C" : "#D6A85F");
        SetThemeBrush("ControlBrush", _lightTheme ? "#E8EDF3" : "#303A49");
        SetThemeBrush("ControlBorderBrush", _lightTheme ? "#D3DAE4" : "#465366");

        RootGrid.Background = (Brush)Resources["AppBackgroundBrush"];
        BoardFrame.Background = (Brush)Resources["PanelBrush"];
        SidebarFrame.Background = (Brush)Resources["PanelBrush"];
        HistoryList.Background = (Brush)Resources["PanelAltBrush"];
        HistoryList.Foreground = (Brush)Resources["PrimaryTextBrush"];
        StatusText.Foreground = (Brush)Resources["PrimaryTextBrush"];
        HistoryPositionText.Foreground = (Brush)Resources["AccentBrush"];
        HintsCheckBox.Foreground = (Brush)Resources["PrimaryTextBrush"];
        ThemeComboBox.Foreground = (Brush)Resources["PrimaryTextBrush"];
        ThemeComboBox.Background = (Brush)Resources["ControlBrush"];
    }

    private void SetThemeBrush(string key, string hexColor)
    {
        Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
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

    private List<string> BuildHistoryEntries(IReadOnlyList<MoveRecord> history)
    {
        var entries = new List<string>();
        var index = 0;
        var turnNumber = 1;

        while (index < history.Count)
        {
            var firstIndex = index;
            var first = history[index];
            var player = first.Player;
            var destinations = new List<Position> { first.From, first.To };
            var details = new List<string>();
            AddMoveDetails(first, firstIndex, details);
            index++;

            // Несколько записей одного игрока подряд означают продолжение
            // обязательного цепного взятия одной и той же шашкой.
            while (index < history.Count &&
                   history[index].Player == player &&
                   history[index - 1].To == history[index].From &&
                   history[index - 1].Captured is not null)
            {
                destinations.Add(history[index].To);
                AddMoveDetails(history[index], index, details);
                index++;
            }

            var route = string.Join(" → ", destinations.Select(CellName));
            var extra = details.Count > 0 ? $" · {string.Join("; ", details)}" : "";
            entries.Add($"{turnNumber}. {(player == PieceColor.White ? "Белые" : "Чёрные")}: {route}{extra}");
            turnNumber++;
        }

        return entries;
    }


    private bool IsPromotionCompletedAtHistoryIndex(int historyIndex, MoveRecord move)
    {
        var boardBeforeMove = _game.GetBoardAtHistoryIndex(historyIndex);
        var piece = boardBeforeMove[move.From];
        if (piece is not { IsKing: false } ||
            !((piece.Color == PieceColor.White && move.To.Row == 0) ||
              (piece.Color == PieceColor.Black && move.To.Row == Board.Size - 1)))
            return false;

        if (historyIndex + 1 < _game.History.Count)
        {
            var next = _game.History[historyIndex + 1];
            if (move.Captured is not null && next.Player == move.Player &&
                next.From == move.To)
                return false;
        }
        return true;
    }

    private void AddMoveDetails(MoveRecord move, int historyIndex, List<string> details)
    {
        if (move.Captured is { } captured)
            details.Add($"взята шашка на {CellName(captured)}");

        if (IsPromotionCompletedAtHistoryIndex(historyIndex, move))
            details.Add($"превращение в дамку на {CellName(move.To)}");
    }

    private static string CellName(Position position) =>
        $"{(char)('A' + position.Column)}{Board.Size - position.Row}";

    private void ExportHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_game.History.Count == 0)
        {
            MessageBox.Show("В текущей партии пока нет ходов для экспорта.",
                "Экспорт истории", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "Текстовый файл (*.txt)|*.txt",
            FileName = "turkish-draughts-history.txt",
            DefaultExt = ".txt",
            AddExtension = true
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            var lines = new List<string>
            {
                "История партии — Турецкие шашки",
                $"Дата экспорта: {DateTimeOffset.Now:dd.MM.yyyy HH:mm:ss}",
                "",
                "Ходы:"
            };

            for (var i = 0; i < _game.History.Count; i++)
            {
                var move = _game.History[i];
                var playerName = move.Player == PieceColor.White ? "Белые" : "Чёрные";
                var line = $"{i + 1}. {playerName}: {CellName(move.From)} → {CellName(move.To)}";

                if (move.Captured is { } captured)
                    line += $" (взята шашка на {CellName(captured)})";

                if (IsPromotionCompletedAtHistoryIndex(i, move))
                    line += " (превращение в дамку)";

                line += $" — {move.Timestamp.ToLocalTime():dd.MM.yyyy HH:mm:ss}";
                lines.Add(line);
            }

            File.WriteAllLines(dialog.FileName, lines, System.Text.Encoding.UTF8);
            MessageBox.Show("История партии успешно экспортирована.",
                "Экспорт истории", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось экспортировать историю: {ex.Message}",
                "Экспорт истории", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "Сохранение игры (*.json)|*.json", FileName = "turkish-draughts.json" };
        if (dialog.ShowDialog() == true)
        {
            try { _game.SaveToFile(dialog.FileName); }
            catch (Exception ex) { MessageBox.Show($"Не удалось сохранить игру: {ex.Message}"); }
        }
    }

    private async void Load_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Сохранение игры (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            _gameSessionVersion++;
            try
            {
                _game.LoadFromFile(dialog.FileName);
                _reviewIndex = null;
                _selected = null;
                _legalMoves = [];
                RenderBoard();
                await RunBotTurnsAsync();
            }
            catch (Exception ex) { MessageBox.Show($"Не удалось загрузить игру: {ex.Message}"); }
        }
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        var controlPressed = System.Windows.Input.Keyboard.Modifiers ==
                            System.Windows.Input.ModifierKeys.Control;

        if (controlPressed && e.Key == System.Windows.Input.Key.S)
        {
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (controlPressed && e.Key == System.Windows.Input.Key.O)
        {
            Load_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.F1)
        {
            ShowHelp();
            e.Handled = true;
        }
        else if (ThemeComboBox.IsKeyboardFocusWithin &&
                 (e.Key == System.Windows.Input.Key.Left ||
                  e.Key == System.Windows.Input.Key.Right ||
                  e.Key == System.Windows.Input.Key.Up ||
                  e.Key == System.Windows.Input.Key.Down ||
                  e.Key == System.Windows.Input.Key.Home ||
                  e.Key == System.Windows.Input.Key.End ||
                  e.Key == System.Windows.Input.Key.Escape))
        {
            // Оставляем клавиши навигации самому ComboBox, в том числе закрытие списка по Esc.
        }
        else if (e.Key == System.Windows.Input.Key.Escape)
        {
            if (_reviewIndex is null)
            {
                if (_game.ForcedCapturePosition is { } forcedPosition)
                {
                    _selected = forcedPosition;
                    _legalMoves = _game.GetLegalMoves(forcedPosition);
                }
                else
                {
                    _selected = null;
                    _legalMoves = [];
                }
                RenderBoard();
            }
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Left)
        {
            PreviousHistory_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Right)
        {
            NextHistory_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Home)
        {
            _reviewIndex = 0;
            _selected = null;
            _legalMoves = [];
            RenderBoard();
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.End)
        {
            ReturnToGame_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    private void ShowHelp()
    {
        MessageBox.Show(
            "КАК ИГРАТЬ\n\n" +
            "• Выберите свою шашку, затем клетку назначения.\n" +
            "• Обычная шашка ходит вперёд и в стороны, но не назад.\n" +
            "• Взятие обязательно. Если после взятия можно продолжить, " +
            "нужно ходить той же шашкой.\n" +
            "• Дамка ходит по горизонтали и вертикали на любое расстояние. " +
            "При взятии она приземляется на ближайшую свободную клетку за " +
            "сбитой шашкой.\n" +
            "• При нескольких вариантах взятия нужно выбрать путь с " +
            "максимальным количеством взятых шашек. Дамка не может " +
            "развернуться на 180° во время цепного взятия.\n" +
            "• Простая шашка становится дамкой после завершения всего хода.\n\n" +
            "КЛАВИШИ\n" +
            "F1 — эта справка\n" +
            "Esc — снять выбор шашки\n" +
            "← / → — предыдущая / следующая позиция истории\n" +
            "Home — начальная позиция\n" +
            "End — вернуться к текущей игре\n" +
            "Ctrl+S — сохранить игру\n" +
            "Ctrl+O — загрузить игру",
            "Справка — Turkish Draughts",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}

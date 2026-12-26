using System.Text.Json;

namespace TurkishDraughts.Core;

public sealed class Game
{
    private readonly List<MoveRecord> _history = [];
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private (int Row, int Column)? _lastCaptureDirection;
    private bool _drawAgreed;

    public Game()
    {
        Board = new Board();
        Reset();
    }

    public Board Board { get; private set; }
    public PieceColor CurrentPlayer { get; private set; }
    public Position? ForcedCapturePosition { get; private set; }
    public bool IsDraw => _drawAgreed || IsSinglePieceEachDraw();
    public bool IsGameOver => IsDraw || GetRuleWinner() is not null;
    public PieceColor? Winner => IsDraw ? null : GetRuleWinner();
    public IReadOnlyList<MoveRecord> History => _history.AsReadOnly();
    public event EventHandler? StateChanged;

    public void AgreeToDraw()
    {
        if (IsGameOver) return;
        _drawAgreed = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public Board GetBoardAtHistoryIndex(int moveCount)
    {
        if (moveCount < 0 || moveCount > _history.Count)
            throw new ArgumentOutOfRangeException(nameof(moveCount));

        var board = new Board();
        for (var row = 1; row <= 2; row++)
        for (var column = 0; column < Board.Size; column++)
            board[new Position(row, column)] = new Piece(PieceColor.Black);
        for (var row = 5; row <= 6; row++)
        for (var column = 0; column < Board.Size; column++)
            board[new Position(row, column)] = new Piece(PieceColor.White);

        foreach (var move in _history.Take(moveCount))
        {
            var piece = board[move.From];
            if (piece is null) continue;
            if (move.Captured is { } captured) board[captured] = null;
            board[move.From] = null;
            board[move.To] = piece;
            // A capture chain is recorded as several segments. Promotion is
            // applied only when the complete turn has ended.
            var nextIsSamePlayerCapture = _history.Skip(move.Number)
                .Take(1).Any(next => next.Player == move.Player && next.Captured is not null);
            if (!nextIsSamePlayerCapture && !piece.IsKing &&
                IsPromotionRow(piece.Color, move.To.Row))
                piece.IsKing = true;
        }
        return board;
    }

    public void SaveToFile(string path)
    {
        var state = new SavedGame
        {
            CurrentPlayer = CurrentPlayer,
            ForcedCaptureRow = ForcedCapturePosition?.Row,
            ForcedCaptureColumn = ForcedCapturePosition?.Column,
            LastCaptureDirectionRow = _lastCaptureDirection?.Row,
            LastCaptureDirectionColumn = _lastCaptureDirection?.Column,
            DrawAgreed = _drawAgreed,
            Pieces = Board.Pieces.Select(item => new SavedPiece
            {
                Row = item.Position.Row,
                Column = item.Position.Column,
                Color = item.Piece.Color,
                IsKing = item.Piece.IsKing
            }).ToList(),
            History = _history.ToList()
        };
        File.WriteAllText(path, JsonSerializer.Serialize(state, JsonOptions));
    }

    public void LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var json = File.ReadAllText(path);
        var state = JsonSerializer.Deserialize<SavedGame>(json)
            ?? throw new InvalidDataException("Файл сохранения пуст или повреждён.");

        if (!Enum.IsDefined(state.CurrentPlayer) || state.Pieces is null || state.History is null)
            throw new InvalidDataException("В сохранении отсутствуют обязательные данные или указан неизвестный игрок.");

        if (state.Pieces.Count > Board.Size * Board.Size ||
            state.Pieces.Any(p => p is null || p.Row < 0 || p.Row >= Board.Size ||
                                  p.Column < 0 || p.Column >= Board.Size || !Enum.IsDefined(p.Color)) ||
            state.Pieces.GroupBy(p => (p.Row, p.Column)).Any(group => group.Count() > 1))
            throw new InvalidDataException("Некорректная расстановка фигур.");

        if (state.History.Any(move => move is null || move.Number <= 0 ||
                                      !Enum.IsDefined(move.Player) ||
                                      !move.From.IsInside || !move.To.IsInside ||
                                      (move.Captured is { } captured && !captured.IsInside)) ||
            state.History.Select(move => move.Number).Distinct().Count() != state.History.Count ||
            !state.History.Select(move => move.Number).Order().SequenceEqual(
                Enumerable.Range(1, state.History.Count)))
            throw new InvalidDataException("История ходов содержит некорректные записи.");

        var hasForcedRow = state.ForcedCaptureRow.HasValue;
        var hasForcedColumn = state.ForcedCaptureColumn.HasValue;
        if (hasForcedRow != hasForcedColumn ||
            (hasForcedRow && (state.ForcedCaptureRow!.Value < 0 ||
                              state.ForcedCaptureRow.Value >= Board.Size ||
                              state.ForcedCaptureColumn!.Value < 0 ||
                              state.ForcedCaptureColumn.Value >= Board.Size)))
            throw new InvalidDataException("Некорректная позиция обязательного продолжения взятия.");

        var hasDirectionRow = state.LastCaptureDirectionRow.HasValue;
        var hasDirectionColumn = state.LastCaptureDirectionColumn.HasValue;
        if (hasDirectionRow != hasDirectionColumn ||
            (hasDirectionRow && !IsUnitDirection(state.LastCaptureDirectionRow!.Value,
                state.LastCaptureDirectionColumn!.Value)))
            throw new InvalidDataException("Некорректное направление цепного взятия.");

        var loadedBoard = new Board();
        foreach (var item in state.Pieces)
            loadedBoard[new Position(item.Row, item.Column)] = new Piece(item.Color, item.IsKing);

        Position? loadedForcedPosition = hasForcedRow
            ? new Position(state.ForcedCaptureRow!.Value, state.ForcedCaptureColumn!.Value)
            : null;
        if (loadedForcedPosition is { } forced && loadedBoard[forced]?.Color != state.CurrentPlayer)
            throw new InvalidDataException("На позиции продолжения взятия нет шашки текущего игрока.");

        Board.Clear();
        foreach (var item in loadedBoard.Pieces)
            Board[item.Position] = new Piece(item.Piece.Color, item.Piece.IsKing);
        CurrentPlayer = state.CurrentPlayer;
        ForcedCapturePosition = loadedForcedPosition;
        _lastCaptureDirection = hasDirectionRow
            ? (state.LastCaptureDirectionRow!.Value, state.LastCaptureDirectionColumn!.Value)
            : null;
        _drawAgreed = state.DrawAgreed;
        _history.Clear();
        _history.AddRange(state.History.OrderBy(move => move.Number));
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class SavedGame
    {
        public SavedGame() { }
        public PieceColor CurrentPlayer { get; set; }
        public int? ForcedCaptureRow { get; set; }
        public int? ForcedCaptureColumn { get; set; }
        public int? LastCaptureDirectionRow { get; set; }
        public int? LastCaptureDirectionColumn { get; set; }
        public bool DrawAgreed { get; set; }
        public List<SavedPiece> Pieces { get; set; } = [];
        public List<MoveRecord> History { get; set; } = [];
    }

    private sealed class SavedPiece
    {
        public SavedPiece() { }
        public int Row { get; set; }
        public int Column { get; set; }
        public PieceColor Color { get; set; }
        public bool IsKing { get; set; }
    }

    public void Reset()
    {
        Board.Clear();
        for (var row = 1; row <= 2; row++)
        for (var column = 0; column < Board.Size; column++)
            Board[new Position(row, column)] = new Piece(PieceColor.Black);
        for (var row = 5; row <= 6; row++)
        for (var column = 0; column < Board.Size; column++)
            Board[new Position(row, column)] = new Piece(PieceColor.White);

        CurrentPlayer = PieceColor.White;
        ForcedCapturePosition = null;
        _lastCaptureDirection = null;
        _drawAgreed = false;
        _history.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<Position> GetLegalMoves(Position from)
    {
        if (IsDraw || !from.IsInside || Board[from] is not { } piece || piece.Color != CurrentPlayer)
            return [];
        if (ForcedCapturePosition is { } forced && from != forced)
            return [];

        var captures = GetCaptures(Board, from, piece,
            ForcedCapturePosition is null ? null : _lastCaptureDirection);
        if (ForcedCapturePosition is not null)
            return FilterMaximumCaptures(Board, from, piece, captures,
                _lastCaptureDirection);

        var allPieces = Board.Pieces.Where(item => item.Piece.Color == CurrentPlayer).ToList();
        var maximum = allPieces
            .SelectMany(item => GetCaptures(Board, item.Position, item.Piece, null)
                .Select(move => 1 + GetMaximumFurtherCaptures(
                    Board, item.Position, move, item.Piece, null)))
            .DefaultIfEmpty(0)
            .Max();

        if (maximum > 0)
            return FilterMaximumCaptures(Board, from, piece, captures, null, maximum);

        var moves = new List<Position>();
        foreach (var (dr, dc) in Directions(piece))
        {
            var next = new Position(from.Row + dr, from.Column + dc);
            while (next.IsInside && Board[next] is null)
            {
                moves.Add(next);
                if (!piece.IsKing) break;
                next = new Position(next.Row + dr, next.Column + dc);
            }
        }
        return moves;
    }

    public bool TryMove(Position from, Position to, out string? error)
    {
        error = null;
        if (IsGameOver)
        {
            error = "Игра уже завершена.";
            return false;
        }
        if (!from.IsInside || !to.IsInside)
        {
            error = "Клетка находится за пределами доски.";
            return false;
        }
        if (!GetLegalMoves(from).Contains(to))
        {
            error = "Недопустимый ход или взятие.";
            return false;
        }

        var piece = Board[from]!;
        var captured = FindCapturedPosition(Board, from, to, piece);
        var direction = (Math.Sign(to.Row - from.Row), Math.Sign(to.Column - from.Column));

        if (captured is { } capturedPosition)
            Board[capturedPosition] = null;

        Board[to] = piece;
        Board[from] = null;

        _history.Add(new MoveRecord(_history.Count + 1, CurrentPlayer,
            from, to, captured, DateTimeOffset.UtcNow));

        if (captured is not null)
        {
            _lastCaptureDirection = direction;
            var furtherCaptures = GetCaptures(Board, to, piece, _lastCaptureDirection);
            if (furtherCaptures.Count > 0)
            {
                ForcedCapturePosition = to;
            }
            else
            {
                FinishTurn(piece, to);
            }
        }
        else
        {
            FinishTurn(piece, to);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void FinishTurn(Piece piece, Position position)
    {
        if (!piece.IsKing && IsPromotionRow(piece.Color, position.Row))
            piece.IsKing = true;

        ForcedCapturePosition = null;
        _lastCaptureDirection = null;
        CurrentPlayer = CurrentPlayer == PieceColor.White ? PieceColor.Black : PieceColor.White;
    }

    private List<Position> FilterMaximumCaptures(
        Board board, Position from, Piece piece, List<Position> candidates,
        (int Row, int Column)? previousDirection, int? requiredMaximum = null)
    {
        if (candidates.Count == 0) return [];
        var maximum = requiredMaximum ?? candidates
            .Max(to => 1 + GetMaximumFurtherCaptures(board, from, to, piece, previousDirection));

        return candidates.Where(to =>
            1 + GetMaximumFurtherCaptures(board, from, to, piece, previousDirection) == maximum).ToList();
    }

    private int GetMaximumFurtherCaptures(
        Board board, Position from, Position to, Piece piece,
        (int Row, int Column)? previousDirection)
    {
        var captured = FindCapturedPosition(board, from, to, piece);
        if (captured is null) return 0;

        var nextBoard = board.Clone();
        nextBoard[captured.Value] = null;
        nextBoard[from] = null;
        nextBoard[to] = new Piece(piece.Color, piece.IsKing);

        var direction = (Math.Sign(to.Row - from.Row), Math.Sign(to.Column - from.Column));
        var nextMoves = GetCaptures(nextBoard, to, nextBoard[to]!, direction);
        if (nextMoves.Count == 0) return 0;

        return nextMoves.Max(next =>
            1 + GetMaximumFurtherCaptures(nextBoard, to, next, nextBoard[to]!, direction));
    }

    private static Position? FindCapturedPosition(Board board, Position from, Position to, Piece piece)
    {
        var dr = Math.Sign(to.Row - from.Row);
        var dc = Math.Sign(to.Column - from.Column);
        if (dr != 0 && dc != 0) return null;

        var row = from.Row + dr;
        var column = from.Column + dc;
        while (row != to.Row || column != to.Column)
        {
            var position = new Position(row, column);
            if (board[position] is { } found && found.Color != piece.Color)
                return position;
            row += dr;
            column += dc;
        }
        return null;
    }

    private static List<Position> GetCaptures(
        Board board, Position from, Piece piece,
        (int Row, int Column)? previousDirection)
    {
        var result = new List<Position>();
        foreach (var (dr, dc) in Directions(piece))
        {
            if (piece.IsKing && previousDirection is { } previous &&
                dr == -previous.Row && dc == -previous.Column)
                continue;

            var enemyPosition = new Position(from.Row + dr, from.Column + dc);
            if (!piece.IsKing)
            {
                var landing = new Position(enemyPosition.Row + dr, enemyPosition.Column + dc);
                if (enemyPosition.IsInside && landing.IsInside &&
                    board[enemyPosition] is { } enemy && enemy.Color != piece.Color &&
                    board[landing] is null)
                    result.Add(landing);
                continue;
            }

            var row = from.Row + dr;
            var column = from.Column + dc;
            while (new Position(row, column).IsInside && board[new Position(row, column)] is null)
            {
                row += dr;
                column += dc;
            }

            var target = new Position(row, column);
            if (!target.IsInside || board[target] is not { } targetPiece ||
                targetPiece.Color == piece.Color)
                continue;

            // In Turkish draughts the square immediately beyond the captured
            // piece must be empty; the king lands on that square.
            var landingAfterEnemy = new Position(row + dr, column + dc);
            if (landingAfterEnemy.IsInside && board[landingAfterEnemy] is null)
                result.Add(landingAfterEnemy);
        }
        return result;
    }

    private PieceColor? GetRuleWinner()
    {
        var white = Board.Pieces.Where(item => item.Piece.Color == PieceColor.White).ToList();
        var black = Board.Pieces.Where(item => item.Piece.Color == PieceColor.Black).ToList();

        if (white.Count > 1 && black.Count == 1 &&
            white.All(item => !item.Piece.IsKing) && !black[0].Piece.IsKing)
            return PieceColor.White;
        if (black.Count > 1 && white.Count == 1 &&
            black.All(item => !item.Piece.IsKing) && !white[0].Piece.IsKing)
            return PieceColor.Black;

        if (white.Count == 0) return PieceColor.Black;
        if (black.Count == 0) return PieceColor.White;

        return HasAnyLegalMove(CurrentPlayer) ? null :
            (CurrentPlayer == PieceColor.White ? PieceColor.Black : PieceColor.White);
    }

    private bool HasAnyLegalMove(PieceColor color)
    {
        if (color != CurrentPlayer) return false;
        return Board.Pieces.Any(item => item.Piece.Color == color &&
            GetLegalMoves(item.Position).Count > 0);
    }

    private bool IsSinglePieceEachDraw()
    {
        var pieces = Board.Pieces.ToList();
        return pieces.Count == 2 &&
               pieces.Count(item => item.Piece.Color == PieceColor.White) == 1 &&
               pieces.Count(item => item.Piece.Color == PieceColor.Black) == 1;
    }

    private bool IsPromotionRow(PieceColor color, int row) =>
        (color == PieceColor.White && row == 0) ||
        (color == PieceColor.Black && row == Board.Size - 1);

    private static bool IsUnitDirection(int row, int column) =>
        Math.Abs(row) + Math.Abs(column) == 1;

    private static IEnumerable<(int Row, int Column)> Directions(Piece piece)
    {
        if (piece.IsKing)
        {
            yield return (-1, 0); yield return (1, 0);
            yield return (0, -1); yield return (0, 1);
            yield break;
        }

        var forward = piece.Color == PieceColor.White ? -1 : 1;
        yield return (forward, 0);
        yield return (0, -1);
        yield return (0, 1);
    }
}

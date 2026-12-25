using System.Text.Json;

namespace TurkishDraughts.Core;

public sealed class Game
{
    private readonly List<MoveRecord> _history = [];
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public Game()
    {
        Board = new Board();
        Reset();
    }

    public Board Board { get; private set; }
    public PieceColor CurrentPlayer { get; private set; }
    public Position? ForcedCapturePosition { get; private set; }
    public bool IsGameOver => !Board.Pieces.Any(item => item.Piece.Color != CurrentPlayer) ||
        !Board.Pieces.Any(item => item.Piece.Color == CurrentPlayer &&
            GetLegalMoves(item.Position).Count > 0);
    public PieceColor? Winner => IsGameOver
        ? (CurrentPlayer == PieceColor.White ? PieceColor.Black : PieceColor.White)
        : null;
    public IReadOnlyList<MoveRecord> History => _history.AsReadOnly();
    public event EventHandler? StateChanged;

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
            if (piece is null)
                continue;

            if (move.Captured is { } captured)
                board[captured] = null;

            board[move.From] = null;
            board[move.To] = piece;
            if (!piece.IsKing &&
                ((piece.Color == PieceColor.White && move.To.Row == 0) ||
                 (piece.Color == PieceColor.Black && move.To.Row == Board.Size - 1)))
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

        // Сначала проверяем весь файл. Текущая партия не меняется,
        // пока не убедимся, что сохранение имеет корректную структуру.
        if (!Enum.IsDefined(state.CurrentPlayer) || state.Pieces is null || state.History is null)
            throw new InvalidDataException("В сохранении отсутствуют обязательные данные или указан неизвестный игрок.");

        if (state.Pieces.Count > Board.Size * Board.Size ||
            state.Pieces.Any(p => p is null || p.Row < 0 || p.Row >= Board.Size ||
                                  p.Column < 0 || p.Column >= Board.Size ||
                                  !Enum.IsDefined(p.Color)) ||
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

        var loadedBoard = new Board();
        foreach (var item in state.Pieces)
            loadedBoard[new Position(item.Row, item.Column)] = new Piece(item.Color, item.IsKing);

        Position? loadedForcedPosition = hasForcedRow
            ? new Position(state.ForcedCaptureRow!.Value, state.ForcedCaptureColumn!.Value)
            : null;
        if (loadedForcedPosition is { } forced &&
            loadedBoard[forced]?.Color != state.CurrentPlayer)
            throw new InvalidDataException("На позиции продолжения взятия нет шашки текущего игрока.");

        Board.Clear();
        foreach (var item in loadedBoard.Pieces)
            Board[item.Position] = new Piece(item.Piece.Color, item.Piece.IsKing);
        CurrentPlayer = state.CurrentPlayer;
        ForcedCapturePosition = loadedForcedPosition;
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
        _history.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<Position> GetLegalMoves(Position from)
    {
        if (!from.IsInside || Board[from] is not { } piece || piece.Color != CurrentPlayer)
            return [];
        if (ForcedCapturePosition is { } forced && from != forced)
            return [];

        var captures = GetCaptures(from, piece);
        if (captures.Count > 0) return captures;
        if (HasAnyCapture(CurrentPlayer)) return [];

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
        Position? captured = FindCapturedPosition(from, to, piece);
        if (captured is { } capturedPosition) Board[capturedPosition] = null;

        Board[to] = piece;
        Board[from] = null;
        if (!piece.IsKing &&
            ((piece.Color == PieceColor.White && to.Row == 0) ||
             (piece.Color == PieceColor.Black && to.Row == Board.Size - 1)))
            piece.IsKing = true;

        _history.Add(new MoveRecord(_history.Count + 1, CurrentPlayer,
            from, to, captured, DateTimeOffset.UtcNow));

        if (captured is not null && GetCaptures(to, piece).Count > 0)
        {
            ForcedCapturePosition = to;
        }
        else
        {
            ForcedCapturePosition = null;
            CurrentPlayer = CurrentPlayer == PieceColor.White ? PieceColor.Black : PieceColor.White;
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private Position? FindCapturedPosition(Position from, Position to, Piece piece)
    {
        var dr = Math.Sign(to.Row - from.Row);
        var dc = Math.Sign(to.Column - from.Column);
        if (dr != 0 && dc != 0) return null;
        var row = from.Row + dr;
        var column = from.Column + dc;
        while (row != to.Row || column != to.Column)
        {
            var position = new Position(row, column);
            if (Board[position] is { } found && found.Color != piece.Color)
                return position;
            row += dr;
            column += dc;
        }
        return null;
    }

    private bool HasAnyCapture(PieceColor color) =>
        Board.Pieces.Any(item => item.Piece.Color == color &&
            GetCaptures(item.Position, item.Piece).Count > 0);

    private List<Position> GetCaptures(Position from, Piece piece)
    {
        var result = new List<Position>();
        foreach (var (dr, dc) in Directions(piece))
        {
            var row = from.Row + dr;
            var column = from.Column + dc;

            if (!piece.IsKing)
            {
                var enemyPosition = new Position(row, column);
                var landing = new Position(row + dr, column + dc);
                if (enemyPosition.IsInside && landing.IsInside &&
                    Board[enemyPosition] is { } enemy && enemy.Color != piece.Color &&
                    Board[landing] is null)
                    result.Add(landing);
                continue;
            }

            Position? enemyFound = null;
            while (new Position(row, column).IsInside)
            {
                var current = new Position(row, column);
                if (Board[current] is { } occupant)
                {
                    if (enemyFound is not null || occupant.Color == piece.Color)
                        break;
                    enemyFound = current;
                }
                else if (enemyFound is not null)
                {
                    result.Add(current);
                }
                row += dr;
                column += dc;
            }
        }
        return result;
    }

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
namespace TurkishDraughts.Core;

public sealed class Game
{
    private readonly List<MoveRecord> _history = [];

    public Game()
    {
        Board = new Board();
        Reset();
    }

    public Board Board { get; private set; }
    public PieceColor CurrentPlayer { get; private set; }
    public IReadOnlyList<MoveRecord> History => _history.AsReadOnly();
    public event EventHandler? StateChanged;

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
        _history.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<Position> GetLegalMoves(Position from)
    {
        if (!from.IsInside || Board[from] is not { } piece ||
            piece.Color != CurrentPlayer)
            return [];

        var captures = GetCaptures(from, piece).ToArray();
        if (captures.Length > 0)
            return captures;

        if (HasAnyCapture(CurrentPlayer))
            return [];

        var moves = new List<Position>();
        foreach (var (dr, dc) in Directions(piece, forCapture: false))
        {
            var target = new Position(from.Row + dr, from.Column + dc);
            if (target.IsInside && Board[target] is null)
                moves.Add(target);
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

        var legalMoves = GetLegalMoves(from);
        if (!legalMoves.Contains(to))
        {
            error = "Недопустимый ход или взятие.";
            return false;
        }

        var piece = Board[from]!;
        Position? captured = null;
        var distance = Math.Abs(to.Row - from.Row) +
                       Math.Abs(to.Column - from.Column);
        if (distance == 2)
        {
            captured = new Position((from.Row + to.Row) / 2,
                                    (from.Column + to.Column) / 2);
            Board[captured.Value] = null;
        }

        Board[to] = piece;
        Board[from] = null;

        if (!piece.IsKing &&
            ((piece.Color == PieceColor.White && to.Row == 0) ||
             (piece.Color == PieceColor.Black && to.Row == Board.Size - 1)))
            piece.IsKing = true;

        _history.Add(new MoveRecord(_history.Count + 1, CurrentPlayer,
                                    from, to, captured, DateTimeOffset.UtcNow));
        CurrentPlayer = CurrentPlayer == PieceColor.White
            ? PieceColor.Black : PieceColor.White;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private bool HasAnyCapture(PieceColor color) =>
        Board.Pieces.Any(item => item.Piece.Color == color &&
                                 GetCaptures(item.Position, item.Piece).Count > 0);

    private List<Position> GetCaptures(Position from, Piece piece)
    {
        var result = new List<Position>();
        foreach (var (dr, dc) in Directions(piece, forCapture: true))
        {
            var adjacent = new Position(from.Row + dr, from.Column + dc);
            var landing = new Position(from.Row + 2 * dr, from.Column + 2 * dc);
            if (!adjacent.IsInside || !landing.IsInside)
                continue;

            if (Board[adjacent] is { } enemy &&
                enemy.Color != piece.Color && Board[landing] is null)
                result.Add(landing);
        }
        return result;
    }

    private static IEnumerable<(int Row, int Column)> Directions(
        Piece piece, bool forCapture)
    {
        if (piece.IsKing)
        {
            yield return (-1, 0);
            yield return (1, 0);
            yield return (0, -1);
            yield return (0, 1);
            yield break;
        }

        var forward = piece.Color == PieceColor.White ? -1 : 1;
        yield return (forward, 0);
        yield return (0, -1);
        yield return (0, 1);
    }
}

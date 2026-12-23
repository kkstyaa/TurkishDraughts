namespace TurkishDraughts.Core;

public sealed class Board
{
    public const int Size = 8;
    private readonly Piece?[,] _cells = new Piece?[Size, Size];

    public Piece? this[Position position]
    {
        get
        {
            Validate(position);
            return _cells[position.Row, position.Column];
        }
        internal set
        {
            Validate(position);
            _cells[position.Row, position.Column] = value;
        }
    }

    public IEnumerable<(Position Position, Piece Piece)> Pieces
    {
        get
        {
            for (var row = 0; row < Size; row++)
            for (var column = 0; column < Size; column++)
                if (_cells[row, column] is { } piece)
                    yield return (new Position(row, column), piece);
        }
    }

    public void Clear() => Array.Clear(_cells);

    public Board Clone()
    {
        var clone = new Board();
        foreach (var (position, piece) in Pieces)
            clone[position] = new Piece(piece.Color, piece.IsKing);
        return clone;
    }

    private static void Validate(Position position)
    {
        if (!position.IsInside)
            throw new ArgumentOutOfRangeException(nameof(position));
    }
}

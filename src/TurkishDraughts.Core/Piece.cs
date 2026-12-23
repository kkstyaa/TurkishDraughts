namespace TurkishDraughts.Core;

public sealed class Piece
{
    public Piece(PieceColor color, bool isKing = false)
    {
        Color = color;
        IsKing = isKing;
    }

    public PieceColor Color { get; }
    public bool IsKing { get; internal set; }
}

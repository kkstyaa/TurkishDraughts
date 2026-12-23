namespace TurkishDraughts.Core;

public readonly record struct Position(int Row, int Column)
{
    public bool IsInside => Row >= 0 && Row < Board.Size &&
                            Column >= 0 && Column < Board.Size;
}

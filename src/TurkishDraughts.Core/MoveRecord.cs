namespace TurkishDraughts.Core;

public sealed record MoveRecord(
    int Number,
    PieceColor Player,
    Position From,
    Position To,
    Position? Captured,
    DateTimeOffset Timestamp);

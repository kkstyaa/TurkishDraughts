using Xunit;
using TurkishDraughts.Core;

namespace TurkishDraughts.Tests;

public sealed class GameTests
{
    [Fact]
    public void NewGame_HasSixteenPiecesPerPlayer()
    {
        var game = new Game();

        Assert.Equal(16, game.Board.Pieces.Count(p => p.Piece.Color == PieceColor.White));
        Assert.Equal(16, game.Board.Pieces.Count(p => p.Piece.Color == PieceColor.Black));
        Assert.Equal(PieceColor.White, game.CurrentPlayer);
    }

    [Fact]
    public void WhitePiece_CanMoveForward()
    {
        var game = new Game();

        Assert.Contains(new Position(4, 0), game.GetLegalMoves(new Position(5, 0)));
    }

    [Fact]
    public void WhitePiece_CanMoveSidewaysButNotBackward()
    {
        var game = new Game();

        // Освобождаем соседнюю клетку: белые ходят, затем чёрные отвечают.
        Assert.True(game.TryMove(new Position(5, 1), new Position(4, 1), out var firstError), firstError);
        Assert.True(game.TryMove(new Position(2, 0), new Position(3, 0), out var secondError), secondError);

        // У шашки на (4, 1) боковая клетка (4, 0) свободна,
        // а клетка позади (5, 1) тоже свободна, но ход назад запрещён.
        var moves = game.GetLegalMoves(new Position(4, 1));
        Assert.Contains(new Position(4, 0), moves);
        Assert.DoesNotContain(new Position(5, 1), moves);
    }

    [Fact]
    public void SuccessfulMove_ChangesPlayerAndAddsHistory()
    {
        var game = new Game();

        var moved = game.TryMove(new Position(5, 0), new Position(4, 0), out var error);

        Assert.True(moved, error);
        Assert.Equal(PieceColor.Black, game.CurrentPlayer);
        Assert.Single(game.History);
        Assert.Equal(new Position(5, 0), game.History[0].From);
        Assert.Equal(new Position(4, 0), game.History[0].To);
    }

    [Fact]
    public void GetBoardAtHistoryIndex_ReconstructsPositionBeforeAndAfterMove()
    {
        var game = new Game();
        var from = new Position(5, 0);
        var to = new Position(4, 0);

        Assert.NotNull(game.GetBoardAtHistoryIndex(0)[from]);
        Assert.Null(game.GetBoardAtHistoryIndex(0)[to]);

        Assert.True(game.TryMove(from, to, out var error), error);

        var initialPosition = game.GetBoardAtHistoryIndex(0);
        var afterMove = game.GetBoardAtHistoryIndex(1);
        Assert.NotNull(initialPosition[from]);
        Assert.Null(initialPosition[to]);
        Assert.Null(afterMove[from]);
        Assert.Equal(PieceColor.White, afterMove[to]?.Color);
    }

    [Fact]
    public void SaveAndLoad_RestoresBoardTurnAndHistory()
    {
        var game = new Game();
        game.TryMove(new Position(5, 0), new Position(4, 0), out _);
        var path = Path.Combine(Path.GetTempPath(), $"draughts-{Guid.NewGuid():N}.json");

        try
        {
            game.SaveToFile(path);
            var restored = new Game();
            restored.LoadFromFile(path);

            Assert.Equal(PieceColor.Black, restored.CurrentPlayer);
            Assert.Single(restored.History);
            Assert.Null(restored.Board[new Position(5, 0)]);
            Assert.NotNull(restored.Board[new Position(4, 0)]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void GameEndsAndDeclaresWinner_WhenOpponentHasNoPieces()
    {
        var game = new Game();
        var path = Path.Combine(Path.GetTempPath(), $"draughts-win-{Guid.NewGuid():N}.json");

        try
        {
            var json = """
            {
              "CurrentPlayer": 0,
              "Pieces": [
                { "Row": 4, "Column": 0, "Color": 0, "IsKing": false }
              ],
              "History": []
            }
            """;
            File.WriteAllText(path, json);
            game.LoadFromFile(path);

            Assert.True(game.IsGameOver);
            Assert.Equal(PieceColor.White, game.Winner);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void CaptureChain_KeepsTurnAndForcesSamePieceUntilNoMoreCaptures()
    {
        var game = new Game();
        var path = Path.Combine(Path.GetTempPath(), $"draughts-chain-{Guid.NewGuid():N}.json");

        try
        {
            var json = """
            {
              "CurrentPlayer": 0,
              "Pieces": [
                { "Row": 4, "Column": 2, "Color": 0, "IsKing": false },
                { "Row": 7, "Column": 0, "Color": 0, "IsKing": false },
                { "Row": 3, "Column": 2, "Color": 1, "IsKing": false },
                { "Row": 2, "Column": 3, "Color": 1, "IsKing": false },
                { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
              ],
              "History": []
            }
            """;
            File.WriteAllText(path, json);
            game.LoadFromFile(path);

            Assert.True(game.TryMove(new Position(4, 2), new Position(2, 2), out var firstError), firstError);
            Assert.Equal(PieceColor.White, game.CurrentPlayer);
            Assert.Equal(new Position(2, 2), game.ForcedCapturePosition);
            Assert.Empty(game.GetLegalMoves(new Position(0, 7)));
            Assert.Contains(new Position(2, 4), game.GetLegalMoves(new Position(2, 2)));

            Assert.True(game.TryMove(new Position(2, 2), new Position(2, 4), out var secondError), secondError);
            Assert.Equal(PieceColor.Black, game.CurrentPlayer);
            Assert.Null(game.ForcedCapturePosition);
            Assert.Null(game.Board[new Position(2, 3)]);
            Assert.Null(game.Board[new Position(3, 2)]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SaveAndLoad_PreservesForcedCaptureDuringChain()
    {
        var game = new Game();
        var setupPath = Path.Combine(Path.GetTempPath(), $"draughts-setup-{Guid.NewGuid():N}.json");
        var savePath = Path.Combine(Path.GetTempPath(), $"draughts-save-{Guid.NewGuid():N}.json");

        try
        {
            File.WriteAllText(setupPath, """
            {
              "CurrentPlayer": 0,
              "Pieces": [
                { "Row": 4, "Column": 2, "Color": 0, "IsKing": false },
                { "Row": 7, "Column": 0, "Color": 0, "IsKing": false },
                { "Row": 3, "Column": 2, "Color": 1, "IsKing": false },
                { "Row": 2, "Column": 3, "Color": 1, "IsKing": false },
                { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
              ],
              "History": []
            }
            """);
            game.LoadFromFile(setupPath);
            Assert.True(game.TryMove(new Position(4, 2), new Position(2, 2), out var error), error);
            game.SaveToFile(savePath);

            var restored = new Game();
            restored.LoadFromFile(savePath);
            Assert.Equal(new Position(2, 2), restored.ForcedCapturePosition);
            Assert.Equal(PieceColor.White, restored.CurrentPlayer);
            Assert.Contains(new Position(2, 4), restored.GetLegalMoves(new Position(2, 2)));
        }
        finally
        {
            if (File.Exists(setupPath)) File.Delete(setupPath);
            if (File.Exists(savePath)) File.Delete(savePath);
        }
    }

    [Fact]
    public void Reset_ClearsHistoryAndRestoresInitialTurn()
    {
        var game = new Game();
        game.TryMove(new Position(5, 0), new Position(4, 0), out _);

        game.Reset();

        Assert.Empty(game.History);
        Assert.Equal(PieceColor.White, game.CurrentPlayer);
        Assert.NotNull(game.Board[new Position(5, 0)]);
    }
    [Fact]
    public void LoadFromFile_InvalidSave_DoesNotChangeCurrentGame()
    {
        var game = new Game();
        Assert.True(game.TryMove(new Position(5, 0), new Position(4, 0), out var moveError), moveError);
        var path = Path.Combine(Path.GetTempPath(), $"draughts-invalid-{Guid.NewGuid():N}.json");

        try
        {
            File.WriteAllText(path, """
            {
              "CurrentPlayer": 0,
              "Pieces": [
                { "Row": 4, "Column": 0, "Color": 0, "IsKing": false },
                { "Row": 4, "Column": 0, "Color": 1, "IsKing": false }
              ],
              "History": []
            }
            """);

            Assert.Throws<InvalidDataException>(() => game.LoadFromFile(path));
            Assert.Equal(PieceColor.Black, game.CurrentPlayer);
            Assert.Equal(1, game.History.Count);
            Assert.Equal(PieceColor.White, game.Board[new Position(4, 0)]?.Color);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void LoadFromFile_RejectsInvalidHistoryCoordinates()
    {
        var game = new Game();
        var path = Path.Combine(Path.GetTempPath(), $"draughts-invalid-history-{Guid.NewGuid():N}.json");

        try
        {
            File.WriteAllText(path, """
            {
              "CurrentPlayer": 0,
              "Pieces": [],
              "History": [
                { "Number": 1, "Player": 0, "From": { "Row": 8, "Column": 0 },
                  "To": { "Row": 4, "Column": 0 }, "Captured": null,
                  "Timestamp": "2026-01-01T00:00:00+00:00" }
              ]
            }
            """);

            Assert.Throws<InvalidDataException>(() => game.LoadFromFile(path));
            Assert.Equal(16, game.Board.Pieces.Count(item => item.Piece.Color == PieceColor.White));
            Assert.Equal(PieceColor.White, game.CurrentPlayer);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void King_CanMoveMultipleSquaresAlongRankAndFile()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 4, "Column": 3, "Color": 0, "IsKing": true },
            { "Row": 7, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        var moves = game.GetLegalMoves(new Position(4, 3));

        Assert.Contains(new Position(1, 3), moves);
        Assert.Contains(new Position(4, 6), moves);
        Assert.DoesNotContain(new Position(3, 2), moves);
    }

    [Fact]
    public void King_CanCaptureAtDistanceAndLandBeyondCapturedPiece()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 4, "Column": 3, "Color": 0, "IsKing": true },
            { "Row": 2, "Column": 3, "Color": 1, "IsKing": false },
            { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        var legalMoves = game.GetLegalMoves(new Position(4, 3));

        Assert.Contains(new Position(1, 3), legalMoves);
        Assert.DoesNotContain(new Position(0, 3), legalMoves);
        Assert.True(game.TryMove(new Position(4, 3), new Position(1, 3), out var error), error);
        Assert.Null(game.Board[new Position(2, 3)]);
        Assert.True(game.Board[new Position(1, 3)]?.IsKing);
        Assert.Equal(PieceColor.Black, game.CurrentPlayer);
    }

    [Fact]
    public void MandatoryCapture_BlocksOrdinaryMovesByOtherPieces()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 5, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 5, "Column": 4, "Color": 0, "IsKing": false },
            { "Row": 4, "Column": 0, "Color": 1, "IsKing": false },
            { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.Contains(new Position(3, 0), game.GetLegalMoves(new Position(5, 0)));
        Assert.Empty(game.GetLegalMoves(new Position(5, 4)));
        Assert.False(game.TryMove(new Position(5, 4), new Position(4, 4), out _));
        Assert.True(game.TryMove(new Position(5, 0), new Position(3, 0), out var error), error);
        Assert.Null(game.Board[new Position(4, 0)]);
    }


    [Fact]
    public void MandatoryCapture_RequiresPathWithMaximumNumberOfCaptures()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 5, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 5, "Column": 4, "Color": 0, "IsKing": false },
            { "Row": 4, "Column": 0, "Color": 1, "IsKing": false },
            { "Row": 3, "Column": 1, "Color": 1, "IsKing": false },
            { "Row": 4, "Column": 4, "Color": 1, "IsKing": false },
            { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.Contains(new Position(3, 0), game.GetLegalMoves(new Position(5, 0)));
        Assert.Empty(game.GetLegalMoves(new Position(5, 4)));
        Assert.False(game.TryMove(new Position(5, 4), new Position(3, 4), out _));
    }

    [Fact]
    public void King_CannotReverseDirectionDuringCaptureChain()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 4, "Column": 3, "Color": 0, "IsKing": true },
            { "Row": 3, "Column": 3, "Color": 1, "IsKing": false },
            { "Row": 5, "Column": 3, "Color": 1, "IsKing": false },
            { "Row": 2, "Column": 4, "Color": 1, "IsKing": false },
            { "Row": 0, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.Contains(new Position(2, 3), game.GetLegalMoves(new Position(4, 3)));
        // Северный путь позволяет взять две шашки, поэтому южный путь
        // с одним взятием запрещён правилом максимального боя.
        Assert.DoesNotContain(new Position(6, 3), game.GetLegalMoves(new Position(4, 3)));

        Assert.True(game.TryMove(new Position(4, 3), new Position(2, 3), out var error), error);

        Assert.Equal(new Position(2, 3), game.ForcedCapturePosition);
        Assert.Contains(new Position(2, 5), game.GetLegalMoves(new Position(2, 3)));
        Assert.DoesNotContain(new Position(6, 3), game.GetLegalMoves(new Position(2, 3)));

        var savePath = Path.Combine(Path.GetTempPath(), $"draughts-king-chain-{Guid.NewGuid():N}.json");
        try
        {
            game.SaveToFile(savePath);
            var restored = new Game();
            restored.LoadFromFile(savePath);

            Assert.Equal(new Position(2, 3), restored.ForcedCapturePosition);
            Assert.Contains(new Position(2, 5), restored.GetLegalMoves(new Position(2, 3)));
            Assert.DoesNotContain(new Position(6, 3), restored.GetLegalMoves(new Position(2, 3)));
        }
        finally
        {
            if (File.Exists(savePath)) File.Delete(savePath);
        }
    }

    [Fact]
    public void Man_ReachingPromotionRowDuringCaptureChain_RemainsManUntilChainEnds()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 2, "Column": 1, "Color": 0, "IsKing": false },
            { "Row": 7, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 1, "Column": 1, "Color": 1, "IsKing": false },
            { "Row": 0, "Column": 2, "Color": 1, "IsKing": false },
            { "Row": 7, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.True(game.TryMove(new Position(2, 1), new Position(0, 1), out var firstError), firstError);
        Assert.False(game.Board[new Position(0, 1)]!.IsKing);
        Assert.Equal(new Position(0, 1), game.ForcedCapturePosition);
        Assert.Contains(new Position(0, 3), game.GetLegalMoves(new Position(0, 1)));

        Assert.True(game.TryMove(new Position(0, 1), new Position(0, 3), out var secondError), secondError);
        Assert.True(game.Board[new Position(0, 3)]!.IsKing);
        Assert.Null(game.ForcedCapturePosition);
        Assert.Equal(PieceColor.Black, game.CurrentPlayer);
    }

    [Fact]
    public void OnePieceEach_IsDraw()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 4, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 2, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsDraw);
        Assert.True(game.IsGameOver);
        Assert.Null(game.Winner);
    }

    [Fact]
    public void MultipleSimplePiecesAgainstOneSimplePiece_WinsImmediately()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 5, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 5, "Column": 2, "Color": 0, "IsKing": false },
            { "Row": 2, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsGameOver);
        Assert.False(game.IsDraw);
        Assert.Equal(PieceColor.White, game.Winner);
    }

    [Fact]
    public void MultipleSimpleBlackPiecesAgainstOneSimpleWhitePiece_WinsForBlack()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 1,
          "Pieces": [
            { "Row": 2, "Column": 0, "Color": 1, "IsKing": false },
            { "Row": 2, "Column": 2, "Color": 1, "IsKing": false },
            { "Row": 5, "Column": 7, "Color": 0, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsGameOver);
        Assert.False(game.IsDraw);
        Assert.Equal(PieceColor.Black, game.Winner);
    }

    [Fact]
    public void MultiplePiecesIncludingAKingAgainstOneSimplePiece_DoesNotTriggerSpecialWin()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 5, "Column": 0, "Color": 0, "IsKing": false },
            { "Row": 5, "Column": 2, "Color": 0, "IsKing": true },
            { "Row": 2, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.False(game.IsGameOver);
        Assert.Null(game.Winner);
    }

    [Fact]
    public void OnePieceEach_IsDrawEvenWhenOnePieceIsKing()
    {
        var game = new Game();
        LoadPosition(game, """
        {
          "CurrentPlayer": 0,
          "Pieces": [
            { "Row": 4, "Column": 0, "Color": 0, "IsKing": true },
            { "Row": 2, "Column": 7, "Color": 1, "IsKing": false }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsDraw);
        Assert.True(game.IsGameOver);
        Assert.Null(game.Winner);
    }

    [Fact]
    public void PlayerWithNoLegalMoves_LosesEvenIfPiecesRemain()
    {
        var game = new Game();
        var pieces = string.Join(",\n", Enumerable.Range(0, 8)
            .Select(column => $"{{ \"Row\": 0, \"Column\": {column}, \"Color\": 0, \"IsKing\": false }}"));
        LoadPosition(game, $$"""
        {
          "CurrentPlayer": 0,
          "Pieces": [
            {{pieces}},
            { "Row": 7, "Column": 7, "Color": 1, "IsKing": true }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsGameOver);
        Assert.False(game.IsDraw);
        Assert.Equal(PieceColor.Black, game.Winner);
    }

    [Fact]
    public void BlackPlayerWithNoLegalMoves_LosesEvenIfPiecesRemain()
    {
        var game = new Game();
        var pieces = string.Join(",\n", Enumerable.Range(0, 8)
            .Select(column => $"{{ \"Row\": 7, \"Column\": {column}, \"Color\": 1, \"IsKing\": false }}"));
        LoadPosition(game, $$"""
        {
          "CurrentPlayer": 1,
          "Pieces": [
            {{pieces}},
            { "Row": 0, "Column": 0, "Color": 0, "IsKing": true }
          ],
          "History": []
        }
        """);

        Assert.True(game.IsGameOver);
        Assert.False(game.IsDraw);
        Assert.Equal(PieceColor.White, game.Winner);
    }

    [Fact]
    public void PlayersCanAgreeToDraw()
    {
        var game = new Game();

        game.AgreeToDraw();

        Assert.True(game.IsDraw);
        Assert.True(game.IsGameOver);
        Assert.Null(game.Winner);
        Assert.False(game.TryMove(new Position(5, 0), new Position(4, 0), out _));
    }

    private static void LoadPosition(Game game, string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"draughts-position-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, json);
            game.LoadFromFile(path);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

}

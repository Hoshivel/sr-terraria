using System.Collections.Generic;
using System.Linq;
using SrTerraria.Core;
using Xunit;

namespace SrTerraria.Core.Tests;

public sealed class AstrolabeBoardTests
{
    [Fact]
    public void AllSixPuzzles_AreSolvableWithinMoveLimit_AndCoverAllSixReactions()
    {
        var triggeredReactions = new HashSet<ReactionKind>();

        Assert.Equal(6, AstrolabeBoard.PuzzleCount);
        IReadOnlyList<PuzzleDefinition> puzzles = AstrolabeBoard.GetAllPuzzles();
        Assert.Equal(6, puzzles.Count);

        foreach (PuzzleDefinition puzzle in puzzles)
        {
            Assert.InRange(puzzle.MoveLimit, 1, 2);
            Assert.InRange(puzzle.Solution.Count, 1, puzzle.MoveLimit);
            Assert.False(string.IsNullOrWhiteSpace(AstrolabeBoard.GetPuzzleHint(puzzle.Index)));

            AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(puzzle.Index);
            Assert.Equal(BoardMode.Puzzle, board.Mode);
            Assert.Equal(puzzle.MoveLimit, board.GetMovesRemaining());

            CastResult? last = null;
            foreach (PuzzleMove move in puzzle.Solution)
            {
                last = board.CastRune(move.Rune, move.X, move.Y, move.Direction);
                Assert.True(last.Accepted, $"Move rejected in {puzzle.Id}: {last.Reason}");
                foreach (ReactionEvent ev in last.Reactions)
                {
                    triggeredReactions.Add(ev.Kind);
                }
            }

            Assert.NotNull(last);
            Assert.True(board.IsPuzzleSolved(), $"Puzzle {puzzle.Id} was not solved.");
            Assert.False(board.IsDefeated());
            Assert.True(board.GetReactionCount(puzzle.PrimaryReaction) >= 1,
                $"Puzzle {puzzle.Id} did not trigger {puzzle.PrimaryReaction}.");
        }

        Assert.Equal(6, triggeredReactions.Count);
        Assert.Contains(ReactionKind.WildfireSpread, triggeredReactions);
        Assert.Contains(ReactionKind.VineBurnDetonation, triggeredReactions);
        Assert.Contains(ReactionKind.FrostFreezeAndShatter, triggeredReactions);
        Assert.Contains(ReactionKind.SteamCloud, triggeredReactions);
        Assert.Contains(ReactionKind.RiftChasmKill, triggeredReactions);
        Assert.Contains(ReactionKind.RiftWallSlam, triggeredReactions);
    }

    [Fact]
    public void WildfireSpread_RespectsRingCap()
    {
        var board = new AstrolabeBoard();
        board.LoadPuzzle(0);
        // Extend Grass chain along row 2 from x=0 to x=5 (distance 5 from x=0).
        for (int x = 0; x < AstrolabeBoard.BoardSize; x++)
        {
            board.SetTileForTest(x, 2, TileKind.Grass);
        }

        CastResult res = board.CastRune(RuneKind.Flame, 0, 2);
        Assert.True(res.Accepted);
        Assert.Equal(TileKind.Fire, board.GetTile(0, 2));
        Assert.Equal(TileKind.Fire, board.GetTile(1, 2));
        Assert.Equal(TileKind.Fire, board.GetTile(2, 2));
        Assert.Equal(TileKind.Fire, board.GetTile(3, 2));
        Assert.Equal(TileKind.Grass, board.GetTile(4, 2));
        Assert.Equal(TileKind.Grass, board.GetTile(5, 2));
    }

    [Fact]
    public void Frost_ShattersAlreadyFrozenEnemy_AndFlameOnWaterMakesSteam()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(0);
        board.SetTileForTest(0, 0, TileKind.Water);
        board.SetTileForTest(1, 0, TileKind.Empty);
        int frozenId = board.SpawnEnemyForTest(1, 0, hp: 10, frozen: true);

        CastResult steamRes = board.CastRune(RuneKind.Flame, 0, 0);
        Assert.True(steamRes.Accepted);
        Assert.Equal(TileKind.Steam, board.GetTile(0, 0));
        Assert.Contains(steamRes.Reactions, r => r.Kind == ReactionKind.SteamCloud);

        board.LoadPuzzle(1); // 2 moves
        int id = board.SpawnEnemyForTest(0, 0, hp: 10, frozen: true);
        Assert.True(id > 0 && frozenId > 0);
        CastResult frostRes = board.CastRune(RuneKind.Frost, 0, 0);
        Assert.True(frostRes.Accepted);
        Assert.Contains(frostRes.Reactions, r => r.Kind == ReactionKind.FrostFreezeAndShatter);
        EnemySnapshot enemy = board.GetEnemies().Single(e => e.Id == id);
        Assert.Equal(3, enemy.Hp); // 10 - 2 direct - 5 shatter
        Assert.False(enemy.Frozen);
    }

    [Fact]
    public void EndlessMode_IsDeterministic_TriggersRelicDraft_AndAdvancesWave()
    {
        var a = new AstrolabeBoard();
        var b = new AstrolabeBoard();
        a.StartEndless(12345);
        b.StartEndless(12345);

        Assert.Equal(1, a.Wave);
        Assert.Equal(a.GetEnemies().Select(e => (e.X, e.Y, e.Hp)), b.GetEnemies().Select(e => (e.X, e.Y, e.Hp)));
        for (int x = 0; x < AstrolabeBoard.BoardSize; x++)
        {
            for (int y = 0; y < AstrolabeBoard.BoardSize; y++)
            {
                Assert.Equal(a.GetTile(x, y), b.GetTile(x, y));
            }
        }

        // Clear wave 1 deterministically by casting Flame/Frost onto enemies until defeated.
        var board = new AstrolabeBoard();
        board.StartEndless(777);
        int safety = 0;
        while (!board.IsRelicDraftPending() && safety++ < 20)
        {
            EnemySnapshot? alive = board.GetEnemies().FirstOrDefault(e => e.Alive);
            Assert.NotNull(alive);
            board.SetTileForTest(alive!.X, alive.Y, TileKind.Vine);
            CastResult r = board.CastRune(RuneKind.Flame, alive.X, alive.Y);
            Assert.True(r.Accepted);
        }

        Assert.True(board.IsRelicDraftPending());
        IReadOnlyList<RelicKind> choices = board.GetRelicDraftChoices();
        Assert.Equal(3, choices.Count);
        Assert.Equal(3, choices.Distinct().Count());

        // Reject casting while draft is pending.
        Assert.False(board.CastRune(RuneKind.Flame, 0, 0).Accepted);

        // Apply first relic and verify wave advances.
        RelicKind picked = choices[0];
        Assert.True(board.ApplyRelic(picked));
        Assert.False(board.IsRelicDraftPending());
        Assert.Equal(2, board.Wave);
        Assert.True(board.HasRelic(picked));
        Assert.Equal(1, board.GetRelicCount(picked));

        if (picked == RelicKind.GaleStride)
        {
            Assert.Equal(8, board.GetMovesRemaining());
        }
        else if (picked == RelicKind.WildfireAmp)
        {
            Assert.Equal(5, board.WildfireRingCap);
        }
    }

    [Fact]
    public void EdgeCases_OutOfBounds_WallOnOccupied_AndDefeat()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(5);
        Assert.False(board.CastRune(RuneKind.Flame, -1, 0).Accepted);
        Assert.False(board.CastRune(RuneKind.Flame, 6, 0).Accepted);
        Assert.False(board.CastRune(RuneKind.Wall, 2, 3).Accepted); // occupied by enemy

        // Burn both moves without killing enemy -> defeated.
        Assert.True(board.CastRune(RuneKind.Frost, 0, 0).Accepted);
        Assert.True(board.CastRune(RuneKind.Frost, 0, 0).Accepted);
        Assert.True(board.IsDefeated());
        Assert.False(board.IsPuzzleSolved());
        Assert.False(board.CastRune(RuneKind.Flame, 2, 3).Accepted);
    }

    [Fact]
    public void PuzzleIndexOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AstrolabeBoard.CreatePuzzle(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AstrolabeBoard.CreatePuzzle(AstrolabeBoard.PuzzleCount));
    }

    [Fact]
    public void CastRune_InvalidDirectionOrRune_LeavesBoardUntouched()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(4);
        int movesBefore = board.GetMovesRemaining();
        EnemySnapshot enemyBefore = board.GetEnemies().Single();

        CastResult badDir = board.CastRune(RuneKind.Rift, 2, 3, (Direction)99);
        Assert.False(badDir.Accepted);
        Assert.Equal(movesBefore, board.GetMovesRemaining());
        Assert.Equal(enemyBefore.Hp, board.GetEnemies().Single().Hp);
        Assert.Equal(enemyBefore.X, board.GetEnemies().Single().X);

        CastResult badRune = board.CastRune((RuneKind)99, 2, 3);
        Assert.False(badRune.Accepted);
        Assert.Equal(movesBefore, board.GetMovesRemaining());
    }

    [Fact]
    public void Rift_StopsBeforeAnotherEnemy_WithoutStacking()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(5);
        // Existing enemy at (2,3) with 6 HP; place blocker at (4,3) with 10 HP.
        int blockerId = board.SpawnEnemyForTest(4, 3, hp: 10);

        CastResult res = board.CastRune(RuneKind.Rift, 2, 3, Direction.East);
        Assert.True(res.Accepted);
        Assert.Contains(res.Reactions, r => r.Kind == ReactionKind.RiftWallSlam);

        EnemySnapshot moved = board.GetEnemies().Single(e => e.Id != blockerId);
        EnemySnapshot blocker = board.GetEnemies().Single(e => e.Id == blockerId);
        Assert.Equal(3, moved.X);
        Assert.Equal(4, blocker.X);
        Assert.True(moved.Stunned);
        Assert.Equal(4, moved.Hp); // 6 - 1 pulse - 1 collision
        Assert.Equal(10, blocker.Hp);
    }

    [Fact]
    public void FlameOnVine_SpreadsWildfireToAdjacentGrass()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(1);
        board.SetTileForTest(3, 3, TileKind.Vine);
        board.SetTileForTest(4, 3, TileKind.Grass);

        CastResult res = board.CastRune(RuneKind.Flame, 3, 3);
        Assert.True(res.Accepted);
        Assert.Contains(res.Reactions, r => r.Kind == ReactionKind.VineBurnDetonation);
        Assert.Contains(res.Reactions, r => r.Kind == ReactionKind.WildfireSpread);
        Assert.Equal(TileKind.Fire, board.GetTile(4, 3));
    }

    [Fact]
    public void TestHelpers_ReportProperParamNameForOutOfRangeY()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(0);
        var ex1 = Assert.Throws<ArgumentOutOfRangeException>(() => board.SetTileForTest(0, -1, TileKind.Grass));
        Assert.Equal("y", ex1.ParamName);
        var ex2 = Assert.Throws<ArgumentOutOfRangeException>(() => board.SpawnEnemyForTest(0, 99, 5));
        Assert.Equal("y", ex2.ParamName);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using SrTerraria.Core;
using Xunit;

namespace SrTerraria.Core.Tests;

public sealed class AstrolabeBoardTests
{
    [Fact]
    public void AllEightTrials_AreSolvableAtPar_Achieve24Stars_AndCoverAllSixReactions()
    {
        var triggeredReactions = new HashSet<ReactionKind>();

        Assert.Equal(8, AstrolabeBoard.PuzzleCount);
        Assert.Equal(24, AstrolabeBoard.MaxTotalStars);

        IReadOnlyList<PuzzleDefinition> puzzles = AstrolabeBoard.GetAllPuzzles();
        Assert.Equal(8, puzzles.Count);

        var trackerBoard = new AstrolabeBoard();
        foreach (PuzzleDefinition puzzle in puzzles)
        {
            Assert.InRange(puzzle.ParMoves, 2, 3);
            Assert.Equal(puzzle.ParMoves, puzzle.Solution.Count);
            Assert.True(puzzle.MoveLimit >= puzzle.ParMoves + 2);
            Assert.False(string.IsNullOrWhiteSpace(AstrolabeBoard.GetPuzzleHint(puzzle.Index)));

            trackerBoard.LoadPuzzle(puzzle.Index);
            Assert.Equal(BoardMode.Puzzle, trackerBoard.Mode);
            Assert.Equal(puzzle.MoveLimit, trackerBoard.GetMovesRemaining());

            CastResult? last = null;
            foreach (PuzzleMove move in puzzle.Solution)
            {
                last = trackerBoard.CastRune(move.Rune, move.X, move.Y, move.Direction);
                Assert.True(last.Accepted, $"Move rejected in {puzzle.Id}: {last.Reason}");
                foreach (ReactionEvent ev in last.Reactions)
                {
                    triggeredReactions.Add(ev.Kind);
                }
            }

            Assert.NotNull(last);
            Assert.True(trackerBoard.IsPuzzleSolved(), $"Trial {puzzle.Id} was not solved.");
            Assert.False(trackerBoard.IsDefeated());
            Assert.Equal(3, last!.StarsEarned);
            Assert.Equal(3, trackerBoard.GetTrialBestStars(puzzle.Index));
            Assert.True(trackerBoard.GetReactionCount(puzzle.PrimaryReaction) >= 1,
                $"Trial {puzzle.Id} did not trigger {puzzle.PrimaryReaction}.");
        }

        Assert.Equal(24, trackerBoard.GetTotalBestStars());
        Assert.Equal(6, triggeredReactions.Count);
        Assert.Contains(ReactionKind.WildfireSpread, triggeredReactions);
        Assert.Contains(ReactionKind.VineBurnDetonation, triggeredReactions);
        Assert.Contains(ReactionKind.FrostFreezeAndShatter, triggeredReactions);
        Assert.Contains(ReactionKind.SteamCloud, triggeredReactions);
        Assert.Contains(ReactionKind.RiftChasmKill, triggeredReactions);
        Assert.Contains(ReactionKind.RiftWallSlam, triggeredReactions);
    }

    [Fact]
    public void AllEightTrials_ExhaustiveDfsProvesZeroSubParCheese()
    {
        // Lossless exhaustive DFS over EVERY legal (Rune, X, Y, Direction) move up to depth (ParMoves - 1).
        // Exact canonical state memoization preserves 100% completeness with zero heuristic pruning.
        RuneKind[] nonRiftRunes = { RuneKind.Flame, RuneKind.Frost, RuneKind.Wall, RuneKind.Vine };
        Direction[] allDirs = { Direction.North, Direction.East, Direction.South, Direction.West };

        foreach (PuzzleDefinition trial in AstrolabeBoard.GetAllPuzzles())
        {
            int maxCheeseDepth = trial.ParMoves - 1;
            AstrolabeBoard root = AstrolabeBoard.CreatePuzzle(trial.Index);
            var visitedBestDepth = new Dictionary<string, int>();

            bool HasSubParSolution(AstrolabeBoard state, int depth)
            {
                if (state.IsPuzzleSolved())
                {
                    return true;
                }
                if (depth >= maxCheeseDepth)
                {
                    return false;
                }

                string key = state.ComputeCanonicalStateKey();
                if (visitedBestDepth.TryGetValue(key, out int prevDepth) && prevDepth <= depth)
                {
                    return false;
                }
                visitedBestDepth[key] = depth;

                for (int y = 0; y < AstrolabeBoard.BoardSize; y++)
                {
                    for (int x = 0; x < AstrolabeBoard.BoardSize; x++)
                    {
                        foreach (RuneKind rk in nonRiftRunes)
                        {
                            AstrolabeBoard next = state.CloneForSearch();
                            CastResult res = next.CastRune(rk, x, y);
                            if (!res.Accepted)
                            {
                                continue;
                            }
                            if (res.Solved || HasSubParSolution(next, depth + 1))
                            {
                                return true;
                            }
                        }

                        // Rift only affects tiles with an alive enemy, but testing all 4 directions on occupied tiles
                        // and empty tiles is still exact because empty Rift never alters state.
                        bool hasEnemy = state.GetEnemies().Any(e => e.Alive && e.X == x && e.Y == y);
                        if (hasEnemy)
                        {
                            foreach (Direction dir in allDirs)
                            {
                                AstrolabeBoard next = state.CloneForSearch();
                                CastResult res = next.CastRune(RuneKind.Rift, x, y, dir);
                                if (!res.Accepted)
                                {
                                    continue;
                                }
                                if (res.Solved || HasSubParSolution(next, depth + 1))
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }

                return false;
            }

            Assert.False(
                HasSubParSolution(root, 0),
                $"Sub-par cheese detected in {trial.Id} (Par={trial.ParMoves}): solvable in <= {maxCheeseDepth} moves!");
        }
    }

    [Fact]
    public void TrialUndoAndReset_RestoreExactState_AndScoreStarsCorrectly()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(1); // Par 2, Limit 4
        string initialKey = board.ComputeCanonicalStateKey();

        // Spend 1 wasted move -> then solve in 3 total moves (Par + 1 => 2 stars).
        Assert.True(board.CastRune(RuneKind.Frost, 0, 0).Accepted);
        Assert.True(board.CanUndo);
        Assert.Equal(1, board.UndoDepth);

        // Undo brings back exact initial board state.
        Assert.True(board.Undo());
        Assert.False(board.CanUndo);
        Assert.Equal(initialKey, board.ComputeCanonicalStateKey());
        Assert.Equal(4, board.GetMovesRemaining());
        Assert.Equal(0, board.MovesUsed);

        // Now waste 1 move, then solve -> 2 stars.
        Assert.True(board.CastRune(RuneKind.Frost, 0, 0).Accepted);
        Assert.True(board.CastRune(RuneKind.Vine, 3, 3).Accepted);
        CastResult res2Star = board.CastRune(RuneKind.Flame, 3, 3);
        Assert.True(res2Star.Solved);
        Assert.Equal(2, res2Star.StarsEarned);
        Assert.Equal(2, board.GetTrialBestStars(1));

        // Reset preserves best stars and clears undo stack.
        board.ResetCurrentTrial();
        Assert.False(board.CanUndo);
        Assert.Equal(2, board.GetTrialBestStars(1));

        // Solve at Par (2 moves) upgrades best stars to 3.
        Assert.True(board.CastRune(RuneKind.Vine, 3, 3).Accepted);
        CastResult res3Star = board.CastRune(RuneKind.Flame, 3, 3);
        Assert.True(res3Star.Solved);
        Assert.Equal(3, res3Star.StarsEarned);
        Assert.Equal(3, board.GetTrialBestStars(1));
    }

    [Fact]
    public void WildfireSpread_RespectsRingCap()
    {
        var board = new AstrolabeBoard();
        board.LoadPuzzle(0);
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
    public void Frost_ShattersAlreadyFrozenEnemy_AndFlameOnWaterMakesSteamWithShock()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(0);
        board.SetTileForTest(0, 0, TileKind.Water);
        int wetId = board.SpawnEnemyForTest(0, 0, hp: 10);

        CastResult steamRes = board.CastRune(RuneKind.Flame, 0, 0);
        Assert.True(steamRes.Accepted);
        Assert.Equal(TileKind.Steam, board.GetTile(0, 0));
        Assert.Contains(steamRes.Reactions, r => r.Kind == ReactionKind.SteamCloud);
        EnemySnapshot wet = board.GetEnemies().Single(e => e.Id == wetId);
        Assert.Equal(4, wet.Hp); // 10 - 2 direct - 4 steam thermal shock

        board.LoadPuzzle(1);
        int id = board.SpawnEnemyForTest(0, 0, hp: 10, frozen: true);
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
        Assert.False(board.CastRune(RuneKind.Flame, 0, 0).Accepted);

        RelicKind picked = choices[0];
        Assert.True(board.ApplyRelic(picked));
        Assert.False(board.IsRelicDraftPending());
        Assert.Equal(2, board.Wave);
        Assert.True(board.HasRelic(picked));
        Assert.Equal(1, board.GetRelicCount(picked));
    }

    [Fact]
    public void EdgeCases_OutOfBounds_WallOnOccupiedOrHighGround_AndDefeat()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(5); // Limit 4
        board.SetTileForTest(1, 1, TileKind.HighGround);
        Assert.False(board.CastRune(RuneKind.Flame, -1, 0).Accepted);
        Assert.False(board.CastRune(RuneKind.Flame, 6, 0).Accepted);
        Assert.False(board.CastRune(RuneKind.Wall, 2, 3).Accepted);
        Assert.False(board.CastRune(RuneKind.Wall, 1, 1).Accepted);

        for (int i = 0; i < 4; i++)
        {
            Assert.True(board.CastRune(RuneKind.Frost, 0, 0).Accepted);
        }

        Assert.True(board.IsDefeated());
        Assert.False(board.IsPuzzleSolved());
        Assert.False(board.CastRune(RuneKind.Flame, 2, 3).Accepted);

        // Undo can rescue from defeat!
        Assert.True(board.Undo());
        Assert.False(board.IsDefeated());
        Assert.Equal(1, board.GetMovesRemaining());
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
        Assert.False(board.CastRune(RuneKind.Rift, 2, 1, (Direction)99).Accepted);
        Assert.Equal(movesBefore, board.GetMovesRemaining());
        Assert.False(board.CastRune((RuneKind)99, 2, 1).Accepted);
        Assert.Equal(movesBefore, board.GetMovesRemaining());
    }

    [Fact]
    public void Rift_StopsBeforeAnotherEnemy_WithoutStacking()
    {
        AstrolabeBoard board = AstrolabeBoard.CreatePuzzle(5);
        int blockerId = board.SpawnEnemyForTest(4, 3, hp: 10);

        CastResult res = board.CastRune(RuneKind.Rift, 2, 3, Direction.East);
        Assert.True(res.Accepted);
        Assert.Contains(res.Reactions, r => r.Kind == ReactionKind.RiftWallSlam);

        EnemySnapshot moved = board.GetEnemies().Single(e => e.Id != blockerId);
        EnemySnapshot blocker = board.GetEnemies().Single(e => e.Id == blockerId);
        Assert.Equal(3, moved.X);
        Assert.Equal(4, blocker.X);
        Assert.True(moved.Stunned);
        Assert.Equal(4, moved.Hp);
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

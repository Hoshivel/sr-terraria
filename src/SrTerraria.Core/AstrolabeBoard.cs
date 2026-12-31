using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SrTerraria.Core;

public enum RuneKind
{
    Flame = 0,
    Frost = 1,
    Wall = 2,
    Vine = 3,
    Rift = 4,
}

public enum TileKind
{
    Empty = 0,
    Grass = 1,
    Water = 2,
    Ice = 3,
    Fire = 4,
    Stone = 5,
    Vine = 6,
    Steam = 7,
    Chasm = 8,
    HighGround = 9,
}

public enum ReactionKind
{
    WildfireSpread = 0,
    VineBurnDetonation = 1,
    FrostFreezeAndShatter = 2,
    SteamCloud = 3,
    RiftChasmKill = 4,
    RiftWallSlam = 5,
}

public enum Direction
{
    North = 0,
    East = 1,
    South = 2,
    West = 3,
}

public enum RelicKind
{
    WildfireAmp = 0,
    PermafrostShatter = 1,
    GaleStride = 2,
    DoubleKnockback = 3,
}

public enum BoardMode
{
    Puzzle = 0,
    Endless = 1,
}

public sealed record EnemySnapshot(
    int Id,
    int X,
    int Y,
    int Hp,
    int MaxHp,
    int ChillStacks,
    bool Frozen,
    bool Burning,
    bool Snared,
    bool Stunned,
    bool Alive);

public sealed record ReactionEvent(
    ReactionKind Kind,
    int X,
    int Y,
    int? EnemyId,
    int Damage,
    string Detail);

public sealed record PuzzleMove(
    RuneKind Rune,
    int X,
    int Y,
    Direction Direction = Direction.East);

public sealed record PuzzleDefinition(
    int Index,
    string Id,
    string Title,
    string Hint,
    int ParMoves,
    int MoveLimit,
    ReactionKind PrimaryReaction,
    IReadOnlyList<PuzzleMove> Solution);

public sealed record CastResult(
    bool Accepted,
    string Reason,
    bool Solved,
    bool Defeated,
    bool RelicDraftPending,
    int StarsEarned,
    IReadOnlyList<ReactionEvent> Reactions);

/// <summary>
/// Deterministic 6x6 Alchemy Trials (8 Par-scored puzzles, 24/24 stars, Undo/Reset)
/// and deterministic Endless Wave engine.
/// </summary>
public sealed class AstrolabeBoard
{
    public const int BoardSize = 6;
    public const int DefaultWildfireRingCap = 3;
    public const int PuzzleCount = 8;
    public const int MaxStarsPerTrial = 3;
    public const int MaxTotalStars = PuzzleCount * MaxStarsPerTrial;
    public const int SteamShockDamage = 4;

    private static readonly int[] Dx = { 0, 1, 0, -1 };
    private static readonly int[] Dy = { -1, 0, 1, 0 };

    private static readonly RelicKind[] AllRelics =
    {
        RelicKind.WildfireAmp,
        RelicKind.PermafrostShatter,
        RelicKind.GaleStride,
        RelicKind.DoubleKnockback,
    };

    private static readonly PuzzleDefinition[] Puzzles =
    {
        new PuzzleDefinition(
            0,
            "trial_wildfire_bridge",
            "Wildfire Bridge",
            "Bridge the empty gap at (3,2) with Vine, then ignite (2,2) with Flame to sweep both foes.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.WildfireSpread,
            new[]
            {
                new PuzzleMove(RuneKind.Vine, 3, 2),
                new PuzzleMove(RuneKind.Flame, 2, 2),
            }),
        new PuzzleDefinition(
            1,
            "trial_thorn_detonation",
            "Thorn Detonation",
            "Snare the foe at (3,3) with Vine first, then detonate it with Flame.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.VineBurnDetonation,
            new[]
            {
                new PuzzleMove(RuneKind.Vine, 3, 3),
                new PuzzleMove(RuneKind.Flame, 3, 3),
            }),
        new PuzzleDefinition(
            2,
            "trial_permafrost_shatter",
            "Permafrost Cascade",
            "Freeze the water and stack Chill to 3 with two Frost casts on (2,2) for Shatter burst.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.FrostFreezeAndShatter,
            new[]
            {
                new PuzzleMove(RuneKind.Frost, 2, 2),
                new PuzzleMove(RuneKind.Frost, 2, 2),
            }),
        new PuzzleDefinition(
            3,
            "trial_steam_quench",
            "Thermal Shock",
            "Ignite Grass at (2,2) to burn the eastern chain, then quench Fire with Frost for Steam Shock.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.SteamCloud,
            new[]
            {
                new PuzzleMove(RuneKind.Flame, 2, 2),
                new PuzzleMove(RuneKind.Frost, 2, 2),
            }),
        new PuzzleDefinition(
            4,
            "trial_twin_abyss",
            "Twin Abyssal Rift",
            "Push both armored foes East into their twin Chasms with Rift.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.RiftChasmKill,
            new[]
            {
                new PuzzleMove(RuneKind.Rift, 2, 1, Direction.East),
                new PuzzleMove(RuneKind.Rift, 2, 4, Direction.East),
            }),
        new PuzzleDefinition(
            5,
            "trial_barrier_slam",
            "Obsidian Barrier Slam",
            "Raise a Stone Wall at (4,3), then cast Rift East from (2,3) to slam the foe.",
            ParMoves: 2,
            MoveLimit: 4,
            ReactionKind.RiftWallSlam,
            new[]
            {
                new PuzzleMove(RuneKind.Wall, 4, 3),
                new PuzzleMove(RuneKind.Rift, 2, 3, Direction.East),
            }),
        new PuzzleDefinition(
            6,
            "trial_glacial_triad",
            "Elemental Triad",
            "Execute three isolated foes in 3 moves: Shatter (1,1), Chasm-push (4,1) East, Detonate (2,4).",
            ParMoves: 3,
            MoveLimit: 5,
            ReactionKind.FrostFreezeAndShatter,
            new[]
            {
                new PuzzleMove(RuneKind.Frost, 1, 1),
                new PuzzleMove(RuneKind.Rift, 4, 1, Direction.East),
                new PuzzleMove(RuneKind.Flame, 2, 4),
            }),
        new PuzzleDefinition(
            7,
            "trial_shattered_convergence",
            "Shattered Realms Convergence",
            "Snare and detonate (4,2) to clear the eastern flank, then Rift (2,2) South into the Chasm.",
            ParMoves: 3,
            MoveLimit: 5,
            ReactionKind.VineBurnDetonation,
            new[]
            {
                new PuzzleMove(RuneKind.Vine, 4, 2),
                new PuzzleMove(RuneKind.Flame, 4, 2),
                new PuzzleMove(RuneKind.Rift, 2, 2, Direction.South),
            }),
    };

    private sealed class Enemy
    {
        public int Id { get; init; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Hp { get; set; }
        public int MaxHp { get; init; }
        public int ChillStacks { get; set; }
        public bool Frozen { get; set; }
        public bool Burning { get; set; }
        public bool Snared { get; set; }
        public bool Stunned { get; set; }
        public bool Alive => Hp > 0;

        public Enemy Clone() => new()
        {
            Id = Id,
            X = X,
            Y = Y,
            Hp = Hp,
            MaxHp = MaxHp,
            ChillStacks = ChillStacks,
            Frozen = Frozen,
            Burning = Burning,
            Snared = Snared,
            Stunned = Stunned,
        };

        public EnemySnapshot ToSnapshot() =>
            new(Id, X, Y, Hp, MaxHp, ChillStacks, Frozen, Burning, Snared, Stunned, Alive);
    }

    private sealed class BoardUndoSnapshot
    {
        public required TileKind[,] Tiles { get; init; }
        public required int[,] SteamTimers { get; init; }
        public required List<Enemy> Enemies { get; init; }
        public required Dictionary<ReactionKind, int> ReactionCounts { get; init; }
        public required int ReactionLogCount { get; init; }
        public required int MovesRemaining { get; init; }
        public required int MovesUsed { get; init; }
        public required int Score { get; init; }
        public required bool PuzzleSolved { get; init; }
        public required bool Defeated { get; init; }
        public required int LastStarsEarned { get; init; }
    }

    private struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(int seed)
        {
            _state = unchecked((ulong)(long)seed) ^ 0x9E3779B97F4A7C15UL;
        }

        public ulong NextUInt64()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            ulong z = _state;
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            return z ^ (z >> 31);
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                return 0;
            }
            return (int)(NextUInt64() % (ulong)maxExclusive);
        }
    }

    private readonly TileKind[,] _tiles = new TileKind[BoardSize, BoardSize];
    private readonly int[,] _steamTimers = new int[BoardSize, BoardSize];
    private readonly List<Enemy> _enemies = new();
    private readonly Dictionary<ReactionKind, int> _reactionCounts = new();
    private readonly List<ReactionEvent> _reactionLog = new();
    private readonly Dictionary<RelicKind, int> _relics = new();
    private readonly List<RelicKind> _pendingDraftChoices = new();
    private readonly Stack<BoardUndoSnapshot> _undoStack = new();
    private readonly int[] _bestTrialStars = new int[PuzzleCount];

    private SplitMix64 _rng;
    private int _nextEnemyId = 1;
    private int _movesRemaining;
    private int _movesUsed;
    private int _score;
    private int _wave;
    private int _currentPuzzleIndex = -1;
    private int _wildfireRingCap = DefaultWildfireRingCap;
    private int _lastStarsEarned;
    private bool _relicDraftPending;
    private bool _puzzleSolved;
    private bool _defeated;

    public BoardMode Mode { get; private set; } = BoardMode.Puzzle;
    public int Wave => _wave;
    public int CurrentPuzzleIndex => _currentPuzzleIndex;
    public int MovesUsed => _movesUsed;
    public int LastStarsEarned => _lastStarsEarned;
    public bool CanUndo => _undoStack.Count > 0;
    public int UndoDepth => _undoStack.Count;
    public int WildfireRingCap => _wildfireRingCap + GetRelicCount(RelicKind.WildfireAmp) * 2;
    public IReadOnlyList<ReactionEvent> ReactionLog => _reactionLog;

    public AstrolabeBoard() : this(initializeDefault: true)
    {
    }

    private AstrolabeBoard(bool initializeDefault)
    {
        if (initializeDefault)
        {
            LoadPuzzle(0);
        }
    }

    public static AstrolabeBoard CreatePuzzle(int index)
    {
        var board = new AstrolabeBoard(initializeDefault: false);
        board.LoadPuzzle(index);
        return board;
    }

    public static PuzzleDefinition GetPuzzleDefinition(int index)
    {
        if (index < 0 || index >= Puzzles.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), $"Puzzle index must be between 0 and {Puzzles.Length - 1}.");
        }
        return Puzzles[index];
    }

    public static string GetPuzzleHint(int index) => GetPuzzleDefinition(index).Hint;

    public static IReadOnlyList<PuzzleDefinition> GetAllPuzzles() => Puzzles;

    public int GetTrialBestStars(int index)
    {
        if (index < 0 || index >= PuzzleCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _bestTrialStars[index];
    }

    public int GetTotalBestStars()
    {
        int sum = 0;
        for (int i = 0; i < _bestTrialStars.Length; i++)
        {
            sum += _bestTrialStars[i];
        }
        return sum;
    }

    public void LoadPuzzle(int index)
    {
        PuzzleDefinition def = GetPuzzleDefinition(index);
        ResetState();
        Mode = BoardMode.Puzzle;
        _currentPuzzleIndex = index;
        _movesRemaining = def.MoveLimit;
        _movesUsed = 0;
        _wildfireRingCap = DefaultWildfireRingCap;

        switch (index)
        {
            case 0:
                // Trial 1 (Par 2): Wildfire Bridge — Vine(3,2), Flame(2,2).
                SetTile(1, 2, TileKind.Grass);
                SetTile(2, 2, TileKind.Grass);
                SetTile(4, 2, TileKind.Grass);
                SetTile(5, 2, TileKind.Grass);
                SpawnEnemy(2, 2, hp: 2);
                SpawnEnemy(5, 2, hp: 2);
                break;

            case 1:
                // Trial 2 (Par 2): Thorn Detonation — Vine(3,3), Flame(3,3).
                SetTile(3, 3, TileKind.Grass);
                SpawnEnemy(3, 3, hp: 8);
                break;

            case 2:
                // Trial 3 (Par 2): Permafrost Cascade — Frost(2,2) x2.
                SetTile(2, 2, TileKind.Water);
                SpawnEnemy(2, 2, hp: 9, chillStacks: 1);
                break;

            case 3:
                // Trial 4 (Par 2): Thermal Shock — Flame(2,2) spreads East, then Frost(2,2) triggers Steam Shock.
                SetTile(2, 2, TileKind.Grass);
                SetTile(3, 2, TileKind.Grass);
                SetTile(4, 2, TileKind.Grass);
                SpawnEnemy(2, 2, hp: 8);
                SpawnEnemy(4, 2, hp: 2);
                break;

            case 4:
                // Trial 5 (Par 2): Twin Abyssal Rift — Rift(2,1,E), Rift(2,4,E).
                SetTile(4, 1, TileKind.Chasm);
                SetTile(4, 4, TileKind.Chasm);
                SpawnEnemy(2, 1, hp: 14);
                SpawnEnemy(2, 4, hp: 14);
                break;

            case 5:
                // Trial 6 (Par 2): Obsidian Barrier Slam — Wall(4,3), Rift(2,3,E).
                SpawnEnemy(2, 3, hp: 6);
                break;

            case 6:
                // Trial 7 (Par 3): Elemental Triad — Frost(1,1), Rift(4,1,E), Flame(2,4).
                SetTile(1, 1, TileKind.Water);
                SetTile(4, 1, TileKind.HighGround);
                SetTile(5, 1, TileKind.Chasm);
                SetTile(2, 4, TileKind.Vine);
                SpawnEnemy(1, 1, hp: 7, chillStacks: 2);
                SpawnEnemy(4, 1, hp: 12);
                SpawnEnemy(2, 4, hp: 8);
                break;

            case 7:
                // Trial 8 (Par 3): Shattered Realms Convergence — Vine(4,2), Flame(4,2), Rift(2,2,S).
                SetTile(2, 2, TileKind.HighGround);
                SetTile(2, 4, TileKind.Chasm);
                SetTile(4, 2, TileKind.Grass);
                SetTile(5, 2, TileKind.Grass);
                SpawnEnemy(2, 2, hp: 12);
                SpawnEnemy(4, 2, hp: 8);
                SpawnEnemy(5, 2, hp: 2);
                break;
        }
    }

    public void ResetCurrentTrial()
    {
        if (Mode == BoardMode.Puzzle && _currentPuzzleIndex >= 0)
        {
            LoadPuzzle(_currentPuzzleIndex);
        }
    }

    /// <summary>
    /// Reverts the last accepted rune cast in Puzzle mode (supports multi-step Undo).
    /// </summary>
    public bool Undo()
    {
        if (Mode != BoardMode.Puzzle || _undoStack.Count == 0)
        {
            return false;
        }

        BoardUndoSnapshot snap = _undoStack.Pop();
        Array.Copy(snap.Tiles, _tiles, _tiles.Length);
        Array.Copy(snap.SteamTimers, _steamTimers, _steamTimers.Length);

        _enemies.Clear();
        foreach (Enemy enemy in snap.Enemies)
        {
            _enemies.Add(enemy.Clone());
        }

        _reactionCounts.Clear();
        foreach (var kv in snap.ReactionCounts)
        {
            _reactionCounts[kv.Key] = kv.Value;
        }

        if (_reactionLog.Count > snap.ReactionLogCount)
        {
            _reactionLog.RemoveRange(snap.ReactionLogCount, _reactionLog.Count - snap.ReactionLogCount);
        }

        _movesRemaining = snap.MovesRemaining;
        _movesUsed = snap.MovesUsed;
        _score = snap.Score;
        _puzzleSolved = snap.PuzzleSolved;
        _defeated = snap.Defeated;
        _lastStarsEarned = snap.LastStarsEarned;
        return true;
    }

    /// <summary>
    /// Produces a compact canonical state signature for lossless exhaustive search deduplication.
    /// </summary>
    public string ComputeCanonicalStateKey()
    {
        var sb = new StringBuilder(128);
        for (int y = 0; y < BoardSize; y++)
        {
            for (int x = 0; x < BoardSize; x++)
            {
                sb.Append((int)_tiles[x, y]);
                sb.Append(_steamTimers[x, y]);
            }
        }
        sb.Append('|');
        foreach (Enemy e in _enemies)
        {
            if (!e.Alive)
            {
                sb.Append("D;");
                continue;
            }
            sb.Append(e.X).Append(',').Append(e.Y).Append(',')
              .Append(e.Hp).Append(',').Append(e.ChillStacks).Append(',')
              .Append(e.Frozen ? '1' : '0')
              .Append(e.Burning ? '1' : '0')
              .Append(e.Snared ? '1' : '0')
              .Append(e.Stunned ? '1' : '0')
              .Append(';');
        }
        return sb.ToString();
    }

    /// <summary>
    /// Creates an isolated deep clone of the current puzzle board state for deterministic search.
    /// </summary>
    public AstrolabeBoard CloneForSearch()
    {
        var copy = new AstrolabeBoard(initializeDefault: false)
        {
            Mode = Mode,
            _currentPuzzleIndex = _currentPuzzleIndex,
            _movesRemaining = _movesRemaining,
            _movesUsed = _movesUsed,
            _score = _score,
            _wave = _wave,
            _wildfireRingCap = _wildfireRingCap,
            _lastStarsEarned = _lastStarsEarned,
            _relicDraftPending = _relicDraftPending,
            _puzzleSolved = _puzzleSolved,
            _defeated = _defeated,
            _nextEnemyId = _nextEnemyId,
            _rng = _rng,
        };

        Array.Copy(_tiles, copy._tiles, _tiles.Length);
        Array.Copy(_steamTimers, copy._steamTimers, _steamTimers.Length);
        foreach (Enemy e in _enemies)
        {
            copy._enemies.Add(e.Clone());
        }
        foreach (var kv in _relics)
        {
            copy._relics[kv.Key] = kv.Value;
        }
        return copy;
    }

    public void StartEndless(int seed)
    {
        ResetState();
        Mode = BoardMode.Endless;
        _currentPuzzleIndex = -1;
        _rng = new SplitMix64(seed);
        _wave = 1;
        _wildfireRingCap = DefaultWildfireRingCap;
        SetupEndlessWave(_wave);
    }

    public TileKind GetTile(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return TileKind.Stone;
        }
        return _tiles[x, y];
    }

    public IReadOnlyList<EnemySnapshot> GetEnemies() =>
        _enemies.Select(e => e.ToSnapshot()).ToList();

    public int GetMovesRemaining() => _movesRemaining;

    public int GetScore() => _score;

    public int GetReactionCount(ReactionKind kind) =>
        _reactionCounts.TryGetValue(kind, out int count) ? count : 0;

    public int GetTotalReactionCount() => _reactionCounts.Values.Sum();

    public int GetRelicCount(RelicKind kind) =>
        _relics.TryGetValue(kind, out int count) ? count : 0;

    public bool HasRelic(RelicKind kind) => GetRelicCount(kind) > 0;

    public IReadOnlyDictionary<RelicKind, int> GetActiveRelics() =>
        new Dictionary<RelicKind, int>(_relics);

    public bool IsPuzzleSolved() => _puzzleSolved;

    public bool IsDefeated() => _defeated;

    public bool IsRelicDraftPending() => _relicDraftPending;

    public IReadOnlyList<RelicKind> GetRelicDraftChoices() =>
        _relicDraftPending ? _pendingDraftChoices.ToList() : Array.Empty<RelicKind>();

    public bool ApplyRelic(RelicKind relic)
    {
        if (Mode != BoardMode.Endless || !_relicDraftPending)
        {
            return false;
        }

        if (!_pendingDraftChoices.Contains(relic))
        {
            return false;
        }

        _relics[relic] = GetRelicCount(relic) + 1;
        _pendingDraftChoices.Clear();
        _relicDraftPending = false;
        _score += 50;
        _wave++;
        SetupEndlessWave(_wave);
        return true;
    }

    public CastResult CastRune(RuneKind rune, int x, int y, Direction dir = Direction.East)
    {
        if (!Enum.IsDefined(typeof(RuneKind), rune))
        {
            return Reject("Unknown rune.");
        }

        if (rune == RuneKind.Rift && !Enum.IsDefined(typeof(Direction), dir))
        {
            return Reject("Invalid direction.");
        }

        if (!InBounds(x, y))
        {
            return Reject("Target is out of bounds.");
        }

        if (_puzzleSolved)
        {
            return Reject("Trial is already solved.");
        }

        if (_defeated)
        {
            return Reject("Board is defeated. Undo or reset to try again.");
        }

        if (_relicDraftPending)
        {
            return Reject("Select a relic before casting.");
        }

        if (_movesRemaining <= 0)
        {
            return Reject("No moves remaining.");
        }

        if (rune == RuneKind.Wall &&
            (_tiles[x, y] == TileKind.Stone || _tiles[x, y] == TileKind.Chasm || _tiles[x, y] == TileKind.HighGround || GetAliveEnemyAt(x, y) != null))
        {
            return Reject("Cannot raise a wall on Stone, Chasm, High Ground, or an occupied tile.");
        }

        if (Mode == BoardMode.Puzzle)
        {
            PushUndoSnapshot();
        }

        _movesRemaining--;
        _movesUsed++;
        var turnReactions = new List<ReactionEvent>();

        switch (rune)
        {
            case RuneKind.Flame:
                ResolveFlame(x, y, turnReactions);
                break;
            case RuneKind.Frost:
                ResolveFrost(x, y, turnReactions);
                break;
            case RuneKind.Wall:
                _tiles[x, y] = TileKind.Stone;
                _steamTimers[x, y] = 0;
                break;
            case RuneKind.Vine:
                ResolveVine(x, y);
                break;
            case RuneKind.Rift:
                ResolveRift(x, y, dir, turnReactions);
                break;
            default:
                _movesRemaining++;
                _movesUsed--;
                return Reject("Unknown rune.");
        }

        DecaySteamTiles(x, y);
        EvaluateEndOfTurn();

        return new CastResult(
            Accepted: true,
            Reason: "ok",
            Solved: _puzzleSolved,
            Defeated: _defeated,
            RelicDraftPending: _relicDraftPending,
            StarsEarned: _lastStarsEarned,
            Reactions: turnReactions);
    }

    public void SetTileForTest(int x, int y, TileKind tile)
    {
        if (x < 0 || x >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Coordinate out of bounds.");
        }
        if (y < 0 || y >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(y), "Coordinate out of bounds.");
        }
        SetTile(x, y, tile);
    }

    public int SpawnEnemyForTest(
        int x,
        int y,
        int hp,
        int chillStacks = 0,
        bool frozen = false,
        bool burning = false,
        bool snared = false)
    {
        if (x < 0 || x >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Coordinate out of bounds.");
        }
        if (y < 0 || y >= BoardSize)
        {
            throw new ArgumentOutOfRangeException(nameof(y), "Coordinate out of bounds.");
        }
        return SpawnEnemy(x, y, hp, chillStacks, frozen, burning, snared).Id;
    }

    public static bool InBounds(int x, int y) =>
        x >= 0 && x < BoardSize && y >= 0 && y < BoardSize;

    private CastResult Reject(string reason) =>
        new(false, reason, _puzzleSolved, _defeated, _relicDraftPending, _lastStarsEarned, Array.Empty<ReactionEvent>());

    private void PushUndoSnapshot()
    {
        var tilesCopy = new TileKind[BoardSize, BoardSize];
        var steamCopy = new int[BoardSize, BoardSize];
        Array.Copy(_tiles, tilesCopy, _tiles.Length);
        Array.Copy(_steamTimers, steamCopy, _steamTimers.Length);

        _undoStack.Push(new BoardUndoSnapshot
        {
            Tiles = tilesCopy,
            SteamTimers = steamCopy,
            Enemies = _enemies.Select(e => e.Clone()).ToList(),
            ReactionCounts = new Dictionary<ReactionKind, int>(_reactionCounts),
            ReactionLogCount = _reactionLog.Count,
            MovesRemaining = _movesRemaining,
            MovesUsed = _movesUsed,
            Score = _score,
            PuzzleSolved = _puzzleSolved,
            Defeated = _defeated,
            LastStarsEarned = _lastStarsEarned,
        });
    }

    private void ResetState()
    {
        for (int x = 0; x < BoardSize; x++)
        {
            for (int y = 0; y < BoardSize; y++)
            {
                _tiles[x, y] = TileKind.Empty;
                _steamTimers[x, y] = 0;
            }
        }

        _enemies.Clear();
        _reactionCounts.Clear();
        _reactionLog.Clear();
        _relics.Clear();
        _pendingDraftChoices.Clear();
        _undoStack.Clear();
        _nextEnemyId = 1;
        _movesUsed = 0;
        _score = 0;
        _wave = 0;
        _lastStarsEarned = 0;
        _relicDraftPending = false;
        _puzzleSolved = false;
        _defeated = false;
    }

    private void SetTile(int x, int y, TileKind tile)
    {
        _tiles[x, y] = tile;
        _steamTimers[x, y] = tile == TileKind.Steam ? 2 : 0;
    }

    private Enemy SpawnEnemy(
        int x,
        int y,
        int hp,
        int chillStacks = 0,
        bool frozen = false,
        bool burning = false,
        bool snared = false)
    {
        int clampedHp = Math.Max(1, hp);
        var enemy = new Enemy
        {
            Id = _nextEnemyId++,
            X = x,
            Y = y,
            Hp = clampedHp,
            MaxHp = clampedHp,
            ChillStacks = chillStacks,
            Frozen = frozen,
            Burning = burning,
            Snared = snared,
        };
        _enemies.Add(enemy);
        return enemy;
    }

    private Enemy? GetAliveEnemyAt(int x, int y) =>
        _enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);

    private void RecordReaction(
        List<ReactionEvent> turnReactions,
        ReactionKind kind,
        int x,
        int y,
        int? enemyId,
        int damage,
        string detail)
    {
        var ev = new ReactionEvent(kind, x, y, enemyId, damage, detail);
        turnReactions.Add(ev);
        _reactionLog.Add(ev);
        _reactionCounts[kind] = GetReactionCount(kind) + 1;
        _score += 20;
    }

    private void DamageEnemy(Enemy enemy, int amount)
    {
        if (!enemy.Alive || amount <= 0)
        {
            return;
        }
        enemy.Hp = Math.Max(0, enemy.Hp - amount);
        if (!enemy.Alive)
        {
            _score += 100;
        }
    }

    private void TriggerVineDetonation(
        int x,
        int y,
        Enemy? occupant,
        bool includeNeighbors,
        string detail,
        List<ReactionEvent> turnReactions)
    {
        int detDamage = 6 + GetRelicCount(RelicKind.WildfireAmp) * 3;
        if (occupant != null)
        {
            occupant.Snared = false;
            DamageEnemy(occupant, detDamage);
        }
        RecordReaction(turnReactions, ReactionKind.VineBurnDetonation, x, y, occupant?.Id, detDamage, detail);

        if (!includeNeighbors)
        {
            return;
        }

        for (int d = 0; d < 4; d++)
        {
            int nx = x + Dx[d];
            int ny = y + Dy[d];
            if (!InBounds(nx, ny))
            {
                continue;
            }
            Enemy? neighbor = GetAliveEnemyAt(nx, ny);
            if (neighbor != null)
            {
                neighbor.Snared = false;
                neighbor.Burning = true;
                DamageEnemy(neighbor, detDamage);
            }
        }
    }

    private void ResolveFlame(int x, int y, List<ReactionEvent> turnReactions)
    {
        TileKind tile = _tiles[x, y];
        Enemy? target = GetAliveEnemyAt(x, y);
        bool triggerVineDetonation = tile == TileKind.Vine || (target != null && target.Snared);

        if (target != null)
        {
            DamageEnemy(target, 2);
            if (target.Alive && tile != TileKind.Water)
            {
                target.Burning = true;
            }
        }

        // Water quenches Flame into Steam with thermal shock before vine detonation can occur.
        if (tile == TileKind.Water)
        {
            SetTile(x, y, TileKind.Steam);
            int shockDmg = 0;
            if (target != null)
            {
                target.Burning = false;
                if (target.Alive)
                {
                    shockDmg = SteamShockDamage;
                    DamageEnemy(target, shockDmg);
                }
            }
            RecordReaction(turnReactions, ReactionKind.SteamCloud, x, y, target?.Id, shockDmg, "Flame evaporated Water into Steam.");
            return;
        }

        if (tile == TileKind.Ice)
        {
            SetTile(x, y, TileKind.Water);
            return;
        }

        if (triggerVineDetonation)
        {
            SetTile(x, y, TileKind.Fire);
            TriggerVineDetonation(x, y, target, includeNeighbors: true, "Vine burn detonation erupted.", turnReactions);
        }

        if (tile == TileKind.Grass || tile == TileKind.Vine)
        {
            SpreadWildfire(x, y, turnReactions);
        }
        else if (tile == TileKind.Empty)
        {
            SetTile(x, y, TileKind.Fire);
        }
    }

    private void SpreadWildfire(int startX, int startY, List<ReactionEvent> turnReactions)
    {
        int maxRing = WildfireRingCap;
        var queue = new Queue<(int X, int Y, int Ring)>();
        var visited = new HashSet<(int X, int Y)>();

        SetTile(startX, startY, TileKind.Fire);
        queue.Enqueue((startX, startY, 0));
        visited.Add((startX, startY));

        while (queue.Count > 0)
        {
            var (cx, cy, ring) = queue.Dequeue();
            if (ring >= maxRing)
            {
                continue;
            }

            for (int d = 0; d < 4; d++)
            {
                int nx = cx + Dx[d];
                int ny = cy + Dy[d];
                if (!InBounds(nx, ny) || visited.Contains((nx, ny)))
                {
                    continue;
                }

                TileKind neighborTile = _tiles[nx, ny];
                if (neighborTile != TileKind.Grass && neighborTile != TileKind.Vine)
                {
                    continue;
                }

                visited.Add((nx, ny));
                bool wasVine = neighborTile == TileKind.Vine;
                SetTile(nx, ny, TileKind.Fire);

                Enemy? occupant = GetAliveEnemyAt(nx, ny);
                if (occupant != null)
                {
                    occupant.Burning = true;
                    DamageEnemy(occupant, 2);
                }

                RecordReaction(
                    turnReactions,
                    ReactionKind.WildfireSpread,
                    nx,
                    ny,
                    occupant?.Id,
                    occupant != null ? 2 : 0,
                    $"Wildfire spread to ring {ring + 1}.");

                if (wasVine)
                {
                    TriggerVineDetonation(nx, ny, occupant, includeNeighbors: false, "Spreading wildfire detonated Vine.", turnReactions);
                }

                queue.Enqueue((nx, ny, ring + 1));
            }
        }
    }

    private void ResolveFrost(int x, int y, List<ReactionEvent> turnReactions)
    {
        TileKind tile = _tiles[x, y];
        Enemy? target = GetAliveEnemyAt(x, y);

        if (tile == TileKind.Water)
        {
            SetTile(x, y, TileKind.Ice);
        }
        else if (tile == TileKind.Fire)
        {
            SetTile(x, y, TileKind.Steam);
            int shockDmg = 0;
            if (target != null)
            {
                target.Burning = false;
                if (target.Alive)
                {
                    shockDmg = SteamShockDamage;
                    DamageEnemy(target, shockDmg);
                }
            }
            RecordReaction(turnReactions, ReactionKind.SteamCloud, x, y, target?.Id, shockDmg, "Frost extinguished Fire into Steam.");
        }

        if (target == null || !target.Alive)
        {
            return;
        }

        DamageEnemy(target, 2);
        if (!target.Alive)
        {
            return;
        }

        int shatterBonus = 5 + GetRelicCount(RelicKind.PermafrostShatter) * 3;
        if (target.Frozen)
        {
            target.Frozen = false;
            target.ChillStacks = 0;
            DamageEnemy(target, shatterBonus);
            RecordReaction(turnReactions, ReactionKind.FrostFreezeAndShatter, x, y, target.Id, shatterBonus, "Shattered a frozen enemy.");
            return;
        }

        target.ChillStacks++;
        if (target.ChillStacks >= 3)
        {
            target.Frozen = true;
            target.ChillStacks = 0;
            DamageEnemy(target, shatterBonus);
            RecordReaction(turnReactions, ReactionKind.FrostFreezeAndShatter, x, y, target.Id, shatterBonus, "Chill stacks froze and shattered the enemy.");
        }
    }

    private void ResolveVine(int x, int y)
    {
        TileKind tile = _tiles[x, y];
        if (tile == TileKind.Empty || tile == TileKind.Grass)
        {
            SetTile(x, y, TileKind.Vine);
        }

        Enemy? target = GetAliveEnemyAt(x, y);
        if (target != null)
        {
            target.Snared = true;
            DamageEnemy(target, 1);
        }
    }

    private void ResolveRift(int x, int y, Direction dir, List<ReactionEvent> turnReactions)
    {
        Enemy? target = GetAliveEnemyAt(x, y);
        if (target == null)
        {
            return;
        }

        DamageEnemy(target, 1);
        if (!target.Alive)
        {
            return;
        }

        int dx = Dx[(int)dir];
        int dy = Dy[(int)dir];
        int maxDistance = HasRelic(RelicKind.DoubleKnockback)
            ? 2 * (1 + GetRelicCount(RelicKind.DoubleKnockback))
            : 2;

        for (int step = 0; step < maxDistance; step++)
        {
            int nx = target.X + dx;
            int ny = target.Y + dy;

            if (!InBounds(nx, ny) || _tiles[nx, ny] == TileKind.Stone)
            {
                int slamDamage = 5;
                target.Stunned = true;
                DamageEnemy(target, slamDamage);
                RecordReaction(turnReactions, ReactionKind.RiftWallSlam, target.X, target.Y, target.Id, slamDamage, "Slammed enemy into barrier.");
                break;
            }

            Enemy? blocker = GetAliveEnemyAt(nx, ny);
            if (blocker != null && blocker.Id != target.Id)
            {
                target.Stunned = true;
                DamageEnemy(target, 1);
                RecordReaction(turnReactions, ReactionKind.RiftWallSlam, target.X, target.Y, target.Id, 1, "Slammed enemy into another enemy.");
                break;
            }

            target.X = nx;
            target.Y = ny;

            if (_tiles[nx, ny] == TileKind.Chasm)
            {
                int killDamage = target.Hp;
                target.Hp = 0;
                _score += 100;
                RecordReaction(turnReactions, ReactionKind.RiftChasmKill, nx, ny, target.Id, killDamage, "Pushed enemy into chasm.");
                break;
            }

            if (_tiles[nx, ny] == TileKind.Fire)
            {
                target.Burning = true;
                DamageEnemy(target, 1);
                if (!target.Alive)
                {
                    break;
                }
            }
            else if (_tiles[nx, ny] == TileKind.Vine)
            {
                target.Snared = true;
            }
        }
    }

    private void DecaySteamTiles(int castX, int castY)
    {
        for (int x = 0; x < BoardSize; x++)
        {
            for (int y = 0; y < BoardSize; y++)
            {
                if (_tiles[x, y] != TileKind.Steam || (x == castX && y == castY))
                {
                    continue;
                }

                _steamTimers[x, y]--;
                if (_steamTimers[x, y] <= 0)
                {
                    _tiles[x, y] = TileKind.Empty;
                    _steamTimers[x, y] = 0;
                }
            }
        }
    }

    private void EvaluateEndOfTurn()
    {
        bool allDead = _enemies.All(e => !e.Alive);
        if (allDead)
        {
            if (Mode == BoardMode.Puzzle)
            {
                _puzzleSolved = true;
                PuzzleDefinition def = Puzzles[_currentPuzzleIndex];
                _lastStarsEarned = _movesUsed <= def.ParMoves
                    ? 3
                    : (_movesUsed == def.ParMoves + 1 ? 2 : 1);
                if (_lastStarsEarned > _bestTrialStars[_currentPuzzleIndex])
                {
                    _bestTrialStars[_currentPuzzleIndex] = _lastStarsEarned;
                }
                _score += 200 + _lastStarsEarned * 100;
            }
            else
            {
                _relicDraftPending = true;
                DrawRelicChoices();
            }
            return;
        }

        if (_movesRemaining <= 0)
        {
            _defeated = true;
        }
    }

    private void SetupEndlessWave(int wave)
    {
        for (int x = 0; x < BoardSize; x++)
        {
            for (int y = 0; y < BoardSize; y++)
            {
                _tiles[x, y] = TileKind.Empty;
                _steamTimers[x, y] = 0;
            }
        }

        _enemies.Clear();
        _movesRemaining = 6 + GetRelicCount(RelicKind.GaleStride) * 2;
        _movesUsed = 0;
        _defeated = false;

        for (int i = 0; i < 6; i++)
        {
            SetTile(_rng.NextInt(BoardSize), _rng.NextInt(BoardSize), TileKind.Grass);
        }
        SetTile(_rng.NextInt(BoardSize), _rng.NextInt(BoardSize), TileKind.Water);
        SetTile(_rng.NextInt(BoardSize), _rng.NextInt(BoardSize), TileKind.Stone);
        SetTile(_rng.NextInt(BoardSize), _rng.NextInt(BoardSize), TileKind.Chasm);
        SetTile(_rng.NextInt(BoardSize), _rng.NextInt(BoardSize), TileKind.HighGround);

        int enemyCount = Math.Min(5, 2 + (wave / 2));
        int baseHp = 4 + wave * 2;
        var used = new HashSet<(int X, int Y)>();

        for (int i = 0; i < enemyCount; i++)
        {
            int attempts = 0;
            while (attempts < 40)
            {
                attempts++;
                int ex = _rng.NextInt(BoardSize);
                int ey = _rng.NextInt(BoardSize);
                if (used.Contains((ex, ey)))
                {
                    continue;
                }
                TileKind tile = _tiles[ex, ey];
                if (tile == TileKind.Stone || tile == TileKind.Chasm)
                {
                    continue;
                }
                used.Add((ex, ey));
                SpawnEnemy(ex, ey, baseHp);
                break;
            }
        }
    }

    private void DrawRelicChoices()
    {
        _pendingDraftChoices.Clear();
        var pool = AllRelics.ToList();
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = _rng.NextInt(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        for (int i = 0; i < 3; i++)
        {
            _pendingDraftChoices.Add(pool[i]);
        }
    }
}

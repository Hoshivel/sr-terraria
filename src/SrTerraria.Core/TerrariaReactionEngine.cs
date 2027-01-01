using System;
using System.Collections.Generic;
using System.Linq;

namespace SrTerraria.Core;

public enum EditKind
{
    TempWall = 0,
    IceBridge = 1,
    Wildfire = 2,
    SteamCloud = 3,
    VineSnare = 4,
}

/// <summary>
/// Terraria biomes that resonate with both in-world elemental staves and the Astrolabe Expedition.
/// </summary>
public enum TerrariaBiomeKind
{
    Forest = 0,
    Snow = 1,
    Jungle = 2,
    Desert = 3,
    Corruption = 4,
    Underworld = 5,
}

/// <summary>
/// Deterministic tactical modifiers granted by live Terraria biome resonance.
/// </summary>
public readonly record struct BiomeResonanceProfile(
    TerrariaBiomeKind Biome,
    int FlameDamageBonus,
    int FrostStackBonus,
    int ShatterDamageBonus,
    int PoisonDamageBonus,
    int VineDetonationBonus,
    int RiftDistanceBonus,
    int HighGroundBonusPercent,
    int WildfireRingBonus,
    int TurnOneEnergyBonus,
    int VulnerableDurationBonus);

public readonly record struct TileCoord(int X, int Y);

public readonly record struct TileSnapshot(
    int X,
    int Y,
    ushort TileType,
    bool HasTile,
    byte LiquidAmount,
    byte LiquidType,
    EditKind Kind,
    long ExpiryTick,
    long SequenceId,
    int PlacedTileType = TerrariaReactionEngine.PlacedUnknown)
{
    /// <summary>
    /// Whether restoring overwrites nothing that the mod did not put there itself: the
    /// coordinate is empty or still holds the temporary tile. Otherwise somebody has
    /// built there since, and the snapshot has to be dropped.
    /// </summary>
    public bool CanRestoreOver(bool hasTile, ushort tileType) =>
        !hasTile ||
        PlacedTileType == TerrariaReactionEngine.PlacedUnknown ||
        PlacedTileType == tileType ||
        SpreadsOnto(PlacedTileType, tileType);

    /// <summary>
    /// Terraria itself turns bare dirt (0) into the grass next to it (2, 23, 109, 199) and ice
    /// (161) into the ice of a spreading biome (163, 164, 200). Nobody built those.
    /// </summary>
    private static bool SpreadsOnto(int placed, ushort current) => placed switch
    {
        0 => current is 2 or 23 or 109 or 199,
        161 => current is 163 or 164 or 200,
        _ => false,
    };
}

public readonly record struct TrackedTileEdit(
    int X,
    int Y,
    ushort OriginalTileType,
    bool OriginalHasTile,
    byte OriginalLiquidAmount,
    byte OriginalLiquidType,
    EditKind Kind,
    long ExpiryTick,
    long SequenceId,
    int PlacedTileType = TerrariaReactionEngine.PlacedUnknown);

public readonly record struct ReactionEngineState(
    long CurrentTick,
    long NextSequenceId,
    IReadOnlyList<TrackedTileEdit> Edits);

public readonly record struct RiftKnockbackResult(
    float VelocityX,
    float VelocityY,
    int StartX,
    int StartY,
    int EndX,
    int EndY,
    bool HitWall,
    bool FellInChasm,
    int BonusDamage,
    bool Stunned);

/// <summary>
/// Tracks temporary elemental terrain modifications decoupled from Terraria's Main.tile.
/// Guarantees original native tile preservation across overlapping spell edits and
/// deterministic restoration order across ticks, eviction, and save/load round-trips.
/// </summary>
public sealed class TerrariaReactionEngine
{
    public const int DefaultMaxTempTiles = 256;
    public const int MinTempTilesLimit = 16;
    public const int MaxTempTilesLimit = 1024;
    public const int DefaultMaxWildfireRing = 3;
    public const int MinWildfireRingLimit = 1;
    public const int MaxWildfireRingLimit = 5;

    private readonly Dictionary<TileCoord, TrackedTileEdit> _edits = new();
    private readonly List<TileSnapshot> _pendingEvictions = new();
    private int _maxTempTiles;
    private int _maxWildfireRing;
    private long _currentTick;
    private long _nextSequenceId = 1;

    /// <summary>What an edit left behind is not known: a save from before this was recorded.</summary>
    public const int PlacedUnknown = -2;

    /// <summary>The edit cleared the tile.</summary>
    public const int PlacedNothing = -1;

    public bool SafeRestoreEnabled { get; set; } = true;

    public int MaxTempTiles
    {
        get => _maxTempTiles;
        set
        {
            _maxTempTiles = Math.Clamp(value, MinTempTilesLimit, MaxTempTilesLimit);
            while (_edits.Count > _maxTempTiles)
            {
                TrackedTileEdit oldest = _edits.Values
                    .OrderBy(e => e.ExpiryTick)
                    .ThenBy(e => e.SequenceId)
                    .First();
                _edits.Remove(new TileCoord(oldest.X, oldest.Y));
                _pendingEvictions.Add(ToSnapshot(oldest));
            }
        }
    }

    public int MaxWildfireRing
    {
        get => _maxWildfireRing;
        set => _maxWildfireRing = Math.Clamp(value, MinWildfireRingLimit, MaxWildfireRingLimit);
    }

    public long CurrentTick => _currentTick;

    public int TrackedCount => _edits.Count;

    public TerrariaReactionEngine(
        bool safeRestoreEnabled = true,
        int maxTempTiles = DefaultMaxTempTiles,
        int maxWildfireRing = DefaultMaxWildfireRing)
    {
        SafeRestoreEnabled = safeRestoreEnabled;
        _maxTempTiles = Math.Clamp(maxTempTiles, MinTempTilesLimit, MaxTempTilesLimit);
        _maxWildfireRing = Math.Clamp(maxWildfireRing, MinWildfireRingLimit, MaxWildfireRingLimit);
    }

    public bool IsTracked(int x, int y) => _edits.ContainsKey(new TileCoord(x, y));

    /// <summary>
    /// Resolves player Terraria zone flags into a canonical resonance biome with deterministic priority.
    /// </summary>
    public static TerrariaBiomeKind ResolveLiveBiome(
        bool underworld,
        bool corruptOrCrimson,
        bool snow,
        bool jungle,
        bool desert)
    {
        if (underworld) return TerrariaBiomeKind.Underworld;
        if (corruptOrCrimson) return TerrariaBiomeKind.Corruption;
        if (snow) return TerrariaBiomeKind.Snow;
        if (jungle) return TerrariaBiomeKind.Jungle;
        if (desert) return TerrariaBiomeKind.Desert;
        return TerrariaBiomeKind.Forest;
    }

    /// <summary>
    /// Returns the deterministic resonance bonus profile for a given Terraria biome.
    /// </summary>
    public static BiomeResonanceProfile GetBiomeResonance(TerrariaBiomeKind biome) => biome switch
    {
        TerrariaBiomeKind.Snow => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Snow,
            FlameDamageBonus: 0,
            FrostStackBonus: 1,
            ShatterDamageBonus: 3,
            PoisonDamageBonus: 0,
            VineDetonationBonus: 0,
            RiftDistanceBonus: 0,
            HighGroundBonusPercent: 0,
            WildfireRingBonus: 0,
            TurnOneEnergyBonus: 0,
            VulnerableDurationBonus: 0),
        TerrariaBiomeKind.Jungle => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Jungle,
            FlameDamageBonus: 0,
            FrostStackBonus: 0,
            ShatterDamageBonus: 0,
            PoisonDamageBonus: 2,
            VineDetonationBonus: 3,
            RiftDistanceBonus: 0,
            HighGroundBonusPercent: 0,
            WildfireRingBonus: 0,
            TurnOneEnergyBonus: 0,
            VulnerableDurationBonus: 0),
        TerrariaBiomeKind.Desert => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Desert,
            FlameDamageBonus: 1,
            FrostStackBonus: 0,
            ShatterDamageBonus: 0,
            PoisonDamageBonus: 0,
            VineDetonationBonus: 0,
            RiftDistanceBonus: 0,
            HighGroundBonusPercent: 10,
            WildfireRingBonus: 0,
            TurnOneEnergyBonus: 0,
            VulnerableDurationBonus: 0),
        TerrariaBiomeKind.Corruption => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Corruption,
            FlameDamageBonus: 0,
            FrostStackBonus: 0,
            ShatterDamageBonus: 0,
            PoisonDamageBonus: 0,
            VineDetonationBonus: 0,
            RiftDistanceBonus: 1,
            HighGroundBonusPercent: 0,
            WildfireRingBonus: 0,
            TurnOneEnergyBonus: 0,
            VulnerableDurationBonus: 1),
        TerrariaBiomeKind.Underworld => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Underworld,
            FlameDamageBonus: 3,
            FrostStackBonus: 0,
            ShatterDamageBonus: 0,
            PoisonDamageBonus: 0,
            VineDetonationBonus: 2,
            RiftDistanceBonus: 0,
            HighGroundBonusPercent: 0,
            WildfireRingBonus: 1,
            TurnOneEnergyBonus: 0,
            VulnerableDurationBonus: 0),
        _ => new BiomeResonanceProfile(
            Biome: TerrariaBiomeKind.Forest,
            FlameDamageBonus: 0,
            FrostStackBonus: 0,
            ShatterDamageBonus: 0,
            PoisonDamageBonus: 0,
            VineDetonationBonus: 0,
            RiftDistanceBonus: 0,
            HighGroundBonusPercent: 0,
            WildfireRingBonus: 0,
            TurnOneEnergyBonus: 1,
            VulnerableDurationBonus: 0),
    };

    /// <summary>
    /// Records a temporary tile edit. If the coordinate is already tracked, the ORIGINAL
    /// native tile snapshot is preserved and only kind/expiry/placed tile are updated, unless
    /// somebody built there since the last edit: then that tile is the one to restore.
    /// Returns any tiles evicted because MaxTempTiles would be exceeded.
    /// </summary>
    public IReadOnlyList<TileSnapshot> RecordEdit(
        int x,
        int y,
        ushort originalTileType,
        bool originalHasTile,
        byte originalLiquidAmount,
        byte originalLiquidType,
        EditKind kind,
        int durationTicks,
        int placedTileType = PlacedUnknown)
    {
        if (!SafeRestoreEnabled)
        {
            return Array.Empty<TileSnapshot>();
        }

        int safeDuration = Math.Max(1, durationTicks);
        long newExpiry = _currentTick + safeDuration;
        var coord = new TileCoord(x, y);

        if (_edits.TryGetValue(coord, out TrackedTileEdit existing))
        {
            if (!ToSnapshot(existing).CanRestoreOver(originalHasTile, originalTileType))
            {
                existing = existing with
                {
                    OriginalTileType = originalTileType,
                    OriginalHasTile = originalHasTile,
                    OriginalLiquidAmount = originalLiquidAmount,
                    OriginalLiquidType = originalLiquidType,
                };
            }

            _edits[coord] = existing with
            {
                PlacedTileType = placedTileType,
                Kind = kind,
                ExpiryTick = Math.Max(existing.ExpiryTick, newExpiry),
            };
            return Array.Empty<TileSnapshot>();
        }

        List<TileSnapshot>? evicted = null;
        while (_edits.Count >= _maxTempTiles)
        {
            TrackedTileEdit oldest = _edits.Values
                .OrderBy(e => e.ExpiryTick)
                .ThenBy(e => e.SequenceId)
                .First();

            _edits.Remove(new TileCoord(oldest.X, oldest.Y));
            evicted ??= new List<TileSnapshot>();
            evicted.Add(ToSnapshot(oldest));
        }

        _edits[coord] = new TrackedTileEdit(
            x,
            y,
            originalTileType,
            originalHasTile,
            originalLiquidAmount,
            originalLiquidType,
            kind,
            newExpiry,
            _nextSequenceId++,
            placedTileType);

        return evicted ?? (IReadOnlyList<TileSnapshot>)Array.Empty<TileSnapshot>();
    }

    /// <summary>
    /// Advances simulation ticks and returns expired original tile snapshots in
    /// deterministic (ExpiryTick ASC, SequenceId ASC) order.
    /// </summary>
    public IReadOnlyList<TileSnapshot> Tick(int ticks = 1)
    {
        if (ticks > 0)
        {
            _currentTick += ticks;
        }

        if (_edits.Count == 0 && _pendingEvictions.Count == 0)
        {
            return Array.Empty<TileSnapshot>();
        }

        List<TrackedTileEdit> due = _edits.Values
            .Where(e => e.ExpiryTick <= _currentTick)
            .OrderBy(e => e.ExpiryTick)
            .ThenBy(e => e.SequenceId)
            .ToList();

        if (due.Count == 0 && _pendingEvictions.Count == 0)
        {
            return Array.Empty<TileSnapshot>();
        }

        var restored = new List<TileSnapshot>(_pendingEvictions.Count + due.Count);
        if (_pendingEvictions.Count > 0)
        {
            restored.AddRange(_pendingEvictions);
            _pendingEvictions.Clear();
        }

        foreach (TrackedTileEdit edit in due)
        {
            _edits.Remove(new TileCoord(edit.X, edit.Y));
            restored.Add(ToSnapshot(edit));
        }

        return restored;
    }

    /// <summary>
    /// Restores all remaining tracked tiles in deterministic reverse-creation order
    /// and clears internal tracking state.
    /// </summary>
    public IReadOnlyList<TileSnapshot> RestoreAll()
    {
        if (_edits.Count == 0 && _pendingEvictions.Count == 0)
        {
            return Array.Empty<TileSnapshot>();
        }

        var restored = new List<TileSnapshot>(_pendingEvictions.Count + _edits.Count);
        if (_pendingEvictions.Count > 0)
        {
            restored.AddRange(_pendingEvictions);
            _pendingEvictions.Clear();
        }

        restored.AddRange(_edits.Values
            .OrderByDescending(e => e.SequenceId)
            .Select(ToSnapshot));

        _edits.Clear();
        return restored;
    }

    public ReactionEngineState ExportState()
    {
        List<TrackedTileEdit> edits = _edits.Values
            .OrderBy(e => e.SequenceId)
            .ToList();
        return new ReactionEngineState(_currentTick, _nextSequenceId, edits);
    }

    public void ImportState(ReactionEngineState state)
    {
        _edits.Clear();
        _pendingEvictions.Clear();
        _currentTick = Math.Max(0, state.CurrentTick);

        var seenCoords = new HashSet<TileCoord>();
        var usedSeqIds = new HashSet<long>();
        var needsReassign = new List<TrackedTileEdit>();
        long maxSeq = 0;

        if (state.Edits != null)
        {
            foreach (TrackedTileEdit edit in state.Edits)
            {
                var coord = new TileCoord(edit.X, edit.Y);
                if (!seenCoords.Add(coord))
                {
                    continue;
                }

                if (edit.SequenceId > 0 && usedSeqIds.Add(edit.SequenceId))
                {
                    _edits[coord] = edit;
                    if (edit.SequenceId > maxSeq)
                    {
                        maxSeq = edit.SequenceId;
                    }
                }
                else
                {
                    needsReassign.Add(edit);
                }
            }
        }

        long nextSeq = Math.Max(state.NextSequenceId, maxSeq + 1);
        foreach (TrackedTileEdit edit in needsReassign)
        {
            var coord = new TileCoord(edit.X, edit.Y);
            _edits[coord] = edit with { SequenceId = nextSeq++ };
        }

        _nextSequenceId = nextSeq;
    }

    /// <summary>
    /// Computes deterministic 2D rift knockback coordinates, wall slam damage, and chasm fall.
    /// </summary>
    public static RiftKnockbackResult ComputeRiftKnockback(
        int startX,
        int startY,
        int dirX,
        int dirY,
        Func<int, int, bool> isSolid,
        Func<int, int, bool> isChasm,
        int maxDistanceTiles = 6,
        int baseSlamDamage = 18,
        float baseSpeed = 12f)
    {
        if (isSolid is null) throw new ArgumentNullException(nameof(isSolid));
        if (isChasm is null) throw new ArgumentNullException(nameof(isChasm));

        int stepX = Math.Sign(dirX);
        int stepY = Math.Sign(dirY);
        if (stepX == 0 && stepY == 0)
        {
            stepX = 1;
        }

        float safeSpeed = float.IsFinite(baseSpeed) && baseSpeed > 0f ? baseSpeed : 0f;
        float norm = MathF.Sqrt(stepX * stepX + stepY * stepY);
        float vx = (stepX / norm) * safeSpeed;
        float vy = (stepY / norm) * safeSpeed;

        int cx = startX;
        int cy = startY;
        bool hitWall = false;
        bool fellInChasm = isChasm(startX, startY);
        int steps = Math.Max(1, maxDistanceTiles);

        if (!fellInChasm)
        {
            for (int i = 0; i < steps; i++)
            {
                int nx = cx + stepX;
                int ny = cy + stepY;

                // Prevent diagonal corner-cutting when both orthogonal neighbors are solid.
                if (stepX != 0 && stepY != 0 && isSolid(cx + stepX, cy) && isSolid(cx, cy + stepY))
                {
                    hitWall = true;
                    break;
                }

                if (isSolid(nx, ny))
                {
                    hitWall = true;
                    break;
                }

                cx = nx;
                cy = ny;

                if (isChasm(cx, cy))
                {
                    fellInChasm = true;
                    break;
                }
            }
        }

        return new RiftKnockbackResult(
            VelocityX: vx,
            VelocityY: vy,
            StartX: startX,
            StartY: startY,
            EndX: cx,
            EndY: cy,
            HitWall: hitWall,
            FellInChasm: fellInChasm,
            BonusDamage: hitWall ? Math.Max(0, baseSlamDamage) : 0,
            Stunned: hitWall);
    }

    private static TileSnapshot ToSnapshot(TrackedTileEdit edit) =>
        new(
            edit.X,
            edit.Y,
            edit.OriginalTileType,
            edit.OriginalHasTile,
            edit.OriginalLiquidAmount,
            edit.OriginalLiquidType,
            edit.Kind,
            edit.ExpiryTick,
            edit.SequenceId,
            edit.PlacedTileType);
}

using System.Collections.Generic;
using System.Linq;
using SrTerraria.Core;
using Xunit;

namespace SrTerraria.Core.Tests;

public sealed class TerrariaReactionEngineTests
{
    [Fact]
    public void OverlappingEdits_PreserveOriginalNativeSnapshot_AndExtendExpiry()
    {
        var engine = new TerrariaReactionEngine();

        // First edit records native Water tile (type=0, no solid tile, liquid=255 water=0).
        IReadOnlyList<TileSnapshot> evicted1 = engine.RecordEdit(
            x: 10, y: 20, originalTileType: 0, originalHasTile: false,
            originalLiquidAmount: 255, originalLiquidType: 0,
            kind: EditKind.IceBridge, durationTicks: 100);
        Assert.Empty(evicted1);

        // Second overlapping spell claims the tile is now Ice (type=161), shorter duration.
        IReadOnlyList<TileSnapshot> evicted2 = engine.RecordEdit(
            x: 10, y: 20, originalTileType: 161, originalHasTile: true,
            originalLiquidAmount: 0, originalLiquidType: 0,
            kind: EditKind.SteamCloud, durationTicks: 50);
        Assert.Empty(evicted2);
        Assert.Equal(1, engine.TrackedCount);

        // Advance 60 ticks: expiry was NOT shortened.
        Assert.Empty(engine.Tick(60));
        // Advance 40 more ticks (total 100): restores ORIGINAL native Water snapshot.
        IReadOnlyList<TileSnapshot> restored = engine.Tick(40);
        TileSnapshot snap = Assert.Single(restored);
        Assert.Equal(10, snap.X);
        Assert.Equal(20, snap.Y);
        Assert.False(snap.HasTile);
        Assert.Equal((byte)255, snap.LiquidAmount);
        Assert.Equal((byte)0, snap.LiquidType);
        Assert.Equal(EditKind.SteamCloud, snap.Kind);
        Assert.Equal(0, engine.TrackedCount);
    }

    [Theory]
    // A wall rune raised gray brick (38) in the air.
    [InlineData(38, true, 38, true)]
    [InlineData(38, false, 0, true)] // mined out again
    [InlineData(38, true, 5, false)] // and replaced by the player
    // Grass spread onto burnt dirt, corruption onto an ice bridge.
    [InlineData(0, true, 2, true)]
    [InlineData(161, true, 163, true)]
    [InlineData(0, true, 163, false)]
    // A flame rune melted the tile.
    [InlineData(TerrariaReactionEngine.PlacedNothing, false, 0, true)]
    [InlineData(TerrariaReactionEngine.PlacedNothing, true, 0, false)]
    // A save from before the placed tile was recorded.
    [InlineData(TerrariaReactionEngine.PlacedUnknown, true, 5, true)]
    public void Restoring_LeavesWhatThePlayerBuilt(int placed, bool hasTile, int tileType, bool restores)
    {
        var engine = new TerrariaReactionEngine();
        engine.RecordEdit(1, 2, 0, false, 0, 0, EditKind.TempWall, durationTicks: 10, placedTileType: placed);
        var reloaded = new TerrariaReactionEngine();
        reloaded.ImportState(engine.ExportState());

        TileSnapshot snap = Assert.Single(reloaded.Tick(10));
        Assert.Equal(restores, snap.CanRestoreOver(hasTile, (ushort)tileType));
    }

    [Fact]
    public void CastingOverWhatThePlayerBuilt_RestoresThatTile()
    {
        var engine = new TerrariaReactionEngine();
        engine.RecordEdit(1, 2, 0, false, 255, 0, EditKind.IceBridge, durationTicks: 100, placedTileType: 161);
        // The player replaced the ice by planks (30), which a second spell covers.
        engine.RecordEdit(1, 2, 30, true, 0, 0, EditKind.TempWall, durationTicks: 10, placedTileType: 38);

        TileSnapshot snap = Assert.Single(engine.Tick(100));
        Assert.True(snap.HasTile);
        Assert.Equal((ushort)30, snap.TileType);
        Assert.True(snap.CanRestoreOver(true, 38));
    }

    [Fact]
    public void MaxTempTiles_EvictsOldestDeterministically()
    {
        var engine = new TerrariaReactionEngine(maxTempTiles: 16);

        for (int i = 0; i < 16; i++)
        {
            IReadOnlyList<TileSnapshot> evicted = engine.RecordEdit(
                i, 0, originalTileType: (ushort)(i + 1), originalHasTile: true,
                0, 0, EditKind.TempWall, durationTicks: 100);
            Assert.Empty(evicted);
        }

        // Adding 17th tile evicts (0,0) which has earliest expiry + lowest sequenceId.
        IReadOnlyList<TileSnapshot> evicted17 = engine.RecordEdit(
            16, 0, originalTileType: 99, originalHasTile: true,
            0, 0, EditKind.TempWall, durationTicks: 100);
        TileSnapshot first = Assert.Single(evicted17);
        Assert.Equal(0, first.X);
        Assert.Equal((ushort)1, first.TileType);
        Assert.Equal(16, engine.TrackedCount);
        Assert.False(engine.IsTracked(0, 0));
        Assert.True(engine.IsTracked(16, 0));
    }

    [Fact]
    public void Tick_AndRestoreAll_ReturnDeterministicOrder()
    {
        var engine = new TerrariaReactionEngine();
        engine.RecordEdit(1, 1, 10, true, 0, 0, EditKind.TempWall, durationTicks: 50);
        engine.RecordEdit(2, 2, 20, true, 0, 0, EditKind.TempWall, durationTicks: 20);
        engine.RecordEdit(3, 3, 30, true, 0, 0, EditKind.TempWall, durationTicks: 20);

        IReadOnlyList<TileSnapshot> due = engine.Tick(25);
        Assert.Equal(new[] { 2, 3 }, due.Select(d => d.X).ToArray());

        engine.RecordEdit(4, 4, 40, true, 0, 0, EditKind.VineSnare, durationTicks: 100);
        IReadOnlyList<TileSnapshot> remaining = engine.RestoreAll();
        // Reverse creation order: seq 4 before seq 1.
        Assert.Equal(new[] { 4, 1 }, remaining.Select(r => r.X).ToArray());
        Assert.Equal(0, engine.TrackedCount);
    }

    [Fact]
    public void ExportImportState_RoundTripsExactly()
    {
        var src = new TerrariaReactionEngine(maxTempTiles: 64, maxWildfireRing: 4);
        src.RecordEdit(5, 6, 12, true, 0, 0, EditKind.TempWall, durationTicks: 40);
        src.RecordEdit(7, 8, 0, false, 200, 0, EditKind.IceBridge, durationTicks: 80);
        src.Tick(10);

        ReactionEngineState state = src.ExportState();

        var dst = new TerrariaReactionEngine(maxTempTiles: 64, maxWildfireRing: 4);
        dst.ImportState(state);

        Assert.Equal(src.CurrentTick, dst.CurrentTick);
        Assert.Equal(src.TrackedCount, dst.TrackedCount);

        IReadOnlyList<TileSnapshot> r1 = dst.Tick(30);
        TileSnapshot s1 = Assert.Single(r1);
        Assert.Equal(5, s1.X);
        Assert.Equal((ushort)12, s1.TileType);

        IReadOnlyList<TileSnapshot> r2 = dst.Tick(40);
        TileSnapshot s2 = Assert.Single(r2);
        Assert.Equal(7, s2.X);
        Assert.False(s2.HasTile);
        Assert.Equal((byte)200, s2.LiquidAmount);
    }

    [Fact]
    public void SafeRestoreDisabled_DoesNotTrack()
    {
        var engine = new TerrariaReactionEngine(safeRestoreEnabled: false);
        Assert.Empty(engine.RecordEdit(1, 1, 1, true, 0, 0, EditKind.TempWall, 50));
        Assert.Equal(0, engine.TrackedCount);
    }

    [Fact]
    public void ConfigBounds_AreClamped()
    {
        var engine = new TerrariaReactionEngine(maxTempTiles: 1, maxWildfireRing: 99);
        Assert.Equal(TerrariaReactionEngine.MinTempTilesLimit, engine.MaxTempTiles);
        Assert.Equal(TerrariaReactionEngine.MaxWildfireRingLimit, engine.MaxWildfireRing);

        engine.MaxTempTiles = 99999;
        engine.MaxWildfireRing = -3;
        Assert.Equal(TerrariaReactionEngine.MaxTempTilesLimit, engine.MaxTempTiles);
        Assert.Equal(TerrariaReactionEngine.MinWildfireRingLimit, engine.MaxWildfireRing);
    }

    [Fact]
    public void ComputeRiftKnockback_HandlesWallSlamAndChasmFall()
    {
        RiftKnockbackResult slam = TerrariaReactionEngine.ComputeRiftKnockback(
            startX: 10, startY: 10, dirX: 1, dirY: 0,
            isSolid: (x, y) => x == 13,
            isChasm: (_, _) => false,
            maxDistanceTiles: 6,
            baseSlamDamage: 24);

        Assert.True(slam.HitWall);
        Assert.False(slam.FellInChasm);
        Assert.True(slam.Stunned);
        Assert.Equal(24, slam.BonusDamage);
        Assert.Equal(12, slam.EndX);
        Assert.Equal(10, slam.EndY);

        RiftKnockbackResult chasm = TerrariaReactionEngine.ComputeRiftKnockback(
            startX: 10, startY: 10, dirX: 1, dirY: 0,
            isSolid: (_, _) => false,
            isChasm: (x, y) => x == 12 && y == 10,
            maxDistanceTiles: 6);

        Assert.False(chasm.HitWall);
        Assert.True(chasm.FellInChasm);
        Assert.False(chasm.Stunned);
        Assert.Equal(0, chasm.BonusDamage);
        Assert.Equal(12, chasm.EndX);
    }

    [Fact]
    public void ImportState_SanitizesNonPositiveAndDuplicateSequenceIds()
    {
        var engine = new TerrariaReactionEngine();
        var edits = new[]
        {
            new TrackedTileEdit(1, 1, 10, true, 0, 0, EditKind.TempWall, 50, SequenceId: 0),
            new TrackedTileEdit(2, 2, 11, true, 0, 0, EditKind.TempWall, 50, SequenceId: 5),
            new TrackedTileEdit(3, 3, 12, true, 0, 0, EditKind.TempWall, 50, SequenceId: 5),
            new TrackedTileEdit(4, 4, 13, true, 0, 0, EditKind.TempWall, 50, SequenceId: -3),
        };

        engine.ImportState(new ReactionEngineState(CurrentTick: 10, NextSequenceId: 2, Edits: edits));
        IReadOnlyList<TileSnapshot> restored = engine.RestoreAll();

        Assert.Equal(4, restored.Count);
        Assert.All(restored, s => Assert.True(s.SequenceId > 0));
        Assert.Equal(4, restored.Select(s => s.SequenceId).Distinct().Count());
    }

    [Fact]
    public void LoweringMaxTempTiles_ImmediatelyEvictsExcessAndRestoresOnTick()
    {
        var engine = new TerrariaReactionEngine(maxTempTiles: 32);
        for (int i = 0; i < 20; i++)
        {
            engine.RecordEdit(i, 0, (ushort)(i + 1), true, 0, 0, EditKind.TempWall, durationTicks: 200);
        }
        Assert.Equal(20, engine.TrackedCount);

        engine.MaxTempTiles = 16;
        Assert.Equal(16, engine.TrackedCount);

        IReadOnlyList<TileSnapshot> flushed = engine.Tick(0);
        Assert.Equal(4, flushed.Count);
        Assert.Equal(new[] { 0, 1, 2, 3 }, flushed.Select(f => f.X).ToArray());
    }

    [Fact]
    public void ComputeRiftKnockback_GuardsNonFiniteSpeed_StartChasm_AndDiagonalCornerCut()
    {
        RiftKnockbackResult nanSpeed = TerrariaReactionEngine.ComputeRiftKnockback(
            0, 0, 1, 0, (_, _) => false, (_, _) => false, baseSpeed: float.NaN);
        Assert.Equal(0f, nanSpeed.VelocityX);
        Assert.Equal(0f, nanSpeed.VelocityY);

        RiftKnockbackResult negSpeed = TerrariaReactionEngine.ComputeRiftKnockback(
            0, 0, 1, 0, (_, _) => false, (_, _) => false, baseSpeed: -5f);
        Assert.Equal(0f, negSpeed.VelocityX);

        RiftKnockbackResult startChasm = TerrariaReactionEngine.ComputeRiftKnockback(
            5, 5, 1, 0, (_, _) => false, (x, y) => x == 5 && y == 5);
        Assert.True(startChasm.FellInChasm);
        Assert.Equal(5, startChasm.EndX);

        // Orthogonal walls at (1,0) and (0,1) block diagonal step to (1,1).
        RiftKnockbackResult corner = TerrariaReactionEngine.ComputeRiftKnockback(
            0, 0, 1, 1,
            isSolid: (x, y) => (x == 1 && y == 0) || (x == 0 && y == 1),
            isChasm: (_, _) => false);
        Assert.True(corner.HitWall);
        Assert.Equal(0, corner.EndX);
        Assert.Equal(0, corner.EndY);
    }

    [Fact]
    public void BiomeResonance_ResolvesPriorityAndDistinctModifiers()
    {
        Assert.Equal(TerrariaBiomeKind.Underworld, TerrariaReactionEngine.ResolveLiveBiome(true, true, true, true, true));
        Assert.Equal(TerrariaBiomeKind.Corruption, TerrariaReactionEngine.ResolveLiveBiome(false, true, true, true, true));
        Assert.Equal(TerrariaBiomeKind.Snow, TerrariaReactionEngine.ResolveLiveBiome(false, false, true, true, true));
        Assert.Equal(TerrariaBiomeKind.Jungle, TerrariaReactionEngine.ResolveLiveBiome(false, false, false, true, true));
        Assert.Equal(TerrariaBiomeKind.Desert, TerrariaReactionEngine.ResolveLiveBiome(false, false, false, false, true));
        Assert.Equal(TerrariaBiomeKind.Forest, TerrariaReactionEngine.ResolveLiveBiome(false, false, false, false, false));

        Assert.Equal(1, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Forest).TurnOneEnergyBonus);
        Assert.Equal(1, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Snow).FrostStackBonus);
        Assert.Equal(3, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Jungle).VineDetonationBonus);
        Assert.Equal(10, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Desert).HighGroundBonusPercent);
        Assert.Equal(1, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Corruption).RiftDistanceBonus);
        Assert.Equal(3, TerrariaReactionEngine.GetBiomeResonance(TerrariaBiomeKind.Underworld).FlameDamageBonus);
    }
}

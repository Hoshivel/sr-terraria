using System;
using System.Collections.Generic;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace SrTerraria.Common.Systems;

/// <summary>
/// Manages the OpenAstrolabe keybind, safe temporary terrain restoration, and hardened world persistence.
/// </summary>
public sealed class SrWorldSystem : ModSystem
{
    private const string TagTick = "sr_tick";
    private const string TagNextSeq = "sr_next_seq";
    private const string TagEdits = "sr_edits";

    public static bool IsLoaded { get; private set; }

    public static ModKeybind? OpenAstrolabeKeybind { get; private set; }

    public TerrariaReactionEngine ReactionEngine { get; } = new();

    public override void Load()
    {
        OpenAstrolabeKeybind = KeybindLoader.RegisterKeybind(Mod, "OpenAstrolabe", "K");
        IsLoaded = true;
    }

    public override void Unload()
    {
        IsLoaded = false;
        OpenAstrolabeKeybind = null;
    }

    public override void ClearWorld()
    {
        ReactionEngine.RestoreAll();
        ApplyConfig(SrTerrariaConfig.Instance);
    }

    public override void OnWorldLoad()
    {
        ApplyConfig(SrTerrariaConfig.Instance);
    }

    public void ApplyConfig(SrTerrariaConfig? config)
    {
        if (config is null)
        {
            return;
        }

        ReactionEngine.SafeRestoreEnabled = config.SafeTerrainRestore;
        ReactionEngine.MaxTempTiles = config.MaxTempTiles;
        ReactionEngine.MaxWildfireRing = config.MaxWildfireRing;

        if (!Main.gameMenu && Main.netMode != NetmodeID.MultiplayerClient)
        {
            ApplySnapshots(ReactionEngine.Tick(0));
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        IReadOnlyList<TileSnapshot> due = ReactionEngine.Tick(1);
        ApplySnapshots(due);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        ReactionEngineState state = ReactionEngine.ExportState();
        tag[TagTick] = state.CurrentTick;
        tag[TagNextSeq] = state.NextSequenceId;

        var serialized = new List<TagCompound>(state.Edits.Count);
        foreach (TrackedTileEdit edit in state.Edits)
        {
            serialized.Add(new TagCompound
            {
                ["x"] = edit.X,
                ["y"] = edit.Y,
                ["t"] = (int)edit.OriginalTileType,
                ["h"] = edit.OriginalHasTile,
                ["la"] = (int)edit.OriginalLiquidAmount,
                ["lt"] = (int)edit.OriginalLiquidType,
                ["k"] = (int)edit.Kind,
                ["e"] = edit.ExpiryTick,
                ["s"] = edit.SequenceId,
                ["p"] = edit.PlacedTileType,
            });
        }

        tag[TagEdits] = serialized;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        long tick = tag.ContainsKey(TagTick) ? Math.Max(0L, tag.GetLong(TagTick)) : 0L;
        long nextSeq = tag.ContainsKey(TagNextSeq) ? Math.Max(1L, tag.GetLong(TagNextSeq)) : 1L;
        var edits = new List<TrackedTileEdit>();

        if (tag.ContainsKey(TagEdits))
        {
            IList<TagCompound> list = tag.GetList<TagCompound>(TagEdits);
            int maxEntries = Math.Min(list.Count, TerrariaReactionEngine.MaxTempTilesLimit);
            for (int i = 0; i < maxEntries; i++)
            {
                TagCompound entry = list[i];
                if (entry is null)
                {
                    continue;
                }

                int x = entry.ContainsKey("x") ? entry.GetInt("x") : -1;
                int y = entry.ContainsKey("y") ? entry.GetInt("y") : -1;
                if (!WorldGen.InWorld(x, y, 2))
                {
                    continue;
                }

                int rawType = entry.ContainsKey("t") ? entry.GetInt("t") : 0;
                ushort tileType = (ushort)Math.Clamp(rawType, 0, Math.Max(0, TileLoader.TileCount - 1));
                bool hasTile = entry.ContainsKey("h") && entry.GetBool("h");
                byte liquidAmt = (byte)Math.Clamp(entry.ContainsKey("la") ? entry.GetInt("la") : 0, 0, 255);
                byte liquidType = (byte)Math.Clamp(entry.ContainsKey("lt") ? entry.GetInt("lt") : 0, 0, 3);
                int rawKind = entry.ContainsKey("k") ? entry.GetInt("k") : 0;
                EditKind kind = Enum.IsDefined(typeof(EditKind), rawKind) ? (EditKind)rawKind : EditKind.TempWall;
                long expiry = entry.ContainsKey("e") ? Math.Max(0L, entry.GetLong("e")) : tick + 60L;
                int placed = entry.ContainsKey("p") ? entry.GetInt("p") : TerrariaReactionEngine.PlacedUnknown;
                long seq = entry.ContainsKey("s") ? Math.Max(0L, entry.GetLong("s")) : 0L;

                edits.Add(new TrackedTileEdit(
                    x,
                    y,
                    tileType,
                    hasTile,
                    liquidAmt,
                    liquidType,
                    kind,
                    expiry,
                    seq,
                    placed));
            }
        }

        ReactionEngine.ImportState(new ReactionEngineState(tick, nextSeq, edits));
    }

    /// <summary>
    /// Checks whether a tile coordinate is safe for temporary elemental mutation or restoration.
    /// Protects chests, containers, frame-important multi-tiles (including Astral Sandbox Tables), and tiles supporting them.
    /// </summary>
    public static bool CanMutateTile(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 2))
        {
            return false;
        }

        Tile tile = Main.tile[x, y];
        if (tile.HasTile && (
            TileID.Sets.BasicChest[tile.TileType] ||
            Main.tileContainer[tile.TileType] ||
            Main.tileFrameImportant[tile.TileType] ||
            !WorldGen.CanKillTile(x, y)))
        {
            return false;
        }

        if (WorldGen.InWorld(x, y - 1, 2))
        {
            Tile above = Main.tile[x, y - 1];
            if (above.HasTile && (
                TileID.Sets.BasicChest[above.TileType] ||
                Main.tileContainer[above.TileType] ||
                Main.tileFrameImportant[above.TileType] ||
                TileID.Sets.PreventsTileRemovalIfOnTopOfIt[above.TileType]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Safely places a temporary tile and tracks its original native state for restoration.
    /// </summary>
    public bool PlaceTemporaryTile(int x, int y, ushort newTileType, EditKind kind, int durationTicks, bool clearLiquid = true)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !CanMutateTile(x, y))
        {
            return false;
        }

        Tile tile = Main.tile[x, y];
        IReadOnlyList<TileSnapshot> evicted = ReactionEngine.RecordEdit(
            x,
            y,
            tile.TileType,
            tile.HasTile,
            tile.LiquidAmount,
            (byte)tile.LiquidType,
            kind,
            durationTicks,
            newTileType);

        ApplySnapshots(evicted);

        tile.HasTile = true;
        tile.TileType = newTileType;
        if (clearLiquid)
        {
            tile.LiquidAmount = 0;
        }

        WorldGen.SquareTileFrame(x, y, true);
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendTileSquare(-1, x, y, 1);
        }

        return true;
    }

    /// <summary>
    /// Safely converts a tile to temporary air/steam and tracks original state for restoration.
    /// </summary>
    public bool RecordTemporaryClear(int x, int y, EditKind kind, int durationTicks)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !CanMutateTile(x, y))
        {
            return false;
        }

        Tile tile = Main.tile[x, y];
        IReadOnlyList<TileSnapshot> evicted = ReactionEngine.RecordEdit(
            x,
            y,
            tile.TileType,
            tile.HasTile,
            tile.LiquidAmount,
            (byte)tile.LiquidType,
            kind,
            durationTicks,
            TerrariaReactionEngine.PlacedNothing);

        ApplySnapshots(evicted);

        tile.HasTile = false;
        tile.LiquidAmount = 0;
        WorldGen.SquareTileFrame(x, y, true);
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendTileSquare(-1, x, y, 1);
        }

        return true;
    }

    private static void ApplySnapshots(IReadOnlyList<TileSnapshot> snapshots)
    {
        if (snapshots.Count == 0)
        {
            return;
        }

        foreach (TileSnapshot snap in snapshots)
        {
            // Re-check safety before restoring so newly placed chests or Astral Sandbox Tables are never overwritten.
            if (!CanMutateTile(snap.X, snap.Y))
            {
                continue;
            }

            Tile tile = Main.tile[snap.X, snap.Y];
            if (!snap.CanRestoreOver(tile.HasTile, tile.TileType))
            {
                continue; // a player built here: keep their tile
            }

            tile.HasTile = snap.HasTile;
            if (snap.HasTile)
            {
                tile.TileType = snap.TileType;
            }

            tile.LiquidAmount = snap.LiquidAmount;
            tile.LiquidType = snap.LiquidType;

            WorldGen.SquareTileFrame(snap.X, snap.Y, true);
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendTileSquare(-1, snap.X, snap.Y, 1);
            }
        }
    }
}

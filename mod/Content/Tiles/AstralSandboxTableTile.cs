using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using SrTerraria.Common.Systems;
using SrTerraria.Content.Items.Placeable;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace SrTerraria.Content.Tiles;

/// <summary>
/// Placeable 3x2 ornate gilded obsidian Astral Sandbox Table.
/// Right-click opens the Shattered Astrolabe UI; PostDraw projects a floating holographic
/// miniature Shattered Realms Tree and celestial aura ring above the tabletop.
/// </summary>
public sealed class AstralSandboxTableTile : ModTile
{
    private static readonly Rectangle HoloTreeSourceRect = new(320, 160, 64, 64);
    private static readonly Rectangle HoloRingSourceRect = new(480, 0, 32, 32);
    private static Asset<Texture2D>? _sheetAsset;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLavaDeath[Type] = false;
        Main.tileLighted[Type] = true;

        if (!Main.dedServ)
        {
            _sheetAsset = ModContent.Request<Texture2D>("SrTerraria/Assets/AstralSheet");
        }

        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x2);
        TileObjectData.newTile.Width = 3;
        TileObjectData.newTile.Height = 2;
        TileObjectData.newTile.Origin = new Point16(1, 1);
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = new[] { 16, 16 };
        TileObjectData.newTile.AnchorBottom = new AnchorData(
            AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
            TileObjectData.newTile.Width,
            0);
        TileObjectData.newTile.HookPostPlaceMyPlayer = new PlacementHook(
            ModContent.GetInstance<AstralSandboxTableEntity>().Hook_AfterPlacement,
            -1,
            0,
            true);
        TileObjectData.addTile(Type);

        AddMapEntry(new Color(214, 172, 74), CreateMapEntryName());
        DustType = DustID.Obsidian;
    }

    public override void Unload()
    {
        _sheetAsset = null;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f + i * 0.25f);
        r = 0.36f * pulse;
        g = 0.56f * pulse;
        b = 0.72f * pulse;
    }

    public override void MouseOver(int i, int j)
    {
        if (Main.dedServ)
        {
            return;
        }

        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ModContent.ItemType<AstralSandboxTableItem>();
    }

    public override bool RightClick(int i, int j)
    {
        Tile tile = Main.tile[i, j];
        int topLeftX = i - (tile.TileFrameX % 54) / 18;
        int topLeftY = j - (tile.TileFrameY % 36) / 18;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SrTerraria.SendTablePulse(topLeftX, topLeftY);
        }
        else if (TileEntity.ByPosition.TryGetValue(new Point16(topLeftX, topLeftY), out TileEntity? te) &&
                 te is AstralSandboxTableEntity tableEntity)
        {
            tableEntity.RecordInteraction();
        }

        if (!Main.dedServ)
        {
            SpawnHologramPulseDust(topLeftX, topLeftY);
            SoundEngine.PlaySound(SoundID.MenuOpen, new Vector2((topLeftX + 1.5f) * 16f, topLeftY * 16f));
            AstrolabeUISystem.ShowUI();
        }

        return true;
    }

    public override void KillMultiTile(int i, int j, int frameX, int frameY)
    {
        // tModLoader 1.4.4 auto-drops AstralSandboxTableItem via Item.DefaultToPlaceableTile.
        ModContent.GetInstance<AstralSandboxTableEntity>().Kill(i, j);
    }

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.dedServ)
        {
            return;
        }

        Tile tile = Main.tile[i, j];
        // Draw the floating holographic Shattered Realms Tree ONCE per 3x2 table (at top-left frame only).
        if (tile.TileFrameX != 0 || tile.TileFrameY != 0)
        {
            return;
        }

        if (_sheetAsset is null || _sheetAsset.State != AssetState.Loaded)
        {
            return;
        }

        Texture2D sheet = _sheetAsset.Value;
        Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        var screenOrigin = new Vector2((int)Main.screenPosition.X, (int)Main.screenPosition.Y);
        float time = Main.GlobalTimeWrappedHourly;
        float bobY = MathF.Sin(time * 2.2f + i * 0.4f) * 3.5f;
        float glowPulse = 0.72f + 0.28f * MathF.Sin(time * 3.1f + j * 0.3f);

        Vector2 anchor = new Vector2((i + 1.5f) * 16f, j * 16f - 22f + bobY) - screenOrigin + zero;

        // Soft glowing celestial aura ring floating horizontally just above the tabletop.
        Vector2 ringPos = new Vector2((i + 1.5f) * 16f, j * 16f - 4f) - screenOrigin + zero;
        Color ringColor = new Color(138, 232, 255, 0) * (0.58f * glowPulse);
        spriteBatch.Draw(
            sheet,
            ringPos,
            HoloRingSourceRect,
            ringColor,
            0f,
            new Vector2(16f, 16f),
            new Vector2(1.45f, 0.48f),
            SpriteEffects.None,
            0f);

        // Floating miniature holographic Shattered Realms Tree.
        Color treeColor = new Color(210, 246, 255, 220) * (0.85f * glowPulse);
        spriteBatch.Draw(
            sheet,
            anchor,
            HoloTreeSourceRect,
            treeColor,
            0f,
            new Vector2(32f, 32f),
            0.78f,
            SpriteEffects.None,
            0f);
    }

    public static void SpawnHologramPulseDust(int topLeftX, int topLeftY)
    {
        if (Main.dedServ)
        {
            return;
        }

        Vector2 origin = new Vector2((topLeftX + 1.5f) * 16f, topLeftY * 16f - 10f);
        for (int k = 0; k < 10; k++)
        {
            Dust.NewDust(origin - new Vector2(18f, 12f), 36, 20, DustID.BlueFairy, Scale: 0.9f);
        }
    }
}

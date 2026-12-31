using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Flame Rune Staff: BFS-connected wildfire spread (capped by MaxWildfireRing),
/// detonates vine-snared NPCs, evaporates water/lava into steam, and melts ice.
/// </summary>
public sealed class FlameRuneStaff : ModItem
{
    private const int BaseDamage = 18;
    private const float BaseKnockBack = 2f;
    private const int SteamRestoreTicks = 240;
    private const int WildfireRestoreTicks = 300;
    private const int MeltRestoreTicks = 300;
    private static readonly (int Dx, int Dy)[] CardinalDirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.DamageType = DamageClass.Magic;
        Item.damage = BaseDamage;
        Item.knockBack = BaseKnockBack;
        Item.mana = 6;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 40);
        Item.UseSound = SoundID.Item20;
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
        {
            return true;
        }

        Vector2 targetWorld = Main.MouseWorld;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SrTerraria.SendStaffCast(SrTerraria.StaffFlame, targetWorld);
            return true;
        }

        ExecuteAt(player, targetWorld, runLogic: true, runFx: !Main.dedServ);
        return true;
    }

    public static void ExecuteAt(Player player, Vector2 targetWorld, bool runLogic, bool runFx)
    {
        if (runFx && !Main.dedServ)
        {
            for (int i = 0; i < 12; i++)
            {
                Dust.NewDust(targetWorld - new Vector2(16f, 16f), 32, 32, DustID.Torch, Scale: 1.3f);
            }
        }

        if (!runLogic || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        int cx = (int)(targetWorld.X / 16f);
        int cy = (int)(targetWorld.Y / 16f);
        SrWorldSystem worldSys = ModContent.GetInstance<SrWorldSystem>();
        int ringCap = worldSys.ReactionEngine.MaxWildfireRing;

        // Immediate 3x3 liquid steam evaporation and ice melting.
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                int tx = cx + dx;
                int ty = cy + dy;
                if (!SrWorldSystem.CanMutateTile(tx, ty))
                {
                    continue;
                }

                Tile tile = Main.tile[tx, ty];
                if (tile.LiquidAmount > 0 && (tile.LiquidType == LiquidID.Water || tile.LiquidType == LiquidID.Lava))
                {
                    worldSys.RecordTemporaryClear(tx, ty, EditKind.SteamCloud, SteamRestoreTicks);
                }
                else if (tile.HasTile && (tile.TileType == TileID.IceBlock || tile.TileType == TileID.BreakableIce))
                {
                    worldSys.RecordTemporaryClear(tx, ty, EditKind.Wildfire, MeltRestoreTicks);
                }
            }
        }

        // BFS-connected wildfire spread so flames do not jump across solid stone walls.
        var queue = new Queue<(int X, int Y, int Ring)>();
        var visited = new HashSet<(int X, int Y)>();
        queue.Enqueue((cx, cy, 0));
        visited.Add((cx, cy));

        while (queue.Count > 0)
        {
            var (tx, ty, ring) = queue.Dequeue();
            bool ignitable = false;
            if (SrWorldSystem.CanMutateTile(tx, ty))
            {
                Tile tile = Main.tile[tx, ty];
                ignitable = tile.HasTile && (
                    tile.TileType == TileID.Grass ||
                    tile.TileType == TileID.JungleGrass ||
                    tile.TileType == TileID.Vines ||
                    tile.TileType == TileID.JungleVines);

                if (ignitable)
                {
                    worldSys.PlaceTemporaryTile(tx, ty, TileID.Dirt, EditKind.Wildfire, WildfireRestoreTicks, clearLiquid: false);
                }
            }

            if (ring >= ringCap)
            {
                continue;
            }

            // Always expand out from the origin tile to seed neighboring grass/vines, then only through ignited tiles.
            if (ring == 0 || ignitable)
            {
                foreach (var (dx, dy) in CardinalDirs)
                {
                    int nx = tx + dx;
                    int ny = ty + dy;
                    if (!visited.Add((nx, ny)))
                    {
                        continue;
                    }
                    queue.Enqueue((nx, ny, ring + 1));
                }
            }
        }

        // Ignite nearby NPCs and detonate poisoned/vine-snared targets.
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage)
            {
                continue;
            }

            if (Vector2.Distance(npc.Center, targetWorld) > 96f)
            {
                continue;
            }

            SrPlayer srPlayer = player.GetModPlayer<SrPlayer>();
            int bonus = srPlayer.CurrentBiomeProfile.FlameDamageBonus
                + (srPlayer.HasPhoenixAsh ? 6 : 0)
                + (srPlayer.HasAstralPrism ? 4 : 0);
            bool isVineSnared = npc.HasBuff(BuffID.Poisoned);
            int damage = (isVineSnared ? BaseDamage + 28 + srPlayer.CurrentBiomeProfile.VineDetonationBonus : BaseDamage) + bonus;
            npc.AddBuff(BuffID.OnFire, 240);
            if (isVineSnared)
            {
                int buffIdx = npc.FindBuffIndex(BuffID.Poisoned);
                if (buffIdx >= 0)
                {
                    npc.DelBuff(buffIdx);
                }
            }

            int dir = npc.Center.X >= player.Center.X ? 1 : -1;
            NPC.HitInfo hit = npc.CalculateHitInfo(damage, dir, false, BaseKnockBack, DamageClass.Magic);
            npc.StrikeNPC(hit);
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendStrikeNPC(npc, hit);
            }
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Wood, 12)
            .AddIngredient(ItemID.Torch, 10)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

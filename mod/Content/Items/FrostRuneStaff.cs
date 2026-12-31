using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Frost Rune Staff: freezes a 3x3 water area into temporary ice bridges,
/// chills NPCs, and triggers Shatter bonus damage on already chilled/frostburned foes.
/// </summary>
public sealed class FrostRuneStaff : ModItem
{
    private const int BaseDamage = 16;
    private const float BaseKnockBack = 1.5f;
    private const int IceBridgeTicks = 360;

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
        Item.UseSound = SoundID.Item28;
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
            SrTerraria.SendStaffCast(SrTerraria.StaffFrost, targetWorld);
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
                Dust.NewDust(targetWorld - new Vector2(18f, 18f), 36, 36, DustID.IceTorch, Scale: 1.2f);
            }
        }

        if (!runLogic || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        int cx = (int)(targetWorld.X / 16f);
        int cy = (int)(targetWorld.Y / 16f);
        SrWorldSystem worldSys = ModContent.GetInstance<SrWorldSystem>();

        // Freeze 3x3 liquid into temporary ice bridge or clear burning torches into steam.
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
                if (tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Water)
                {
                    worldSys.PlaceTemporaryTile(tx, ty, TileID.IceBlock, EditKind.IceBridge, IceBridgeTicks, clearLiquid: true);
                }
                else if (tile.HasTile && tile.TileType == TileID.Torches)
                {
                    worldSys.RecordTemporaryClear(tx, ty, EditKind.SteamCloud, 180);
                }
            }
        }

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
            int shatterBonus = 24 + srPlayer.CurrentBiomeProfile.ShatterDamageBonus * 2
                + (srPlayer.HasFrostMirror ? 8 : 0)
                + (srPlayer.HasAstralPrism ? 4 : 0);
            bool alreadyChilled = npc.HasBuff(BuffID.Chilled) || npc.HasBuff(BuffID.Frostburn2);
            int damage = alreadyChilled ? BaseDamage + shatterBonus : BaseDamage + (srPlayer.HasFrostMirror ? 4 : 0);
            npc.AddBuff(BuffID.Chilled, 240);
            npc.AddBuff(BuffID.Frostburn2, 180);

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
            .AddIngredient(ItemID.IceBlock, 12)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

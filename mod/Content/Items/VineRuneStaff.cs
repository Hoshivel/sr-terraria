using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Vine Rune Staff: conjures a temporary vine/thorn snare zone that slows and poisons NPCs,
/// priming them for Flame Rune Staff Vine Burn Detonation.
/// </summary>
public sealed class VineRuneStaff : ModItem
{
    private const int BaseDamage = 10;
    private const float BaseKnockBack = 0.5f;
    private const int VineDurationTicks = 300;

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
        Item.UseSound = SoundID.Grass;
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
            SrTerraria.SendStaffCast(SrTerraria.StaffVine, targetWorld);
            return true;
        }

        ExecuteAt(player, targetWorld, runLogic: true, runFx: !Main.dedServ);
        return true;
    }

    public static void ExecuteAt(Player player, Vector2 targetWorld, bool runLogic, bool runFx)
    {
        if (runFx && !Main.dedServ)
        {
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDust(targetWorld - new Vector2(20f, 12f), 40, 24, DustID.Grass, Scale: 1.1f);
            }
        }

        if (!runLogic || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        int cx = (int)(targetWorld.X / 16f);
        int cy = (int)(targetWorld.Y / 16f);
        SrWorldSystem worldSys = ModContent.GetInstance<SrWorldSystem>();

        for (int dx = -1; dx <= 1; dx++)
        {
            int tx = cx + dx;
            if (!SrWorldSystem.CanMutateTile(tx, cy))
            {
                continue;
            }

            Tile tile = Main.tile[tx, cy];
            if (!tile.HasTile)
            {
                worldSys.PlaceTemporaryTile(tx, cy, TileID.Cobweb, EditKind.VineSnare, VineDurationTicks, clearLiquid: false);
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
            int bonus = srPlayer.CurrentBiomeProfile.PoisonDamageBonus * 2
                + (srPlayer.HasBriarCrown ? 6 : 0)
                + (srPlayer.HasAstralPrism ? 3 : 0);
            npc.AddBuff(BuffID.Poisoned, srPlayer.HasBriarCrown ? 420 : 300);
            npc.velocity *= 0.25f;
            npc.netUpdate = true;

            int dir = npc.Center.X >= player.Center.X ? 1 : -1;
            NPC.HitInfo hit = npc.CalculateHitInfo(BaseDamage + bonus, dir, false, BaseKnockBack, DamageClass.Magic);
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
            .AddIngredient(ItemID.Acorn, 5)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

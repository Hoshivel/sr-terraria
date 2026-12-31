using System;
using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Rift Rune Staff: fires a directional knockback pulse using
/// <see cref="TerrariaReactionEngine.ComputeRiftKnockback"/> for wall-slam bonus damage and chasm drops.
/// </summary>
public sealed class RiftRuneStaff : ModItem
{
    private const int BaseDamage = 14;
    private const float BaseKnockBack = 8f;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useTime = 26;
        Item.useAnimation = 26;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.DamageType = DamageClass.Magic;
        Item.damage = BaseDamage;
        Item.knockBack = BaseKnockBack;
        Item.mana = 7;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 45);
        Item.UseSound = SoundID.Item8;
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
            SrTerraria.SendStaffCast(SrTerraria.StaffRift, targetWorld);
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
                Dust.NewDust(targetWorld - new Vector2(16f, 16f), 32, 32, DustID.PurpleTorch, Scale: 1.25f);
            }
        }

        if (!runLogic || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        // Clean symmetric 8-way direction from caster to cursor.
        Vector2 delta = targetWorld - player.Center;
        float absX = Math.Abs(delta.X);
        float absY = Math.Abs(delta.Y);
        int dirX = absY > absX * 2f ? 0 : (delta.X >= 0f ? 1 : -1);
        int dirY = absX > absY * 2f ? 0 : (delta.Y >= 0f ? 1 : -1);
        if (dirX == 0 && dirY == 0)
        {
            dirX = player.direction >= 0 ? 1 : -1;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.knockBackResist <= 0f)
            {
                continue;
            }

            if (Vector2.Distance(npc.Center, targetWorld) > 112f)
            {
                continue;
            }

            int startX = (int)(npc.Center.X / 16f);
            int startY = (int)(npc.Center.Y / 16f);

            SrPlayer srPlayer = player.GetModPlayer<SrPlayer>();
            int maxDist = 6 + srPlayer.CurrentBiomeProfile.RiftDistanceBonus + (srPlayer.HasRiftCompass ? 2 : 0);
            int slamDmg = 22 + (srPlayer.HasRiftCompass ? 8 : 0) + (srPlayer.HasAstralPrism ? 5 : 0);

            RiftKnockbackResult kb = TerrariaReactionEngine.ComputeRiftKnockback(
                startX,
                startY,
                dirX,
                dirY,
                isSolid: (tx, ty) => WorldGen.InWorld(tx, ty, 2) && Main.tile[tx, ty].HasTile && Main.tileSolid[Main.tile[tx, ty].TileType],
                isChasm: (tx, ty) => !WorldGen.InWorld(tx, ty, 2) || (ty > startY + 5 && !Main.tile[tx, ty].HasTile),
                maxDistanceTiles: maxDist,
                baseSlamDamage: slamDmg,
                baseSpeed: 12f);

            float extraDownward = kb.FellInChasm ? 6f : 0f;
            npc.velocity = new Vector2(kb.VelocityX, kb.VelocityY + extraDownward);
            npc.netUpdate = true;

            int totalDamage = BaseDamage + kb.BonusDamage + (kb.FellInChasm ? 12 : 0);
            if (kb.Stunned)
            {
                npc.AddBuff(BuffID.Confused, 120);
            }

            int hitDir = dirX != 0 ? dirX : (npc.Center.X >= player.Center.X ? 1 : -1);
            NPC.HitInfo hit = npc.CalculateHitInfo(totalDamage, hitDir, false, BaseKnockBack, DamageClass.Magic);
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
            .AddIngredient(ItemID.Feather, 3)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

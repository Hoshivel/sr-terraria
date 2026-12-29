using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Wall Rune Staff: raises a temporary 3-high stone brick barrier tracked for safe restoration.
/// </summary>
public sealed class WallRuneStaff : ModItem
{
    private const int WallDurationTicks = 420;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useTime = 28;
        Item.useAnimation = 28;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 0;
        Item.mana = 8;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 40);
        Item.UseSound = SoundID.Tink;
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
            SrTerraria.SendStaffCast(SrTerraria.StaffWall, targetWorld);
            return true;
        }

        ExecuteAt(player, targetWorld, runLogic: true, runFx: !Main.dedServ);
        return true;
    }

    public static void ExecuteAt(Player player, Vector2 targetWorld, bool runLogic, bool runFx)
    {
        _ = player;
        if (runFx && !Main.dedServ)
        {
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDust(targetWorld - new Vector2(12f, 24f), 24, 48, DustID.Stone, Scale: 1.1f);
            }
        }

        if (!runLogic || Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        int cx = (int)(targetWorld.X / 16f);
        int cy = (int)(targetWorld.Y / 16f);
        SrWorldSystem worldSys = ModContent.GetInstance<SrWorldSystem>();

        for (int dy = -1; dy <= 1; dy++)
        {
            int ty = cy + dy;
            if (!SrWorldSystem.CanMutateTile(cx, ty))
            {
                continue;
            }

            Tile tile = Main.tile[cx, ty];
            if (!tile.HasTile)
            {
                worldSys.PlaceTemporaryTile(cx, ty, TileID.GrayBrick, EditKind.TempWall, WallDurationTicks, clearLiquid: false);
            }
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Wood, 10)
            .AddIngredient(ItemID.GrayBrick, 15)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

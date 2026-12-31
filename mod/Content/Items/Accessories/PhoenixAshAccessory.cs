using SrTerraria.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Accessories;

/// <summary>
/// Phoenix Ash Accessory Relic: fire resistance, OnFire immunity, and low-HP Phoenix ember burst (20s cooldown).
/// </summary>
public sealed class PhoenixAshAccessory : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1, silver: 50);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.fireWalk = true;
        player.buffImmune[BuffID.OnFire] = true;
        player.GetModPlayer<SrPlayer>().HasPhoenixAsh = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Obsidian, 15)
            .AddIngredient(ItemID.Torch, 20)
            .AddIngredient(ItemID.FallenStar, 3)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

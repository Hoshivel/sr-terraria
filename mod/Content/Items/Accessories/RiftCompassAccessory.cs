using SrTerraria.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Accessories;

/// <summary>
/// Rift Compass Accessory Relic: +14% movement speed, knockback immunity, and enhanced Rift Rune knockback.
/// </summary>
public sealed class RiftCompassAccessory : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(gold: 1, silver: 25);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.moveSpeed += 0.14f;
        player.noKnockback = true;
        player.GetModPlayer<SrPlayer>().HasRiftCompass = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Feather, 6)
            .AddIngredient(ItemID.FallenStar, 3)
            .AddIngredient(ItemID.Glass, 6)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

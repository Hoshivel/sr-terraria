using SrTerraria.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Accessories;

/// <summary>
/// Briar Crown Accessory Relic: +3 life regeneration, +35% thorns reflection, and stronger Vine Rune snares.
/// </summary>
public sealed class BriarCrownAccessory : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(gold: 1, silver: 20);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.lifeRegen += 3;
        player.thorns += 0.35f;
        player.GetModPlayer<SrPlayer>().HasBriarCrown = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.JungleSpores, 8)
            .AddIngredient(ItemID.Stinger, 6)
            .AddIngredient(ItemID.Acorn, 5)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

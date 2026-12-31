using SrTerraria.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Placeable;

/// <summary>
/// Placeable item for the 3x2 Astral Sandbox Table.
/// </summary>
public sealed class AstralSandboxTableItem : ModItem
{
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<AstralSandboxTableTile>());
        Item.width = 32;
        Item.height = 24;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Obsidian, 12)
            .AddIngredient(ItemID.FallenStar, 3)
            .AddIngredient(ItemID.Wood, 15)
            .AddIngredient(ItemID.Glass, 8)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

using SrTerraria.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Accessories;

/// <summary>
/// Frost Mirror Accessory Relic: +4 defense, Chilled/Frozen immunity, and Cryo Ward retaliation.
/// </summary>
public sealed class FrostMirrorAccessory : ModItem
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
        player.statDefense += 4;
        player.buffImmune[BuffID.Chilled] = true;
        player.buffImmune[BuffID.Frozen] = true;
        player.GetModPlayer<SrPlayer>().HasFrostMirror = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.IceBlock, 25)
            .AddIngredient(ItemID.Glass, 10)
            .AddIngredient(ItemID.FallenStar, 2)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

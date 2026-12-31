using SrTerraria.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items.Accessories;

/// <summary>
/// Astral Prism Accessory Relic: +40 max mana, -10% mana cost, +8% magic damage, +5% magic crit, and elemental resonance.
/// </summary>
public sealed class AstralPrismAccessory : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1, silver: 80);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.statManaMax2 += 40;
        player.manaCost -= 0.10f;
        player.GetDamage(DamageClass.Magic) += 0.08f;
        player.GetCritChance(DamageClass.Magic) += 5f;
        player.GetModPlayer<SrPlayer>().HasAstralPrism = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FallenStar, 5)
            .AddIngredient(ItemID.Glass, 12)
            .AddIngredient(ItemID.Diamond, 1)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

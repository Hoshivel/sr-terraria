using SrTerraria.Common.Systems;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria.Content.Items;

/// <summary>
/// Shattered Astrolabe: zero-mana reusable item that toggles the standalone 6x6 board UI.
/// Players can also press the OpenAstrolabe keybind (default K).
/// </summary>
public sealed class ShatteredAstrolabeItem : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useTime = 15;
        Item.useAnimation = 15;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.consumable = false;
        Item.mana = 0;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(silver: 50);
    }

    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.MenuOpen, player.Center);
            AstrolabeUISystem.ToggleUI();
        }
        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FallenStar, 1)
            .AddIngredient(ItemID.Wood, 5)
            .AddIngredient(ItemID.StoneBlock, 5)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

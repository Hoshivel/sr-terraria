using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace SrTerraria.Common.Systems;

/// <summary>
/// Handles the OpenAstrolabe hotkey trigger and optional world-entry hint message.
/// </summary>
public sealed class SrPlayer : ModPlayer
{
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.dedServ)
        {
            return;
        }

        if (SrWorldSystem.OpenAstrolabeKeybind?.JustPressed == true)
        {
            AstrolabeUISystem.ToggleUI();
        }
    }

    public override void OnEnterWorld()
    {
        if (Main.dedServ)
        {
            return;
        }

        if (SrTerrariaClientConfig.Instance?.ShowAstrolabeHint != false)
        {
            Main.NewText(Language.GetTextValue("Mods.SrTerraria.Messages.WelcomeHint"), new Color(255, 224, 140));
        }
    }
}

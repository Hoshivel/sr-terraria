using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SrTerraria.Common.UI;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace SrTerraria.Common.Systems;

/// <summary>
/// Manages the client-side standalone Shattered Astrolabe UserInterface overlay.
/// Defers Activate() until first ShowUI() so localization tables are guaranteed loaded.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class AstrolabeUISystem : ModSystem
{
    private static UserInterface? _userInterface;
    private static AstrolabeUIState? _uiState;
    private static bool _activated;
    private static bool _isOpen;

    public static bool IsOpen => _isOpen;

    public override void Load()
    {
        if (Main.dedServ)
        {
            return;
        }

        _uiState = new AstrolabeUIState();
        _userInterface = new UserInterface();
        _activated = false;
    }

    public override void Unload()
    {
        _userInterface = null;
        _uiState = null;
        _activated = false;
        _isOpen = false;
    }

    public static void ToggleUI()
    {
        if (_isOpen)
        {
            HideUI();
        }
        else
        {
            ShowUI();
        }
    }

    public static void ShowUI()
    {
        if (Main.dedServ || _userInterface is null || _uiState is null)
        {
            return;
        }

        if (!_activated)
        {
            _uiState.Activate();
            _activated = true;
        }

        _uiState.RefreshAll();
        _userInterface.SetState(_uiState);
        _isOpen = true;
    }

    public static void HideUI()
    {
        if (Main.dedServ || _userInterface is null)
        {
            return;
        }

        _userInterface.SetState(null);
        _isOpen = false;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (_isOpen && _userInterface?.CurrentState != null)
        {
            _userInterface.Update(gameTime);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (mouseTextIndex == -1)
        {
            return;
        }

        layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
            "SrTerraria: Shattered Astrolabe",
            () =>
            {
                if (_isOpen && _userInterface?.CurrentState != null)
                {
                    _userInterface.Draw(Main.spriteBatch, new GameTime());
                }
                return true;
            },
            InterfaceScaleType.UI));
    }
}

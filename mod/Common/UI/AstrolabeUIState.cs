using Microsoft.Xna.Framework;
using Terraria;
using Terraria.UI;

namespace SrTerraria.Common.UI;

/// <summary>
/// Standalone UIState hosting the bespoke SpriteBatch-rendered AstrolabeCanvasElement.
/// Uses zero stock UITextPanel grids; all frames, isometric tiles, sprites, bars, and cards
/// are drawn directly via AstralSheet.png.
/// </summary>
public sealed class AstrolabeUIState : UIState
{
    private AstrolabeCanvasElement? _canvas;

    public override void OnInitialize()
    {
        _canvas = new AstrolabeCanvasElement();
        _canvas.Width.Set(980f, 0f);
        _canvas.Height.Set(620f, 0f);
        _canvas.HAlign = 0.5f;
        _canvas.VAlign = 0.5f;
        Append(_canvas);
    }

    public void SyncLiveBiome()
    {
        _canvas?.SyncLiveBiome();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (!Main.dedServ && _canvas != null && _canvas.ContainsPoint(Main.MouseScreen))
        {
            Main.LocalPlayer.mouseInterface = true;
        }
    }
}

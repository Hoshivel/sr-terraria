using System.ComponentModel;
using SrTerraria.Core;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace SrTerraria;

/// <summary>
/// Server-side configuration for safe terrain restoration and wildfire spread limits.
/// </summary>
public sealed class SrTerrariaConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;

    public static SrTerrariaConfig? Instance { get; private set; }

    public override void OnLoaded()
    {
        Instance = this;
    }

    public static void ClearInstance()
    {
        Instance = null;
    }

    public override void OnChanged()
    {
        if (!Main.gameMenu && Common.Systems.SrWorldSystem.IsLoaded)
        {
            ModContent.GetInstance<Common.Systems.SrWorldSystem>().ApplyConfig(this);
        }
    }

    [Header("$Mods.SrTerraria.Configs.SrTerrariaConfig.Headers.Terrain")]
    [DefaultValue(true)]
    public bool SafeTerrainRestore { get; set; } = true;

    [Range(TerrariaReactionEngine.MinTempTilesLimit, TerrariaReactionEngine.MaxTempTilesLimit)]
    [DefaultValue(TerrariaReactionEngine.DefaultMaxTempTiles)]
    public int MaxTempTiles { get; set; } = TerrariaReactionEngine.DefaultMaxTempTiles;

    [Range(TerrariaReactionEngine.MinWildfireRingLimit, TerrariaReactionEngine.MaxWildfireRingLimit)]
    [DefaultValue(TerrariaReactionEngine.DefaultMaxWildfireRing)]
    public int MaxWildfireRing { get; set; } = TerrariaReactionEngine.DefaultMaxWildfireRing;
}

/// <summary>
/// Client-side preferences for Shattered Astrolabe hints and navigation (<see cref="SrLinks.WebsiteUrl"/>).
/// </summary>
public sealed class SrTerrariaClientConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    public static SrTerrariaClientConfig? Instance { get; private set; }

    public override void OnLoaded()
    {
        Instance = this;
    }

    public static void ClearInstance()
    {
        Instance = null;
    }

    [Header("$Mods.SrTerraria.Configs.SrTerrariaClientConfig.Headers.About")]
    [DefaultValue(true)]
    public bool ShowAstrolabeHint { get; set; } = true;
}

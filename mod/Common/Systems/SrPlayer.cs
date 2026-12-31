using Microsoft.Xna.Framework;
using SrTerraria.Core;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace SrTerraria.Common.Systems;

/// <summary>
/// Tracks equipped elemental accessory relics, live Terraria Biome Resonance,
/// Phoenix Ash ember-burst cooldown, and the OpenAstrolabe hotkey trigger.
/// </summary>
public sealed class SrPlayer : ModPlayer
{
    private const int PhoenixBurstCooldownTicks = 1200; // 20 seconds
    private const int PhoenixBurstHeal = 25;
    private const int PhoenixBurstDamage = 36;
    private const float PhoenixBurstRadiusPixels = 160f;

    public bool HasFrostMirror { get; set; }
    public bool HasPhoenixAsh { get; set; }
    public bool HasRiftCompass { get; set; }
    public bool HasBriarCrown { get; set; }
    public bool HasAstralPrism { get; set; }

    public TerrariaBiomeKind CurrentBiome { get; private set; } = TerrariaBiomeKind.Forest;
    public BiomeResonanceProfile CurrentBiomeProfile => TerrariaReactionEngine.GetBiomeResonance(CurrentBiome);

    private int _phoenixCooldown;

    public override void ResetEffects()
    {
        HasFrostMirror = false;
        HasPhoenixAsh = false;
        HasRiftCompass = false;
        HasBriarCrown = false;
        HasAstralPrism = false;
    }

    public override void PostUpdateMiscEffects()
    {
        // Exact tModLoader 1.4.4 biome zone properties.
        CurrentBiome = TerrariaReactionEngine.ResolveLiveBiome(
            underworld: Player.ZoneUnderworldHeight,
            corruptOrCrimson: Player.ZoneCorrupt || Player.ZoneCrimson,
            snow: Player.ZoneSnow,
            jungle: Player.ZoneJungle,
            desert: Player.ZoneDesert);
    }

    public override void PostUpdateEquips()
    {
        if (_phoenixCooldown > 0)
        {
            _phoenixCooldown--;
        }

        if (HasPhoenixAsh && !Player.dead && _phoenixCooldown <= 0 && Player.statLife > 0 && Player.statLifeMax2 > 0)
        {
            int threshold = Player.statLifeMax2 * 35 / 100;
            if (Player.statLife <= threshold)
            {
                TriggerPhoenixEmberBurst();
            }
        }
    }

    public override void OnHitByNPC(NPC npc, Player.HurtInfo hurtInfo)
    {
        if (!HasFrostMirror || (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer))
        {
            return;
        }

        if (npc.active && !npc.friendly && !npc.dontTakeDamage)
        {
            npc.AddBuff(BuffID.Chilled, 240);
            npc.AddBuff(BuffID.Frostburn2, 180);
        }
    }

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

    private void TriggerPhoenixEmberBurst()
    {
        _phoenixCooldown = PhoenixBurstCooldownTicks;

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            Player.Heal(PhoenixBurstHeal);
            for (int i = 0; i < 20; i++)
            {
                Dust.NewDust(Player.Center - new Vector2(24f, 24f), 48, 48, DustID.Torch, Scale: 1.5f);
            }
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage)
            {
                continue;
            }

            if (Vector2.Distance(npc.Center, Player.Center) > PhoenixBurstRadiusPixels)
            {
                continue;
            }

            npc.AddBuff(BuffID.OnFire, 300);
            int dir = npc.Center.X >= Player.Center.X ? 1 : -1;
            NPC.HitInfo hit = npc.CalculateHitInfo(PhoenixBurstDamage, dir, false, 4f, DamageClass.Magic);
            npc.StrikeNPC(hit);
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendStrikeNPC(npc, hit);
            }
        }

        if (Main.netMode == NetmodeID.Server)
        {
            SrTerraria.BroadcastPhoenixBurstFx(Player.Center, ignoreClient: Player.whoAmI);
        }
    }
}

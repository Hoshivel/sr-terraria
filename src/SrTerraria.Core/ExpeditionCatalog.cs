using System;
using System.Collections.Generic;

namespace SrTerraria.Core;

/// <summary>
/// Immutable static catalog of 5 SR heroes, 24 upgradeable tactical cards,
/// 12 relics, 7 enemy archetypes (including Star Colossus Boss), and the 10-node Shattered Realms Tree Constellation.
/// </summary>
public static class ExpeditionCatalog
{
    public const int HeroCount = 5;
    public const int PartySize = 3;
    public const int CardCount = 24;
    public const int RelicCount = 12;
    public const int ConstellationNodeCount = 10;

    public static readonly IReadOnlyList<HeroDefinition> Heroes = new HeroDefinition[]
    {
        new(
            HeroId.Hakuto,
            "Hakuto",
            RuneKind.Frost,
            MaxHp: 42,
            BaseAttack: 7,
            MoveRange: 3,
            StartsWithPhoenixRebirth: false,
            StarterCards: new[] { CardId.FrostLance, CardId.PermafrostWard, CardId.StarlightMend },
            UltimateId: "UltBegoniaBloom"),
        new(
            HeroId.Sekien,
            "Sekien",
            RuneKind.Flame,
            MaxHp: 46,
            BaseAttack: 9,
            MoveRange: 3,
            StartsWithPhoenixRebirth: true,
            StarterCards: new[] { CardId.EmberBolt, CardId.WildfireWave, CardId.CinderDetonate },
            UltimateId: "UltSolarSupernova"),
        new(
            HeroId.Shadow,
            "Shadow",
            RuneKind.Rift,
            MaxHp: 38,
            BaseAttack: 10,
            MoveRange: 4,
            StartsWithPhoenixRebirth: false,
            StarterCards: new[] { CardId.RiftPulse, CardId.VoidMark, CardId.ShadowStep },
            UltimateId: "UltAllShadows"),
        new(
            HeroId.Aoiro,
            "Aoiro",
            RuneKind.Vine,
            MaxHp: 40,
            BaseAttack: 8,
            MoveRange: 3,
            StartsWithPhoenixRebirth: false,
            StarterCards: new[] { CardId.BriarSnare, CardId.VenomDart, CardId.ThornBloom },
            UltimateId: "UltNeurotoxinBarrage"),
        new(
            HeroId.Kaijin,
            "Kaijin",
            RuneKind.Wall,
            MaxHp: 44,
            BaseAttack: 7,
            MoveRange: 3,
            StartsWithPhoenixRebirth: false,
            StarterCards: new[] { CardId.BastionRaise, CardId.AshVeil, CardId.TectonicSlam },
            UltimateId: "UltAshenCitadel"),
    };

    public static readonly IReadOnlyList<CardDefinition> Cards = new CardDefinition[]
    {
        // Flame (4)
        new(CardId.EmberBolt, RuneKind.Flame, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 3,
            BaseDamage: 7, UpgradedDamage: 10, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 2, UpgradedBurnStacks: 3, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Fire),
        new(CardId.WildfireWave, RuneKind.Flame, CardTargetMode.EnemyOrTile,
            EnergyCost: 2, UpgradedEnergyCost: 1, Range: 3,
            BaseDamage: 6, UpgradedDamage: 9, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 2, UpgradedBurnStacks: 3, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Fire),
        new(CardId.CinderDetonate, RuneKind.Flame, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 3,
            BaseDamage: 6, UpgradedDamage: 9, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 1, UpgradedBurnStacks: 2, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 2, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.SolarFlare, RuneKind.Flame, CardTargetMode.EnemyOrTile,
            EnergyCost: 2, UpgradedEnergyCost: 2, Range: 4,
            BaseDamage: 12, UpgradedDamage: 17, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 3, UpgradedBurnStacks: 4, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 1, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Fire),

        // Frost (4)
        new(CardId.FrostLance, RuneKind.Frost, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 6, UpgradedDamage: 9, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 2, UpgradedFrostStacks: 2,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Ice),
        new(CardId.GlacialNova, RuneKind.Frost, CardTargetMode.EnemyOrTile,
            EnergyCost: 2, UpgradedEnergyCost: 2, Range: 3,
            BaseDamage: 7, UpgradedDamage: 10, BaseShield: 4, UpgradedShield: 6, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 2, UpgradedFrostStacks: 3,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Ice),
        new(CardId.PermafrostWard, RuneKind.Frost, CardTargetMode.AllyOrSelf,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 3,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 9, UpgradedShield: 14, BaseHeal: 2, UpgradedHeal: 4,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.ShatterSpike, RuneKind.Frost, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 8, UpgradedDamage: 12, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 1, UpgradedFrostStacks: 2,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 2, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),

        // Rift / Void (4)
        new(CardId.RiftPulse, RuneKind.Rift, CardTargetMode.RiftDirectional,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 5, UpgradedDamage: 8, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 1, PushDistance: 2, UpgradedPushDistance: 3,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.ShadowStep, RuneKind.Rift, CardTargetMode.EmptyTile,
            EnergyCost: 1, UpgradedEnergyCost: 0, Range: 4,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 5, UpgradedShield: 8, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 1, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.VoidMark, RuneKind.Rift, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 6, UpgradedDamage: 10, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 2, UpgradedVulnerableTurns: 3, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 1, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.AbyssalPull, RuneKind.Rift, CardTargetMode.RiftDirectional,
            EnergyCost: 2, UpgradedEnergyCost: 1, Range: 5,
            BaseDamage: 9, UpgradedDamage: 13, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 2, PushDistance: 3, UpgradedPushDistance: 4,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),

        // Vine / Poison (4)
        new(CardId.BriarSnare, RuneKind.Vine, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 5, UpgradedDamage: 8, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 2, UpgradedPoisonStacks: 3, RootTurns: 1, UpgradedRootTurns: 2,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Vine),
        new(CardId.VenomDart, RuneKind.Vine, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 6, UpgradedDamage: 9, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 3, UpgradedPoisonStacks: 5, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.ThornBloom, RuneKind.Vine, CardTargetMode.EnemyOrTile,
            EnergyCost: 2, UpgradedEnergyCost: 2, Range: 3,
            BaseDamage: 7, UpgradedDamage: 11, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 2, UpgradedPoisonStacks: 3, RootTurns: 1, UpgradedRootTurns: 2,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Vine),
        new(CardId.SporeCloud, RuneKind.Vine, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 4, UpgradedDamage: 7, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 2, UpgradedPoisonStacks: 3, RootTurns: 0, UpgradedRootTurns: 1,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 2, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),

        // Wall / Ash (4)
        new(CardId.BastionRaise, RuneKind.Wall, CardTargetMode.EmptyTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 8, UpgradedShield: 12, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.Stone),
        new(CardId.AshVeil, RuneKind.Wall, CardTargetMode.AllyOrSelf,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 10, UpgradedShield: 15, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.StarlightMend, RuneKind.Wall, CardTargetMode.AllyOrSelf,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 4, UpgradedShield: 6, BaseHeal: 9, UpgradedHeal: 14,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.TectonicSlam, RuneKind.Wall, CardTargetMode.EnemyOrTile,
            EnergyCost: 2, UpgradedEnergyCost: 2, Range: 2,
            BaseDamage: 11, UpgradedDamage: 16, BaseShield: 6, UpgradedShield: 10, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 1, UpgradedRootTurns: 1,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 2, PushDistance: 1, UpgradedPushDistance: 2,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),

        // Celestial / Tactical (4)
        new(CardId.HighGroundLeap, RuneKind.Wall, CardTargetMode.EmptyTile,
            EnergyCost: 1, UpgradedEnergyCost: 0, Range: 4,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 4, UpgradedShield: 7, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: TileKind.HighGround),
        new(CardId.AstrolabeSurge, RuneKind.Rift, CardTargetMode.SelfOnly,
            EnergyCost: 0, UpgradedEnergyCost: 0, Range: 0,
            BaseDamage: 0, UpgradedDamage: 0, BaseShield: 3, UpgradedShield: 6, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 0, UpgradedBurnStacks: 0, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 0, UpgradedVulnerableTurns: 0, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 2, EnergyGain: 1, TerrainToPlace: null),
        new(CardId.ElementalConduit, RuneKind.Flame, CardTargetMode.EnemyOrTile,
            EnergyCost: 1, UpgradedEnergyCost: 1, Range: 4,
            BaseDamage: 8, UpgradedDamage: 12, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 1, UpgradedBurnStacks: 2, FrostStacks: 1, UpgradedFrostStacks: 2,
            PoisonStacks: 1, UpgradedPoisonStacks: 2, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 1, UpgradedVulnerableTurns: 1, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 0, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
        new(CardId.StarfallBeam, RuneKind.Rift, CardTargetMode.EnemyOrTile,
            EnergyCost: 3, UpgradedEnergyCost: 2, Range: 5,
            BaseDamage: 18, UpgradedDamage: 24, BaseShield: 0, UpgradedShield: 0, BaseHeal: 0, UpgradedHeal: 0,
            BurnStacks: 2, UpgradedBurnStacks: 3, FrostStacks: 0, UpgradedFrostStacks: 0,
            PoisonStacks: 0, UpgradedPoisonStacks: 0, RootTurns: 0, UpgradedRootTurns: 0,
            VulnerableTurns: 2, UpgradedVulnerableTurns: 3, PushDistance: 0, UpgradedPushDistance: 0,
            AoeRadius: 1, DrawCards: 0, EnergyGain: 0, TerrainToPlace: null),
    };

    public static readonly IReadOnlyList<ExpeditionRelicDefinition> Relics = new ExpeditionRelicDefinition[]
    {
        new(ExpeditionRelicId.FrostMirror, "FrostMirror", 60),
        new(ExpeditionRelicId.PhoenixAsh, "PhoenixAsh", 65),
        new(ExpeditionRelicId.RiftCompass, "RiftCompass", 55),
        new(ExpeditionRelicId.BriarCrown, "BriarCrown", 60),
        new(ExpeditionRelicId.AstralPrism, "AstralPrism", 80),
        new(ExpeditionRelicId.HighlandCrest, "HighlandCrest", 55),
        new(ExpeditionRelicId.StarwoodBark, "StarwoodBark", 50),
        new(ExpeditionRelicId.CinderLens, "CinderLens", 60),
        new(ExpeditionRelicId.ObsidianIdol, "ObsidianIdol", 55),
        new(ExpeditionRelicId.MoonlitDew, "MoonlitDew", 50),
        new(ExpeditionRelicId.ShatteredHourglass, "ShatteredHourglass", 65),
        new(ExpeditionRelicId.WorldTreeSeed, "WorldTreeSeed", 75),
    };

    public static readonly IReadOnlyList<EnemyDefinition> Enemies = new EnemyDefinition[]
    {
        new(EnemyArchetype.AshSlime, "AshSlime", MaxHp: 18, Attack: 6, MoveRange: 2, AttackRange: 1, StartingShield: 0, IsBoss: false, RewardCoins: 15),
        new(EnemyArchetype.FrostWisp, "FrostWisp", MaxHp: 16, Attack: 6, MoveRange: 3, AttackRange: 3, StartingShield: 3, IsBoss: false, RewardCoins: 18),
        new(EnemyArchetype.BriarStalker, "BriarStalker", MaxHp: 22, Attack: 7, MoveRange: 3, AttackRange: 2, StartingShield: 0, IsBoss: false, RewardCoins: 20),
        new(EnemyArchetype.RiftHound, "RiftHound", MaxHp: 20, Attack: 8, MoveRange: 4, AttackRange: 1, StartingShield: 0, IsBoss: false, RewardCoins: 22),
        new(EnemyArchetype.ObsidianGolem, "ObsidianGolem", MaxHp: 34, Attack: 9, MoveRange: 2, AttackRange: 1, StartingShield: 8, IsBoss: false, RewardCoins: 28),
        new(EnemyArchetype.CinderWarlock, "CinderWarlock", MaxHp: 30, Attack: 10, MoveRange: 2, AttackRange: 3, StartingShield: 4, IsBoss: false, RewardCoins: 34),
        new(EnemyArchetype.StarColossus, "StarColossus", MaxHp: 88, Attack: 13, MoveRange: 2, AttackRange: 3, StartingShield: 14, IsBoss: true, RewardCoins: 100),
    };

    /// <summary>
    /// 10-node branching Shattered Realms Tree Constellation leading from Root Skirmish to Crown Star Colossus Boss.
    /// Includes all 7 node types: Skirmish, Elite, Event, Shop, Relic, Rest, and Boss.
    /// </summary>
    public static readonly IReadOnlyList<ConstellationNode> Constellation = new ConstellationNode[]
    {
        new(0, Tier: 0, Lane: 1, ConstellationNodeType.Skirmish, NextNodes: new[] { 1, 2 }),
        new(1, Tier: 1, Lane: 0, ConstellationNodeType.Skirmish, NextNodes: new[] { 3, 4 }),
        new(2, Tier: 1, Lane: 2, ConstellationNodeType.Event, NextNodes: new[] { 4, 5 }),
        new(3, Tier: 2, Lane: 0, ConstellationNodeType.Elite, NextNodes: new[] { 6 }),
        new(4, Tier: 2, Lane: 1, ConstellationNodeType.Shop, NextNodes: new[] { 6, 7 }),
        new(5, Tier: 2, Lane: 2, ConstellationNodeType.Relic, NextNodes: new[] { 7, 8 }),
        new(6, Tier: 3, Lane: 0, ConstellationNodeType.Rest, NextNodes: new[] { 9 }),
        new(7, Tier: 3, Lane: 1, ConstellationNodeType.Elite, NextNodes: new[] { 9 }),
        new(8, Tier: 3, Lane: 2, ConstellationNodeType.Rest, NextNodes: new[] { 9 }),
        new(9, Tier: 4, Lane: 1, ConstellationNodeType.Boss, NextNodes: Array.Empty<int>()),
    };

    public static HeroDefinition GetHero(HeroId id) => Heroes[(int)id];

    public static CardDefinition GetCard(CardId id) => Cards[(int)id];

    public static ExpeditionRelicDefinition GetRelic(ExpeditionRelicId id) => Relics[(int)id];

    public static EnemyDefinition GetEnemy(EnemyArchetype archetype) => Enemies[(int)archetype];

    public static ConstellationNode GetNode(int nodeId)
    {
        if (nodeId < 0 || nodeId >= Constellation.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeId));
        }
        return Constellation[nodeId];
    }
}

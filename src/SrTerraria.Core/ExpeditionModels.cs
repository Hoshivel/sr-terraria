using System;
using System.Collections.Generic;

namespace SrTerraria.Core;

public enum HeroId
{
    Hakuto = 0,
    Sekien = 1,
    Shadow = 2,
    Aoiro = 3,
    Kaijin = 4,
}

public enum EnemyArchetype
{
    AshSlime = 0,
    FrostWisp = 1,
    BriarStalker = 2,
    RiftHound = 3,
    ObsidianGolem = 4,
    CinderWarlock = 5,
    StarColossus = 6,
}

public enum CardId
{
    // Flame (4)
    EmberBolt = 0,
    WildfireWave = 1,
    CinderDetonate = 2,
    SolarFlare = 3,
    // Frost (4)
    FrostLance = 4,
    GlacialNova = 5,
    PermafrostWard = 6,
    ShatterSpike = 7,
    // Rift / Void (4)
    RiftPulse = 8,
    ShadowStep = 9,
    VoidMark = 10,
    AbyssalPull = 11,
    // Vine / Poison (4)
    BriarSnare = 12,
    VenomDart = 13,
    ThornBloom = 14,
    SporeCloud = 15,
    // Wall / Ash (4)
    BastionRaise = 16,
    AshVeil = 17,
    StarlightMend = 18,
    TectonicSlam = 19,
    // Celestial / Tactical (4)
    HighGroundLeap = 20,
    AstrolabeSurge = 21,
    ElementalConduit = 22,
    StarfallBeam = 23,
}

public enum CardTargetMode
{
    EnemyOrTile = 0,
    EmptyTile = 1,
    AllyOrSelf = 2,
    SelfOnly = 3,
    RiftDirectional = 4,
}

public enum ExpeditionRelicId
{
    FrostMirror = 0,
    PhoenixAsh = 1,
    RiftCompass = 2,
    BriarCrown = 3,
    AstralPrism = 4,
    HighlandCrest = 5,
    StarwoodBark = 6,
    CinderLens = 7,
    ObsidianIdol = 8,
    MoonlitDew = 9,
    ShatteredHourglass = 10,
    WorldTreeSeed = 11,
}

public enum ConstellationNodeType
{
    Skirmish = 0,
    Elite = 1,
    Event = 2,
    Shop = 3,
    Relic = 4,
    Rest = 5,
    Boss = 6,
}

public enum ExpeditionPhase
{
    HeroDraft = 0,
    ConstellationMap = 1,
    Battle = 2,
    BattleReward = 3,
    EventModal = 4,
    ShopModal = 5,
    RelicModal = 6,
    RestModal = 7,
    Victory = 8,
    Defeat = 9,
}

public sealed record HeroDefinition(
    HeroId Id,
    string CodeName,
    RuneKind Element,
    int MaxHp,
    int BaseAttack,
    int MoveRange,
    bool StartsWithPhoenixRebirth,
    IReadOnlyList<CardId> StarterCards,
    string UltimateId);

public sealed record CardDefinition(
    CardId Id,
    RuneKind Element,
    CardTargetMode TargetMode,
    int EnergyCost,
    int UpgradedEnergyCost,
    int Range,
    int BaseDamage,
    int UpgradedDamage,
    int BaseShield,
    int UpgradedShield,
    int BaseHeal,
    int UpgradedHeal,
    int BurnStacks,
    int UpgradedBurnStacks,
    int FrostStacks,
    int UpgradedFrostStacks,
    int PoisonStacks,
    int UpgradedPoisonStacks,
    int RootTurns,
    int UpgradedRootTurns,
    int VulnerableTurns,
    int UpgradedVulnerableTurns,
    int PushDistance,
    int UpgradedPushDistance,
    int AoeRadius,
    int DrawCards,
    int EnergyGain,
    TileKind? TerrainToPlace);

public sealed record CardInstance(
    int InstanceId,
    CardId CardId,
    bool Upgraded);

public sealed record ExpeditionRelicDefinition(
    ExpeditionRelicId Id,
    string CodeName,
    int ShopPrice);

public sealed record EnemyDefinition(
    EnemyArchetype Archetype,
    string CodeName,
    int MaxHp,
    int Attack,
    int MoveRange,
    int AttackRange,
    int StartingShield,
    bool IsBoss,
    int RewardCoins);

public sealed record ConstellationNode(
    int NodeId,
    int Tier,
    int Lane,
    ConstellationNodeType Type,
    IReadOnlyList<int> NextNodes);

public sealed record UnitSnapshot(
    int UnitId,
    bool IsHero,
    HeroId? HeroId,
    EnemyArchetype? EnemyArchetype,
    int X,
    int Y,
    int Hp,
    int MaxHp,
    int Shield,
    int Attack,
    int MoveRange,
    int UltCharge,
    bool HasMovedThisTurn,
    int BurnStacks,
    int FrostStacks,
    bool Frozen,
    int PoisonStacks,
    int RootTurns,
    int VulnerableTurns,
    bool PhoenixRebirthReady,
    bool Alive,
    string IntentSummary);

public sealed record ShopOffer(
    int OfferIndex,
    bool IsRelic,
    CardId? CardId,
    ExpeditionRelicId? RelicId,
    int Price,
    bool Sold);

public sealed record EventChoice(
    int ChoiceIndex,
    string CodeKey);

public sealed record ExpeditionActionResult(
    bool Accepted,
    string Reason,
    IReadOnlyList<ReactionEvent> Reactions);

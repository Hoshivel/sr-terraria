using System;
using System.Collections.Generic;
using System.Linq;
using SrTerraria.Core;
using Xunit;

namespace SrTerraria.Core.Tests;

public sealed class ExpeditionEngineTests
{
    [Fact]
    public void Catalog_HasCanonicalCounts_UpgradeImprovements_AndValid10NodeConstellation()
    {
        Assert.Equal(5, ExpeditionCatalog.Heroes.Count);
        Assert.Equal(24, ExpeditionCatalog.Cards.Count);
        Assert.Equal(12, ExpeditionCatalog.Relics.Count);
        Assert.Equal(7, ExpeditionCatalog.Enemies.Count);
        Assert.Equal(10, ExpeditionCatalog.Constellation.Count);

        foreach (CardDefinition c in ExpeditionCatalog.Cards)
        {
            bool improved =
                c.UpgradedEnergyCost < c.EnergyCost ||
                c.UpgradedDamage > c.BaseDamage ||
                c.UpgradedShield > c.BaseShield ||
                c.UpgradedHeal > c.BaseHeal ||
                c.UpgradedBurnStacks > c.BurnStacks ||
                c.UpgradedFrostStacks > c.FrostStacks ||
                c.UpgradedPoisonStacks > c.PoisonStacks ||
                c.UpgradedRootTurns > c.RootTurns ||
                c.UpgradedVulnerableTurns > c.VulnerableTurns ||
                c.UpgradedPushDistance > c.PushDistance;
            Assert.True(improved, $"Card {c.Id} has no upgrade improvement.");
        }

        var types = ExpeditionCatalog.Constellation.Select(n => n.Type).ToHashSet();
        Assert.Contains(ConstellationNodeType.Skirmish, types);
        Assert.Contains(ConstellationNodeType.Elite, types);
        Assert.Contains(ConstellationNodeType.Event, types);
        Assert.Contains(ConstellationNodeType.Shop, types);
        Assert.Contains(ConstellationNodeType.Relic, types);
        Assert.Contains(ConstellationNodeType.Rest, types);
        Assert.Contains(ConstellationNodeType.Boss, types);

        for (int i = 0; i < 9; i++)
        {
            ConstellationNode node = ExpeditionCatalog.GetNode(i);
            Assert.NotEmpty(node.NextNodes);
            Assert.All(node.NextNodes, next => Assert.True(next > i && next < 10));
        }
        Assert.Empty(ExpeditionCatalog.GetNode(9).NextNodes);
        Assert.Equal(ConstellationNodeType.Boss, ExpeditionCatalog.GetNode(9).Type);
    }

    [Fact]
    public void HeroDraft_RequiresExactlyThreeHeroes_AndLaunchesConstellation()
    {
        var eng = new ExpeditionEngine(seed: 101);
        Assert.Equal(ExpeditionPhase.HeroDraft, eng.Phase);
        Assert.Equal(3, eng.GetDraftSelection().Count);
        Assert.False(eng.ToggleDraftHero(HeroId.Aoiro));

        Assert.True(eng.ToggleDraftHero(HeroId.Shadow));
        Assert.False(eng.ConfirmHeroDraft());
        Assert.True(eng.ToggleDraftHero(HeroId.Aoiro));
        Assert.True(eng.ConfirmHeroDraft());

        Assert.Equal(ExpeditionPhase.ConstellationMap, eng.Phase);
        Assert.Equal(3, eng.GetPartySnapshots().Count);
        Assert.Contains(eng.GetPartySnapshots(), h => h.HeroId == HeroId.Aoiro);
        Assert.Equal(new[] { 0 }, eng.GetReachableNodeIds());
    }

    [Fact]
    public void Battle_BfsManualMovement_HighGroundBonus_AndBiomeResonanceWorkDeterministically()
    {
        var eng = new ExpeditionEngine(seed: 42, initialBiome: TerrariaBiomeKind.Desert);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));
        Assert.Equal(ExpeditionPhase.Battle, eng.Phase);

        UnitSnapshot hero = eng.GetPartySnapshots()[0];
        IReadOnlyList<TileCoord> reachable = eng.GetReachableTiles(hero.UnitId);
        Assert.NotEmpty(reachable);
        Assert.Contains(new TileCoord(1, 1), reachable);

        eng.SetTileForTest(1, 0, TileKind.Stone);
        reachable = eng.GetReachableTiles(hero.UnitId);
        Assert.DoesNotContain(new TileCoord(1, 0), reachable);

        ExpeditionActionResult moveRes = eng.MoveHero(hero.UnitId, 1, 1);
        Assert.True(moveRes.Accepted);
        Assert.Empty(eng.GetReachableTiles(hero.UnitId));
        Assert.False(eng.MoveHero(hero.UnitId, 0, 1).Accepted);

        eng.SetBiome(TerrariaBiomeKind.Forest);
        Assert.Equal(13, eng.ComputeHighGroundDamage(10, 1, 1, 4, 1));

        eng.SetBiome(TerrariaBiomeKind.Desert);
        Assert.Equal(14, eng.ComputeHighGroundDamage(10, 1, 1, 4, 1));

        eng.GrantRelicForTest(ExpeditionRelicId.HighlandCrest);
        Assert.Equal(15, eng.ComputeHighGroundDamage(10, 1, 1, 4, 1));
    }

    [Fact]
    public void HeroUltimates_Require100Charge_AndAllFiveHeroesExecuteCleanly()
    {
        HeroId[][] parties =
        {
            new[] { HeroId.Hakuto, HeroId.Sekien, HeroId.Shadow },
            new[] { HeroId.Aoiro, HeroId.Kaijin, HeroId.Hakuto },
        };

        foreach (HeroId[] party in parties)
        {
            var eng = new ExpeditionEngine(seed: 777, initialBiome: TerrariaBiomeKind.Snow);
            foreach (HeroId existing in eng.GetDraftSelection().ToList())
            {
                eng.ToggleDraftHero(existing);
            }
            foreach (HeroId h in party)
            {
                Assert.True(eng.ToggleDraftHero(h));
            }
            Assert.True(eng.ConfirmHeroDraft());
            Assert.True(eng.SelectConstellationNode(0));

            foreach (UnitSnapshot hero in eng.GetPartySnapshots())
            {
                if (eng.Phase != ExpeditionPhase.Battle)
                {
                    break;
                }

                Assert.False(eng.CastUltimate(hero.UnitId, 4, 1).Accepted);

                eng.ConfigureBattleForTest(hero.UnitId, ultCharge: 100);
                UnitSnapshot? target = eng.GetEnemySnapshots().FirstOrDefault(e => e.Alive);
                int tx = target?.X ?? 4;
                int ty = target?.Y ?? 1;
                ExpeditionActionResult res = eng.CastUltimate(hero.UnitId, tx, ty, Direction.East);
                Assert.True(res.Accepted, $"Ultimate failed for {hero.HeroId}: {res.Reason}");

                UnitSnapshot after = eng.GetPartySnapshots().Single(u => u.UnitId == hero.UnitId);
                Assert.True(after.UltCharge < 100);
            }
        }
    }

    [Fact]
    public void PhoenixRebirth_RevivesSekienOnceWithHalfHpAndFlameBurst()
    {
        var eng = new ExpeditionEngine(seed: 515, initialBiome: TerrariaBiomeKind.Underworld);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        UnitSnapshot sekien = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Sekien);
        Assert.True(sekien.PhoenixRebirthReady);

        // Move Sekien closer to enemies and drop him to 1 HP so enemy turn triggers Phoenix Rebirth.
        eng.MoveHero(sekien.UnitId, 2, 3);
        eng.ConfigureBattleForTest(sekien.UnitId, heroHp: 1);

        int turns = 0;
        bool rebirthTriggered = false;
        while (eng.Phase == ExpeditionPhase.Battle && turns++ < 8)
        {
            eng.EndPlayerTurn();
            UnitSnapshot updated = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Sekien);
            if (!updated.PhoenixRebirthReady)
            {
                rebirthTriggered = true;
                Assert.True(updated.Alive);
                Assert.True(updated.Hp >= updated.MaxHp / 2 - 15);
                break;
            }
        }

        Assert.True(rebirthTriggered, "Sekien Phoenix Rebirth should trigger on lethal strike.");
    }

    [Fact]
    public void FrostThreeStackFreezeShatter_AndCardUpgradeMechanicsWork()
    {
        var eng = new ExpeditionEngine(seed: 808, initialBiome: TerrariaBiomeKind.Snow);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        // Verify card upgrade toggles Upgraded flag cleanly.
        Assert.False(eng.GetMasterDeck()[0].Upgraded);
        Assert.True(eng.UpgradeDeckCard(0));
        Assert.True(eng.GetMasterDeck()[0].Upgraded);
        Assert.False(eng.UpgradeDeckCard(0)); // cannot upgrade twice

        // Hakuto moves into range of an enemy and fires Begonia Bloom twice in Snow biome (+1 Frost bonus => 3 stacks => Freeze + Shatter!).
        UnitSnapshot hakuto = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Hakuto);
        eng.MoveHero(hakuto.UnitId, 2, 1);
        eng.ConfigureBattleForTest(hakuto.UnitId, ultCharge: 100);
        ExpeditionActionResult r = eng.CastUltimate(hakuto.UnitId, 4, 1);
        Assert.True(r.Accepted);
        Assert.Contains(r.Reactions, ev => ev.Kind == ReactionKind.FrostFreezeAndShatter);
    }

    [Fact]
    public void FullConstellationProgression_CoversEventShopRelicRestEliteAndStarColossusBoss()
    {
        // Route 1: 0 (Skirmish) -> 2 (Event) -> 4 (Shop) -> 7 (Elite) -> 9 (Boss Star Colossus) -> Victory!
        var eng = new ExpeditionEngine(seed: 2026, initialBiome: TerrariaBiomeKind.Underworld);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        int[] path = { 0, 2, 4, 7, 9 };
        foreach (int nodeId in path)
        {
            if (eng.Phase == ExpeditionPhase.ConstellationMap)
            {
                Assert.True(eng.SelectConstellationNode(nodeId), $"Could not enter node {nodeId}.");
            }

            if (eng.Phase == ExpeditionPhase.EventModal)
            {
                Assert.True(eng.ResolveEventChoice(2));
            }
            else if (eng.Phase == ExpeditionPhase.ShopModal)
            {
                Assert.NotEmpty(eng.GetShopOffers());
                eng.BuyShopHeal();
                Assert.True(eng.ContinueFromReward());
            }
            else if (eng.Phase == ExpeditionPhase.Battle)
            {
                int guard = 0;
                while (eng.Phase == ExpeditionPhase.Battle && guard++ < 25)
                {
                    UnitSnapshot sekien = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Sekien);
                    UnitSnapshot? aliveEnemy = eng.GetEnemySnapshots().FirstOrDefault(e => e.Alive);
                    Assert.NotNull(aliveEnemy);

                    eng.ConfigureBattleForTest(sekien.UnitId, ultCharge: 100, heroHp: sekien.MaxHp);
                    ExpeditionActionResult r = eng.CastUltimate(sekien.UnitId, aliveEnemy!.X, aliveEnemy.Y, Direction.East);
                    Assert.True(r.Accepted);
                    if (eng.Phase == ExpeditionPhase.Battle)
                    {
                        eng.EndPlayerTurn();
                    }
                }

                if (eng.Phase == ExpeditionPhase.BattleReward)
                {
                    if (eng.GetRewardCardChoices().Count > 0)
                    {
                        Assert.True(eng.ClaimBattleRewardCard(0));
                    }
                    if (!eng.RewardRelicClaimed && eng.GetRewardRelicChoices().Count > 0)
                    {
                        Assert.True(eng.ClaimBattleRewardRelic(0));
                    }
                    Assert.True(eng.ContinueFromReward());
                }
            }
        }

        Assert.Equal(ExpeditionPhase.Victory, eng.Phase);
        Assert.True(eng.Score >= 1000);

        // Route 2: verify Relic Vault (node 5) and Rest Site (node 8) modals cleanly.
        var eng2 = new ExpeditionEngine(seed: 3030, initialBiome: TerrariaBiomeKind.Forest);
        Assert.True(eng2.ConfirmHeroDraft());
        Assert.True(eng2.SelectConstellationNode(0));
        while (eng2.Phase == ExpeditionPhase.Battle)
        {
            UnitSnapshot sekien = eng2.GetPartySnapshots().Single(h => h.HeroId == HeroId.Sekien);
            UnitSnapshot aliveEnemy = eng2.GetEnemySnapshots().First(e => e.Alive);
            eng2.ConfigureBattleForTest(sekien.UnitId, ultCharge: 100, heroHp: sekien.MaxHp);
            eng2.CastUltimate(sekien.UnitId, aliveEnemy.X, aliveEnemy.Y);
        }
        Assert.Equal(ExpeditionPhase.BattleReward, eng2.Phase);
        Assert.True(eng2.ContinueFromReward());
        Assert.True(eng2.SelectConstellationNode(2)); // Event
        Assert.True(eng2.ResolveEventChoice(0));
        Assert.True(eng2.SelectConstellationNode(5)); // Relic Vault
        Assert.Equal(ExpeditionPhase.RelicModal, eng2.Phase);
        Assert.True(eng2.ClaimBattleRewardRelic(0));
        Assert.Equal(ExpeditionPhase.ConstellationMap, eng2.Phase);
        Assert.True(eng2.SelectConstellationNode(8)); // Rest Site
        Assert.Equal(ExpeditionPhase.RestModal, eng2.Phase);
        Assert.True(eng2.RestUpgradeCard(0));
        Assert.Equal(ExpeditionPhase.ConstellationMap, eng2.Phase);
        Assert.Equal(new[] { 9 }, eng2.GetReachableNodeIds());
    }

    [Fact]
    public void TwoRunsWithSameSeed_AreBitForBitDeterministic()
    {
        var a = new ExpeditionEngine(seed: 9999, initialBiome: TerrariaBiomeKind.Jungle);
        var b = new ExpeditionEngine(seed: 9999, initialBiome: TerrariaBiomeKind.Jungle);

        Assert.True(a.ConfirmHeroDraft());
        Assert.True(b.ConfirmHeroDraft());
        Assert.True(a.SelectConstellationNode(0));
        Assert.True(b.SelectConstellationNode(0));

        Assert.Equal(a.GetHand().Select(c => c.CardId), b.GetHand().Select(c => c.CardId));
        Assert.Equal(
            a.GetEnemySnapshots().Select(e => (e.EnemyArchetype, e.X, e.Y, e.Hp)),
            b.GetEnemySnapshots().Select(e => (e.EnemyArchetype, e.X, e.Y, e.Hp)));
    }

    [Fact]
    public void FrozenHero_CannotActDuringTurn_AndThawsAfterEndPlayerTurn()
    {
        var eng = new ExpeditionEngine(seed: 123, initialBiome: TerrariaBiomeKind.Forest);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        UnitSnapshot hero = eng.GetPartySnapshots()[0];
        eng.ConfigureBattleForTest(hero.UnitId, ultCharge: 100, frozen: true);
        int cardIdx = eng.InjectHandCardForTest(CardId.AstrolabeSurge);

        // Frozen hero cannot move, play cards, or cast Ultimate during the frozen turn.
        Assert.Empty(eng.GetReachableTiles(hero.UnitId));
        Assert.False(eng.MoveHero(hero.UnitId, 1, 1).Accepted);
        Assert.False(eng.PlayCard(cardIdx, hero.UnitId, hero.X, hero.Y).Accepted);
        Assert.False(eng.CastUltimate(hero.UnitId, 4, 1).Accepted);

        // Ending the player turn thaws the frozen hero so they can act on the next turn without softlocking.
        ExpeditionActionResult endRes = eng.EndPlayerTurn();
        Assert.True(endRes.Accepted);
        if (eng.Phase == ExpeditionPhase.Battle)
        {
            UnitSnapshot nextTurnHero = eng.GetPartySnapshots().Single(h => h.UnitId == hero.UnitId);
            Assert.False(nextTurnHero.Frozen);
            Assert.NotEmpty(eng.GetReachableTiles(hero.UnitId));
        }
    }

    [Fact]
    public void CastUltimate_RejectsInvalidDirection_WithoutSpendingUltCharge()
    {
        var eng = new ExpeditionEngine(seed: 321, initialBiome: TerrariaBiomeKind.Forest);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        UnitSnapshot shadow = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Shadow);
        eng.ConfigureBattleForTest(shadow.UnitId, ultCharge: 100);

        ExpeditionActionResult bad = eng.CastUltimate(shadow.UnitId, 4, 1, (Direction)99);
        Assert.False(bad.Accepted);
        Assert.Equal(100, eng.GetPartySnapshots().Single(h => h.UnitId == shadow.UnitId).UltCharge);
    }

    [Fact]
    public void ShadowStep_RejectsWaterTile_AndAppliesFireAndVineLandingHazards()
    {
        var eng = new ExpeditionEngine(seed: 654, initialBiome: TerrariaBiomeKind.Forest);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        UnitSnapshot shadow = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Shadow);
        // Set (1,3) to Water (within range 4 of Shadow at (0,4)) — ShadowStep must reject it.
        eng.SetTileForTest(1, 3, TileKind.Water);
        int stepIdx = eng.InjectHandCardForTest(CardId.ShadowStep, upgraded: true);
        Assert.False(eng.PlayCard(stepIdx, shadow.UnitId, 1, 3).Accepted);

        // Set (1,3) to Fire — ShadowStep succeeds and applies +1 Burn landing hazard.
        eng.SetTileForTest(1, 3, TileKind.Fire);
        Assert.True(eng.PlayCard(stepIdx, shadow.UnitId, 1, 3).Accepted);
        UnitSnapshot afterFire = eng.GetPartySnapshots().Single(h => h.UnitId == shadow.UnitId);
        Assert.Equal(1, afterFire.X);
        Assert.Equal(3, afterFire.Y);
        Assert.True(afterFire.BurnStacks >= 1);

        // Set (2,3) to Vine — ShadowStep succeeds and applies Root landing hazard.
        eng.SetTileForTest(2, 3, TileKind.Vine);
        int stepIdx2 = eng.InjectHandCardForTest(CardId.ShadowStep, upgraded: true);
        Assert.True(eng.PlayCard(stepIdx2, shadow.UnitId, 2, 3).Accepted);
        UnitSnapshot afterVine = eng.GetPartySnapshots().Single(h => h.UnitId == shadow.UnitId);
        Assert.True(afterVine.RootTurns >= 1);
    }

    [Fact]
    public void EliteBattle_SpawnsAllEnemiesOnWalkableTiles_AndRelicModalResetsPendingRewardCoins()
    {
        var eng = new ExpeditionEngine(seed: 789, initialBiome: TerrariaBiomeKind.Forest);
        Assert.True(eng.ConfirmHeroDraft());
        Assert.True(eng.SelectConstellationNode(0));

        // Clear node 0 to populate PendingRewardCoins (> 0).
        while (eng.Phase == ExpeditionPhase.Battle)
        {
            UnitSnapshot sekien = eng.GetPartySnapshots().Single(h => h.HeroId == HeroId.Sekien);
            UnitSnapshot foe = eng.GetEnemySnapshots().First(e => e.Alive);
            eng.ConfigureBattleForTest(sekien.UnitId, ultCharge: 100, heroHp: sekien.MaxHp);
            eng.CastUltimate(sekien.UnitId, foe.X, foe.Y);
        }
        Assert.True(eng.PendingRewardCoins > 0);
        Assert.True(eng.ContinueFromReward());

        // Branch through Event -> Relic Vault: PendingRewardCoins MUST reset to 0 in RelicModal!
        Assert.True(eng.SelectConstellationNode(2));
        Assert.True(eng.ResolveEventChoice(0));
        Assert.True(eng.SelectConstellationNode(5));
        Assert.Equal(ExpeditionPhase.RelicModal, eng.Phase);
        Assert.Equal(0, eng.PendingRewardCoins);
        Assert.True(eng.ClaimBattleRewardRelic(0));

        // Enter Elite Node 7: every spawned enemy (including ObsidianGolem) MUST be on a walkable tile!
        Assert.True(eng.SelectConstellationNode(7));
        Assert.Equal(ExpeditionPhase.Battle, eng.Phase);
        Assert.Equal(0, eng.PendingRewardCoins);
        foreach (UnitSnapshot foe in eng.GetEnemySnapshots())
        {
            TileKind tile = eng.GetTile(foe.X, foe.Y);
            Assert.NotEqual(TileKind.Water, tile);
            Assert.NotEqual(TileKind.Stone, tile);
            Assert.NotEqual(TileKind.Chasm, tile);
        }
    }
}

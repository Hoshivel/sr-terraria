using System;
using System.Collections.Generic;
using System.Linq;

namespace SrTerraria.Core;

/// <summary>
/// Mode 1 ("Starway Breakthrough 1.0") deterministic 5-Hero Tactical Roguelike engine:
/// 3-of-5 Hero Draft, BFS manual movement, High-Ground +25%, Hero Ultimates (0..100%),
/// full 7-status combat (Burn/Frost/3-stack Freeze+Shatter/Poison/Root/Vulnerable/Phoenix Rebirth),
/// 24 upgradeable cards, 12 relics, 10-node branching Shattered Realms Tree Constellation, and live Terraria Biome Resonance.
/// </summary>
public sealed class ExpeditionEngine
{
    public const int BoardSize = AstrolabeBoard.BoardSize;
    public const int BaseMaxEnergy = 3;
    public const int BaseHandDraw = 5;
    public const int MaxHandSize = 8;
    public const int BaseHighGroundBonusPercent = 25;
    public const int BaseShatterBonusDamage = 8;
    public const int RestHealPercent = 35;

    private static readonly int[] Dx = { 0, 1, 0, -1 };
    private static readonly int[] Dy = { -1, 0, 1, 0 };

    private struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(int seed)
        {
            _state = unchecked((ulong)(long)seed) ^ 0x9E3779B97F4A7C15UL;
        }

        public ulong NextUInt64()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            ulong z = _state;
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            return z ^ (z >> 31);
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                return 0;
            }
            return (int)(NextUInt64() % (ulong)maxExclusive);
        }
    }

    private sealed class Unit
    {
        public int UnitId { get; init; }
        public bool IsHero { get; init; }
        public HeroId? HeroId { get; init; }
        public EnemyArchetype? EnemyArchetype { get; init; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public int Shield { get; set; }
        public int Attack { get; set; }
        public int MoveRange { get; set; }
        public int AttackRange { get; set; }
        public int UltCharge { get; set; }
        public bool HasMovedThisTurn { get; set; }
        public int BurnStacks { get; set; }
        public int FrostStacks { get; set; }
        public bool Frozen { get; set; }
        public int PoisonStacks { get; set; }
        public int RootTurns { get; set; }
        public int VulnerableTurns { get; set; }
        public bool PhoenixRebirthReady { get; set; }
        public string IntentSummary { get; set; } = string.Empty;
        public bool Alive => Hp > 0;

        public UnitSnapshot ToSnapshot() => new(
            UnitId,
            IsHero,
            HeroId,
            EnemyArchetype,
            X,
            Y,
            Hp,
            MaxHp,
            Shield,
            Attack,
            MoveRange,
            UltCharge,
            HasMovedThisTurn,
            BurnStacks,
            FrostStacks,
            Frozen,
            PoisonStacks,
            RootTurns,
            VulnerableTurns,
            PhoenixRebirthReady,
            Alive,
            IntentSummary);
    }

    private readonly TileKind[,] _tiles = new TileKind[BoardSize, BoardSize];
    private readonly List<HeroId> _draftSelection = new();
    private readonly List<Unit> _party = new();
    private readonly List<Unit> _enemies = new();
    private readonly List<CardInstance> _masterDeck = new();
    private readonly List<CardInstance> _drawPile = new();
    private readonly List<CardInstance> _hand = new();
    private readonly List<CardInstance> _discardPile = new();
    private readonly HashSet<ExpeditionRelicId> _relics = new();
    private readonly HashSet<int> _visitedNodes = new();
    private readonly List<CardId> _rewardCardChoices = new();
    private readonly List<ExpeditionRelicId> _rewardRelicChoices = new();
    private readonly List<ShopOffer> _shopOffers = new();
    private readonly List<EventChoice> _eventChoices = new();
    private readonly List<ReactionEvent> _battleReactionLog = new();

    private SplitMix64 _rng;
    private int _nextUnitId = 1;
    private int _nextCardInstanceId = 1;
    private int _currentNodeId = -1;
    private int _turnNumber;
    private int _energy;
    private int _maxEnergy = BaseMaxEnergy;
    private int _starCoins;
    private int _score;
    private int _selectedHeroUnitId = -1;
    private int _pendingRewardCoins;
    private bool _rewardCardClaimed;
    private bool _rewardRelicClaimed;
    private bool _shopUpgradeUsed;
    private bool _shopHealUsed;
    private int _activeEventId;

    public ExpeditionPhase Phase { get; private set; } = ExpeditionPhase.HeroDraft;
    public TerrariaBiomeKind ActiveBiome { get; private set; } = TerrariaBiomeKind.Forest;
    public BiomeResonanceProfile BiomeProfile => TerrariaReactionEngine.GetBiomeResonance(ActiveBiome);
    public int CurrentNodeId => _currentNodeId;
    public int TurnNumber => _turnNumber;
    public int Energy => _energy;
    public int MaxEnergy => _maxEnergy;
    public int StarCoins => _starCoins;
    public int Score => _score;
    public int SelectedHeroUnitId => _selectedHeroUnitId;
    public int ActiveEventId => _activeEventId;
    public int PendingRewardCoins => _pendingRewardCoins;
    public bool RewardCardClaimed => _rewardCardClaimed;
    public bool RewardRelicClaimed => _rewardRelicClaimed;
    public bool ShopUpgradeUsed => _shopUpgradeUsed;
    public bool ShopHealUsed => _shopHealUsed;

    public ExpeditionEngine(int seed = 202601, TerrariaBiomeKind initialBiome = TerrariaBiomeKind.Forest)
    {
        StartNewRun(seed, initialBiome);
    }

    public void StartNewRun(int seed, TerrariaBiomeKind biome = TerrariaBiomeKind.Forest)
    {
        _rng = new SplitMix64(seed);
        ActiveBiome = biome;
        Phase = ExpeditionPhase.HeroDraft;
        _draftSelection.Clear();
        _draftSelection.Add(HeroId.Hakuto);
        _draftSelection.Add(HeroId.Sekien);
        _draftSelection.Add(HeroId.Shadow);
        _party.Clear();
        _enemies.Clear();
        _masterDeck.Clear();
        _drawPile.Clear();
        _hand.Clear();
        _discardPile.Clear();
        _relics.Clear();
        _visitedNodes.Clear();
        _rewardCardChoices.Clear();
        _rewardRelicChoices.Clear();
        _shopOffers.Clear();
        _eventChoices.Clear();
        _battleReactionLog.Clear();
        _nextUnitId = 1;
        _nextCardInstanceId = 1;
        _currentNodeId = -1;
        _turnNumber = 0;
        _energy = 0;
        _maxEnergy = BaseMaxEnergy;
        _starCoins = 45;
        _score = 0;
        _selectedHeroUnitId = -1;
        _pendingRewardCoins = 0;
        ClearBoard();
    }

    public void SetBiome(TerrariaBiomeKind biome)
    {
        if (Enum.IsDefined(typeof(TerrariaBiomeKind), biome))
        {
            ActiveBiome = biome;
        }
    }

    public IReadOnlyList<HeroId> GetDraftSelection() => _draftSelection.ToList();

    public bool ToggleDraftHero(HeroId hero)
    {
        if (Phase != ExpeditionPhase.HeroDraft || !Enum.IsDefined(typeof(HeroId), hero))
        {
            return false;
        }

        if (_draftSelection.Contains(hero))
        {
            _draftSelection.Remove(hero);
            return true;
        }

        if (_draftSelection.Count >= ExpeditionCatalog.PartySize)
        {
            return false;
        }

        _draftSelection.Add(hero);
        return true;
    }

    public bool ConfirmHeroDraft()
    {
        if (Phase != ExpeditionPhase.HeroDraft || _draftSelection.Count != ExpeditionCatalog.PartySize)
        {
            return false;
        }

        _party.Clear();
        _masterDeck.Clear();

        foreach (HeroId hid in _draftSelection)
        {
            HeroDefinition def = ExpeditionCatalog.GetHero(hid);
            var heroUnit = new Unit
            {
                UnitId = _nextUnitId++,
                IsHero = true,
                HeroId = def.Id,
                X = 0,
                Y = 0,
                Hp = def.MaxHp,
                MaxHp = def.MaxHp,
                Shield = 0,
                Attack = def.BaseAttack,
                MoveRange = def.MoveRange,
                AttackRange = 3,
                UltCharge = 0,
                PhoenixRebirthReady = def.StartsWithPhoenixRebirth,
            };
            _party.Add(heroUnit);

            foreach (CardId cardId in def.StarterCards)
            {
                _masterDeck.Add(new CardInstance(_nextCardInstanceId++, cardId, Upgraded: false));
            }
        }

        // Add one universal tactical card so every party has rich positional options from Node 0.
        _masterDeck.Add(new CardInstance(_nextCardInstanceId++, CardId.HighGroundLeap, Upgraded: false));
        _masterDeck.Add(new CardInstance(_nextCardInstanceId++, CardId.AstrolabeSurge, Upgraded: false));

        _selectedHeroUnitId = _party[0].UnitId;
        Phase = ExpeditionPhase.ConstellationMap;
        return true;
    }

    public IReadOnlyList<int> GetReachableNodeIds()
    {
        if (Phase != ExpeditionPhase.ConstellationMap)
        {
            return Array.Empty<int>();
        }

        if (_currentNodeId < 0)
        {
            return new[] { 0 };
        }

        return ExpeditionCatalog.GetNode(_currentNodeId).NextNodes;
    }

    public IReadOnlyCollection<int> GetVisitedNodeIds() => _visitedNodes.ToList();

    public bool SelectConstellationNode(int nodeId)
    {
        if (Phase != ExpeditionPhase.ConstellationMap)
        {
            return false;
        }

        IReadOnlyList<int> reachable = GetReachableNodeIds();
        if (!reachable.Contains(nodeId))
        {
            return false;
        }

        ConstellationNode node = ExpeditionCatalog.GetNode(nodeId);
        _currentNodeId = nodeId;
        _visitedNodes.Add(nodeId);

        switch (node.Type)
        {
            case ConstellationNodeType.Skirmish:
            case ConstellationNodeType.Elite:
            case ConstellationNodeType.Boss:
                StartBattleForNode(node);
                return true;

            case ConstellationNodeType.Event:
                PrepareEventModal();
                return true;

            case ConstellationNodeType.Shop:
                PrepareShopModal();
                return true;

            case ConstellationNodeType.Relic:
                PrepareRelicModal();
                return true;

            case ConstellationNodeType.Rest:
                Phase = ExpeditionPhase.RestModal;
                return true;

            default:
                return false;
        }
    }

    public TileKind GetTile(int x, int y) =>
        InBounds(x, y) ? _tiles[x, y] : TileKind.Stone;

    public IReadOnlyList<UnitSnapshot> GetPartySnapshots() =>
        _party.Select(u => u.ToSnapshot()).ToList();

    public IReadOnlyList<UnitSnapshot> GetEnemySnapshots() =>
        _enemies.Select(u => u.ToSnapshot()).ToList();

    public IReadOnlyList<CardInstance> GetMasterDeck() => _masterDeck.ToList();

    public IReadOnlyList<CardInstance> GetHand() => _hand.ToList();

    public int DrawPileCount => _drawPile.Count;

    public int DiscardPileCount => _discardPile.Count;

    public IReadOnlyList<ExpeditionRelicId> GetRelics() => _relics.OrderBy(r => (int)r).ToList();

    public bool HasRelic(ExpeditionRelicId id) => _relics.Contains(id);

    public IReadOnlyList<CardId> GetRewardCardChoices() => _rewardCardChoices.ToList();

    public IReadOnlyList<ExpeditionRelicId> GetRewardRelicChoices() => _rewardRelicChoices.ToList();

    public IReadOnlyList<ShopOffer> GetShopOffers() => _shopOffers.ToList();

    public IReadOnlyList<EventChoice> GetEventChoices() => _eventChoices.ToList();

    public IReadOnlyList<ReactionEvent> GetBattleReactionLog() => _battleReactionLog.ToList();

    public bool SelectHero(int heroUnitId)
    {
        Unit? hero = _party.FirstOrDefault(h => h.UnitId == heroUnitId && h.Alive);
        if (hero is null)
        {
            return false;
        }
        _selectedHeroUnitId = hero.UnitId;
        return true;
    }

    /// <summary>
    /// Computes exact BFS reachable tiles for manual tactical movement.
    /// Blocked by Stone, Chasm, Water (until frozen into Ice), occupied tiles, Root, and Freeze.
    /// </summary>
    public IReadOnlyList<TileCoord> GetReachableTiles(int heroUnitId)
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return Array.Empty<TileCoord>();
        }

        Unit? hero = _party.FirstOrDefault(h => h.UnitId == heroUnitId && h.Alive);
        if (hero is null || hero.HasMovedThisTurn || hero.Frozen || hero.RootTurns > 0)
        {
            return Array.Empty<TileCoord>();
        }

        int moveRange = GetEffectiveMoveRange(hero);
        if (moveRange <= 0)
        {
            return Array.Empty<TileCoord>();
        }

        var reachable = new List<TileCoord>();
        var visited = new HashSet<TileCoord> { new(hero.X, hero.Y) };
        var queue = new Queue<(int X, int Y, int Dist)>();
        queue.Enqueue((hero.X, hero.Y, 0));

        while (queue.Count > 0)
        {
            var (cx, cy, dist) = queue.Dequeue();
            if (dist >= moveRange)
            {
                continue;
            }

            for (int d = 0; d < 4; d++)
            {
                int nx = cx + Dx[d];
                int ny = cy + Dy[d];
                var coord = new TileCoord(nx, ny);
                if (!InBounds(nx, ny) || visited.Contains(coord))
                {
                    continue;
                }

                if (!IsTileWalkable(nx, ny))
                {
                    continue;
                }

                // Units cannot pass through hostile units or stop on occupied tiles.
                Unit? occupant = GetAliveUnitAt(nx, ny);
                if (occupant != null && !occupant.IsHero)
                {
                    continue;
                }

                visited.Add(coord);
                if (occupant is null)
                {
                    reachable.Add(coord);
                }

                queue.Enqueue((nx, ny, dist + 1));
            }
        }

        return reachable;
    }

    public ExpeditionActionResult MoveHero(int heroUnitId, int targetX, int targetY)
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return Reject("Not in battle.");
        }

        Unit? hero = _party.FirstOrDefault(h => h.UnitId == heroUnitId && h.Alive);
        if (hero is null)
        {
            return Reject("Hero not found or defeated.");
        }

        if (hero.HasMovedThisTurn)
        {
            return Reject("Hero has already moved this turn.");
        }

        if (hero.Frozen)
        {
            return Reject("Hero is Frozen.");
        }

        if (hero.RootTurns > 0)
        {
            return Reject("Hero is Rooted.");
        }

        IReadOnlyList<TileCoord> reachable = GetReachableTiles(heroUnitId);
        if (!reachable.Contains(new TileCoord(targetX, targetY)))
        {
            return Reject("Target tile is not reachable via BFS movement.");
        }

        hero.X = targetX;
        hero.Y = targetY;
        hero.HasMovedThisTurn = true;
        _selectedHeroUnitId = hero.UnitId;

        var reactions = new List<ReactionEvent>();
        ApplyTileLandingHazard(hero, targetX, targetY);

        return new ExpeditionActionResult(true, "moved", reactions);
    }

    /// <summary>
    /// Plays a tactical card from the current hand using the specified alive hero.
    /// </summary>
    public ExpeditionActionResult PlayCard(
        int handIndex,
        int actorHeroUnitId,
        int targetX,
        int targetY,
        Direction dir = Direction.East)
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return Reject("Not in battle.");
        }

        if (handIndex < 0 || handIndex >= _hand.Count)
        {
            return Reject("Invalid hand index.");
        }

        if (!InBounds(targetX, targetY))
        {
            return Reject("Target out of bounds.");
        }

        if (!Enum.IsDefined(typeof(Direction), dir))
        {
            return Reject("Invalid direction.");
        }

        Unit? actor = _party.FirstOrDefault(h => h.UnitId == actorHeroUnitId && h.Alive);
        if (actor is null)
        {
            return Reject("Selected hero is unavailable.");
        }

        if (actor.Frozen)
        {
            return Reject("Frozen hero cannot play cards.");
        }

        CardInstance inst = _hand[handIndex];
        CardDefinition def = ExpeditionCatalog.GetCard(inst.CardId);
        int cost = inst.Upgraded ? def.UpgradedEnergyCost : def.EnergyCost;
        if (_energy < cost)
        {
            return Reject("Not enough energy.");
        }

        int dist = Math.Abs(actor.X - targetX) + Math.Abs(actor.Y - targetY);
        if (def.TargetMode != CardTargetMode.SelfOnly && dist > def.Range)
        {
            return Reject("Target is out of range.");
        }

        if (def.TargetMode == CardTargetMode.EmptyTile)
        {
            if (GetAliveUnitAt(targetX, targetY) != null || _tiles[targetX, targetY] == TileKind.Stone || _tiles[targetX, targetY] == TileKind.Chasm)
            {
                return Reject("Target tile must be empty and open.");
            }
            if (def.TerrainToPlace is null && !IsTileWalkable(targetX, targetY))
            {
                return Reject("Target tile is not walkable.");
            }
        }
        else if (def.TargetMode == CardTargetMode.AllyOrSelf)
        {
            Unit? ally = GetAliveHeroAt(targetX, targetY);
            if (ally is null)
            {
                return Reject("Target must be an alive hero.");
            }
        }

        _energy -= cost;
        _hand.RemoveAt(handIndex);
        _discardPile.Add(inst);
        _selectedHeroUnitId = actor.UnitId;

        var reactions = new List<ReactionEvent>();
        GainUltCharge(actor, HasRelic(ExpeditionRelicId.AstralPrism) ? 30 : 20);

        int dmg = inst.Upgraded ? def.UpgradedDamage : def.BaseDamage;
        int shield = inst.Upgraded ? def.UpgradedShield : def.BaseShield;
        int heal = inst.Upgraded ? def.UpgradedHeal : def.BaseHeal;
        int burn = inst.Upgraded ? def.UpgradedBurnStacks : def.BurnStacks;
        int frost = inst.Upgraded ? def.UpgradedFrostStacks : def.FrostStacks;
        int poison = inst.Upgraded ? def.UpgradedPoisonStacks : def.PoisonStacks;
        int root = inst.Upgraded ? def.UpgradedRootTurns : def.RootTurns;
        int vuln = inst.Upgraded ? def.UpgradedVulnerableTurns : def.VulnerableTurns;
        int push = inst.Upgraded ? def.UpgradedPushDistance : def.PushDistance;

        if (def.EnergyGain > 0)
        {
            _energy += def.EnergyGain;
        }

        if (def.TargetMode == CardTargetMode.SelfOnly)
        {
            actor.Shield += shield;
            HealUnit(actor, heal);
        }
        else if (def.TargetMode == CardTargetMode.AllyOrSelf)
        {
            if (def.AoeRadius > 0)
            {
                foreach (Unit ally in _party.Where(h => h.Alive && Manhattan(h.X, h.Y, targetX, targetY) <= def.AoeRadius))
                {
                    ally.Shield += shield;
                    HealUnit(ally, heal);
                }
            }
            else
            {
                Unit? ally = GetAliveHeroAt(targetX, targetY);
                if (ally != null)
                {
                    ally.Shield += shield;
                    HealUnit(ally, heal);
                }
            }
        }
        else if (def.TargetMode == CardTargetMode.EmptyTile)
        {
            if (inst.CardId == CardId.ShadowStep || inst.CardId == CardId.HighGroundLeap)
            {
                if (def.TerrainToPlace.HasValue)
                {
                    _tiles[targetX, targetY] = def.TerrainToPlace.Value;
                }
                actor.X = targetX;
                actor.Y = targetY;
                actor.Shield += shield;
                ApplyTileLandingHazard(actor, targetX, targetY);
            }
            else if (def.TerrainToPlace.HasValue)
            {
                _tiles[targetX, targetY] = def.TerrainToPlace.Value;
                actor.Shield += shield;
            }
        }
        else
        {
            if (shield > 0)
            {
                actor.Shield += shield;
            }

            List<TileCoord> affectedTiles = GetTilesInRadius(targetX, targetY, def.AoeRadius);
            foreach (TileCoord tileCoord in affectedTiles)
            {
                Unit? enemy = GetAliveEnemyAt(tileCoord.X, tileCoord.Y);
                if (enemy != null)
                {
                    ApplyOffensiveCardHit(actor, enemy, def.Element, dmg, burn, frost, poison, root, vuln, reactions);
                    if (push > 0 && enemy.Alive)
                    {
                        ApplyRiftPush(actor, enemy, dir, push, reactions);
                    }
                }

                ApplyElementalTerrainInteraction(actor, tileCoord.X, tileCoord.Y, def.Element, def.TerrainToPlace, reactions);
            }
        }

        if (def.DrawCards > 0)
        {
            DrawCards(def.DrawCards);
        }

        CheckBattleOutcome();
        return new ExpeditionActionResult(true, "played", reactions);
    }

    /// <summary>
    /// Unleashes a hero's signature Ultimate when their UltCharge reaches 100%.
    /// </summary>
    public ExpeditionActionResult CastUltimate(
        int heroUnitId,
        int targetX,
        int targetY,
        Direction dir = Direction.East)
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return Reject("Not in battle.");
        }

        if (!InBounds(targetX, targetY))
        {
            return Reject("Target out of bounds.");
        }

        if (!Enum.IsDefined(typeof(Direction), dir))
        {
            return Reject("Invalid direction.");
        }

        Unit? hero = _party.FirstOrDefault(h => h.UnitId == heroUnitId && h.Alive);
        if (hero is null || !hero.HeroId.HasValue)
        {
            return Reject("Hero unavailable.");
        }

        if (hero.Frozen)
        {
            return Reject("Frozen hero cannot cast Ultimate.");
        }

        if (hero.UltCharge < 100)
        {
            return Reject("Ultimate is not fully charged (requires 100%).");
        }

        hero.UltCharge = 0;
        var reactions = new List<ReactionEvent>();

        switch (hero.HeroId.Value)
        {
            case HeroId.Hakuto:
                // Begonia Bloom: AoE Cryo damage + 2 Frost within range 3, +8 Shield & +6 HP to all allies.
                foreach (Unit ally in _party.Where(h => h.Alive))
                {
                    ally.Shield += 8;
                    HealUnit(ally, 6);
                }
                foreach (Unit enemy in _enemies.Where(e => e.Alive && Manhattan(hero.X, hero.Y, e.X, e.Y) <= 3).ToList())
                {
                    ApplyOffensiveCardHit(hero, enemy, RuneKind.Frost, 10, 0, 2, 0, 0, 0, reactions);
                }
                break;

            case HeroId.Sekien:
                // Solar Supernova: Cross AoE Flame burst + 3 Burn + ignites terrain.
                foreach (TileCoord tc in GetTilesInRadius(targetX, targetY, 1))
                {
                    Unit? enemy = GetAliveEnemyAt(tc.X, tc.Y);
                    if (enemy != null)
                    {
                        ApplyOffensiveCardHit(hero, enemy, RuneKind.Flame, 16, 3, 0, 0, 0, 0, reactions);
                    }
                    ApplyElementalTerrainInteraction(hero, tc.X, tc.Y, RuneKind.Flame, TileKind.Fire, reactions);
                }
                break;

            case HeroId.Shadow:
                // All Shadows Devour: High Rift burst + 2 Vulnerable + 2-tile knockback.
                Unit? shadowTarget = GetAliveEnemyAt(targetX, targetY)
                    ?? _enemies.Where(e => e.Alive).OrderBy(e => Manhattan(targetX, targetY, e.X, e.Y)).FirstOrDefault();
                if (shadowTarget != null)
                {
                    ApplyOffensiveCardHit(hero, shadowTarget, RuneKind.Rift, 15, 0, 0, 0, 0, 2, reactions);
                    if (shadowTarget.Alive)
                    {
                        ApplyRiftPush(hero, shadowTarget, dir, 2, reactions);
                    }
                }
                break;

            case HeroId.Aoiro:
                // Neurotoxin Barrage: Hits up to 3 enemies with 9 dmg + 3 Poison + 2 Root + Vine tiles.
                foreach (Unit enemy in _enemies.Where(e => e.Alive).OrderBy(e => Manhattan(targetX, targetY, e.X, e.Y)).Take(3).ToList())
                {
                    ApplyOffensiveCardHit(hero, enemy, RuneKind.Vine, 9, 0, 0, 3, 2, 0, reactions);
                    if (_tiles[enemy.X, enemy.Y] == TileKind.Empty || _tiles[enemy.X, enemy.Y] == TileKind.Grass)
                    {
                        _tiles[enemy.X, enemy.Y] = TileKind.Vine;
                    }
                }
                break;

            case HeroId.Kaijin:
                // Ashen Citadel: +12 Shield to all allies, raises HighGround at target if empty, 8 dmg + 2 Vulnerable to nearby enemies.
                foreach (Unit ally in _party.Where(h => h.Alive))
                {
                    ally.Shield += 12;
                }
                if (GetAliveUnitAt(targetX, targetY) is null && _tiles[targetX, targetY] != TileKind.Chasm)
                {
                    _tiles[targetX, targetY] = TileKind.HighGround;
                }
                foreach (Unit enemy in _enemies.Where(e => e.Alive && Manhattan(hero.X, hero.Y, e.X, e.Y) <= 3).ToList())
                {
                    ApplyOffensiveCardHit(hero, enemy, RuneKind.Wall, 8, 0, 0, 0, 0, 2, reactions);
                }
                break;
        }

        CheckBattleOutcome();
        return new ExpeditionActionResult(true, "ultimate", reactions);
    }

    /// <summary>
    /// Ends the player turn, runs enemy status ticks & AI actions, and begins the next player turn.
    /// </summary>
    public ExpeditionActionResult EndPlayerTurn()
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return Reject("Not in battle.");
        }

        var reactions = new List<ReactionEvent>();

        // Discard remaining hand.
        _discardPile.AddRange(_hand);
        _hand.Clear();

        // Thaw Frozen heroes at the end of the player's turn so Freeze genuinely skips 1 turn and cannot softlock.
        foreach (Unit hero in _party.Where(h => h.Alive && h.Frozen))
        {
            hero.Frozen = false;
            hero.FrostStacks = 0;
        }

        // Enemy turn: status ticks -> action if alive & not frozen.
        foreach (Unit enemy in _enemies.Where(e => e.Alive).ToList())
        {
            TickUnitStartStatuses(enemy, reactions);
            if (!enemy.Alive)
            {
                continue;
            }

            if (enemy.Frozen)
            {
                enemy.Frozen = false;
                enemy.FrostStacks = 0;
                continue;
            }

            ExecuteEnemyAiTurn(enemy, reactions);
            if (CheckBattleOutcome())
            {
                return new ExpeditionActionResult(true, "enemy_turn_ended_battle", reactions);
            }
        }

        if (CheckBattleOutcome())
        {
            return new ExpeditionActionResult(true, "battle_ended", reactions);
        }

        // Start next player turn.
        StartPlayerTurn(reactions);
        CheckBattleOutcome();
        return new ExpeditionActionResult(true, "next_turn", reactions);
    }

    /// <summary>
    /// Deterministic High-Ground damage calculation (+25% base, +10% in Desert, +15% with HighlandCrest).
    /// </summary>
    public int ComputeHighGroundDamage(int baseDamage, int attackerX, int attackerY, int defenderX, int defenderY)
    {
        if (baseDamage <= 0)
        {
            return 0;
        }

        bool attackerElevated = GetTile(attackerX, attackerY) == TileKind.HighGround;
        bool defenderElevated = GetTile(defenderX, defenderY) == TileKind.HighGround;
        if (!attackerElevated || defenderElevated)
        {
            return baseDamage;
        }

        int bonusPct = BaseHighGroundBonusPercent
            + BiomeProfile.HighGroundBonusPercent
            + (HasRelic(ExpeditionRelicId.HighlandCrest) ? 15 : 0);

        return (int)Math.Ceiling(baseDamage * (100 + bonusPct) / 100.0);
    }

    public bool ClaimBattleRewardCard(int choiceIndex)
    {
        if (Phase != ExpeditionPhase.BattleReward || _rewardCardClaimed)
        {
            return false;
        }
        if (choiceIndex < 0 || choiceIndex >= _rewardCardChoices.Count)
        {
            return false;
        }

        _masterDeck.Add(new CardInstance(_nextCardInstanceId++, _rewardCardChoices[choiceIndex], Upgraded: false));
        _rewardCardClaimed = true;
        return true;
    }

    public bool ClaimBattleRewardRelic(int choiceIndex)
    {
        if ((Phase != ExpeditionPhase.BattleReward && Phase != ExpeditionPhase.RelicModal) || _rewardRelicClaimed)
        {
            return false;
        }
        if (choiceIndex < 0 || choiceIndex >= _rewardRelicChoices.Count)
        {
            return false;
        }

        GrantRelic(_rewardRelicChoices[choiceIndex]);
        _rewardRelicClaimed = true;
        if (Phase == ExpeditionPhase.RelicModal)
        {
            Phase = ExpeditionPhase.ConstellationMap;
        }
        return true;
    }

    public bool ContinueFromReward()
    {
        if (Phase != ExpeditionPhase.BattleReward && Phase != ExpeditionPhase.RelicModal && Phase != ExpeditionPhase.ShopModal)
        {
            return false;
        }

        if (_currentNodeId == ExpeditionCatalog.ConstellationNodeCount - 1)
        {
            Phase = ExpeditionPhase.Victory;
            return true;
        }

        Phase = ExpeditionPhase.ConstellationMap;
        return true;
    }

    public bool ResolveEventChoice(int choiceIndex)
    {
        if (Phase != ExpeditionPhase.EventModal || choiceIndex < 0 || choiceIndex >= _eventChoices.Count)
        {
            return false;
        }

        switch (choiceIndex)
        {
            case 0:
                // Drink from Shattered Realms Tree Dew: Heal all alive heroes +12 HP and gain +25 Star Coins.
                foreach (Unit h in _party.Where(u => u.Alive))
                {
                    HealUnit(h, 12);
                }
                _starCoins += 25;
                break;

            case 1:
                // Temper Astral Deck: Upgrade first non-upgraded card; lose 5 HP per hero (never lethal).
                foreach (Unit h in _party.Where(u => u.Alive))
                {
                    h.Hp = Math.Max(1, h.Hp - 5);
                }
                int upgIdx = _masterDeck.FindIndex(c => !c.Upgraded);
                if (upgIdx >= 0)
                {
                    UpgradeDeckCard(upgIdx);
                }
                else
                {
                    _starCoins += 40;
                }
                break;

            case 2:
                // Claim Ancient Relic: Grant a random unowned relic and +40 score.
                List<ExpeditionRelicId> pool = GetUnownedRelics();
                if (pool.Count > 0)
                {
                    GrantRelic(pool[_rng.NextInt(pool.Count)]);
                }
                else
                {
                    _starCoins += 50;
                }
                _score += 40;
                break;
        }

        Phase = ExpeditionPhase.ConstellationMap;
        return true;
    }

    public bool BuyShopOffer(int offerIndex)
    {
        if (Phase != ExpeditionPhase.ShopModal || offerIndex < 0 || offerIndex >= _shopOffers.Count)
        {
            return false;
        }

        ShopOffer offer = _shopOffers[offerIndex];
        if (offer.Sold || _starCoins < offer.Price)
        {
            return false;
        }

        _starCoins -= offer.Price;
        _shopOffers[offerIndex] = offer with { Sold = true };

        if (offer.IsRelic && offer.RelicId.HasValue)
        {
            GrantRelic(offer.RelicId.Value);
        }
        else if (offer.CardId.HasValue)
        {
            _masterDeck.Add(new CardInstance(_nextCardInstanceId++, offer.CardId.Value, Upgraded: false));
        }

        return true;
    }

    public bool BuyShopUpgrade(int deckIndex)
    {
        const int upgradePrice = 30;
        if (Phase != ExpeditionPhase.ShopModal || _shopUpgradeUsed || _starCoins < upgradePrice)
        {
            return false;
        }

        if (!UpgradeDeckCard(deckIndex))
        {
            return false;
        }

        _starCoins -= upgradePrice;
        _shopUpgradeUsed = true;
        return true;
    }

    public bool BuyShopHeal()
    {
        const int healPrice = 25;
        if (Phase != ExpeditionPhase.ShopModal || _shopHealUsed || _starCoins < healPrice)
        {
            return false;
        }

        _starCoins -= healPrice;
        _shopHealUsed = true;
        foreach (Unit h in _party.Where(u => u.Alive))
        {
            HealUnit(h, 14);
        }
        return true;
    }

    public bool RestHealParty()
    {
        if (Phase != ExpeditionPhase.RestModal)
        {
            return false;
        }

        foreach (Unit h in _party)
        {
            if (!h.Alive)
            {
                h.Hp = Math.Max(1, h.MaxHp * 25 / 100);
            }
            else
            {
                HealUnit(h, Math.Max(8, h.MaxHp * RestHealPercent / 100));
            }
        }

        Phase = ExpeditionPhase.ConstellationMap;
        return true;
    }

    public bool RestUpgradeCard(int deckIndex)
    {
        if (Phase != ExpeditionPhase.RestModal)
        {
            return false;
        }

        if (!UpgradeDeckCard(deckIndex))
        {
            return false;
        }

        Phase = ExpeditionPhase.ConstellationMap;
        return true;
    }

    public bool UpgradeDeckCard(int deckIndex)
    {
        if (deckIndex < 0 || deckIndex >= _masterDeck.Count)
        {
            return false;
        }

        CardInstance current = _masterDeck[deckIndex];
        if (current.Upgraded)
        {
            return false;
        }

        _masterDeck[deckIndex] = current with { Upgraded = true };
        return true;
    }

    public static bool InBounds(int x, int y) =>
        x >= 0 && x < BoardSize && y >= 0 && y < BoardSize;

    /// <summary>
    /// Deterministic test helper to adjust a unit's Ult charge, HP, Frozen state, or tile state during battle verification.
    /// </summary>
    public void ConfigureBattleForTest(
        int heroUnitId,
        int? ultCharge = null,
        int? heroHp = null,
        TileKind? tileUnderHero = null,
        bool? frozen = null)
    {
        Unit? hero = _party.FirstOrDefault(h => h.UnitId == heroUnitId);
        if (hero is null)
        {
            return;
        }
        if (ultCharge.HasValue)
        {
            hero.UltCharge = Math.Clamp(ultCharge.Value, 0, 100);
        }
        if (heroHp.HasValue)
        {
            hero.Hp = Math.Clamp(heroHp.Value, 1, hero.MaxHp);
        }
        if (tileUnderHero.HasValue)
        {
            _tiles[hero.X, hero.Y] = tileUnderHero.Value;
        }
        if (frozen.HasValue)
        {
            hero.Frozen = frozen.Value;
            if (frozen.Value)
            {
                hero.FrostStacks = 0;
            }
        }
    }

    public int InjectHandCardForTest(CardId cardId, bool upgraded = false)
    {
        var inst = new CardInstance(_nextCardInstanceId++, cardId, upgraded);
        _hand.Add(inst);
        return _hand.Count - 1;
    }

    public void SetTileForTest(int x, int y, TileKind tile)
    {
        if (InBounds(x, y))
        {
            _tiles[x, y] = tile;
        }
    }

    public void GrantRelicForTest(ExpeditionRelicId relic) => GrantRelic(relic);

    private static int Manhattan(int x1, int y1, int x2, int y2) =>
        Math.Abs(x1 - x2) + Math.Abs(y1 - y2);

    private void ApplyTileLandingHazard(Unit unit, int x, int y)
    {
        if (_tiles[x, y] == TileKind.Fire)
        {
            unit.BurnStacks += 1;
        }
        else if (_tiles[x, y] == TileKind.Vine)
        {
            unit.RootTurns = Math.Max(unit.RootTurns, 1);
        }
    }

    private ExpeditionActionResult Reject(string reason) =>
        new(false, reason, Array.Empty<ReactionEvent>());

    private void ClearBoard()
    {
        for (int x = 0; x < BoardSize; x++)
        {
            for (int y = 0; y < BoardSize; y++)
            {
                _tiles[x, y] = TileKind.Empty;
            }
        }
    }

    private void StartBattleForNode(ConstellationNode node)
    {
        Phase = ExpeditionPhase.Battle;
        _turnNumber = 0;
        _pendingRewardCoins = 0;
        _enemies.Clear();
        _battleReactionLog.Clear();
        ClearBoard();

        // Build rich deterministic battlefield with HighGround, Grass, Water, Stone, and Chasm features.
        _tiles[1, 1] = TileKind.HighGround;
        _tiles[1, 4] = TileKind.HighGround;
        _tiles[3, 2] = TileKind.Grass;
        _tiles[4, 2] = TileKind.Grass;
        _tiles[3, 3] = TileKind.Water;
        _tiles[2, 3] = TileKind.Grass;
        _tiles[5, 0] = TileKind.Chasm;
        _tiles[5, 5] = TileKind.Chasm;
        if (node.Tier >= 2)
        {
            _tiles[3, 1] = TileKind.Stone;
            _tiles[4, 4] = TileKind.HighGround;
        }

        // Deploy alive heroes on western column; revive downed heroes with 20% HP at battle start if needed.
        int[] spawnY = { 1, 3, 4 };
        for (int i = 0; i < _party.Count; i++)
        {
            Unit hero = _party[i];
            if (!hero.Alive)
            {
                hero.Hp = Math.Max(1, hero.MaxHp / 5);
            }
            hero.X = 0;
            hero.Y = spawnY[i % spawnY.Length];
            hero.Shield = HasRelic(ExpeditionRelicId.StarwoodBark) ? 6 : 0;
            hero.BurnStacks = 0;
            hero.FrostStacks = 0;
            hero.Frozen = false;
            hero.PoisonStacks = 0;
            hero.RootTurns = 0;
            hero.VulnerableTurns = 0;
            hero.HasMovedThisTurn = false;
            hero.PhoenixRebirthReady = hero.HeroId == HeroId.Sekien;
            if (HasRelic(ExpeditionRelicId.WorldTreeSeed))
            {
                hero.UltCharge = Math.Min(100, Math.Max(hero.UltCharge, 20));
            }
        }
        _selectedHeroUnitId = _party.First(h => h.Alive).UnitId;

        // Spawn enemies according to node type and tier (strictly on walkable tiles).
        if (node.Type == ConstellationNodeType.Boss)
        {
            SpawnBattleEnemy(EnemyArchetype.StarColossus, 4, 2, tierScale: 0);
            SpawnBattleEnemy(EnemyArchetype.FrostWisp, 5, 1, tierScale: 1);
            SpawnBattleEnemy(EnemyArchetype.CinderWarlock, 5, 4, tierScale: 0);
        }
        else if (node.Type == ConstellationNodeType.Elite)
        {
            SpawnBattleEnemy(EnemyArchetype.CinderWarlock, 4, 1, tierScale: node.Tier);
            SpawnBattleEnemy(EnemyArchetype.ObsidianGolem, 3, 2, tierScale: node.Tier);
            SpawnBattleEnemy(EnemyArchetype.RiftHound, 4, 4, tierScale: node.Tier);
        }
        else
        {
            EnemyArchetype[] skirmishPool =
            {
                EnemyArchetype.AshSlime,
                EnemyArchetype.FrostWisp,
                EnemyArchetype.BriarStalker,
                EnemyArchetype.RiftHound,
            };
            int count = node.Tier == 0 ? 2 : 3;
            (int X, int Y)[] enemySpawns = { (4, 1), (4, 3), (3, 4) };
            for (int i = 0; i < count; i++)
            {
                EnemyArchetype arch = skirmishPool[_rng.NextInt(skirmishPool.Length)];
                SpawnBattleEnemy(arch, enemySpawns[i].X, enemySpawns[i].Y, tierScale: node.Tier);
            }
        }

        if (HasRelic(ExpeditionRelicId.BriarCrown))
        {
            foreach (Unit e in _enemies)
            {
                if (_tiles[e.X, e.Y] == TileKind.Empty || _tiles[e.X, e.Y] == TileKind.Grass)
                {
                    _tiles[e.X, e.Y] = TileKind.Vine;
                }
            }
        }

        // Prepare shuffled deck piles.
        _drawPile.Clear();
        _hand.Clear();
        _discardPile.Clear();
        _drawPile.AddRange(_masterDeck);
        Shuffle(_drawPile);

        var initReactions = new List<ReactionEvent>();
        StartPlayerTurn(initReactions);
    }

    private void SpawnBattleEnemy(EnemyArchetype archetype, int x, int y, int tierScale)
    {
        EnemyDefinition def = ExpeditionCatalog.GetEnemy(archetype);
        int hp = def.MaxHp + tierScale * 3;
        int atk = def.Attack + tierScale;
        var enemy = new Unit
        {
            UnitId = _nextUnitId++,
            IsHero = false,
            EnemyArchetype = archetype,
            X = x,
            Y = y,
            Hp = hp,
            MaxHp = hp,
            Shield = def.StartingShield,
            Attack = atk,
            MoveRange = def.MoveRange,
            AttackRange = def.AttackRange,
            IntentSummary = def.IsBoss ? "STARFALL" : $"ATK {atk}",
        };
        _enemies.Add(enemy);
    }

    private void StartPlayerTurn(List<ReactionEvent> reactions)
    {
        _turnNumber++;
        _maxEnergy = BaseMaxEnergy + (HasRelic(ExpeditionRelicId.AstralPrism) ? 1 : 0);
        _energy = _maxEnergy + (_turnNumber == 1 ? BiomeProfile.TurnOneEnergyBonus : 0);

        foreach (Unit hero in _party.Where(h => h.Alive).ToList())
        {
            hero.HasMovedThisTurn = false;
            TickUnitStartStatuses(hero, reactions);
            if (!hero.Alive)
            {
                continue;
            }

            if (hero.HeroId == HeroId.Kaijin)
            {
                hero.Shield += 4;
                if (_tiles[hero.X, hero.Y] == TileKind.HighGround)
                {
                    _energy += 1;
                }
            }
        }

        int drawCount = BaseHandDraw + (_turnNumber == 1 && HasRelic(ExpeditionRelicId.ShatteredHourglass) ? 1 : 0);
        DrawCards(drawCount);
        UpdateEnemyIntents();
    }

    private void UpdateEnemyIntents()
    {
        foreach (Unit e in _enemies.Where(u => u.Alive))
        {
            if (e.Frozen)
            {
                e.IntentSummary = "FROZEN";
            }
            else if (e.EnemyArchetype == EnemyArchetype.StarColossus)
            {
                e.IntentSummary = (_turnNumber % 2 == 0) ? $"STARFALL {e.Attack + 4}" : $"BEAM {e.Attack} +SHD";
            }
            else
            {
                e.IntentSummary = $"ATK {e.Attack}";
            }
        }
    }

    private void DrawCards(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (_hand.Count >= MaxHandSize)
            {
                break;
            }

            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0)
                {
                    break;
                }
                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile);
            }

            int last = _drawPile.Count - 1;
            _hand.Add(_drawPile[last]);
            _drawPile.RemoveAt(last);
        }
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void ApplyOffensiveCardHit(
        Unit actor,
        Unit target,
        RuneKind element,
        int baseDamage,
        int burn,
        int frost,
        int poison,
        int root,
        int vulnerable,
        List<ReactionEvent> reactions)
    {
        int dmg = baseDamage;

        // Element & biome & relic bonuses.
        if (element == RuneKind.Flame)
        {
            dmg += BiomeProfile.FlameDamageBonus + (HasRelic(ExpeditionRelicId.PhoenixAsh) ? 3 : 0);
        }

        // Hero passives.
        if (actor.HeroId == HeroId.Shadow && target.VulnerableTurns > 0)
        {
            dmg += 4;
        }
        if (actor.HeroId == HeroId.Aoiro && (target.RootTurns > 0 || target.PoisonStacks > 0))
        {
            dmg += 3;
            GainUltCharge(actor, 15);
        }

        // High-Ground elevation bonus (+25% base, +Desert/HighlandCrest).
        dmg = ComputeHighGroundDamage(dmg, actor.X, actor.Y, target.X, target.Y);

        // Vulnerable (+50% damage).
        if (target.VulnerableTurns > 0 && dmg > 0)
        {
            dmg = (int)Math.Ceiling(dmg * 1.5);
        }

        if (dmg > 0)
        {
            DealDamage(actor, target, dmg, ignoreShield: false, reactions);
        }

        if (!target.Alive)
        {
            return;
        }

        if (burn > 0)
        {
            target.BurnStacks += burn;
        }

        if (poison > 0)
        {
            target.PoisonStacks += poison;
        }

        if (root > 0)
        {
            target.RootTurns = Math.Max(target.RootTurns, root);
        }

        if (vulnerable > 0)
        {
            target.VulnerableTurns += vulnerable + BiomeProfile.VulnerableDurationBonus;
        }

        if (frost > 0)
        {
            int totalFrost = frost + BiomeProfile.FrostStackBonus + (HasRelic(ExpeditionRelicId.FrostMirror) ? 1 : 0);
            ApplyFrostAndShatter(actor, target, totalFrost, reactions);
            if (actor.HeroId == HeroId.Hakuto)
            {
                actor.Shield += 3;
            }
        }
    }

    private void ApplyFrostAndShatter(Unit actor, Unit target, int frostGain, List<ReactionEvent> reactions)
    {
        int shatterDmg = BaseShatterBonusDamage
            + BiomeProfile.ShatterDamageBonus
            + (HasRelic(ExpeditionRelicId.FrostMirror) ? 4 : 0);

        if (target.Frozen)
        {
            target.Frozen = false;
            target.FrostStacks = 0;
            DealDamage(actor, target, shatterDmg, ignoreShield: false, reactions);
            RecordReaction(reactions, ReactionKind.FrostFreezeAndShatter, target.X, target.Y, target.UnitId, shatterDmg, "Shattered Frozen target!");
            GainUltCharge(actor, 15);
            return;
        }

        target.FrostStacks += frostGain;
        if (target.FrostStacks >= 3)
        {
            target.Frozen = true;
            target.FrostStacks = 0;
            DealDamage(actor, target, shatterDmg, ignoreShield: false, reactions);
            RecordReaction(reactions, ReactionKind.FrostFreezeAndShatter, target.X, target.Y, target.UnitId, shatterDmg, "3 Frost stacks triggered Freeze & Shatter!");
            GainUltCharge(actor, 15);
        }
    }

    private void ApplyElementalTerrainInteraction(
        Unit actor,
        int x,
        int y,
        RuneKind element,
        TileKind? requestedTerrain,
        List<ReactionEvent> reactions)
    {
        TileKind tile = _tiles[x, y];
        Unit? target = GetAliveEnemyAt(x, y);

        if (element == RuneKind.Flame)
        {
            if (tile == TileKind.Water)
            {
                _tiles[x, y] = TileKind.Steam;
                if (target != null)
                {
                    DealDamage(actor, target, 4, ignoreShield: false, reactions);
                }
                RecordReaction(reactions, ReactionKind.SteamCloud, x, y, target?.UnitId, target != null ? 4 : 0, "Flame vaporized Water into Steam.");
                GainUltCharge(actor, 15);
                return;
            }

            if (tile == TileKind.Ice)
            {
                _tiles[x, y] = TileKind.Water;
                return;
            }

            if (tile == TileKind.Vine || (target != null && target.RootTurns > 0))
            {
                _tiles[x, y] = TileKind.Fire;
                int detDmg = 8 + BiomeProfile.VineDetonationBonus + (HasRelic(ExpeditionRelicId.CinderLens) ? 5 : 0);
                foreach (TileCoord tc in GetTilesInRadius(x, y, 1))
                {
                    Unit? victim = GetAliveEnemyAt(tc.X, tc.Y);
                    if (victim != null)
                    {
                        victim.BurnStacks += 2;
                        DealDamage(actor, victim, detDmg, ignoreShield: false, reactions);
                    }
                }
                RecordReaction(reactions, ReactionKind.VineBurnDetonation, x, y, target?.UnitId, detDmg, "Vine Burn Detonation!");
                GainUltCharge(actor, 15);
            }

            if (tile == TileKind.Grass || tile == TileKind.Vine)
            {
                SpreadExpeditionWildfire(actor, x, y, reactions);
            }
            else if (tile == TileKind.Empty && requestedTerrain == TileKind.Fire)
            {
                _tiles[x, y] = TileKind.Fire;
            }
        }
        else if (element == RuneKind.Frost)
        {
            if (tile == TileKind.Water)
            {
                _tiles[x, y] = TileKind.Ice;
            }
            else if (tile == TileKind.Fire)
            {
                _tiles[x, y] = TileKind.Steam;
                if (target != null)
                {
                    DealDamage(actor, target, 4, ignoreShield: false, reactions);
                }
                RecordReaction(reactions, ReactionKind.SteamCloud, x, y, target?.UnitId, target != null ? 4 : 0, "Frost quenched Fire into Steam.");
                GainUltCharge(actor, 15);
            }
        }
        else if (element == RuneKind.Vine && requestedTerrain == TileKind.Vine)
        {
            if (tile == TileKind.Empty || tile == TileKind.Grass)
            {
                _tiles[x, y] = TileKind.Vine;
            }
        }
    }

    private void SpreadExpeditionWildfire(Unit actor, int startX, int startY, List<ReactionEvent> reactions)
    {
        int ringCap = 2 + BiomeProfile.WildfireRingBonus + (HasRelic(ExpeditionRelicId.CinderLens) ? 2 : 0);
        var queue = new Queue<(int X, int Y, int Ring)>();
        var visited = new HashSet<TileCoord> { new(startX, startY) };
        _tiles[startX, startY] = TileKind.Fire;
        queue.Enqueue((startX, startY, 0));

        while (queue.Count > 0)
        {
            var (cx, cy, ring) = queue.Dequeue();
            if (ring >= ringCap)
            {
                continue;
            }

            for (int d = 0; d < 4; d++)
            {
                int nx = cx + Dx[d];
                int ny = cy + Dy[d];
                var coord = new TileCoord(nx, ny);
                if (!InBounds(nx, ny) || visited.Contains(coord))
                {
                    continue;
                }

                TileKind nt = _tiles[nx, ny];
                if (nt != TileKind.Grass && nt != TileKind.Vine)
                {
                    continue;
                }

                visited.Add(coord);
                _tiles[nx, ny] = TileKind.Fire;
                Unit? victim = GetAliveEnemyAt(nx, ny);
                if (victim != null)
                {
                    victim.BurnStacks += 1;
                    DealDamage(actor, victim, 4, ignoreShield: false, reactions);
                }

                RecordReaction(reactions, ReactionKind.WildfireSpread, nx, ny, victim?.UnitId, victim != null ? 4 : 0, $"Wildfire spread ring {ring + 1}");
                queue.Enqueue((nx, ny, ring + 1));
            }
        }
    }

    private void ApplyRiftPush(Unit actor, Unit target, Direction dir, int baseDistance, List<ReactionEvent> reactions)
    {
        int dx = Dx[(int)dir];
        int dy = Dy[(int)dir];
        int distance = baseDistance
            + BiomeProfile.RiftDistanceBonus
            + (HasRelic(ExpeditionRelicId.RiftCompass) ? 1 : 0);

        for (int step = 0; step < distance; step++)
        {
            int nx = target.X + dx;
            int ny = target.Y + dy;

            if (!InBounds(nx, ny) || _tiles[nx, ny] == TileKind.Stone)
            {
                int slamDmg = 7 + (HasRelic(ExpeditionRelicId.ObsidianIdol) ? 6 : 0);
                DealDamage(actor, target, slamDmg, ignoreShield: false, reactions);
                if (HasRelic(ExpeditionRelicId.ObsidianIdol) && target.Alive)
                {
                    target.VulnerableTurns += 1;
                }
                RecordReaction(reactions, ReactionKind.RiftWallSlam, target.X, target.Y, target.UnitId, slamDmg, "Slammed enemy into barrier!");
                GainUltCharge(actor, 15);
                break;
            }

            if (GetAliveUnitAt(nx, ny) != null)
            {
                DealDamage(actor, target, 4, ignoreShield: false, reactions);
                RecordReaction(reactions, ReactionKind.RiftWallSlam, target.X, target.Y, target.UnitId, 4, "Unit collision slam!");
                break;
            }

            target.X = nx;
            target.Y = ny;

            if (_tiles[nx, ny] == TileKind.Chasm)
            {
                if (target.EnemyArchetype == EnemyArchetype.StarColossus)
                {
                    // Bosses resist instant pitfall but suffer heavy abyssal crush damage.
                    DealDamage(actor, target, 24, ignoreShield: true, reactions);
                    target.X = nx - dx;
                    target.Y = ny - dy;
                    RecordReaction(reactions, ReactionKind.RiftChasmKill, nx, ny, target.UnitId, 24, "Star Colossus resisted abyssal drop (-24 HP)!");
                }
                else
                {
                    int lethal = target.Hp;
                    target.Hp = 0;
                    _score += 120;
                    GainUltCharge(actor, 20);
                    RecordReaction(reactions, ReactionKind.RiftChasmKill, nx, ny, target.UnitId, lethal, "Pushed foe into the Chasm!");
                }
                break;
            }
        }
    }

    private void TickUnitStartStatuses(Unit unit, List<ReactionEvent> reactions)
    {
        if (unit.BurnStacks > 0)
        {
            int burnDmg = unit.BurnStacks * 2 + (!unit.IsHero && HasRelic(ExpeditionRelicId.PhoenixAsh) ? 2 : 0);
            DealDamage(null, unit, burnDmg, ignoreShield: false, reactions);
            unit.BurnStacks = Math.Max(0, unit.BurnStacks - 1);
            if (!unit.Alive)
            {
                return;
            }
        }

        if (unit.PoisonStacks > 0)
        {
            int poisonDmg = unit.PoisonStacks * 2 + (!unit.IsHero ? BiomeProfile.PoisonDamageBonus + (HasRelic(ExpeditionRelicId.BriarCrown) ? 2 : 0) : 0);
            DealDamage(null, unit, poisonDmg, ignoreShield: true, reactions);
            unit.PoisonStacks = Math.Max(0, unit.PoisonStacks - 1);
            if (!unit.Alive)
            {
                return;
            }
        }

        if (unit.RootTurns > 0)
        {
            unit.RootTurns--;
        }

        if (unit.VulnerableTurns > 0)
        {
            unit.VulnerableTurns--;
        }
    }

    private void ExecuteEnemyAiTurn(Unit enemy, List<ReactionEvent> reactions)
    {
        Unit? targetHero = _party
            .Where(h => h.Alive)
            .OrderBy(h => Manhattan(enemy.X, enemy.Y, h.X, h.Y))
            .ThenBy(h => h.Hp)
            .FirstOrDefault();

        if (targetHero is null)
        {
            return;
        }

        // Move toward target if not rooted and out of attack range.
        if (enemy.RootTurns <= 0 && Manhattan(enemy.X, enemy.Y, targetHero.X, targetHero.Y) > enemy.AttackRange)
        {
            int steps = Math.Max(1, enemy.MoveRange - (enemy.FrostStacks > 0 ? 1 : 0));
            for (int s = 0; s < steps; s++)
            {
                if (Manhattan(enemy.X, enemy.Y, targetHero.X, targetHero.Y) <= enemy.AttackRange)
                {
                    break;
                }

                TileCoord? nextStep = FindBestEnemyStep(enemy, targetHero);
                if (!nextStep.HasValue)
                {
                    break;
                }
                enemy.X = nextStep.Value.X;
                enemy.Y = nextStep.Value.Y;
            }
        }

        // Execute attack if within range.
        if (enemy.EnemyArchetype == EnemyArchetype.StarColossus)
        {
            if (_turnNumber % 2 == 0)
            {
                // Starfall sweeps all alive heroes within range 4.
                foreach (Unit h in _party.Where(u => u.Alive && Manhattan(enemy.X, enemy.Y, u.X, u.Y) <= 4).ToList())
                {
                    int dmg = ComputeHighGroundDamage(enemy.Attack + 4, enemy.X, enemy.Y, h.X, h.Y);
                    DealDamage(enemy, h, dmg, ignoreShield: false, reactions);
                    if (h.Alive)
                    {
                        h.BurnStacks += 1;
                    }
                }
            }
            else
            {
                enemy.Shield += 8;
                int dmg = ComputeHighGroundDamage(enemy.Attack, enemy.X, enemy.Y, targetHero.X, targetHero.Y);
                DealDamage(enemy, targetHero, dmg, ignoreShield: false, reactions);
            }
            return;
        }

        if (Manhattan(enemy.X, enemy.Y, targetHero.X, targetHero.Y) <= enemy.AttackRange)
        {
            int dmg = ComputeHighGroundDamage(enemy.Attack, enemy.X, enemy.Y, targetHero.X, targetHero.Y);
            if (targetHero.VulnerableTurns > 0)
            {
                dmg = (int)Math.Ceiling(dmg * 1.5);
            }
            DealDamage(enemy, targetHero, dmg, ignoreShield: false, reactions);

            if (targetHero.Alive)
            {
                switch (enemy.EnemyArchetype)
                {
                    case EnemyArchetype.FrostWisp:
                        ApplyFrostAndShatter(enemy, targetHero, 1, reactions);
                        break;
                    case EnemyArchetype.BriarStalker:
                        targetHero.PoisonStacks += 1;
                        targetHero.RootTurns = Math.Max(targetHero.RootTurns, 1);
                        break;
                    case EnemyArchetype.CinderWarlock:
                        targetHero.BurnStacks += 2;
                        break;
                }
            }
        }
    }

    private TileCoord? FindBestEnemyStep(Unit enemy, Unit targetHero)
    {
        TileCoord? best = null;
        int bestDist = Manhattan(enemy.X, enemy.Y, targetHero.X, targetHero.Y);
        for (int d = 0; d < 4; d++)
        {
            int nx = enemy.X + Dx[d];
            int ny = enemy.Y + Dy[d];
            if (!InBounds(nx, ny) || !IsTileWalkable(nx, ny) || GetAliveUnitAt(nx, ny) != null)
            {
                continue;
            }
            int dist = Manhattan(nx, ny, targetHero.X, targetHero.Y);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = new TileCoord(nx, ny);
            }
        }
        return best;
    }

    private void DealDamage(Unit? attacker, Unit target, int amount, bool ignoreShield, List<ReactionEvent> reactions)
    {
        if (!target.Alive || amount <= 0)
        {
            return;
        }

        int remaining = amount;
        if (!ignoreShield && target.Shield > 0)
        {
            int absorbed = Math.Min(target.Shield, remaining);
            target.Shield -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0)
        {
            target.Hp = Math.Max(0, target.Hp - remaining);
            if (target.IsHero && target.Alive)
            {
                GainUltCharge(target, 15);
            }
        }

        // Phoenix Rebirth triggers once per battle when lethal damage strikes Sekien!
        if (!target.Alive && target.IsHero && target.PhoenixRebirthReady)
        {
            target.PhoenixRebirthReady = false;
            target.Hp = Math.Max(1, target.MaxHp / 2);
            target.BurnStacks = 0;
            target.FrostStacks = 0;
            target.Frozen = false;
            target.PoisonStacks = 0;
            target.RootTurns = 0;
            target.VulnerableTurns = 0;
            target.Shield += 8;
            GainUltCharge(target, 35);

            foreach (Unit foe in _enemies.Where(e => e.Alive && Manhattan(target.X, target.Y, e.X, e.Y) <= 1).ToList())
            {
                foe.BurnStacks += 2;
                DealDamage(target, foe, 10, ignoreShield: false, reactions);
            }
            RecordReaction(reactions, ReactionKind.WildfireSpread, target.X, target.Y, target.UnitId, 10, "Phoenix Rebirth erupted!");
            return;
        }

        if (!target.Alive && !target.IsHero)
        {
            _score += target.EnemyArchetype == EnemyArchetype.StarColossus ? 500 : 100;
            if (attacker != null && attacker.IsHero && attacker.Alive)
            {
                GainUltCharge(attacker, 20);
            }
        }
    }

    private static void HealUnit(Unit unit, int amount)
    {
        if (!unit.Alive || amount <= 0)
        {
            return;
        }
        unit.Hp = Math.Min(unit.MaxHp, unit.Hp + amount);
    }

    private static void GainUltCharge(Unit hero, int amount)
    {
        if (!hero.IsHero || !hero.Alive || amount <= 0)
        {
            return;
        }
        hero.UltCharge = Math.Min(100, hero.UltCharge + amount);
    }

    private bool CheckBattleOutcome()
    {
        if (Phase != ExpeditionPhase.Battle)
        {
            return true;
        }

        if (_party.All(h => !h.Alive))
        {
            Phase = ExpeditionPhase.Defeat;
            return true;
        }

        if (_enemies.All(e => !e.Alive))
        {
            // Post-battle relic healing.
            if (HasRelic(ExpeditionRelicId.MoonlitDew))
            {
                foreach (Unit h in _party.Where(u => u.Alive))
                {
                    HealUnit(h, 6);
                }
            }

            ConstellationNode node = ExpeditionCatalog.GetNode(_currentNodeId);
            if (node.Type == ConstellationNodeType.Boss)
            {
                _score += 1000;
                Phase = ExpeditionPhase.Victory;
                return true;
            }

            _pendingRewardCoins = node.Type == ConstellationNodeType.Elite ? 45 : 28;
            _starCoins += _pendingRewardCoins;
            _rewardCardClaimed = false;
            _rewardRelicClaimed = node.Type != ConstellationNodeType.Elite;

            _rewardCardChoices.Clear();
            var cardPool = Enum.GetValues<CardId>().ToList();
            Shuffle(cardPool);
            _rewardCardChoices.AddRange(cardPool.Take(3));

            _rewardRelicChoices.Clear();
            if (node.Type == ConstellationNodeType.Elite)
            {
                List<ExpeditionRelicId> relicPool = GetUnownedRelics();
                Shuffle(relicPool);
                _rewardRelicChoices.AddRange(relicPool.Take(3));
                if (_rewardRelicChoices.Count == 0)
                {
                    _rewardRelicClaimed = true;
                }
            }

            Phase = ExpeditionPhase.BattleReward;
            return true;
        }

        return false;
    }

    private void PrepareEventModal()
    {
        Phase = ExpeditionPhase.EventModal;
        _activeEventId = _rng.NextInt(3);
        _eventChoices.Clear();
        _eventChoices.Add(new EventChoice(0, "EventChoiceDew"));
        _eventChoices.Add(new EventChoice(1, "EventChoiceForge"));
        _eventChoices.Add(new EventChoice(2, "EventChoiceVault"));
    }

    private void PrepareShopModal()
    {
        Phase = ExpeditionPhase.ShopModal;
        _shopOffers.Clear();
        _shopUpgradeUsed = false;
        _shopHealUsed = false;

        var cards = Enum.GetValues<CardId>().ToList();
        Shuffle(cards);
        for (int i = 0; i < 3; i++)
        {
            _shopOffers.Add(new ShopOffer(i, IsRelic: false, cards[i], null, Price: 25 + i * 5, Sold: false));
        }

        List<ExpeditionRelicId> relics = GetUnownedRelics();
        Shuffle(relics);
        for (int i = 0; i < Math.Min(2, relics.Count); i++)
        {
            ExpeditionRelicDefinition def = ExpeditionCatalog.GetRelic(relics[i]);
            _shopOffers.Add(new ShopOffer(_shopOffers.Count, IsRelic: true, null, def.Id, Price: def.ShopPrice, Sold: false));
        }
    }

    private void PrepareRelicModal()
    {
        Phase = ExpeditionPhase.RelicModal;
        _pendingRewardCoins = 0;
        _rewardRelicClaimed = false;
        _rewardRelicChoices.Clear();
        List<ExpeditionRelicId> relics = GetUnownedRelics();
        Shuffle(relics);
        _rewardRelicChoices.AddRange(relics.Take(3));
        if (_rewardRelicChoices.Count == 0)
        {
            _starCoins += 60;
            Phase = ExpeditionPhase.ConstellationMap;
        }
    }

    private void GrantRelic(ExpeditionRelicId relic)
    {
        if (!_relics.Add(relic))
        {
            return;
        }

        if (relic == ExpeditionRelicId.WorldTreeSeed)
        {
            foreach (Unit h in _party)
            {
                h.MaxHp += 8;
                if (h.Alive)
                {
                    h.Hp += 8;
                }
            }
        }
    }

    private List<ExpeditionRelicId> GetUnownedRelics() =>
        Enum.GetValues<ExpeditionRelicId>().Where(r => !_relics.Contains(r)).ToList();

    private int GetEffectiveMoveRange(Unit hero)
    {
        int move = hero.MoveRange + (HasRelic(ExpeditionRelicId.RiftCompass) ? 1 : 0);
        if (hero.FrostStacks > 0)
        {
            move = Math.Max(1, move - 1);
        }
        return move;
    }

    private bool IsTileWalkable(int x, int y)
    {
        TileKind tile = _tiles[x, y];
        return tile != TileKind.Stone && tile != TileKind.Chasm && tile != TileKind.Water;
    }

    private Unit? GetAliveUnitAt(int x, int y) =>
        _party.FirstOrDefault(h => h.Alive && h.X == x && h.Y == y)
        ?? _enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);

    private Unit? GetAliveHeroAt(int x, int y) =>
        _party.FirstOrDefault(h => h.Alive && h.X == x && h.Y == y);

    private Unit? GetAliveEnemyAt(int x, int y) =>
        _enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);

    private static List<TileCoord> GetTilesInRadius(int cx, int cy, int radius)
    {
        var list = new List<TileCoord>();
        for (int y = 0; y < BoardSize; y++)
        {
            for (int x = 0; x < BoardSize; x++)
            {
                if (Manhattan(cx, cy, x, y) <= radius)
                {
                    list.Add(new TileCoord(x, y));
                }
            }
        }
        return list;
    }

    private void RecordReaction(
        List<ReactionEvent> turnReactions,
        ReactionKind kind,
        int x,
        int y,
        int? unitId,
        int damage,
        string detail)
    {
        var ev = new ReactionEvent(kind, x, y, unitId, damage, detail);
        turnReactions.Add(ev);
        _battleReactionLog.Add(ev);
        _score += 25;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace SrTerraria.Common.UI;

/// <summary>
/// Bespoke self-drawn SpriteBatch 2.5D UI canvas for the Shattered Astrolabe v1.0.0.
/// Renders Celestial-Atlas gilded obsidian frames, isometric/elevated pixel-art board tiles
/// from SrTerraria/Assets/AstralSheet, hero/enemy sprites, HP/Shield/Ult bars, hover previews,
/// 10-node Shattered Realms Tree Constellation, 8 Par-scored Alchemy Trials, and Codex/Ecosystem Hub.
/// </summary>
public sealed class AstrolabeCanvasElement : UIElement
{
    private enum AstrolabeMode
    {
        Expedition = 0,
        AlchemyTrials = 1,
        CodexAndLinks = 2,
    }

    private readonly record struct HitBox(Rectangle Bounds, Action OnClick);

    // Celestial-Atlas color palette.
    private static readonly Color BgObsidianDeep = new(13, 16, 30, 246);
    private static readonly Color BgObsidianPanel = new(22, 26, 46, 240);
    private static readonly Color BgObsidianCard = new(28, 34, 58, 245);
    private static readonly Color BgHover = new(44, 54, 88, 245);
    private static readonly Color GoldBorder = new(214, 172, 74);
    private static readonly Color GoldBright = new(250, 224, 132);
    private static readonly Color GoldDim = new(126, 94, 38);
    private static readonly Color CyanAccent = new(118, 224, 250);
    private static readonly Color CrimsonAccent = new(236, 86, 78);
    private static readonly Color EmeraldAccent = new(106, 218, 108);
    private static readonly Color TextPrimary = new(244, 240, 228);
    private static readonly Color TextMuted = new(176, 184, 206);

    private readonly ExpeditionEngine _expedition = new(seed: 202601);
    private readonly AstrolabeBoard _trials = AstrolabeBoard.CreatePuzzle(0);
    private readonly List<HitBox> _hitboxes = new();

    private AstrolabeMode _mode = AstrolabeMode.Expedition;
    private int _runSeed = 202601;

    // Mode 1 interaction state.
    private int _selectedHandIndex = -1;
    private bool _moveMode;
    private bool _ultMode;
    private Direction _expeditionDir = Direction.East;

    // Mode 2 interaction state.
    private RuneKind _selectedRune = RuneKind.Flame;
    private Direction _trialDir = Direction.East;

    // Mode 3 interaction state.
    private string? _pendingUrl;

    private string _toastMessage = string.Empty;
    private TerrariaBiomeKind _liveBiome = TerrariaBiomeKind.Forest;

    public void SyncLiveBiome()
    {
        if (Main.dedServ || Main.gameMenu || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers || Main.LocalPlayer is not { active: true } player)
        {
            return;
        }

        _liveBiome = player.GetModPlayer<SrPlayer>().CurrentBiome;
        _expedition.SetBiome(_liveBiome);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (!Main.dedServ && !Main.gameMenu && Main.myPlayer >= 0 && Main.myPlayer < Main.maxPlayers && Main.LocalPlayer is { active: true } player)
        {
            SyncLiveBiome();
            if (ContainsPoint(Main.MouseScreen))
            {
                player.mouseInterface = true;
            }
        }
    }

    public override void LeftClick(UIMouseEvent evt)
    {
        base.LeftClick(evt);
        if (Main.dedServ)
        {
            return;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        // Iterate in reverse so top-most overlays intercept clicks first.
        for (int i = _hitboxes.Count - 1; i >= 0; i--)
        {
            if (_hitboxes[i].Bounds.Contains(mouse))
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                _hitboxes[i].OnClick();
                return;
            }
        }
    }

    public override void RightClick(UIMouseEvent evt)
    {
        base.RightClick(evt);
        if (Main.dedServ)
        {
            return;
        }

        // Right-click cancels card/ult selection or cycles Rift direction conveniently.
        if (_mode == AstrolabeMode.Expedition)
        {
            if (_selectedHandIndex >= 0 || _ultMode || _moveMode)
            {
                _selectedHandIndex = -1;
                _ultMode = false;
                _moveMode = false;
            }
            else
            {
                _expeditionDir = (Direction)(((int)_expeditionDir + 1) % 4);
            }
        }
        else if (_mode == AstrolabeMode.AlchemyTrials)
        {
            _trialDir = (Direction)(((int)_trialDir + 1) % 4);
        }
    }

    protected override void DrawSelf(SpriteBatch sb)
    {
        if (Main.dedServ)
        {
            return;
        }

        _hitboxes.Clear();
        Rectangle root = GetDimensions().ToRectangle();
        Point mouse = Main.MouseScreen.ToPoint();

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Asset<Texture2D> atlasAsset = ModContent.Request<Texture2D>("SrTerraria/Assets/AstralSheet");
        Texture2D? atlas = atlasAsset.State == AssetState.Loaded ? atlasAsset.Value : null;

        // 1. Gilded Obsidian Outer Frame + 4 Atlas Filigree Corners.
        DrawGildedPanel(sb, pixel, root, BgObsidianDeep, GoldBorder, 2);
        if (atlas != null)
        {
            sb.Draw(atlas, new Rectangle(root.X + 2, root.Y + 2, 28, 28), CellRect(10, 0), Color.White);
            sb.Draw(atlas, new Rectangle(root.Right - 30, root.Y + 2, 28, 28), CellRect(11, 0), Color.White);
            sb.Draw(atlas, new Rectangle(root.X + 2, root.Bottom - 30, 28, 28), CellRect(12, 0), Color.White);
            sb.Draw(atlas, new Rectangle(root.Right - 30, root.Bottom - 30, 28, 28), CellRect(13, 0), Color.White);
        }

        // 2. Celestial Top Header Bar.
        DrawHeaderBar(sb, pixel, font, atlas, root, mouse);

        // 3. Active Mode Content Viewport.
        var body = new Rectangle(root.X + 14, root.Y + 62, root.Width - 28, root.Height - 98);
        switch (_mode)
        {
            case AstrolabeMode.Expedition:
                DrawExpeditionMode(sb, pixel, font, atlas, body, mouse);
                break;
            case AstrolabeMode.AlchemyTrials:
                DrawAlchemyTrialsMode(sb, pixel, font, atlas, body, mouse);
                break;
            case AstrolabeMode.CodexAndLinks:
                DrawCodexAndLinksMode(sb, pixel, font, atlas, body, mouse);
                break;
        }

        // 4. Bottom Status / Toast Ribbon.
        var footer = new Rectangle(root.X + 14, root.Bottom - 30, root.Width - 28, 22);
        sb.Draw(pixel, footer, new Color(18, 22, 38, 230));
        DrawBorder(sb, pixel, footer, GoldDim, 1);
        string statusLine = string.IsNullOrWhiteSpace(_toastMessage)
            ? T("Mods.SrTerraria.UI.FooterHint")
            : _toastMessage;
        DrawLabel(sb, font, statusLine, footer.X + 8, footer.Y + 3, GoldBright, 0.72f, footer.Width - 16);
    }

    private void DrawHeaderBar(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle root,
        Point mouse)
    {
        var headerRect = new Rectangle(root.X + 14, root.Y + 12, root.Width - 28, 44);
        sb.Draw(pixel, headerRect, BgObsidianPanel);
        DrawBorder(sb, pixel, headerRect, GoldDim, 1);

        if (atlas != null)
        {
            sb.Draw(atlas, new Rectangle(headerRect.X + 6, headerRect.Y + 6, 32, 32), new Rectangle(384, 160, 64, 64), Color.White);
        }
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.Title"), headerRect.X + 44, headerRect.Y + 12, GoldBright, 0.92f, 140);

        // 3 Mode Tabs.
        (AstrolabeMode Mode, string Key, int Width)[] tabs =
        {
            (AstrolabeMode.Expedition, "Mods.SrTerraria.UI.TabExpedition", 190),
            (AstrolabeMode.AlchemyTrials, "Mods.SrTerraria.UI.TabTrials", 190),
            (AstrolabeMode.CodexAndLinks, "Mods.SrTerraria.UI.TabCodex", 180),
        };

        int tx = headerRect.X + 190;
        foreach (var tab in tabs)
        {
            var r = new Rectangle(tx, headerRect.Y + 6, tab.Width, 32);
            bool active = _mode == tab.Mode;
            bool hover = r.Contains(mouse);
            DrawButton(sb, pixel, font, r, T(tab.Key), active, hover, () =>
            {
                _mode = tab.Mode;
                _pendingUrl = null;
                _selectedHandIndex = -1;
                _moveMode = false;
                _ultMode = false;
            }, 0.74f);
            tx += tab.Width + 6;
        }

        // Live Terraria Biome Resonance Pill.
        var biomeRect = new Rectangle(headerRect.Right - 178, headerRect.Y + 6, 134, 32);
        DrawGildedPanel(sb, pixel, biomeRect, new Color(26, 36, 62, 240), CyanAccent, 1);
        if (atlas != null)
        {
            sb.Draw(atlas, new Rectangle(biomeRect.X + 4, biomeRect.Y + 4, 24, 24), CellRect(5 + (int)_liveBiome, 3), Color.White);
        }
        DrawLabel(sb, font, GetBiomeName(_liveBiome), biomeRect.X + 32, biomeRect.Y + 8, CyanAccent, 0.72f, biomeRect.Width - 38);

        // Close Button.
        var closeRect = new Rectangle(headerRect.Right - 38, headerRect.Y + 6, 32, 32);
        DrawButton(sb, pixel, font, closeRect, "X", false, closeRect.Contains(mouse), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            AstrolabeUISystem.HideUI();
        }, 0.8f, CrimsonAccent);
    }

    // ==================== MODE 1: EXPEDITION 1.0 ====================

    private void DrawExpeditionMode(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        switch (_expedition.Phase)
        {
            case ExpeditionPhase.HeroDraft:
                DrawHeroDraftView(sb, pixel, font, atlas, body, mouse);
                break;
            case ExpeditionPhase.ConstellationMap:
                DrawConstellationMapView(sb, pixel, font, atlas, body, mouse);
                break;
            case ExpeditionPhase.Battle:
                DrawExpeditionBattleView(sb, pixel, font, atlas, body, mouse);
                break;
            default:
                DrawExpeditionModalView(sb, pixel, font, atlas, body, mouse);
                break;
        }
    }

    private void DrawHeroDraftView(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        DrawGildedPanel(sb, pixel, body, BgObsidianPanel, GoldDim, 1);
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.DraftHeader"), body.X + 18, body.Y + 14, GoldBright, 0.96f, body.Width - 36);
        DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.BiomeResonanceLabel")}: {GetBiomeName(_liveBiome)} — {GetBiomeDesc(_liveBiome)}",
            body.X + 18, body.Y + 42, CyanAccent, 0.74f, body.Width - 36);

        IReadOnlyList<HeroId> selected = _expedition.GetDraftSelection();
        int cardW = 172;
        int cardH = 310;
        int gap = 14;
        int startX = body.X + (body.Width - (5 * cardW + 4 * gap)) / 2;
        int startY = body.Y + 76;

        for (int i = 0; i < ExpeditionCatalog.Heroes.Count; i++)
        {
            HeroDefinition h = ExpeditionCatalog.Heroes[i];
            var card = new Rectangle(startX + i * (cardW + gap), startY, cardW, cardH);
            bool isPicked = selected.Contains(h.Id);
            bool hover = card.Contains(mouse);
            Color border = isPicked ? GoldBright : (hover ? CyanAccent : GoldDim);
            DrawGildedPanel(sb, pixel, card, isPicked ? new Color(36, 46, 78, 250) : BgObsidianCard, border, isPicked ? 2 : 1);

            if (atlas != null)
            {
                // 48x48 Hero Portrait scaled cleanly to 96x96.
                sb.Draw(atlas, new Rectangle(card.X + (cardW - 96) / 2, card.Y + 14, 96, 96), new Rectangle(i * 48, 160, 48, 48), Color.White);
                // Element rune emblem.
                sb.Draw(atlas, new Rectangle(card.Right - 34, card.Y + 12, 24, 24), CellRect((int)h.Element, 3), Color.White);
            }

            DrawLabel(sb, font, GetHeroName(h.Id), card.X + 12, card.Y + 120, GoldBright, 0.9f, cardW - 24);
            DrawLabel(sb, font, $"HP {h.MaxHp}  ATK {h.BaseAttack}  MV {h.MoveRange}", card.X + 12, card.Y + 146, TextPrimary, 0.72f, cardW - 24);
            DrawLabel(sb, font, GetHeroRole(h.Id), card.X + 12, card.Y + 172, CyanAccent, 0.68f, cardW - 24);
            DrawLabel(sb, font, GetHeroUltName(h.Id), card.X + 12, card.Y + 198, GoldBright, 0.68f, cardW - 24);
            if (h.StartsWithPhoenixRebirth)
            {
                DrawLabel(sb, font, T("Mods.SrTerraria.UI.PhoenixBadge"), card.X + 12, card.Y + 224, CrimsonAccent, 0.68f, cardW - 24);
            }

            string pickLabel = isPicked ? T("Mods.SrTerraria.UI.DraftPicked") : T("Mods.SrTerraria.UI.DraftPick");
            var pickBar = new Rectangle(card.X + 12, card.Bottom - 36, cardW - 24, 26);
            DrawGildedPanel(sb, pixel, pickBar, isPicked ? new Color(68, 54, 22, 240) : BgObsidianDeep, border, 1);
            DrawLabel(sb, font, pickLabel, pickBar.X + 12, pickBar.Y + 5, isPicked ? GoldBright : TextMuted, 0.72f, pickBar.Width - 16);

            HeroId captured = h.Id;
            _hitboxes.Add(new HitBox(card, () =>
            {
                _expedition.ToggleDraftHero(captured);
                _toastMessage = $"{GetHeroName(captured)} ({_expedition.GetDraftSelection().Count}/3)";
            }));
        }

        // Launch Constellation Button.
        var launchBtn = new Rectangle(body.X + body.Width / 2 - 140, body.Bottom - 62, 280, 44);
        bool canLaunch = selected.Count == ExpeditionCatalog.PartySize;
        DrawButton(sb, pixel, font, launchBtn, $"{T("Mods.SrTerraria.UI.LaunchExpedition")} ({selected.Count}/3)",
            canLaunch, launchBtn.Contains(mouse), () =>
            {
                if (_expedition.ConfirmHeroDraft())
                {
                    _toastMessage = T("Mods.SrTerraria.UI.ConstellationReady");
                }
            }, 0.84f, canLaunch ? GoldBright : TextMuted);
    }

    private void DrawConstellationMapView(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        DrawGildedPanel(sb, pixel, body, BgObsidianPanel, GoldDim, 1);

        // Top Party & Relics Status Strip.
        var hud = new Rectangle(body.X + 12, body.Y + 10, body.Width - 24, 48);
        DrawGildedPanel(sb, pixel, hud, BgObsidianDeep, GoldDim, 1);
        int hx = hud.X + 12;
        foreach (UnitSnapshot hero in _expedition.GetPartySnapshots())
        {
            if (atlas != null && hero.HeroId.HasValue)
            {
                sb.Draw(atlas, new Rectangle(hx, hud.Y + 8, 32, 32), CellRect((int)hero.HeroId.Value, 1), Color.White);
            }
            DrawLabel(sb, font, $"{GetHeroName(hero.HeroId!.Value)} {hero.Hp}/{hero.MaxHp}", hx + 36, hud.Y + 15, hero.Alive ? TextPrimary : CrimsonAccent, 0.72f);
            hx += 172;
        }
        DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.CoinsLabel")}: {_expedition.StarCoins}  |  {T("Mods.SrTerraria.UI.RelicsLabel")}: {_expedition.GetRelics().Count}",
            hud.Right - 270, hud.Y + 15, GoldBright, 0.75f);

        // Starfield Constellation Canvas (10 branching nodes).
        var mapRect = new Rectangle(body.X + 12, body.Y + 68, body.Width - 24, body.Height - 122);
        sb.Draw(pixel, mapRect, new Color(10, 13, 28, 250));
        DrawBorder(sb, pixel, mapRect, GoldDim, 1);

        Vector2 GetNodePos(ConstellationNode node)
        {
            float x = mapRect.X + 95f + node.Tier * ((mapRect.Width - 190f) / 4f);
            float y = mapRect.Y + 75f + node.Lane * ((mapRect.Height - 150f) / 2f);
            return new Vector2(x, y);
        }

        IReadOnlyList<int> reachable = _expedition.GetReachableNodeIds();
        IReadOnlyCollection<int> visited = _expedition.GetVisitedNodeIds();

        // Draw golden constellation star-lines first.
        foreach (ConstellationNode node in ExpeditionCatalog.Constellation)
        {
            Vector2 p0 = GetNodePos(node);
            foreach (int nextId in node.NextNodes)
            {
                Vector2 p1 = GetNodePos(ExpeditionCatalog.GetNode(nextId));
                bool highlighted = node.NodeId == _expedition.CurrentNodeId && reachable.Contains(nextId);
                DrawPixelLine(sb, pixel, p0, p1, highlighted ? GoldBright : new Color(92, 114, 168, 170), highlighted ? 3 : 2);
            }
        }

        // Draw all 10 constellation node medallions.
        foreach (ConstellationNode node in ExpeditionCatalog.Constellation)
        {
            Vector2 pos = GetNodePos(node);
            int size = node.Type == ConstellationNodeType.Boss ? 60 : 48;
            var nodeRect = new Rectangle((int)pos.X - size / 2, (int)pos.Y - size / 2, size, size);
            bool isReachable = reachable.Contains(node.NodeId);
            bool isVisited = visited.Contains(node.NodeId);
            bool hover = nodeRect.Contains(mouse);

            if (isReachable)
            {
                var halo = new Rectangle(nodeRect.X - 5, nodeRect.Y - 5, nodeRect.Width + 10, nodeRect.Height + 10);
                sb.Draw(pixel, halo, hover ? new Color(250, 224, 132, 120) : new Color(118, 224, 250, 75));
                DrawBorder(sb, pixel, halo, hover ? GoldBright : CyanAccent, 2);
            }

            if (atlas != null)
            {
                Color tint = isVisited ? new Color(130, 140, 165) : Color.White;
                sb.Draw(atlas, nodeRect, GetNodeAtlasRect(node.Type), tint);
            }
            else
            {
                DrawGildedPanel(sb, pixel, nodeRect, BgObsidianCard, GoldBorder, 1);
            }

            DrawLabel(sb, font, GetNodeTypeName(node.Type), nodeRect.X - 8, nodeRect.Bottom + 4,
                isReachable ? GoldBright : (isVisited ? TextMuted : TextPrimary), 0.68f);

            if (isReachable)
            {
                int targetNodeId = node.NodeId;
                _hitboxes.Add(new HitBox(nodeRect, () =>
                {
                    if (_expedition.SelectConstellationNode(targetNodeId))
                    {
                        _selectedHandIndex = -1;
                        _moveMode = false;
                        _ultMode = false;
                        _toastMessage = GetNodeTypeName(ExpeditionCatalog.GetNode(targetNodeId).Type);
                    }
                }));
            }
        }

        // Bottom New Run Button.
        var restartBtn = new Rectangle(body.X + 12, body.Bottom - 44, 180, 32);
        DrawButton(sb, pixel, font, restartBtn, T("Mods.SrTerraria.UI.NewRunButton"), false, restartBtn.Contains(mouse), () =>
        {
            _runSeed++;
            _expedition.StartNewRun(_runSeed, _liveBiome);
            _toastMessage = T("Mods.SrTerraria.UI.DraftHeader");
        }, 0.72f);
    }

    private void DrawExpeditionBattleView(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        // Left: 6x6 Elevated 2.5D Pixel-Art Tactical Board (396x372).
        int tileSize = 62;
        int boardX = body.X + 8;
        int boardY = body.Y + 6;
        var boardFrame = new Rectangle(boardX - 6, boardY - 6, tileSize * 6 + 12, tileSize * 6 + 12);
        DrawGildedPanel(sb, pixel, boardFrame, new Color(12, 15, 28, 245), GoldBorder, 2);

        IReadOnlyList<UnitSnapshot> heroes = _expedition.GetPartySnapshots();
        IReadOnlyList<UnitSnapshot> enemies = _expedition.GetEnemySnapshots();
        UnitSnapshot? selectedHero = heroes.FirstOrDefault(h => h.UnitId == _expedition.SelectedHeroUnitId && h.Alive)
            ?? heroes.FirstOrDefault(h => h.Alive);

        HashSet<TileCoord> reachableMoveTiles = (_moveMode && selectedHero != null)
            ? _expedition.GetReachableTiles(selectedHero.UnitId).ToHashSet()
            : new HashSet<TileCoord>();

        int hoveredX = -1;
        int hoveredY = -1;

        for (int y = 0; y < ExpeditionEngine.BoardSize; y++)
        {
            for (int x = 0; x < ExpeditionEngine.BoardSize; x++)
            {
                var cellRect = new Rectangle(boardX + x * tileSize, boardY + y * tileSize, tileSize, tileSize);
                TileKind tile = _expedition.GetTile(x, y);
                bool hover = cellRect.Contains(mouse);
                if (hover)
                {
                    hoveredX = x;
                    hoveredY = y;
                }

                if (atlas != null)
                {
                    sb.Draw(atlas, cellRect, CellRect((int)tile, 0), Color.White);
                }
                else
                {
                    sb.Draw(pixel, cellRect, BgObsidianCard);
                }

                // BFS reachable movement overlay.
                if (reachableMoveTiles.Contains(new TileCoord(x, y)))
                {
                    if (atlas != null)
                    {
                        sb.Draw(atlas, cellRect, CellRect(12, 4), Color.White);
                    }
                    else
                    {
                        sb.Draw(pixel, cellRect, new Color(74, 196, 255, 90));
                    }
                }

                // Hover target reticle when casting card or ultimate.
                if (hover && (_selectedHandIndex >= 0 || _ultMode))
                {
                    if (atlas != null)
                    {
                        sb.Draw(atlas, cellRect, CellRect(13, 4), Color.White);
                    }
                    else
                    {
                        DrawBorder(sb, pixel, cellRect, CrimsonAccent, 2);
                    }
                }
                else if (hover)
                {
                    DrawBorder(sb, pixel, cellRect, GoldBright, 1);
                }

                // Render Hero or Enemy unit occupying this cell.
                UnitSnapshot? unit = heroes.FirstOrDefault(h => h.Alive && h.X == x && h.Y == y)
                    ?? enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);

                if (unit != null)
                {
                    int liftY = tile == TileKind.HighGround ? -6 : 0;
                    var spriteRect = new Rectangle(cellRect.X + 7, cellRect.Y + 4 + liftY, 48, 48);

                    if (unit.IsHero && selectedHero != null && unit.UnitId == selectedHero.UnitId && atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(cellRect.X + 4, cellRect.Y + 2 + liftY, 54, 54), CellRect(15, 4), Color.White);
                    }

                    if (atlas != null)
                    {
                        Rectangle src = unit.IsHero
                            ? CellRect((int)unit.HeroId!.Value, 1)
                            : CellRect(5 + (int)unit.EnemyArchetype!.Value, 1);
                        sb.Draw(atlas, spriteRect, src, Color.White);
                    }

                    // Crisp HP + Shield bar & Hero Ult bar.
                    DrawUnitBars(sb, pixel, font, atlas, cellRect, unit, liftY);
                }

                int cx = x;
                int cy = y;
                _hitboxes.Add(new HitBox(cellRect, () => OnExpeditionCellClicked(cx, cy)));
            }
        }

        // Right Tactical Command Column (x = boardFrame.Right + 12 .. body.Right).
        int rx = boardFrame.Right + 12;
        int rw = body.Right - rx;
        var rightPanel = new Rectangle(rx, boardY - 6, rw, tileSize * 6 + 12);
        DrawGildedPanel(sb, pixel, rightPanel, BgObsidianPanel, GoldDim, 1);

        // Energy, Turn, Score & Biome Bar.
        if (atlas != null)
        {
            sb.Draw(atlas, new Rectangle(rx + 10, rightPanel.Y + 8, 24, 24), CellRect(13, 3), Color.White);
        }
        DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.EnergyLabel")}: {_expedition.Energy}/{_expedition.MaxEnergy}  |  T{_expedition.TurnNumber}",
            rx + 38, rightPanel.Y + 11, CyanAccent, 0.78f, rw - 48);

        // Party Roster Quick Select + Ult Bars.
        int py = rightPanel.Y + 40;
        foreach (UnitSnapshot h in heroes)
        {
            var hRect = new Rectangle(rx + 10, py, rw - 20, 46);
            bool isSel = selectedHero != null && h.UnitId == selectedHero.UnitId;
            DrawGildedPanel(sb, pixel, hRect, isSel ? BgHover : BgObsidianCard, isSel ? GoldBright : GoldDim, isSel ? 2 : 1);
            if (atlas != null && h.HeroId.HasValue)
            {
                sb.Draw(atlas, new Rectangle(hRect.X + 4, hRect.Y + 6, 34, 34), CellRect((int)h.HeroId.Value, 1), h.Alive ? Color.White : Color.Gray);
            }
            DrawLabel(sb, font, $"{GetHeroName(h.HeroId!.Value)}  HP {h.Hp}/{h.MaxHp}  SHD {h.Shield}", hRect.X + 42, hRect.Y + 5, h.Alive ? TextPrimary : CrimsonAccent, 0.7f, hRect.Width - 48);
            DrawLabel(sb, font, $"ULT {h.UltCharge}%{(h.PhoenixRebirthReady ? " [PHOENIX]" : string.Empty)}", hRect.X + 42, hRect.Y + 24, h.UltCharge >= 100 ? GoldBright : CyanAccent, 0.68f, hRect.Width - 48);

            int heroId = h.UnitId;
            if (h.Alive)
            {
                _hitboxes.Add(new HitBox(hRect, () =>
                {
                    _expedition.SelectHero(heroId);
                    _selectedHandIndex = -1;
                    _ultMode = false;
                }));
            }
            py += 50;
        }

        // Action Buttons: Move (BFS), Hero Ultimate (100%), Rift Compass, End Turn.
        int btnY = py + 4;
        var moveBtn = new Rectangle(rx + 10, btnY, (rw - 26) / 2, 30);
        bool canMove = selectedHero != null && !selectedHero.HasMovedThisTurn && !selectedHero.Frozen && selectedHero.RootTurns <= 0;
        DrawButton(sb, pixel, font, moveBtn, T("Mods.SrTerraria.UI.MoveButton"), _moveMode, moveBtn.Contains(mouse), () =>
        {
            if (canMove)
            {
                _moveMode = !_moveMode;
                _selectedHandIndex = -1;
                _ultMode = false;
            }
        }, 0.72f, canMove ? CyanAccent : TextMuted);

        var ultBtn = new Rectangle(moveBtn.Right + 6, btnY, (rw - 26) / 2, 30);
        bool ultReady = selectedHero != null && selectedHero.UltCharge >= 100;
        DrawButton(sb, pixel, font, ultBtn, $"{T("Mods.SrTerraria.UI.UltButton")} ({selectedHero?.UltCharge ?? 0}%)", _ultMode, ultBtn.Contains(mouse), () =>
        {
            if (ultReady)
            {
                _ultMode = !_ultMode;
                _moveMode = false;
                _selectedHandIndex = -1;
            }
        }, 0.7f, ultReady ? GoldBright : TextMuted);

        // Rift Direction Compass Row.
        int dirY = btnY + 36;
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.DirectionHeader"), rx + 10, dirY + 4, TextMuted, 0.68f);
        for (int d = 0; d < 4; d++)
        {
            var dr = new Rectangle(rx + 140 + d * 36, dirY, 32, 28);
            Direction dir = (Direction)d;
            bool activeDir = _expeditionDir == dir;
            DrawGildedPanel(sb, pixel, dr, activeDir ? BgHover : BgObsidianDeep, activeDir ? GoldBright : GoldDim, 1);
            if (atlas != null)
            {
                sb.Draw(atlas, new Rectangle(dr.X + 4, dr.Y + 2, 24, 24), CellRect(8 + d, 4), Color.White);
            }
            _hitboxes.Add(new HitBox(dr, () => _expeditionDir = dir));
        }

        // Active Relics Row (icons from AstralSheet Row 2).
        int relY = dirY + 34;
        IReadOnlyList<ExpeditionRelicId> relics = _expedition.GetRelics();
        DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.RelicsLabel")} ({relics.Count})", rx + 10, relY, GoldBright, 0.68f);
        for (int i = 0; i < Math.Min(10, relics.Count); i++)
        {
            if (atlas != null)
            {
                sb.Draw(atlas, new Rectangle(rx + 10 + i * 28, relY + 18, 24, 24), CellRect((int)relics[i], 2), Color.White);
            }
        }

        // Hover Cell Tactical Readout.
        string hoverInfo = hoveredX >= 0
            ? FormatBattleHoverInfo(hoveredX, hoveredY, selectedHero)
            : $"{T("Mods.SrTerraria.UI.HighGroundHint")}";
        DrawLabel(sb, font, hoverInfo, rx + 10, rightPanel.Bottom - 62, TextMuted, 0.66f, rw - 24);

        // End Turn Button.
        var endTurnBtn = new Rectangle(rx + 10, rightPanel.Bottom - 36, rw - 20, 30);
        DrawButton(sb, pixel, font, endTurnBtn, T("Mods.SrTerraria.UI.EndTurnButton"), false, endTurnBtn.Contains(mouse), () =>
        {
            _selectedHandIndex = -1;
            _moveMode = false;
            _ultMode = false;
            ExpeditionActionResult res = _expedition.EndPlayerTurn();
            _toastMessage = res.Accepted ? T("Mods.SrTerraria.UI.NextTurnToast") : res.Reason;
        }, 0.76f, GoldBright);

        // Bottom Tactical Card Tray (y = boardFrame.Bottom + 8 .. body.Bottom).
        var trayRect = new Rectangle(body.X + 2, boardFrame.Bottom + 8, body.Width - 4, body.Bottom - (boardFrame.Bottom + 8));
        DrawGildedPanel(sb, pixel, trayRect, BgObsidianDeep, GoldDim, 1);

        IReadOnlyList<CardInstance> hand = _expedition.GetHand();
        int cardCount = hand.Count;
        if (cardCount > 0)
        {
            int cw = Math.Min(132, (trayRect.Width - 20 - (cardCount - 1) * 6) / cardCount);
            int ch = trayRect.Height - 12;
            int cx0 = trayRect.X + 10;
            for (int i = 0; i < cardCount; i++)
            {
                CardInstance inst = hand[i];
                CardDefinition def = ExpeditionCatalog.GetCard(inst.CardId);
                int cost = inst.Upgraded ? def.UpgradedEnergyCost : def.EnergyCost;
                int dmg = inst.Upgraded ? def.UpgradedDamage : def.BaseDamage;
                int shd = inst.Upgraded ? def.UpgradedShield : def.BaseShield;
                int heal = inst.Upgraded ? def.UpgradedHeal : def.BaseHeal;

                bool isSel = _selectedHandIndex == i;
                var cr = new Rectangle(cx0 + i * (cw + 6), trayRect.Y + (isSel ? 2 : 6), cw, ch);
                bool affordable = _expedition.Energy >= cost;
                Color border = isSel ? GoldBright : (inst.Upgraded ? CyanAccent : (affordable ? GoldBorder : GoldDim));
                DrawGildedPanel(sb, pixel, cr, isSel ? BgHover : BgObsidianCard, border, isSel ? 2 : 1);

                if (atlas != null)
                {
                    sb.Draw(atlas, new Rectangle(cr.X + 4, cr.Y + 4, 20, 20), CellRect((int)def.Element, 3), Color.White);
                }
                DrawLabel(sb, font, $"{cost}E", cr.Right - 26, cr.Y + 4, affordable ? CyanAccent : CrimsonAccent, 0.72f);
                string cardTitle = inst.Upgraded ? $"{GetCardName(inst.CardId)}+" : GetCardName(inst.CardId);
                DrawLabel(sb, font, cardTitle, cr.X + 6, cr.Y + 26, inst.Upgraded ? GoldBright : TextPrimary, 0.64f, cw - 12);

                string statLine = dmg > 0 ? $"DMG {dmg}" : (shd > 0 ? $"SHD {shd}" : (heal > 0 ? $"HEAL {heal}" : "TACTIC"));
                DrawLabel(sb, font, $"{statLine}  R{def.Range}", cr.X + 6, cr.Bottom - 22, TextMuted, 0.62f, cw - 12);

                int idx = i;
                _hitboxes.Add(new HitBox(cr, () =>
                {
                    if (_expedition.Energy < cost)
                    {
                        _toastMessage = T("Mods.SrTerraria.UI.NotEnoughEnergy");
                        return;
                    }
                    _selectedHandIndex = (_selectedHandIndex == idx) ? -1 : idx;
                    _moveMode = false;
                    _ultMode = false;
                }));
            }
        }
    }

    private void DrawExpeditionModalView(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        DrawGildedPanel(sb, pixel, body, BgObsidianPanel, GoldBorder, 2);

        if (_expedition.Phase == ExpeditionPhase.BattleReward || _expedition.Phase == ExpeditionPhase.RelicModal)
        {
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.RewardHeader"), body.X + 20, body.Y + 18, GoldBright, 1.0f, body.Width - 40);
            string coinBonus = _expedition.PendingRewardCoins > 0 ? $" (+{_expedition.PendingRewardCoins})" : string.Empty;
            DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.CoinsLabel")}: {_expedition.StarCoins}{coinBonus}",
                body.X + 20, body.Y + 48, CyanAccent, 0.78f, body.Width - 40);

            int y = body.Y + 86;
            if (_expedition.Phase == ExpeditionPhase.BattleReward && !_expedition.RewardCardClaimed)
            {
                IReadOnlyList<CardId> cards = _expedition.GetRewardCardChoices();
                for (int i = 0; i < cards.Count; i++)
                {
                    var r = new Rectangle(body.X + 24 + i * 290, y, 270, 96);
                    CardId cid = cards[i];
                    CardDefinition def = ExpeditionCatalog.GetCard(cid);
                    DrawGildedPanel(sb, pixel, r, BgObsidianCard, r.Contains(mouse) ? GoldBright : GoldBorder, 1);
                    if (atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(r.X + 10, r.Y + 10, 28, 28), CellRect((int)def.Element, 3), Color.White);
                    }
                    DrawLabel(sb, font, GetCardName(cid), r.X + 46, r.Y + 14, GoldBright, 0.8f, r.Width - 54);
                    DrawLabel(sb, font, $"{def.EnergyCost}E | DMG {def.BaseDamage} | SHD {def.BaseShield} | R{def.Range}", r.X + 12, r.Y + 52, TextPrimary, 0.7f, r.Width - 24);
                    int idx = i;
                    _hitboxes.Add(new HitBox(r, () => _expedition.ClaimBattleRewardCard(idx)));
                }
                y += 116;
            }

            if (!_expedition.RewardRelicClaimed && _expedition.GetRewardRelicChoices().Count > 0)
            {
                IReadOnlyList<ExpeditionRelicId> relics = _expedition.GetRewardRelicChoices();
                for (int i = 0; i < relics.Count; i++)
                {
                    var r = new Rectangle(body.X + 24 + i * 290, y, 270, 86);
                    ExpeditionRelicId rid = relics[i];
                    DrawGildedPanel(sb, pixel, r, BgObsidianCard, r.Contains(mouse) ? GoldBright : CyanAccent, 1);
                    if (atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(r.X + 10, r.Y + 14, 32, 32), CellRect((int)rid, 2), Color.White);
                    }
                    DrawLabel(sb, font, GetExpeditionRelicName(rid), r.X + 50, r.Y + 22, GoldBright, 0.78f, r.Width - 58);
                    int idx = i;
                    _hitboxes.Add(new HitBox(r, () => _expedition.ClaimBattleRewardRelic(idx)));
                }
            }

            var contBtn = new Rectangle(body.X + body.Width / 2 - 120, body.Bottom - 56, 240, 38);
            DrawButton(sb, pixel, font, contBtn, T("Mods.SrTerraria.UI.ContinueButton"), true, contBtn.Contains(mouse), () => _expedition.ContinueFromReward(), 0.82f, GoldBright);
        }
        else if (_expedition.Phase == ExpeditionPhase.EventModal)
        {
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.EventTitle"), body.X + 24, body.Y + 20, GoldBright, 1.0f, body.Width - 48);
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.EventDesc"), body.X + 24, body.Y + 56, TextPrimary, 0.78f, body.Width - 48);
            string[] keys = { "Mods.SrTerraria.UI.EventChoiceDew", "Mods.SrTerraria.UI.EventChoiceForge", "Mods.SrTerraria.UI.EventChoiceVault" };
            for (int i = 0; i < keys.Length; i++)
            {
                var r = new Rectangle(body.X + 40, body.Y + 110 + i * 68, body.Width - 80, 52);
                int idx = i;
                DrawButton(sb, pixel, font, r, T(keys[i]), false, r.Contains(mouse), () => _expedition.ResolveEventChoice(idx), 0.78f, GoldBright);
            }
        }
        else if (_expedition.Phase == ExpeditionPhase.ShopModal)
        {
            DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.ShopTitle")}  |  {T("Mods.SrTerraria.UI.CoinsLabel")}: {_expedition.StarCoins}",
                body.X + 24, body.Y + 18, GoldBright, 0.96f, body.Width - 48);

            IReadOnlyList<ShopOffer> offers = _expedition.GetShopOffers();
            for (int i = 0; i < offers.Count; i++)
            {
                ShopOffer o = offers[i];
                var r = new Rectangle(body.X + 24 + (i % 3) * 296, body.Y + 64 + (i / 3) * 92, 280, 78);
                string title = o.IsRelic && o.RelicId.HasValue
                    ? GetExpeditionRelicName(o.RelicId.Value)
                    : (o.CardId.HasValue ? GetCardName(o.CardId.Value) : "Offer");
                string label = o.Sold ? $"{title} [SOLD]" : $"{title} ({o.Price}c)";
                int idx = i;
                DrawButton(sb, pixel, font, r, label, false, !o.Sold && r.Contains(mouse), () => _expedition.BuyShopOffer(idx), 0.74f,
                    o.Sold ? TextMuted : GoldBright);
            }

            var healBtn = new Rectangle(body.X + 24, body.Y + 270, 260, 40);
            DrawButton(sb, pixel, font, healBtn, T("Mods.SrTerraria.UI.ShopHealButton"), false, !_expedition.ShopHealUsed && healBtn.Contains(mouse),
                () => _expedition.BuyShopHeal(), 0.76f, _expedition.ShopHealUsed ? TextMuted : EmeraldAccent);

            var upgBtn = new Rectangle(body.X + 304, body.Y + 270, 280, 40);
            int firstUpgradable = _expedition.GetMasterDeck().ToList().FindIndex(c => !c.Upgraded);
            DrawButton(sb, pixel, font, upgBtn, T("Mods.SrTerraria.UI.ShopUpgradeButton"), false, !_expedition.ShopUpgradeUsed && firstUpgradable >= 0 && upgBtn.Contains(mouse),
                () => { if (firstUpgradable >= 0) _expedition.BuyShopUpgrade(firstUpgradable); }, 0.76f, CyanAccent);

            var leaveBtn = new Rectangle(body.X + body.Width / 2 - 120, body.Bottom - 56, 240, 38);
            DrawButton(sb, pixel, font, leaveBtn, T("Mods.SrTerraria.UI.ContinueButton"), true, leaveBtn.Contains(mouse), () => _expedition.ContinueFromReward(), 0.82f, GoldBright);
        }
        else if (_expedition.Phase == ExpeditionPhase.RestModal)
        {
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.RestTitle"), body.X + 24, body.Y + 24, GoldBright, 1.0f, body.Width - 48);
            var healBtn = new Rectangle(body.X + 60, body.Y + 110, 360, 74);
            DrawButton(sb, pixel, font, healBtn, T("Mods.SrTerraria.UI.RestHealButton"), false, healBtn.Contains(mouse),
                () => _expedition.RestHealParty(), 0.82f, EmeraldAccent);

            int firstUpgradable = _expedition.GetMasterDeck().ToList().FindIndex(c => !c.Upgraded);
            var forgeBtn = new Rectangle(body.X + 460, body.Y + 110, 360, 74);
            DrawButton(sb, pixel, font, forgeBtn, T("Mods.SrTerraria.UI.RestUpgradeButton"), false, firstUpgradable >= 0 && forgeBtn.Contains(mouse),
                () => { if (firstUpgradable >= 0) _expedition.RestUpgradeCard(firstUpgradable); }, 0.82f, CyanAccent);
        }
        else
        {
            bool won = _expedition.Phase == ExpeditionPhase.Victory;
            DrawLabel(sb, font, won ? T("Mods.SrTerraria.UI.VictoryTitle") : T("Mods.SrTerraria.UI.DefeatTitle"),
                body.X + 24, body.Y + 40, won ? GoldBright : CrimsonAccent, 1.1f, body.Width - 48);
            DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.ScoreLabel")}: {_expedition.Score}  |  {T("Mods.SrTerraria.UI.RelicsLabel")}: {_expedition.GetRelics().Count}",
                body.X + 24, body.Y + 96, TextPrimary, 0.85f, body.Width - 48);

            var retryBtn = new Rectangle(body.X + body.Width / 2 - 130, body.Y + 180, 260, 44);
            DrawButton(sb, pixel, font, retryBtn, T("Mods.SrTerraria.UI.NewRunButton"), true, retryBtn.Contains(mouse), () =>
            {
                _runSeed++;
                _expedition.StartNewRun(_runSeed, _liveBiome);
            }, 0.84f, GoldBright);
        }
    }

    private void OnExpeditionCellClicked(int x, int y)
    {
        UnitSnapshot? selectedHero = _expedition.GetPartySnapshots().FirstOrDefault(h => h.UnitId == _expedition.SelectedHeroUnitId && h.Alive)
            ?? _expedition.GetPartySnapshots().FirstOrDefault(h => h.Alive);

        if (selectedHero is null)
        {
            return;
        }

        // Clicking another alive hero switches active selection when not targeting a card/ult.
        UnitSnapshot? clickedHero = _expedition.GetPartySnapshots().FirstOrDefault(h => h.Alive && h.X == x && h.Y == y);
        if (clickedHero != null && _selectedHandIndex < 0 && !_ultMode && !_moveMode)
        {
            _expedition.SelectHero(clickedHero.UnitId);
            _toastMessage = GetHeroName(clickedHero.HeroId!.Value);
            return;
        }

        if (_moveMode)
        {
            ExpeditionActionResult res = _expedition.MoveHero(selectedHero.UnitId, x, y);
            _toastMessage = res.Accepted ? T("Mods.SrTerraria.UI.MovedToast") : res.Reason;
            _moveMode = false;
            return;
        }

        if (_ultMode)
        {
            ExpeditionActionResult res = _expedition.CastUltimate(selectedHero.UnitId, x, y, _expeditionDir);
            _toastMessage = res.Accepted ? GetHeroUltName(selectedHero.HeroId!.Value) : res.Reason;
            _ultMode = false;
            return;
        }

        if (_selectedHandIndex >= 0)
        {
            ExpeditionActionResult res = _expedition.PlayCard(_selectedHandIndex, selectedHero.UnitId, x, y, _expeditionDir);
            _toastMessage = res.Accepted
                ? (res.Reactions.Count > 0 ? string.Join(", ", res.Reactions.Select(r => r.Kind.ToString()).Distinct()) : T("Mods.SrTerraria.UI.CardPlayedToast"))
                : res.Reason;
            if (res.Accepted)
            {
                _selectedHandIndex = -1;
            }
        }
    }

    // ==================== MODE 2: ALCHEMY TRIALS (8 STAGES, 24/24 STARS) ====================

    private void DrawAlchemyTrialsMode(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        int tileSize = 68;
        int boardX = body.X + 12;
        int boardY = body.Y + 12;
        var boardFrame = new Rectangle(boardX - 6, boardY - 6, tileSize * 6 + 12, tileSize * 6 + 12);
        DrawGildedPanel(sb, pixel, boardFrame, new Color(12, 15, 28, 245), GoldBorder, 2);

        IReadOnlyList<EnemySnapshot> enemies = _trials.GetEnemies();
        for (int y = 0; y < AstrolabeBoard.BoardSize; y++)
        {
            for (int x = 0; x < AstrolabeBoard.BoardSize; x++)
            {
                var cellRect = new Rectangle(boardX + x * tileSize, boardY + y * tileSize, tileSize, tileSize);
                TileKind tile = _trials.GetTile(x, y);
                bool hover = cellRect.Contains(mouse);

                if (atlas != null)
                {
                    sb.Draw(atlas, cellRect, CellRect((int)tile, 0), Color.White);
                }
                else
                {
                    sb.Draw(pixel, cellRect, BgObsidianCard);
                }

                if (hover)
                {
                    if (atlas != null)
                    {
                        sb.Draw(atlas, cellRect, CellRect(13, 4), Color.White);
                    }
                    DrawBorder(sb, pixel, cellRect, GoldBright, 2);
                }

                EnemySnapshot? enemy = enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);
                if (enemy != null)
                {
                    int lift = tile == TileKind.HighGround ? -6 : 0;
                    if (atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(cellRect.X + 10, cellRect.Y + 4 + lift, 48, 48), CellRect(9, 1), Color.White);
                    }

                    // Enemy HP bar & chill/burn/snare tag.
                    var hpBg = new Rectangle(cellRect.X + 6, cellRect.Bottom - 16, cellRect.Width - 12, 10);
                    sb.Draw(pixel, hpBg, new Color(14, 12, 22, 220));
                    int fillW = (int)((hpBg.Width - 2) * (enemy.Hp / (float)Math.Max(1, enemy.MaxHp)));
                    sb.Draw(pixel, new Rectangle(hpBg.X + 1, hpBg.Y + 1, fillW, hpBg.Height - 2), CrimsonAccent);
                    DrawLabel(sb, font, $"{enemy.Hp}", cellRect.X + 8, cellRect.Y + 4, GoldBright, 0.72f);

                    if (enemy.ChillStacks > 0 && atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(cellRect.Right - 20, cellRect.Y + 4, 16, 16), CellRect(1, 4), Color.White);
                    }
                    else if (enemy.Snared && atlas != null)
                    {
                        sb.Draw(atlas, new Rectangle(cellRect.Right - 20, cellRect.Y + 4, 16, 16), CellRect(4, 4), Color.White);
                    }
                }

                int cx = x;
                int cy = y;
                _hitboxes.Add(new HitBox(cellRect, () =>
                {
                    CastResult res = _trials.CastRune(_selectedRune, cx, cy, _trialDir);
                    if (!res.Accepted)
                    {
                        _toastMessage = res.Reason;
                    }
                    else if (res.Solved)
                    {
                        _toastMessage = $"{T("Mods.SrTerraria.UI.StateSolved")} {res.StarsEarned}/3*";
                    }
                    else if (res.Reactions.Count > 0)
                    {
                        _toastMessage = string.Join(", ", res.Reactions.Select(r => r.Kind.ToString()).Distinct());
                    }
                }));
            }
        }

        // Right Panel: 8 Trials Selector + 24 Stars Counter + 5 Runes + Compass + Undo/Reset.
        int rx = boardFrame.Right + 14;
        int rw = body.Right - rx - 4;
        var panel = new Rectangle(rx, boardY - 6, rw, body.Height - 12);
        DrawGildedPanel(sb, pixel, panel, BgObsidianPanel, GoldDim, 1);

        DrawLabel(sb, font, $"{T("Mods.SrTerraria.UI.TrialsHeader")}  ({_trials.GetTotalBestStars()}/{AstrolabeBoard.MaxTotalStars}*)",
            rx + 12, panel.Y + 10, GoldBright, 0.86f, rw - 24);

        // 8 Trial Buttons (2 rows x 4 cols) with star pips.
        int tBtnW = (rw - 24 - 18) / 4;
        for (int i = 0; i < AstrolabeBoard.PuzzleCount; i++)
        {
            var r = new Rectangle(rx + 12 + (i % 4) * (tBtnW + 6), panel.Y + 38 + (i / 4) * 44, tBtnW, 38);
            bool active = _trials.CurrentPuzzleIndex == i;
            int stars = _trials.GetTrialBestStars(i);
            DrawGildedPanel(sb, pixel, r, active ? BgHover : BgObsidianCard, active ? GoldBright : GoldDim, active ? 2 : 1);
            DrawLabel(sb, font, $"T{i + 1}", r.X + 8, r.Y + 4, active ? GoldBright : TextPrimary, 0.72f);

            if (atlas != null)
            {
                for (int s = 0; s < 3; s++)
                {
                    sb.Draw(atlas, new Rectangle(r.X + 8 + s * 14, r.Y + 21, 13, 13), CellRect(s < stars ? 11 : 12, 3), Color.White);
                }
            }

            int idx = i;
            _hitboxes.Add(new HitBox(r, () =>
            {
                _trials.LoadPuzzle(idx);
                _toastMessage = GetTrialHint(idx);
            }));
        }

        // Current Trial Info + Par / Moves Gauge.
        PuzzleDefinition cur = AstrolabeBoard.GetPuzzleDefinition(Math.Max(0, _trials.CurrentPuzzleIndex));
        int infoY = panel.Y + 132;
        DrawLabel(sb, font, $"T{cur.Index + 1}: {GetTrialTitle(cur.Index)}  |  Par {cur.ParMoves}  |  {T("Mods.SrTerraria.UI.MovesLabel")}: {_trials.GetMovesRemaining()}",
            rx + 12, infoY, CyanAccent, 0.74f, rw - 24);
        DrawLabel(sb, font, GetTrialHint(cur.Index), rx + 12, infoY + 22, TextMuted, 0.64f, rw - 24);

        // 5 Elemental Rune Buttons with AstralSheet Row 3 icons.
        int runeY = infoY + 58;
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.RunesHeader"), rx + 12, runeY, GoldBright, 0.74f, rw - 24);
        RuneKind[] runes = { RuneKind.Flame, RuneKind.Frost, RuneKind.Wall, RuneKind.Vine, RuneKind.Rift };
        int runeW = (rw - 24 - 16) / 3;
        for (int i = 0; i < runes.Length; i++)
        {
            RuneKind rk = runes[i];
            var rr = new Rectangle(rx + 12 + (i % 3) * (runeW + 8), runeY + 24 + (i / 3) * 38, runeW, 32);
            bool active = _selectedRune == rk;
            DrawGildedPanel(sb, pixel, rr, active ? BgHover : BgObsidianCard, active ? GoldBright : GoldDim, active ? 2 : 1);
            if (atlas != null)
            {
                sb.Draw(atlas, new Rectangle(rr.X + 4, rr.Y + 4, 24, 24), CellRect((int)rk, 3), Color.White);
            }
            DrawLabel(sb, font, GetRuneLabel(rk), rr.X + 32, rr.Y + 7, active ? GoldBright : TextPrimary, 0.72f, runeW - 36);
            _hitboxes.Add(new HitBox(rr, () => _selectedRune = rk));
        }

        // 4-Way Rift Direction Compass.
        int dirY = runeY + 106;
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.DirectionHeader"), rx + 12, dirY + 4, TextMuted, 0.72f, 140);
        for (int d = 0; d < 4; d++)
        {
            var dr = new Rectangle(rx + 160 + d * 40, dirY, 34, 30);
            Direction dir = (Direction)d;
            bool active = _trialDir == dir;
            DrawGildedPanel(sb, pixel, dr, active ? BgHover : BgObsidianDeep, active ? GoldBright : GoldDim, active ? 2 : 1);
            if (atlas != null)
            {
                sb.Draw(atlas, new Rectangle(dr.X + 5, dr.Y + 3, 24, 24), CellRect(8 + d, 4), Color.White);
            }
            _hitboxes.Add(new HitBox(dr, () => _trialDir = dir));
        }

        // Undo & Reset Buttons.
        int ctrlY = panel.Bottom - 46;
        var undoBtn = new Rectangle(rx + 12, ctrlY, (rw - 30) / 2, 34);
        DrawButton(sb, pixel, font, undoBtn, $"{T("Mods.SrTerraria.UI.UndoButton")} ({_trials.UndoDepth})", false, _trials.CanUndo && undoBtn.Contains(mouse), () =>
        {
            if (_trials.Undo())
            {
                _toastMessage = T("Mods.SrTerraria.UI.UndoDone");
            }
        }, 0.76f, _trials.CanUndo ? CyanAccent : TextMuted);

        var resetBtn = new Rectangle(undoBtn.Right + 6, ctrlY, (rw - 30) / 2, 34);
        DrawButton(sb, pixel, font, resetBtn, T("Mods.SrTerraria.UI.ResetButton"), false, resetBtn.Contains(mouse), () =>
        {
            _trials.ResetCurrentTrial();
            _toastMessage = T("Mods.SrTerraria.UI.ResetDone");
        }, 0.76f, GoldBright);
    }

    // ==================== MODE 3: CODEX & ECOSYSTEM NAVIGATION ====================

    private void DrawCodexAndLinksMode(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle body,
        Point mouse)
    {
        int halfW = (body.Width - 12) / 2;
        var leftCol = new Rectangle(body.X, body.Y, halfW, body.Height);
        var rightCol = new Rectangle(body.X + halfW + 12, body.Y, halfW, body.Height);

        DrawGildedPanel(sb, pixel, leftCol, BgObsidianPanel, GoldDim, 1);
        DrawGildedPanel(sb, pixel, rightCol, BgObsidianPanel, GoldDim, 1);

        // Left Column: 6 Elemental Reactions + 6 Terraria Biome Synergies.
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.CodexTitle"), leftCol.X + 12, leftCol.Y + 10, GoldBright, 0.84f, leftCol.Width - 24);
        string[] reactionKeys =
        {
            "Mods.SrTerraria.UI.CodexWildfire",
            "Mods.SrTerraria.UI.CodexVine",
            "Mods.SrTerraria.UI.CodexFrost",
            "Mods.SrTerraria.UI.CodexSteam",
            "Mods.SrTerraria.UI.CodexChasm",
            "Mods.SrTerraria.UI.CodexWallSlam",
        };
        for (int i = 0; i < reactionKeys.Length; i++)
        {
            DrawLabel(sb, font, T(reactionKeys[i]), leftCol.X + 14, leftCol.Y + 36 + i * 26, TextPrimary, 0.64f, leftCol.Width - 28);
        }

        int bioY = leftCol.Y + 206;
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.CodexBiomesTitle"), leftCol.X + 12, bioY, CyanAccent, 0.82f, leftCol.Width - 24);
        TerrariaBiomeKind[] biomes =
        {
            TerrariaBiomeKind.Forest,
            TerrariaBiomeKind.Snow,
            TerrariaBiomeKind.Jungle,
            TerrariaBiomeKind.Desert,
            TerrariaBiomeKind.Corruption,
            TerrariaBiomeKind.Underworld,
        };
        for (int i = 0; i < biomes.Length; i++)
        {
            TerrariaBiomeKind b = biomes[i];
            int rowY = bioY + 26 + i * 38;
            bool isLive = b == _liveBiome;
            var br = new Rectangle(leftCol.X + 10, rowY, leftCol.Width - 20, 32);
            if (isLive)
            {
                DrawGildedPanel(sb, pixel, br, new Color(28, 44, 74, 240), CyanAccent, 1);
            }
            if (atlas != null)
            {
                sb.Draw(atlas, new Rectangle(br.X + 4, br.Y + 4, 24, 24), CellRect(5 + (int)b, 3), Color.White);
            }
            DrawLabel(sb, font, $"{GetBiomeName(b)}: {GetBiomeDesc(b)}", br.X + 34, br.Y + 8, isLive ? GoldBright : TextPrimary, 0.64f, br.Width - 40);
        }

        // Right Column: About + Official Allowlisted Links with Two-Step Confirmation.
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.AboutBody"), rightCol.X + 14, rightCol.Y + 12, GoldBright, 0.78f, rightCol.Width - 28);
        DrawLabel(sb, font, T("Mods.SrTerraria.UI.AboutNote"), rightCol.X + 14, rightCol.Y + 38, TextMuted, 0.66f, rightCol.Width - 28);

        (string Key, string Url)[] links =
        {
            ("Mods.SrTerraria.UI.LinkDemo", SrLinks.DemoUrl),
            ("Mods.SrTerraria.UI.LinkWebsite", SrLinks.WebsiteUrl),
            ("Mods.SrTerraria.UI.LinkHoshivel", SrLinks.HoshivelUrl),
            ("Mods.SrTerraria.UI.LinkRepo", SrLinks.RepoUrl),
            ("Mods.SrTerraria.UI.LinkSrMc", SrLinks.SrMcUrl),
            ("Mods.SrTerraria.UI.LinkSrMini", SrLinks.SrMiniUrl),
            ("Mods.SrTerraria.UI.LinkSrWallpaper", SrLinks.SrWallpaperUrl),
            ("Mods.SrTerraria.UI.LinkIssues", SrLinks.IssuesUrl),
        };

        int linkW = (rightCol.Width - 34) / 2;
        for (int i = 0; i < links.Length; i++)
        {
            string url = links[i].Url;
            var r = new Rectangle(rightCol.X + 12 + (i % 2) * (linkW + 10), rightCol.Y + 72 + (i / 2) * 42, linkW, 34);
            bool selected = string.Equals(_pendingUrl, url, StringComparison.Ordinal);
            DrawButton(sb, pixel, font, r, T(links[i].Key), selected, r.Contains(mouse), () =>
            {
                if (SrLinks.IsAllowedUrl(url))
                {
                    _pendingUrl = url;
                }
            }, 0.7f, GoldBright);
        }

        // Two-Step URL Preview & Confirmation Panel.
        var confirmBox = new Rectangle(rightCol.X + 12, rightCol.Y + 258, rightCol.Width - 24, 150);
        DrawGildedPanel(sb, pixel, confirmBox, BgObsidianDeep, string.IsNullOrEmpty(_pendingUrl) ? GoldDim : CyanAccent, 1);

        if (string.IsNullOrEmpty(_pendingUrl))
        {
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.LinkHint"), confirmBox.X + 12, confirmBox.Y + 18, TextMuted, 0.7f, confirmBox.Width - 24);
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.CodexHotkey"), confirmBox.X + 12, confirmBox.Y + 52, GoldBright, 0.68f, confirmBox.Width - 24);
        }
        else
        {
            string confirmed = _pendingUrl;
            DrawLabel(sb, font, T("Mods.SrTerraria.UI.LinkConfirmPrompt"), confirmBox.X + 12, confirmBox.Y + 12, GoldBright, 0.74f, confirmBox.Width - 24);
            DrawLabel(sb, font, confirmed, confirmBox.X + 12, confirmBox.Y + 38, CyanAccent, 0.62f, confirmBox.Width - 24);

            var openBtn = new Rectangle(confirmBox.X + 12, confirmBox.Bottom - 44, 190, 32);
            DrawButton(sb, pixel, font, openBtn, T("Mods.SrTerraria.UI.LinkConfirmOpen"), true, openBtn.Contains(mouse), () =>
            {
                if (SrLinks.IsAllowedUrl(confirmed))
                {
                    Utils.OpenToURL(confirmed);
                }
                _pendingUrl = null;
            }, 0.74f, EmeraldAccent);

            var cancelBtn = new Rectangle(openBtn.Right + 10, confirmBox.Bottom - 44, 120, 32);
            DrawButton(sb, pixel, font, cancelBtn, T("Mods.SrTerraria.UI.LinkConfirmCancel"), false, cancelBtn.Contains(mouse), () =>
            {
                _pendingUrl = null;
            }, 0.74f, CrimsonAccent);
        }
    }

    // ==================== DRAWING HELPERS ====================

    private void DrawUnitBars(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Texture2D? atlas,
        Rectangle cell,
        UnitSnapshot unit,
        int liftY)
    {
        var hpBar = new Rectangle(cell.X + 5, cell.Bottom - 13, cell.Width - 10, 7);
        sb.Draw(pixel, hpBar, new Color(12, 12, 20, 225));
        int hpW = (int)((hpBar.Width - 2) * (unit.Hp / (float)Math.Max(1, unit.MaxHp)));
        sb.Draw(pixel, new Rectangle(hpBar.X + 1, hpBar.Y + 1, hpW, hpBar.Height - 2), unit.IsHero ? EmeraldAccent : CrimsonAccent);

        if (unit.Shield > 0)
        {
            var shBar = new Rectangle(cell.X + 5, hpBar.Y - 4, Math.Min(hpBar.Width, 8 + unit.Shield * 2), 3);
            sb.Draw(pixel, shBar, CyanAccent);
        }

        if (unit.IsHero)
        {
            var ultBar = new Rectangle(cell.X + 5, cell.Bottom - 5, cell.Width - 10, 3);
            sb.Draw(pixel, ultBar, new Color(24, 24, 40, 220));
            int ultW = (int)(ultBar.Width * (unit.UltCharge / 100f));
            sb.Draw(pixel, new Rectangle(ultBar.X, ultBar.Y, ultW, ultBar.Height), GoldBright);
        }

        // Top-right mini status badge.
        if (atlas != null)
        {
            int badgeCol = unit.Frozen ? 2 : (unit.BurnStacks > 0 ? 0 : (unit.FrostStacks > 0 ? 1 : (unit.PoisonStacks > 0 ? 3 : (unit.RootTurns > 0 ? 4 : (unit.VulnerableTurns > 0 ? 5 : -1)))));
            if (badgeCol >= 0)
            {
                sb.Draw(atlas, new Rectangle(cell.Right - 18, cell.Y + 3 + liftY, 15, 15), CellRect(badgeCol, 4), Color.White);
            }
        }

        DrawLabel(sb, font, $"{unit.Hp}", cell.X + 4, cell.Y + 2 + liftY, GoldBright, 0.62f);
    }

    private string FormatBattleHoverInfo(int x, int y, UnitSnapshot? selectedHero)
    {
        TileKind tile = _expedition.GetTile(x, y);
        UnitSnapshot? enemy = _expedition.GetEnemySnapshots().FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);
        if (enemy != null)
        {
            string extra = selectedHero != null && _expedition.GetTile(selectedHero.X, selectedHero.Y) == TileKind.HighGround && tile != TileKind.HighGround
                ? " [HIGH-GROUND +25%+]"
                : string.Empty;
            return $"({x},{y}) {enemy.EnemyArchetype} HP {enemy.Hp}/{enemy.MaxHp} {enemy.IntentSummary}{extra}";
        }
        return $"({x},{y}) {tile}";
    }

    private void DrawButton(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        bool active,
        bool hover,
        Action onClick,
        float scale = 0.74f,
        Color? textColor = null)
    {
        Color bg = active ? new Color(56, 48, 28, 248) : (hover ? BgHover : BgObsidianCard);
        Color border = active ? GoldBright : (hover ? CyanAccent : GoldDim);
        DrawGildedPanel(sb, pixel, rect, bg, border, active ? 2 : 1);
        DrawLabel(sb, font, label, rect.X + 10, rect.Y + (rect.Height - 16) / 2, textColor ?? (active ? GoldBright : TextPrimary), scale, rect.Width - 16);
        _hitboxes.Add(new HitBox(rect, onClick));
    }

    private static void DrawGildedPanel(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color fill, Color border, int thickness)
    {
        sb.Draw(pixel, rect, fill);
        DrawBorder(sb, pixel, rect, border, thickness);
    }

    private static void DrawBorder(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color color, int t)
    {
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, t), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - t, rect.Width, t), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, t, rect.Height), color);
        sb.Draw(pixel, new Rectangle(rect.Right - t, rect.Y, t, rect.Height), color);
    }

    private static void DrawPixelLine(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, Color color, int thickness)
    {
        Vector2 edge = b - a;
        float length = edge.Length();
        if (length <= 0.01f)
        {
            return;
        }
        float angle = MathF.Atan2(edge.Y, edge.X);
        sb.Draw(pixel, a, null, color, angle, new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
    }

    private static void DrawLabel(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        float x,
        float y,
        Color color,
        float scale,
        float maxWidth = -1f)
    {
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            text,
            new Vector2(x, y),
            color,
            0f,
            Vector2.Zero,
            new Vector2(scale),
            maxWidth);
    }

    private static Rectangle CellRect(int col, int row) => new(col * 32, row * 32, 32, 32);

    private static Rectangle GetNodeAtlasRect(ConstellationNodeType type) => type switch
    {
        ConstellationNodeType.Skirmish => CellRect(12, 1),
        ConstellationNodeType.Elite => CellRect(13, 1),
        ConstellationNodeType.Boss => CellRect(14, 1),
        ConstellationNodeType.Event => CellRect(15, 1),
        ConstellationNodeType.Shop => CellRect(12, 2),
        ConstellationNodeType.Relic => CellRect(13, 2),
        ConstellationNodeType.Rest => CellRect(14, 2),
        _ => CellRect(12, 1),
    };

    private static string GetHeroName(HeroId id) => id switch
    {
        HeroId.Hakuto => T("Mods.SrTerraria.UI.HeroHakuto"),
        HeroId.Sekien => T("Mods.SrTerraria.UI.HeroSekien"),
        HeroId.Shadow => T("Mods.SrTerraria.UI.HeroShadow"),
        HeroId.Aoiro => T("Mods.SrTerraria.UI.HeroAoiro"),
        HeroId.Kaijin => T("Mods.SrTerraria.UI.HeroKaijin"),
        _ => id.ToString(),
    };

    private static string GetHeroRole(HeroId id) => id switch
    {
        HeroId.Hakuto => T("Mods.SrTerraria.UI.HeroHakutoRole"),
        HeroId.Sekien => T("Mods.SrTerraria.UI.HeroSekienRole"),
        HeroId.Shadow => T("Mods.SrTerraria.UI.HeroShadowRole"),
        HeroId.Aoiro => T("Mods.SrTerraria.UI.HeroAoiroRole"),
        HeroId.Kaijin => T("Mods.SrTerraria.UI.HeroKaijinRole"),
        _ => string.Empty,
    };

    private static string GetHeroUltName(HeroId id) => id switch
    {
        HeroId.Hakuto => T("Mods.SrTerraria.UI.UltHakuto"),
        HeroId.Sekien => T("Mods.SrTerraria.UI.UltSekien"),
        HeroId.Shadow => T("Mods.SrTerraria.UI.UltShadow"),
        HeroId.Aoiro => T("Mods.SrTerraria.UI.UltAoiro"),
        HeroId.Kaijin => T("Mods.SrTerraria.UI.UltKaijin"),
        _ => string.Empty,
    };

    private static string GetBiomeName(TerrariaBiomeKind biome) => biome switch
    {
        TerrariaBiomeKind.Snow => T("Mods.SrTerraria.UI.BiomeSnow"),
        TerrariaBiomeKind.Jungle => T("Mods.SrTerraria.UI.BiomeJungle"),
        TerrariaBiomeKind.Desert => T("Mods.SrTerraria.UI.BiomeDesert"),
        TerrariaBiomeKind.Corruption => T("Mods.SrTerraria.UI.BiomeCorruption"),
        TerrariaBiomeKind.Underworld => T("Mods.SrTerraria.UI.BiomeUnderworld"),
        _ => T("Mods.SrTerraria.UI.BiomeForest"),
    };

    private static string GetBiomeDesc(TerrariaBiomeKind biome) => biome switch
    {
        TerrariaBiomeKind.Snow => T("Mods.SrTerraria.UI.BiomeSnowDesc"),
        TerrariaBiomeKind.Jungle => T("Mods.SrTerraria.UI.BiomeJungleDesc"),
        TerrariaBiomeKind.Desert => T("Mods.SrTerraria.UI.BiomeDesertDesc"),
        TerrariaBiomeKind.Corruption => T("Mods.SrTerraria.UI.BiomeCorruptionDesc"),
        TerrariaBiomeKind.Underworld => T("Mods.SrTerraria.UI.BiomeUnderworldDesc"),
        _ => T("Mods.SrTerraria.UI.BiomeForestDesc"),
    };

    private static string GetNodeTypeName(ConstellationNodeType type) => type switch
    {
        ConstellationNodeType.Skirmish => T("Mods.SrTerraria.UI.NodeSkirmish"),
        ConstellationNodeType.Elite => T("Mods.SrTerraria.UI.NodeElite"),
        ConstellationNodeType.Event => T("Mods.SrTerraria.UI.NodeEvent"),
        ConstellationNodeType.Shop => T("Mods.SrTerraria.UI.NodeShop"),
        ConstellationNodeType.Relic => T("Mods.SrTerraria.UI.NodeRelic"),
        ConstellationNodeType.Rest => T("Mods.SrTerraria.UI.NodeRest"),
        ConstellationNodeType.Boss => T("Mods.SrTerraria.UI.NodeBoss"),
        _ => type.ToString(),
    };

    private static string GetRuneLabel(RuneKind rune) => rune switch
    {
        RuneKind.Flame => T("Mods.SrTerraria.UI.RuneFlame"),
        RuneKind.Frost => T("Mods.SrTerraria.UI.RuneFrost"),
        RuneKind.Wall => T("Mods.SrTerraria.UI.RuneWall"),
        RuneKind.Vine => T("Mods.SrTerraria.UI.RuneVine"),
        RuneKind.Rift => T("Mods.SrTerraria.UI.RuneRift"),
        _ => rune.ToString(),
    };

    private static string GetTrialTitle(int index) => T($"Mods.SrTerraria.UI.TrialTitle_{index}");

    private static string GetTrialHint(int index) => T($"Mods.SrTerraria.UI.TrialHint_{index}");

    private static string GetCardName(CardId id) => T($"Mods.SrTerraria.UI.Card_{id}");

    private static string GetExpeditionRelicName(ExpeditionRelicId id) => T($"Mods.SrTerraria.UI.ExpRelic_{id}");

    private static string T(string key) => Language.GetTextValue(key);
}

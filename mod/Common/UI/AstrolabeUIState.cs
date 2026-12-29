using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using SrTerraria.Common.Systems;
using SrTerraria.Core;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.UI;

namespace SrTerraria.Common.UI;

/// <summary>
/// Standalone 3-tab Shattered Astrolabe UIState featuring the 6x6 elemental board,
/// elemental reaction codex, and allowlisted ecosystem navigation with two-step confirmation.
/// </summary>
public sealed class AstrolabeUIState : UIState
{
    private enum ActiveTab
    {
        Board = 0,
        Codex = 1,
        About = 2,
    }

    private readonly AstrolabeBoard _board = AstrolabeBoard.CreatePuzzle(0);
    private ActiveTab _tab = ActiveTab.Board;
    private RuneKind _selectedRune = RuneKind.Flame;
    private Direction _selectedDirection = Direction.East;
    private int _endlessSeed = 202601;
    private string? _pendingUrl;
    private string _statusMessage = string.Empty;
    private bool _dirty;

    private UIPanel? _rootPanel;
    private UIElement? _contentHost;
    private UIText? _titleText;
    private UITextPanel<string>? _tabBoardBtn;
    private UITextPanel<string>? _tabCodexBtn;
    private UITextPanel<string>? _tabAboutBtn;
    private UIText? _statusText;
    private UIText? _pendingUrlText;

    public override void OnInitialize()
    {
        // Root panel inner bounds with default 12px padding: 656 x 496.
        _rootPanel = new UIPanel();
        _rootPanel.Width.Set(680f, 0f);
        _rootPanel.Height.Set(520f, 0f);
        _rootPanel.HAlign = 0.5f;
        _rootPanel.VAlign = 0.5f;
        _rootPanel.BackgroundColor = new Color(18, 22, 38, 240);
        _rootPanel.BorderColor = new Color(214, 178, 92);
        Append(_rootPanel);

        _titleText = new UIText(T("Mods.SrTerraria.UI.Title"), 1.0f);
        _titleText.Left.Set(8f, 0f);
        _titleText.Top.Set(6f, 0f);
        _rootPanel.Append(_titleText);

        var closeBtn = new UITextPanel<string>("X", 0.8f);
        closeBtn.Width.Set(40f, 0f);
        closeBtn.Height.Set(28f, 0f);
        closeBtn.Left.Set(612f, 0f);
        closeBtn.Top.Set(2f, 0f);
        closeBtn.OnLeftClick += (_, _) => AstrolabeUISystem.HideUI();
        _rootPanel.Append(closeBtn);

        _tabBoardBtn = AddTabButton(T("Mods.SrTerraria.UI.TabBoard"), 8f, ActiveTab.Board);
        _tabCodexBtn = AddTabButton(T("Mods.SrTerraria.UI.TabCodex"), 220f, ActiveTab.Codex);
        _tabAboutBtn = AddTabButton(T("Mods.SrTerraria.UI.TabAbout"), 432f, ActiveTab.About);

        _contentHost = new UIElement();
        _contentHost.Left.Set(4f, 0f);
        _contentHost.Top.Set(80f, 0f);
        _contentHost.Width.Set(648f, 0f);
        _contentHost.Height.Set(408f, 0f);
        _rootPanel.Append(_contentHost);

        _dirty = true;
    }

    public override void Update(GameTime gameTime)
    {
        if (_dirty)
        {
            _dirty = false;
            RefreshHeaderLabels();
            RebuildTab();
        }

        base.Update(gameTime);
        if (_rootPanel != null && _rootPanel.ContainsPoint(Main.MouseScreen))
        {
            Main.LocalPlayer.mouseInterface = true;
        }
    }

    public void RefreshAll()
    {
        RefreshHeaderLabels();
        RebuildTab();
        _dirty = false;
    }

    private void RefreshHeaderLabels()
    {
        _titleText?.SetText(T("Mods.SrTerraria.UI.Title"));
        _tabBoardBtn?.SetText(T("Mods.SrTerraria.UI.TabBoard"));
        _tabCodexBtn?.SetText(T("Mods.SrTerraria.UI.TabCodex"));
        _tabAboutBtn?.SetText(T("Mods.SrTerraria.UI.TabAbout"));
    }

    private UITextPanel<string> AddTabButton(string label, float left, ActiveTab tab)
    {
        var btn = new UITextPanel<string>(label, 0.78f);
        btn.Width.Set(204f, 0f);
        btn.Height.Set(32f, 0f);
        btn.Left.Set(left, 0f);
        btn.Top.Set(38f, 0f);
        btn.OnLeftClick += (_, _) =>
        {
            _tab = tab;
            _pendingUrl = null;
            _dirty = true;
        };
        _rootPanel!.Append(btn);
        return btn;
    }

    private void RebuildTab()
    {
        if (_contentHost is null)
        {
            return;
        }

        _contentHost.RemoveAllChildren();
        switch (_tab)
        {
            case ActiveTab.Board:
                BuildBoardTab();
                break;
            case ActiveTab.Codex:
                BuildCodexTab();
                break;
            case ActiveTab.About:
                BuildAboutTab();
                break;
        }

        _contentHost.Recalculate();
    }

    private void BuildBoardTab()
    {
        if (_contentHost is null)
        {
            return;
        }

        // Left: 6x6 grid (width ~336px).
        for (int y = 0; y < AstrolabeBoard.BoardSize; y++)
        {
            for (int x = 0; x < AstrolabeBoard.BoardSize; x++)
            {
                int cx = x;
                int cy = y;
                var cell = new UITextPanel<string>(FormatTileCell(cx, cy), 0.72f);
                cell.Width.Set(52f, 0f);
                cell.Height.Set(44f, 0f);
                cell.Left.Set(4f + cx * 55f, 0f);
                cell.Top.Set(4f + cy * 47f, 0f);
                cell.BackgroundColor = GetTileColor(_board.GetTile(cx, cy), HasAliveEnemy(cx, cy));
                cell.OnLeftClick += (_, _) => OnCellClicked(cx, cy);
                _contentHost.Append(cell);
            }
        }

        // Right controls: mode / puzzle buttons.
        float rx = 348f;
        var puzzleHeader = new UIText(T("Mods.SrTerraria.UI.PuzzlesHeader"), 0.82f);
        puzzleHeader.Left.Set(rx, 0f);
        puzzleHeader.Top.Set(4f, 0f);
        _contentHost.Append(puzzleHeader);

        for (int i = 0; i < AstrolabeBoard.PuzzleCount; i++)
        {
            int idx = i;
            var pBtn = new UITextPanel<string>($"P{idx + 1}", 0.7f);
            pBtn.Width.Set(44f, 0f);
            pBtn.Height.Set(28f, 0f);
            pBtn.Left.Set(rx + idx * 48f, 0f);
            pBtn.Top.Set(26f, 0f);
            pBtn.OnLeftClick += (_, _) =>
            {
                _board.LoadPuzzle(idx);
                _statusMessage = AstrolabeBoard.GetPuzzleHint(idx);
                _dirty = true;
            };
            _contentHost.Append(pBtn);
        }

        var endlessBtn = new UITextPanel<string>(T("Mods.SrTerraria.UI.EndlessButton"), 0.72f);
        endlessBtn.Width.Set(138f, 0f);
        endlessBtn.Height.Set(28f, 0f);
        endlessBtn.Left.Set(rx, 0f);
        endlessBtn.Top.Set(60f, 0f);
        endlessBtn.OnLeftClick += (_, _) =>
        {
            _endlessSeed++;
            _board.StartEndless(_endlessSeed);
            _statusMessage = T("Mods.SrTerraria.UI.EndlessStarted");
            _dirty = true;
        };
        _contentHost.Append(endlessBtn);

        var resetBtn = new UITextPanel<string>(T("Mods.SrTerraria.UI.ResetButton"), 0.72f);
        resetBtn.Width.Set(138f, 0f);
        resetBtn.Height.Set(28f, 0f);
        resetBtn.Left.Set(rx + 146f, 0f);
        resetBtn.Top.Set(60f, 0f);
        resetBtn.OnLeftClick += (_, _) =>
        {
            if (_board.Mode == BoardMode.Puzzle && _board.CurrentPuzzleIndex >= 0)
            {
                _board.LoadPuzzle(_board.CurrentPuzzleIndex);
            }
            else
            {
                _board.StartEndless(_endlessSeed);
            }
            _statusMessage = T("Mods.SrTerraria.UI.ResetDone");
            _dirty = true;
        };
        _contentHost.Append(resetBtn);

        // Rune selector.
        var runeHeader = new UIText(T("Mods.SrTerraria.UI.RunesHeader"), 0.82f);
        runeHeader.Left.Set(rx, 0f);
        runeHeader.Top.Set(96f, 0f);
        _contentHost.Append(runeHeader);

        RuneKind[] runes = { RuneKind.Flame, RuneKind.Frost, RuneKind.Wall, RuneKind.Vine, RuneKind.Rift };
        for (int i = 0; i < runes.Length; i++)
        {
            RuneKind rk = runes[i];
            var rBtn = new UITextPanel<string>(GetRuneLabel(rk), 0.7f);
            rBtn.Width.Set(90f, 0f);
            rBtn.Height.Set(28f, 0f);
            rBtn.Left.Set(rx + (i % 3) * 96f, 0f);
            rBtn.Top.Set(118f + (i / 3) * 32f, 0f);
            if (_selectedRune == rk)
            {
                rBtn.BorderColor = new Color(255, 220, 100);
            }
            rBtn.OnLeftClick += (_, _) =>
            {
                _selectedRune = rk;
                _dirty = true;
            };
            _contentHost.Append(rBtn);
        }

        // Direction selector for Rift.
        var dirHeader = new UIText(T("Mods.SrTerraria.UI.DirectionHeader"), 0.8f);
        dirHeader.Left.Set(rx, 0f);
        dirHeader.Top.Set(188f, 0f);
        _contentHost.Append(dirHeader);

        Direction[] dirs = { Direction.North, Direction.East, Direction.South, Direction.West };
        string[] dirLabels = { "N", "E", "S", "W" };
        for (int i = 0; i < dirs.Length; i++)
        {
            Direction d = dirs[i];
            var dBtn = new UITextPanel<string>(dirLabels[i], 0.72f);
            dBtn.Width.Set(60f, 0f);
            dBtn.Height.Set(26f, 0f);
            dBtn.Left.Set(rx + i * 66f, 0f);
            dBtn.Top.Set(210f, 0f);
            if (_selectedDirection == d)
            {
                dBtn.BorderColor = new Color(255, 220, 100);
            }
            dBtn.OnLeftClick += (_, _) =>
            {
                _selectedDirection = d;
                _dirty = true;
            };
            _contentHost.Append(dBtn);
        }

        // Relic draft choices when clearing an Endless wave.
        if (_board.IsRelicDraftPending())
        {
            var relicHeader = new UIText(T("Mods.SrTerraria.UI.RelicDraftHeader"), 0.8f);
            relicHeader.Left.Set(rx, 0f);
            relicHeader.Top.Set(246f, 0f);
            _contentHost.Append(relicHeader);

            IReadOnlyList<RelicKind> choices = _board.GetRelicDraftChoices();
            for (int i = 0; i < choices.Count; i++)
            {
                RelicKind relic = choices[i];
                var relBtn = new UITextPanel<string>(GetRelicLabel(relic), 0.68f);
                relBtn.Width.Set(284f, 0f);
                relBtn.Height.Set(26f, 0f);
                relBtn.Left.Set(rx, 0f);
                relBtn.Top.Set(268f + i * 30f, 0f);
                relBtn.OnLeftClick += (_, _) =>
                {
                    if (_board.ApplyRelic(relic))
                    {
                        _statusMessage = T("Mods.SrTerraria.UI.RelicApplied");
                        _dirty = true;
                    }
                };
                _contentHost.Append(relBtn);
            }
        }

        // Wrapped summary & status strictly inside left column below grid (no overlap with right relic buttons).
        string modeLabel = _board.Mode == BoardMode.Puzzle
            ? $"{T("Mods.SrTerraria.UI.ModePuzzle")} {_board.CurrentPuzzleIndex + 1}"
            : $"{T("Mods.SrTerraria.UI.ModeEndless")} W{_board.Wave}";

        string outcome = _board.IsPuzzleSolved()
            ? T("Mods.SrTerraria.UI.StateSolved")
            : _board.IsDefeated()
                ? T("Mods.SrTerraria.UI.StateDefeated")
                : string.Empty;

        string summary = $"{modeLabel} | {T("Mods.SrTerraria.UI.MovesLabel")}: {_board.GetMovesRemaining()} | " +
                         $"{T("Mods.SrTerraria.UI.ScoreLabel")}: {_board.GetScore()} | " +
                         $"{T("Mods.SrTerraria.UI.ReactionsLabel")}: {_board.GetTotalReactionCount()} {outcome}";

        var summaryText = new UIText(summary, 0.72f) { IsWrapped = true };
        summaryText.Left.Set(6f, 0f);
        summaryText.Top.Set(294f, 0f);
        summaryText.Width.Set(334f, 0f);
        _contentHost.Append(summaryText);

        string message = string.IsNullOrWhiteSpace(_statusMessage)
            ? (_board.Mode == BoardMode.Puzzle && _board.CurrentPuzzleIndex >= 0
                ? AstrolabeBoard.GetPuzzleHint(_board.CurrentPuzzleIndex)
                : T("Mods.SrTerraria.UI.EndlessStarted"))
            : _statusMessage;

        _statusText = new UIText(message, 0.7f) { IsWrapped = true };
        _statusText.Left.Set(6f, 0f);
        _statusText.Top.Set(340f, 0f);
        _statusText.Width.Set(334f, 0f);
        _contentHost.Append(_statusText);
    }

    private void BuildCodexTab()
    {
        if (_contentHost is null)
        {
            return;
        }

        string[] lines =
        {
            T("Mods.SrTerraria.UI.CodexTitle"),
            T("Mods.SrTerraria.UI.CodexWildfire"),
            T("Mods.SrTerraria.UI.CodexVine"),
            T("Mods.SrTerraria.UI.CodexFrost"),
            T("Mods.SrTerraria.UI.CodexSteam"),
            T("Mods.SrTerraria.UI.CodexChasm"),
            T("Mods.SrTerraria.UI.CodexWallSlam"),
            T("Mods.SrTerraria.UI.CodexHotkey"),
        };

        for (int i = 0; i < lines.Length; i++)
        {
            var text = new UIText(lines[i], i == 0 ? 0.9f : 0.75f) { IsWrapped = true };
            text.Left.Set(10f, 0f);
            text.Top.Set(10f + i * 44f, 0f);
            text.Width.Set(620f, 0f);
            _contentHost.Append(text);
        }
    }

    private void BuildAboutTab()
    {
        if (_contentHost is null)
        {
            return;
        }

        var info = new UIText(T("Mods.SrTerraria.UI.AboutBody"), 0.8f) { IsWrapped = true };
        info.Left.Set(10f, 0f);
        info.Top.Set(8f, 0f);
        info.Width.Set(620f, 0f);
        _contentHost.Append(info);

        var note = new UIText(T("Mods.SrTerraria.UI.AboutNote"), 0.74f) { IsWrapped = true };
        note.Left.Set(10f, 0f);
        note.Top.Set(42f, 0f);
        note.Width.Set(620f, 0f);
        _contentHost.Append(note);

        (string LabelKey, string Url)[] links =
        {
            ("Mods.SrTerraria.UI.LinkWebsite", SrLinks.WebsiteUrl),
            ("Mods.SrTerraria.UI.LinkDemo", SrLinks.DemoUrl),
            ("Mods.SrTerraria.UI.LinkSrMc", SrLinks.SrMcUrl),
            ("Mods.SrTerraria.UI.LinkSrMini", SrLinks.SrMiniUrl),
            ("Mods.SrTerraria.UI.LinkSrWallpaper", SrLinks.SrWallpaperUrl),
            ("Mods.SrTerraria.UI.LinkIssues", SrLinks.IssuesUrl),
        };

        for (int i = 0; i < links.Length; i++)
        {
            string url = links[i].Url;
            var btn = new UITextPanel<string>(T(links[i].LabelKey), 0.74f);
            btn.Width.Set(292f, 0f);
            btn.Height.Set(32f, 0f);
            btn.Left.Set(10f + (i % 2) * 312f, 0f);
            btn.Top.Set(90f + (i / 2) * 44f, 0f);
            btn.OnLeftClick += (_, _) =>
            {
                if (SrLinks.IsAllowedUrl(url))
                {
                    _pendingUrl = url;
                    _dirty = true;
                }
            };
            _contentHost.Append(btn);
        }

        string preview = string.IsNullOrEmpty(_pendingUrl)
            ? T("Mods.SrTerraria.UI.LinkHint")
            : $"{T("Mods.SrTerraria.UI.LinkConfirmPrompt")} {_pendingUrl}";

        _pendingUrlText = new UIText(preview, 0.7f) { IsWrapped = true };
        _pendingUrlText.Left.Set(10f, 0f);
        _pendingUrlText.Top.Set(236f, 0f);
        _pendingUrlText.Width.Set(620f, 0f);
        _contentHost.Append(_pendingUrlText);

        if (!string.IsNullOrEmpty(_pendingUrl) && SrLinks.IsAllowedUrl(_pendingUrl))
        {
            string confirmed = _pendingUrl;
            var openBtn = new UITextPanel<string>(T("Mods.SrTerraria.UI.LinkConfirmOpen"), 0.76f);
            openBtn.Width.Set(180f, 0f);
            openBtn.Height.Set(32f, 0f);
            openBtn.Left.Set(10f, 0f);
            openBtn.Top.Set(304f, 0f);
            openBtn.OnLeftClick += (_, _) =>
            {
                if (SrLinks.IsAllowedUrl(confirmed))
                {
                    Utils.OpenToURL(confirmed);
                }
                _pendingUrl = null;
                _dirty = true;
            };
            _contentHost.Append(openBtn);

            var cancelBtn = new UITextPanel<string>(T("Mods.SrTerraria.UI.LinkConfirmCancel"), 0.76f);
            cancelBtn.Width.Set(140f, 0f);
            cancelBtn.Height.Set(32f, 0f);
            cancelBtn.Left.Set(206f, 0f);
            cancelBtn.Top.Set(304f, 0f);
            cancelBtn.OnLeftClick += (_, _) =>
            {
                _pendingUrl = null;
                _dirty = true;
            };
            _contentHost.Append(cancelBtn);
        }
    }

    private void OnCellClicked(int x, int y)
    {
        CastResult res = _board.CastRune(_selectedRune, x, y, _selectedDirection);
        if (!res.Accepted)
        {
            _statusMessage = res.Reason;
        }
        else if (res.Reactions.Count > 0)
        {
            _statusMessage = string.Join(", ", res.Reactions.Select(r => r.Kind.ToString()).Distinct());
        }
        else
        {
            _statusMessage = $"{GetRuneLabel(_selectedRune)} ({x},{y})";
        }
        _dirty = true;
    }

    private bool HasAliveEnemy(int x, int y) =>
        _board.GetEnemies().Any(e => e.Alive && e.X == x && e.Y == y);

    private string FormatTileCell(int x, int y)
    {
        EnemySnapshot? enemy = _board.GetEnemies().FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);
        if (enemy != null)
        {
            return $"E{enemy.Hp}";
        }

        return _board.GetTile(x, y) switch
        {
            TileKind.Grass => "G",
            TileKind.Water => "W",
            TileKind.Ice => "I",
            TileKind.Fire => "F",
            TileKind.Stone => "#",
            TileKind.Vine => "V",
            TileKind.Steam => "~",
            TileKind.Chasm => "O",
            _ => ".",
        };
    }

    private static Color GetTileColor(TileKind tile, bool hasEnemy)
    {
        if (hasEnemy)
        {
            return new Color(148, 42, 48, 235);
        }

        return tile switch
        {
            TileKind.Grass => new Color(46, 110, 58, 230),
            TileKind.Water => new Color(36, 90, 158, 230),
            TileKind.Ice => new Color(112, 186, 224, 230),
            TileKind.Fire => new Color(188, 76, 28, 230),
            TileKind.Stone => new Color(92, 92, 102, 235),
            TileKind.Vine => new Color(68, 128, 42, 230),
            TileKind.Steam => new Color(164, 174, 188, 220),
            TileKind.Chasm => new Color(14, 12, 22, 245),
            _ => new Color(38, 44, 68, 220),
        };
    }

    private static string GetRuneLabel(RuneKind rune) => rune switch
    {
        RuneKind.Flame => T("Mods.SrTerraria.UI.RuneFlame"),
        RuneKind.Frost => T("Mods.SrTerraria.UI.RuneFrost"),
        RuneKind.Wall => T("Mods.SrTerraria.UI.RuneWall"),
        RuneKind.Vine => T("Mods.SrTerraria.UI.RuneVine"),
        RuneKind.Rift => T("Mods.SrTerraria.UI.RuneRift"),
        _ => rune.ToString(),
    };

    private static string GetRelicLabel(RelicKind relic) => relic switch
    {
        RelicKind.WildfireAmp => T("Mods.SrTerraria.UI.RelicWildfireAmp"),
        RelicKind.PermafrostShatter => T("Mods.SrTerraria.UI.RelicPermafrostShatter"),
        RelicKind.GaleStride => T("Mods.SrTerraria.UI.RelicGaleStride"),
        RelicKind.DoubleKnockback => T("Mods.SrTerraria.UI.RelicDoubleKnockback"),
        _ => relic.ToString(),
    };

    private static string T(string key) => Language.GetTextValue(key);
}

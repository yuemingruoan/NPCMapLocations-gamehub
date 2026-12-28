using GameHub.ModRuntime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace NPCMapLocations;

internal sealed class HudTrackerRenderer
{
    private const int PanelWidth = 344;
    private const int Padding = 14;
    private const int HeaderHeight = 30;
    private const int RowHeight = 26;
    private const int IconSize = 20;
    private const int PagerBarHeight = 24;
    private const int FooterHintHeight = 20;
    private const int BottomSafeMargin = 112;

    private int _currentPage;

    public int CurrentPage => _currentPage;
    public int TotalPages { get; private set; } = 1;
    public int LastTotalTracked { get; private set; }
    public Rectangle PanelBounds { get; private set; } = Rectangle.Empty;
    public Rectangle PrevButtonBounds { get; private set; } = Rectangle.Empty;
    public Rectangle NextButtonBounds { get; private set; } = Rectangle.Empty;

    public void ResetPage()
    {
        _currentPage = 0;
    }

    public bool NextPage()
    {
        if (TotalPages <= 1)
            return false;

        _currentPage = (_currentPage + 1) % TotalPages;
        return true;
    }

    public bool PreviousPage()
    {
        if (TotalPages <= 1)
            return false;

        _currentPage = (_currentPage - 1 + TotalPages) % TotalPages;
        return true;
    }

    public bool SetPage(int oneBasedPage)
    {
        if (TotalPages <= 0)
            return false;

        int target = Math.Clamp(oneBasedPage - 1, 0, TotalPages - 1);
        _currentPage = target;
        return true;
    }

    public bool IsPointInPanel(int x, int y)
    {
        return !PanelBounds.IsEmpty && PanelBounds.Contains(x, y);
    }

    public int TryHandleClick(int mouseX, int mouseY)
    {
        if (TotalPages <= 1)
            return 0;

        if (!PrevButtonBounds.IsEmpty && PrevButtonBounds.Contains(mouseX, mouseY))
        {
            PreviousPage();
            return -1;
        }

        if (!NextButtonBounds.IsEmpty && NextButtonBounds.Contains(mouseX, mouseY))
        {
            NextPage();
            return 1;
        }

        return 0;
    }

    public void RenderHud(SpriteBatch b, IReadOnlyList<TrackedNpc> npcs, ModConfig config)
    {
        if (!config.ShowMinimap || !Game1.hasLoadedGame || Game1.player == null || Game1.currentLocation == null
            || !Game1.displayHUD || Game1.eventUp || Game1.activeClickableMenu != null)
        {
            ClearHitboxes();
            return;
        }

        GameLocation playerLoc = Game1.currentLocation;
        Point playerTile = Game1.player.TilePoint;

        var prioritized = npcs
            .Select(n => new
            {
                Entry = n,
                SameLocation = ReferenceEquals(n.Location, playerLoc)
                    || string.Equals(n.Location.NameOrUniqueName, playerLoc.NameOrUniqueName, StringComparison.OrdinalIgnoreCase),
                DistSq = (n.Tile.X - playerTile.X) * (n.Tile.X - playerTile.X) + (n.Tile.Y - playerTile.Y) * (n.Tile.Y - playerTile.Y)
            })
            .OrderByDescending(x => x.SameLocation)
            .ThenByDescending(x => x.Entry.HasActiveQuest)
            .ThenByDescending(x => x.Entry.IsBirthday)
            .ThenBy(x => x.SameLocation ? x.DistSq : int.MaxValue)
            .ThenBy(x => x.Entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int x = Math.Max(8, config.MinimapX);
        int y = Math.Max(8, config.MinimapY);

        // Avoid overlapping the vanilla mine/volcano floor counter drawn at the top-left corner.
        if ((playerLoc is MineShaft || playerLoc is VolcanoDungeon) && x < 140 && y < 92)
            y = 92;

        int viewportWidth = Game1.uiViewport.Width;
        int viewportHeight = Game1.uiViewport.Height;

        int maxFooterHeight = PagerBarHeight + FooterHintHeight + 6;
        int pageSize = ComputePageSize(config.MaxMinimapEntries, viewportHeight, y, HeaderHeight, maxFooterHeight, Padding, RowHeight);
        var slice = ComputePageSlice(prioritized.Count, pageSize, _currentPage);

        _currentPage = slice.PageIndex;
        TotalPages = slice.TotalPages;
        LastTotalTracked = prioritized.Count;

        bool hasPager = slice.TotalPages > 1;
        int footerHeight = hasPager ? (PagerBarHeight + FooterHintHeight + 6) : (FooterHintHeight + 4);
        int visibleRows = Math.Max(1, slice.Count);
        int panelHeight = Padding * 2 + HeaderHeight + visibleRows * RowHeight + footerHeight;

        // Clamp within UI viewport
        if (x + PanelWidth > viewportWidth - 8)
            x = Math.Max(8, viewportWidth - PanelWidth - 8);
        if (y + panelHeight > viewportHeight - 8)
            y = Math.Max(8, viewportHeight - panelHeight - 8);

        PanelBounds = new Rectangle(x, y, PanelWidth, panelHeight);

        IClickableMenu.drawTextureBox(
            b,
            Game1.menuTexture,
            new Rectangle(0, 256, 60, 60),
            x,
            y,
            PanelWidth,
            panelHeight,
            Color.White * 0.92f,
            1f,
            drawShadow: true);

        SpriteFont font = Game1.smallFont;
        int contentWidth = PanelWidth - Padding * 2;
        int curY = y + Padding;

        string locName = NpcTracker.GetFriendlyLocationName(playerLoc);
        string title = TruncateToWidth(ModI18n.Format("hud.title", "NPC Tracker - {0}", locName), font, 0.84f, contentWidth);
        Utility.drawTextWithShadow(b, title, font, new Vector2(x + Padding, curY), Game1.textColor, 0.84f);
        curY += HeaderHeight - 4;

        // Top divider line
        b.Draw(Game1.staminaRect, new Rectangle(x + Padding, curY, contentWidth, 2), new Color(160, 118, 74) * 0.7f);
        curY += 6;

        if (slice.Count == 0)
        {
            Utility.drawTextWithShadow(b, ModI18n.Get("hud.empty", "No villagers tracked"), font, new Vector2(x + Padding, curY), Color.DimGray, 0.8f);
            curY += RowHeight;
        }
        else
        {
            int textX = x + Padding + IconSize + 8;
            int maxRowTextWidth = (x + PanelWidth - Padding) - textX;

            for (int i = 0; i < slice.Count; i++)
            {
                var item = prioritized[slice.StartIndex + i];
                var entry = item.Entry;
                var iconRect = new Rectangle(x + Padding, curY + 2, IconSize, IconSize);
                b.Draw(Game1.staminaRect, new Rectangle(iconRect.X - 1, iconRect.Y - 1, iconRect.Width + 2, iconRect.Height + 2), new Color(84, 52, 28));
                MapOverlayRenderer.DrawNpcHead(b, entry.Npc, iconRect, config.UseSpriteMugshots);

                string badge = entry.HasActiveQuest
                    ? ModI18n.Get("hud.badge.quest", "[!] ")
                    : entry.IsBirthday
                        ? ModI18n.Get("hud.badge.birthday", "[B] ")
                        : "";
                string info;
                Color textColor;

                if (item.SameLocation)
                {
                    int tiles = (int)Math.Round(Math.Sqrt(item.DistSq));
                    string dir = GetDirectionTag(playerTile, entry.Tile);
                    info = ModI18n.Format("hud.same_loc", "{0}{1} ({2} {3}t)", badge, entry.DisplayName, dir, tiles);
                    textColor = new Color(32, 108, 42);
                }
                else
                {
                    info = ModI18n.Format("hud.other_loc", "{0}{1} - {2}", badge, entry.DisplayName, entry.LocationDisplayName);
                    textColor = entry.HasActiveQuest
                        ? new Color(168, 92, 0)
                        : entry.IsBirthday
                            ? new Color(165, 42, 96)
                            : Game1.textColor;
                }

                info = TruncateToWidth(info, font, 0.78f, maxRowTextWidth);
                Utility.drawTextWithShadow(b, info, font, new Vector2(textX, curY + 1), textColor, 0.78f);
                curY += RowHeight;
            }
        }

        int footerTop = y + panelHeight - Padding - footerHeight + 4;
        if (hasPager)
        {
            b.Draw(Game1.staminaRect, new Rectangle(x + Padding, footerTop - 4, contentWidth, 1), new Color(160, 118, 74) * 0.5f);

            int btnW = 28;
            int btnH = 20;
            PrevButtonBounds = new Rectangle(x + Padding, footerTop, btnW, btnH);
            NextButtonBounds = new Rectangle(x + PanelWidth - Padding - btnW, footerTop, btnW, btnH);

            int mouseX = Game1.getMouseX(true);
            int mouseY = Game1.getMouseY(true);
            DrawPagerButton(b, font, PrevButtonBounds, "<", PrevButtonBounds.Contains(mouseX, mouseY));
            DrawPagerButton(b, font, NextButtonBounds, ">", NextButtonBounds.Contains(mouseX, mouseY));

            int firstItem = slice.StartIndex + 1;
            int lastItem = slice.StartIndex + slice.Count;
            string pageText = ModI18n.Format("hud.page", "Page {0}/{1} ({2}-{3} / {4})", slice.PageIndex + 1, slice.TotalPages, firstItem, lastItem, prioritized.Count);
            float pageScale = 0.74f;
            Vector2 pageSizePx = font.MeasureString(pageText) * pageScale;
            float centerX = x + Padding + btnW + ((contentWidth - btnW * 2) - pageSizePx.X) * 0.5f;
            Utility.drawTextWithShadow(b, pageText, font, new Vector2(MathF.Max(x + Padding + btnW + 4, centerX), footerTop + 1), new Color(84, 52, 28), pageScale);

            string toggleLabel = FormatKeyLabel(config.ResolveToggleButton());
            string prevLabel = FormatKeyLabel(config.ResolvePrevPageButton());
            string nextLabel = FormatKeyLabel(config.ResolveNextPageButton());
            string hint = TruncateToWidth(ModI18n.Format("hud.hint.paged", "[{0}] Hide | {1}/{2} or Wheel: Page", toggleLabel, prevLabel, nextLabel), font, 0.68f, contentWidth);
            Utility.drawTextWithShadow(b, hint, font, new Vector2(x + Padding, footerTop + PagerBarHeight + 1), new Color(110, 78, 48), 0.68f);
        }
        else
        {
            PrevButtonBounds = Rectangle.Empty;
            NextButtonBounds = Rectangle.Empty;

            string toggleLabel = FormatKeyLabel(config.ResolveToggleButton());
            string footer = TruncateToWidth(ModI18n.Format("hud.hint.single", "[{0}] Toggle  |  Total {1}", toggleLabel, prioritized.Count), font, 0.72f, contentWidth);
            Utility.drawTextWithShadow(b, footer, font, new Vector2(x + Padding, footerTop + 2), new Color(110, 78, 48), 0.72f);
        }
    }

    internal static int ComputePageSize(
        int configuredMax,
        int viewportHeight,
        int panelY,
        int headerHeight = HeaderHeight,
        int footerHeight = PagerBarHeight + FooterHintHeight + 6,
        int padding = Padding,
        int rowHeight = RowHeight)
    {
        int requested = Math.Clamp(configuredMax, 3, 40);
        int availableHeight = viewportHeight - panelY - BottomSafeMargin - padding * 2 - headerHeight - footerHeight;
        int fitRows = availableHeight > 0 ? availableHeight / Math.Max(1, rowHeight) : 3;
        return Math.Max(3, Math.Min(requested, fitRows));
    }

    internal static (int PageIndex, int TotalPages, int StartIndex, int Count) ComputePageSlice(
        int totalItems,
        int pageSize,
        int requestedPage)
    {
        int safePageSize = Math.Max(1, pageSize);
        int totalPages = totalItems <= 0 ? 1 : (totalItems + safePageSize - 1) / safePageSize;
        int pageIndex = Math.Clamp(requestedPage, 0, totalPages - 1);
        int startIndex = pageIndex * safePageSize;
        int count = Math.Max(0, Math.Min(safePageSize, totalItems - startIndex));
        return (pageIndex, totalPages, startIndex, count);
    }

    private void ClearHitboxes()
    {
        PanelBounds = Rectangle.Empty;
        PrevButtonBounds = Rectangle.Empty;
        NextButtonBounds = Rectangle.Empty;
    }

    private static void DrawPagerButton(SpriteBatch b, SpriteFont font, Rectangle rect, string glyph, bool isHovered)
    {
        Texture2D pixel = Game1.staminaRect;
        Color borderColor = isHovered ? new Color(214, 152, 24) : new Color(116, 78, 42);
        Color fillColor = isHovered ? new Color(255, 244, 206) : new Color(240, 218, 174);

        b.Draw(pixel, new Rectangle(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2), borderColor);
        b.Draw(pixel, rect, fillColor);

        float scale = 0.76f;
        Vector2 size = font.MeasureString(glyph) * scale;
        float tx = rect.X + (rect.Width - size.X) * 0.5f;
        float ty = rect.Y + (rect.Height - size.Y) * 0.5f - 1f;
        Utility.drawTextWithShadow(b, glyph, font, new Vector2(tx, ty), new Color(72, 42, 18), scale);
    }

    private static string FormatKeyLabel(GhButton button)
    {
        return button switch
        {
            GhButton.OemOpenBrackets => "[",
            GhButton.OemCloseBrackets => "]",
            GhButton.OemComma => ",",
            GhButton.OemPeriod => ".",
            GhButton.OemMinus => "-",
            GhButton.OemPlus => "+",
            GhButton.PageUp => "PgUp",
            GhButton.PageDown => "PgDn",
            _ => button.ToString()
        };
    }

    private static string GetDirectionTag(Point from, Point to)
    {
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (Math.Abs(dx) <= 2 && Math.Abs(dy) <= 2)
            return ModI18n.Get("dir.here", "Here");

        string ns = dy < -2 ? "n" : dy > 2 ? "s" : "";
        string ew = dx < -2 ? "w" : dx > 2 ? "e" : "";
        string code = ns + ew;
        return ModI18n.Get($"dir.{code}", code.ToUpperInvariant());
    }

    private static string TruncateToWidth(string text, SpriteFont font, float scale, int maxPixelWidth)
    {
        if (string.IsNullOrEmpty(text) || maxPixelWidth <= 0)
            return text;

        if (font.MeasureString(text).X * scale <= maxPixelWidth)
            return text;

        const string ellipsis = "..";
        int lo = 1;
        int hi = text.Length - 1;
        int best = 1;

        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            string candidate = text.Substring(0, mid) + ellipsis;
            if (font.MeasureString(candidate).X * scale <= maxPixelWidth)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return text.Substring(0, best) + ellipsis;
    }
}

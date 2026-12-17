using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace NPCMapLocations;

internal sealed class HudTrackerRenderer
{
    private const int PanelWidth = 316;
    private const int Padding = 14;
    private const int RowHeight = 28;
    private const int IconSize = 22;

    public void RenderHud(SpriteBatch b, IReadOnlyList<TrackedNpc> npcs, ModConfig config)
    {
        if (!config.ShowMinimap || !Game1.hasLoadedGame || Game1.player == null || Game1.currentLocation == null)
            return;

        if (!Game1.displayHUD || Game1.eventUp || Game1.activeClickableMenu != null)
            return;

        GameLocation playerLoc = Game1.currentLocation;
        Point playerTile = Game1.player.TilePoint;
        int maxEntries = Math.Clamp(config.MaxMinimapEntries, 3, 20);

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
            .Take(maxEntries)
            .ToList();

        int visibleRows = Math.Max(1, prioritized.Count);
        int headerHeight = 32;
        int footerHeight = 24;
        int panelHeight = Padding * 2 + headerHeight + visibleRows * RowHeight + footerHeight;

        int x = Math.Max(8, config.MinimapX);
        int y = Math.Max(8, config.MinimapY);

        // Avoid overlapping the vanilla mine/volcano floor counter drawn at the top-left corner.
        if ((playerLoc is MineShaft || playerLoc is VolcanoDungeon) && x < 140 && y < 92)
            y = 92;

        // Clamp within UI viewport
        if (x + PanelWidth > Game1.uiViewport.Width - 8)
            x = Math.Max(8, Game1.uiViewport.Width - PanelWidth - 8);
        if (y + panelHeight > Game1.uiViewport.Height - 8)
            y = Math.Max(8, Game1.uiViewport.Height - panelHeight - 8);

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
        int curY = y + Padding;
        string locName = Truncate(NpcTracker.GetFriendlyLocationName(playerLoc), 18);
        string title = $"NPC Tracker - {locName}";
        Utility.drawTextWithShadow(b, title, font, new Vector2(x + Padding, curY), Game1.textColor, 0.85f);
        curY += headerHeight - 4;

        // Divider line
        b.Draw(Game1.staminaRect, new Rectangle(x + Padding, curY, PanelWidth - Padding * 2, 2), new Color(160, 118, 74) * 0.7f);
        curY += 6;

        if (prioritized.Count == 0)
        {
            Utility.drawTextWithShadow(b, "No villagers tracked", font, new Vector2(x + Padding, curY), Color.DimGray, 0.8f);
            curY += RowHeight;
        }
        else
        {
            foreach (var item in prioritized)
            {
                var entry = item.Entry;
                var iconRect = new Rectangle(x + Padding, curY + 2, IconSize, IconSize);
                b.Draw(Game1.staminaRect, new Rectangle(iconRect.X - 1, iconRect.Y - 1, iconRect.Width + 2, iconRect.Height + 2), new Color(84, 52, 28));
                MapOverlayRenderer.DrawNpcHead(b, entry.Npc, iconRect, config.UseSpriteMugshots);

                string badge = entry.HasActiveQuest ? "[!] " : entry.IsBirthday ? "[B] " : "";
                string info;
                Color textColor;

                if (item.SameLocation)
                {
                    int tiles = (int)Math.Round(Math.Sqrt(item.DistSq));
                    string dir = GetDirectionTag(playerTile, entry.Tile);
                    info = $"{badge}{entry.DisplayName} ({dir} {tiles}t)";
                    textColor = new Color(32, 108, 42);
                }
                else
                {
                    info = $"{badge}{entry.DisplayName} - {entry.LocationDisplayName}";
                    textColor = entry.HasActiveQuest
                        ? new Color(168, 92, 0)
                        : entry.IsBirthday
                            ? new Color(165, 42, 96)
                            : Game1.textColor;
                }

                info = Truncate(info, 28);
                Utility.drawTextWithShadow(b, info, font, new Vector2(x + Padding + IconSize + 8, curY + 2), textColor, 0.78f);
                curY += RowHeight;
            }
        }

        string footer = $"[{config.ToggleKey}] Toggle  |  {npcs.Count} tracked";
        Utility.drawTextWithShadow(b, footer, font, new Vector2(x + Padding, y + panelHeight - Padding - 18), new Color(110, 78, 48), 0.72f);
    }

    private static string GetDirectionTag(Point from, Point to)
    {
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (Math.Abs(dx) <= 2 && Math.Abs(dy) <= 2)
            return "Here";

        string ns = dy < -2 ? "N" : dy > 2 ? "S" : "";
        string ew = dx < -2 ? "W" : dx > 2 ? "E" : "";
        return ns + ew;
    }

    private static string Truncate(string text, int maxChars)
    {
        if (text.Length <= maxChars)
            return text;
        return text.Substring(0, Math.Max(1, maxChars - 2)) + "..";
    }
}

using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NPCMapLocations;

internal sealed class MapOverlayRenderer
{
    internal const int MarkerSize = 30;
    private const int HalfMarker = MarkerSize / 2;
    private const int BorderThickness = 2;
    private const int ViewportPadding = 4;
    // 30px portrait + 4px outer border (2px each side) + 4px clean breathing gap = 38px center-to-center.
    internal const int MinMarkerSpacing = MarkerSize + BorderThickness * 2 + 4;
    private const int FallbackSpacing = MarkerSize + BorderThickness * 2;
    private const int TightFallbackSpacing = MarkerSize;

    private static readonly Point[] SpiralHalfStepOffsets = BuildSpiralOffsets(maxSteps: 10);

    private static readonly Rectangle QuestExclamationSource = new(395, 497, 3, 8);
    private static readonly Rectangle GiftIconSource = new(147, 412, 10, 11);

    internal readonly record struct TooltipNpcInfo(
        string DisplayName,
        bool IsMet,
        int Hearts,
        string LocationDisplayName,
        bool IsBirthday,
        bool HasActiveQuest);

    private readonly List<(TrackedNpc Entry, Rectangle Bounds)> _drawnMarkers = new();

    public void RenderOnMap(
        SpriteBatch b,
        IClickableMenu activeMenu,
        MapPage mapPage,
        IReadOnlyList<TrackedNpc> npcs,
        ModConfig config,
        string? vanillaHoverText = null,
        bool suppressMapTooltip = false)
    {
        _drawnMarkers.Clear();
        var hovered = new List<(TrackedNpc Entry, Rectangle Bounds)>();

        if (mapPage.mapRegion != null && npcs.Count > 0)
        {
            string regionId = mapPage.mapRegion.Id;
            Rectangle mapBounds = mapPage.mapBounds;
            // Stardew 1.6 MapRegion.GetMapPixelBounds() stores screen-space (X, Y) but divides (Width, Height) by 4,
            // while MapAreaPosition.GetMapPixelPosition() returns 4x screen pixels relative to (mapBounds.X, mapBounds.Y).
            int mapScreenWidth = mapBounds.Width * 4;
            int mapScreenHeight = mapBounds.Height * 4;
            int margin = HalfMarker + BorderThickness + ViewportPadding;
            int minX = mapBounds.Left + margin;
            int maxX = Math.Max(minX, mapBounds.Left + mapScreenWidth - margin);
            int minY = mapBounds.Top + margin;
            int maxY = Math.Max(minY, mapBounds.Top + mapScreenHeight - margin);
            var clampBounds = new Rectangle(minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY));

            // Filter to this map region and sort deterministically so markers never jitter between refresh ticks.
            var regionEntries = new List<(TrackedNpc Entry, Point Anchor)>();
            foreach (var entry in npcs)
            {
                if (entry.MapPixelPosition == null || !string.Equals(entry.MapRegionId, regionId, StringComparison.OrdinalIgnoreCase))
                    continue;

                int anchorX = mapBounds.X + (int)MathF.Round(entry.MapPixelPosition.Value.X);
                int anchorY = mapBounds.Y + (int)MathF.Round(entry.MapPixelPosition.Value.Y);
                regionEntries.Add((entry, new Point(anchorX, anchorY)));
            }

            if (regionEntries.Count > 0)
            {
                regionEntries.Sort((a, bItem) =>
                {
                    int cmp = bItem.Entry.HasActiveQuest.CompareTo(a.Entry.HasActiveQuest);
                    if (cmp != 0) return cmp;
                    cmp = bItem.Entry.IsBirthday.CompareTo(a.Entry.IsBirthday);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Entry.Name, bItem.Entry.Name, StringComparison.OrdinalIgnoreCase);
                });

                var anchors = new List<Point>(regionEntries.Count);
                for (int i = 0; i < regionEntries.Count; i++)
                    anchors.Add(regionEntries[i].Anchor);

                List<Point> placedCenters = ComputeMarkerPositions(anchors, clampBounds, MinMarkerSpacing);

                for (int i = 0; i < regionEntries.Count; i++)
                {
                    Point center = placedCenters[i];
                    var rect = new Rectangle(center.X - HalfMarker, center.Y - HalfMarker, MarkerSize, MarkerSize);
                    _drawnMarkers.Add((regionEntries[i].Entry, rect));
                }

                int mouseX = Game1.getMouseX(true);
                int mouseY = Game1.getMouseY(true);

                // First draw non-hovered markers, then hovered markers on top so hovered faces are never occluded.
                foreach (var item in _drawnMarkers)
                {
                    if (item.Bounds.Contains(mouseX, mouseY))
                        hovered.Add(item);
                    else
                        DrawNpcMarker(b, item.Entry, item.Bounds, isHovered: false, config);
                }

                foreach (var item in hovered)
                {
                    DrawNpcMarker(b, item.Entry, item.Bounds, isHovered: true, config);
                }
            }
        }

        // Draw at most ONE unified tooltip cleanly above all NPC markers (avoiding vanilla/NPC tooltip overlap).
        bool drewTooltip = false;
        if (!suppressMapTooltip)
        {
            var hoveredInfos = new List<TooltipNpcInfo>(hovered.Count);
            for (int i = 0; i < hovered.Count; i++)
            {
                var entry = hovered[i].Entry;
                hoveredInfos.Add(new TooltipNpcInfo(
                    entry.DisplayName,
                    entry.IsMet,
                    entry.Hearts,
                    entry.LocationDisplayName,
                    entry.IsBirthday,
                    entry.HasActiveQuest));
            }

            string tooltipText = BuildTooltipText(
                hoveredInfos,
                vanillaHoverText,
                LocalizedContentManager.CurrentLanguageCode);

            if (!string.IsNullOrEmpty(tooltipText))
            {
                IClickableMenu.drawHoverText(b, tooltipText, Game1.smallFont);
                drewTooltip = true;
            }
        }

        // Keep cursor rendered above our custom map markers and unified tooltip.
        if (_drawnMarkers.Count > 0 || drewTooltip)
        {
            activeMenu.drawMouse(b);
        }
    }

    internal static string BuildTooltipText(
        IReadOnlyList<TooltipNpcInfo> hoveredNpcs,
        string? vanillaHoverText,
        LocalizedContentManager.LanguageCode language)
    {
        string[] vanillaLines = NormalizeTooltipLines(vanillaHoverText);

        if (hoveredNpcs.Count == 0)
            return vanillaLines.Length == 0 ? string.Empty : string.Join('\n', vanillaLines);

        string locationLabel = ModI18n.Get("tooltip.location", "  Location: ", language);
        string birthdayBadge = ModI18n.Get("tooltip.birthday", "  [Birthday!]", language);
        string questBadge = ModI18n.Get("tooltip.quest", "  [Quest!]", language);

        bool allMatchVanillaHeader = vanillaLines.Length > 0;
        if (allMatchVanillaHeader)
        {
            string vanillaHeader = vanillaLines[0];
            for (int i = 0; i < hoveredNpcs.Count; i++)
            {
                string npcLoc = (hoveredNpcs[i].LocationDisplayName ?? string.Empty).Trim();
                if (!string.Equals(npcLoc, vanillaHeader, StringComparison.OrdinalIgnoreCase))
                {
                    allMatchVanillaHeader = false;
                    break;
                }
            }
        }

        var sb = new StringBuilder();
        for (int i = 0; i < hoveredNpcs.Count; i++)
        {
            var entry = hoveredNpcs[i];
            if (i > 0)
                sb.Append('\n');

            sb.Append(entry.DisplayName);
            if (entry.IsMet)
            {
                sb.Append(entry.Hearts == 1
                    ? ModI18n.FormatFor(language, "tooltip.heart_single", " (1 Heart)", entry.Hearts)
                    : ModI18n.FormatFor(language, "tooltip.heart_plural", " ({0} Hearts)", entry.Hearts));
            }

            if (entry.IsBirthday)
                sb.Append(birthdayBadge);
            if (entry.HasActiveQuest)
                sb.Append(questBadge);

            string npcLoc = (entry.LocationDisplayName ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(npcLoc))
            {
                sb.Append('\n');
                sb.Append(locationLabel).Append(npcLoc);
            }
        }

        if (vanillaLines.Length > 0)
        {
            if (allMatchVanillaHeader)
            {
                // Location name is already shown under the NPC; keep only extra vanilla details (e.g. open hours).
                if (vanillaLines.Length > 1)
                {
                    if (hoveredNpcs.Count > 1)
                        sb.Append('\n');

                    for (int i = 1; i < vanillaLines.Length; i++)
                    {
                        sb.Append('\n');
                        if (hoveredNpcs.Count == 1)
                            sb.Append("  ");
                        sb.Append(vanillaLines[i]);
                    }
                }
            }
            else
            {
                sb.Append("\n\n");
                for (int i = 0; i < vanillaLines.Length; i++)
                {
                    if (i > 0)
                        sb.Append('\n');
                    sb.Append(vanillaLines[i]);
                }
            }
        }

        return sb.ToString();
    }

    private static string[] NormalizeTooltipLines(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Array.Empty<string>();

        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] rawLines = normalized.Split('\n');
        var lines = new List<string>(rawLines.Length);
        for (int i = 0; i < rawLines.Length; i++)
        {
            string trimmed = rawLines[i].Trim();
            if (!string.IsNullOrEmpty(trimmed))
                lines.Add(trimmed);
        }

        return lines.Count == 0 ? Array.Empty<string>() : lines.ToArray();
    }

    internal static List<Point> ComputeMarkerPositions(
        IReadOnlyList<Point> anchors,
        Rectangle clampBounds,
        int preferredSpacing = MinMarkerSpacing)
    {
        var result = new List<Point>(anchors.Count);
        if (anchors.Count == 0)
            return result;

        int minX = clampBounds.Left;
        int maxX = clampBounds.Right;
        int minY = clampBounds.Top;
        int maxY = clampBounds.Bottom;

        int[] spacingTiers = preferredSpacing > FallbackSpacing
            ? new[] { preferredSpacing, FallbackSpacing, TightFallbackSpacing }
            : new[] { preferredSpacing, TightFallbackSpacing };

        for (int i = 0; i < anchors.Count; i++)
        {
            int ax = Math.Clamp(anchors[i].X, minX, maxX);
            int ay = Math.Clamp(anchors[i].Y, minY, maxY);

            Point chosen = new(ax, ay);
            bool found = false;

            for (int tier = 0; tier < spacingTiers.Length && !found; tier++)
            {
                int spacing = spacingTiers[tier];
                if (!HasCollision(ax, ay, result, spacing))
                {
                    chosen = new Point(ax, ay);
                    found = true;
                    break;
                }

                if (TryFindNearestFreeSlot(ax, ay, minX, maxX, minY, maxY, result, spacing, out Point freeSlot))
                {
                    chosen = freeSlot;
                    found = true;
                }
            }

            result.Add(chosen);
        }

        return result;
    }

    private static bool TryFindNearestFreeSlot(
        int ax,
        int ay,
        int minX,
        int maxX,
        int minY,
        int maxY,
        List<Point> placed,
        int spacing,
        out Point best)
    {
        Point bestCandidate = default;
        long bestDistSq = long.MaxValue;
        bool found = false;

        void Consider(int rawX, int rawY)
        {
            int cx = Math.Clamp(rawX, minX, maxX);
            int cy = Math.Clamp(rawY, minY, maxY);
            long dx = cx - ax;
            long dy = cy - ay;
            long distSq = dx * dx + dy * dy;

            if (distSq > bestDistSq)
                return;

            if (distSq == bestDistSq && found)
            {
                if (cy > bestCandidate.Y || (cy == bestCandidate.Y && cx >= bestCandidate.X))
                    return;
            }

            if (HasCollision(cx, cy, placed, spacing))
                return;

            bestCandidate = new Point(cx, cy);
            bestDistSq = distSq;
            found = true;
        }

        // 1. Exact tangent snaps adjacent to nearby placed markers (minimizes displacement for nearby houses).
        int nearRange = spacing * 3;
        for (int i = 0; i < placed.Count; i++)
        {
            Point p = placed[i];
            if (Math.Abs(p.X - ax) > nearRange || Math.Abs(p.Y - ay) > nearRange)
                continue;

            Consider(p.X + spacing, ay);
            Consider(p.X - spacing, ay);
            Consider(ax, p.Y + spacing);
            Consider(ax, p.Y - spacing);

            Consider(p.X + spacing, p.Y);
            Consider(p.X - spacing, p.Y);
            Consider(p.X, p.Y + spacing);
            Consider(p.X, p.Y - spacing);

            Consider(p.X + spacing, p.Y - spacing);
            Consider(p.X - spacing, p.Y - spacing);
            Consider(p.X + spacing, p.Y + spacing);
            Consider(p.X - spacing, p.Y + spacing);
        }

        // 2. Expanding spiral half-step search around the anchor so dense clusters pack compactly in all directions.
        int halfStep = Math.Max(1, spacing / 2);
        for (int i = 0; i < SpiralHalfStepOffsets.Length; i++)
        {
            Point o = SpiralHalfStepOffsets[i];
            int dx = o.X * halfStep;
            int dy = o.Y * halfStep;
            long idealDistSq = (long)dx * dx + (long)dy * dy;
            // Once even unclamped radial distance exceeds our best found slot by a full spacing, we can stop.
            if (found && idealDistSq > bestDistSq + (long)spacing * spacing)
                break;

            Consider(ax + dx, ay + dy);
        }

        best = bestCandidate;
        return found;
    }

    private static bool HasCollision(int cx, int cy, List<Point> placed, int spacing)
    {
        for (int i = 0; i < placed.Count; i++)
        {
            if (Math.Abs(cx - placed[i].X) < spacing && Math.Abs(cy - placed[i].Y) < spacing)
                return true;
        }

        return false;
    }

    private static Point[] BuildSpiralOffsets(int maxSteps)
    {
        var list = new List<Point>((maxSteps * 2 + 1) * (maxSteps * 2 + 1));
        for (int dy = -maxSteps; dy <= maxSteps; dy++)
        {
            for (int dx = -maxSteps; dx <= maxSteps; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                list.Add(new Point(dx, dy));
            }
        }

        list.Sort((a, b) =>
        {
            int da = a.X * a.X + a.Y * a.Y;
            int db = b.X * b.X + b.Y * b.Y;
            int cmp = da.CompareTo(db);
            if (cmp != 0) return cmp;
            cmp = a.Y.CompareTo(b.Y);
            return cmp != 0 ? cmp : a.X.CompareTo(b.X);
        });

        return list.ToArray();
    }

    internal static void DrawNpcMarker(SpriteBatch b, TrackedNpc entry, Rectangle bounds, bool isHovered, ModConfig config)
    {
        Texture2D pixel = Game1.staminaRect;

        // Soft drop shadow
        b.Draw(pixel, new Rectangle(bounds.X + 2, bounds.Y + 3, bounds.Width, bounds.Height), Color.Black * 0.45f);

        // Outer border (bright gold on hover/quest, pink-gold on birthday, warm brown normally)
        Color borderColor = isHovered
            ? new Color(255, 232, 96)
            : entry.HasActiveQuest
                ? new Color(255, 210, 64)
                : entry.IsBirthday
                    ? new Color(255, 130, 175)
                    : new Color(84, 52, 28);

        int border = isHovered ? BorderThickness + 1 : BorderThickness;
        b.Draw(pixel, new Rectangle(bounds.X - border, bounds.Y - border, bounds.Width + border * 2, bounds.Height + border * 2), borderColor);
        b.Draw(pixel, bounds, new Color(245, 224, 182));

        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
        DrawNpcHead(b, entry.Npc, inner, config.UseSpriteMugshots);

        if (config.ShowQuests && entry.HasActiveQuest && Game1.mouseCursors != null)
        {
            var badgeBg = new Rectangle(bounds.Right - 10, bounds.Top - 6, 12, 18);
            b.Draw(pixel, badgeBg, new Color(60, 32, 12) * 0.9f);
            b.Draw(
                Game1.mouseCursors,
                new Vector2(bounds.Right - 7, bounds.Top - 5),
                QuestExclamationSource,
                Color.White,
                0f,
                Vector2.Zero,
                2f,
                SpriteEffects.None,
                1f);
        }

        if (entry.IsBirthday && Game1.mouseCursors != null)
        {
            b.Draw(
                Game1.mouseCursors,
                new Vector2(bounds.Left - 5, bounds.Top - 6),
                GiftIconSource,
                Color.White,
                0f,
                Vector2.Zero,
                1.6f,
                SpriteEffects.None,
                1f);
        }
    }

    internal static void DrawNpcHead(SpriteBatch b, NPC npc, Rectangle dest, bool preferSpriteMugshot)
    {
        if (!preferSpriteMugshot && npc.Portrait != null)
        {
            b.Draw(npc.Portrait, dest, new Rectangle(0, 0, 64, 64), Color.White);
            return;
        }

        Texture2D? spriteTex = npc.Sprite?.Texture;
        if (spriteTex != null)
        {
            Rectangle mug = npc.getMugShotSourceRect();
            if (mug.Width > 0 && mug.Height > 0)
            {
                b.Draw(spriteTex, dest, mug, Color.White);
                return;
            }
        }

        if (npc.Portrait != null)
        {
            b.Draw(npc.Portrait, dest, new Rectangle(0, 0, 64, 64), Color.White);
        }
    }
}

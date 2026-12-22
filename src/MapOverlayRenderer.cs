using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NPCMapLocations;

internal sealed class MapOverlayRenderer
{
    private const int MarkerSize = 34;
    private const int HalfMarker = MarkerSize / 2;
    private const int ClusterBucketSize = 18;

    private static readonly Point[] ClusterOffsets =
    {
        Point.Zero,
        new Point(16, -12),
        new Point(-16, -12),
        new Point(16, 12),
        new Point(-16, 12),
        new Point(0, -20),
        new Point(0, 20),
        new Point(24, 0),
        new Point(-24, 0)
    };

    private static readonly Rectangle QuestExclamationSource = new(395, 497, 3, 8);
    private static readonly Rectangle GiftIconSource = new(147, 412, 10, 11);

    private readonly List<(TrackedNpc Entry, Rectangle Bounds)> _drawnMarkers = new();

    public void RenderOnMap(SpriteBatch b, IClickableMenu activeMenu, MapPage mapPage, IReadOnlyList<TrackedNpc> npcs, ModConfig config)
    {
        if (mapPage.mapRegion == null || npcs.Count == 0)
            return;

        string regionId = mapPage.mapRegion.Id;
        Rectangle mapBounds = mapPage.mapBounds;
        // Stardew 1.6 MapRegion.GetMapPixelBounds() stores screen-space (X, Y) but divides (Width, Height) by 4,
        // while MapAreaPosition.GetMapPixelPosition() returns 4x screen pixels relative to (mapBounds.X, mapBounds.Y).
        int mapScreenWidth = mapBounds.Width * 4;
        int mapScreenHeight = mapBounds.Height * 4;
        int minX = mapBounds.Left + HalfMarker;
        int maxX = Math.Max(minX, mapBounds.Left + mapScreenWidth - HalfMarker);
        int minY = mapBounds.Top + HalfMarker;
        int maxY = Math.Max(minY, mapBounds.Top + mapScreenHeight - HalfMarker);

        _drawnMarkers.Clear();
        var clusterCounts = new Dictionary<(int Bx, int By), int>();

        int mouseX = Game1.getMouseX(true);
        int mouseY = Game1.getMouseY(true);

        foreach (var entry in npcs)
        {
            if (entry.MapPixelPosition == null || !string.Equals(entry.MapRegionId, regionId, StringComparison.OrdinalIgnoreCase))
                continue;

            int baseX = mapBounds.X + (int)MathF.Round(entry.MapPixelPosition.Value.X);
            int baseY = mapBounds.Y + (int)MathF.Round(entry.MapPixelPosition.Value.Y);

            var bucket = (baseX / ClusterBucketSize, baseY / ClusterBucketSize);
            clusterCounts.TryGetValue(bucket, out int slotIndex);
            clusterCounts[bucket] = slotIndex + 1;

            Point offset = ClusterOffsets[slotIndex % ClusterOffsets.Length];
            int ring = slotIndex / ClusterOffsets.Length;
            int centerX = baseX + offset.X * (1 + ring);
            int centerY = baseY + offset.Y * (1 + ring);

            // Clamp within visible map bounds with slight margin.
            centerX = Math.Clamp(centerX, minX, maxX);
            centerY = Math.Clamp(centerY, minY, maxY);

            var rect = new Rectangle(centerX - HalfMarker, centerY - HalfMarker, MarkerSize, MarkerSize);
            _drawnMarkers.Add((entry, rect));
        }

        // First draw non-hovered markers, then hovered markers on top so hovered faces are never occluded.
        var hovered = new List<(TrackedNpc Entry, Rectangle Bounds)>();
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

        // Draw crisp Stardew tooltip for hovered NPC(s).
        if (hovered.Count > 0)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < hovered.Count; i++)
            {
                var entry = hovered[i].Entry;
                if (i > 0)
                    sb.AppendLine();

                sb.Append(entry.DisplayName);
                if (entry.IsMet)
                    sb.Append($" ({entry.Hearts} Hearts)");

                sb.AppendLine();
                sb.Append("  Location: ").Append(entry.LocationDisplayName);

                if (entry.IsBirthday)
                    sb.Append("  [Birthday!]");
                if (entry.HasActiveQuest)
                    sb.Append("  [Quest!]");
            }

            IClickableMenu.drawHoverText(b, sb.ToString(), Game1.smallFont);
        }

        // Keep cursor rendered above our custom map markers and tooltip.
        activeMenu.drawMouse(b);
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

        b.Draw(pixel, new Rectangle(bounds.X - 2, bounds.Y - 2, bounds.Width + 4, bounds.Height + 4), borderColor);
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

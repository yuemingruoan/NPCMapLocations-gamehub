using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Quests;
using StardewValley.WorldMaps;

namespace NPCMapLocations;

internal sealed class NpcTracker
{
    private readonly List<TrackedNpc> _tracked = new();
    private readonly HashSet<string> _questTargets = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<TrackedNpc> Tracked => _tracked;

    public void Clear()
    {
        _tracked.Clear();
        _questTargets.Clear();
    }

    public void Refresh(ModConfig config)
    {
        _tracked.Clear();
        _questTargets.Clear();

        if (!Game1.hasLoadedGame || Game1.player == null)
            return;

        CollectQuestTargets();

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var player = Game1.player;

        Utility.ForEachVillager(npc =>
        {
            if (npc == null || string.IsNullOrWhiteSpace(npc.Name))
                return true;

            if (!seenNames.Add(npc.Name))
                return true;

            if (npc is Monster)
                return true;

            if (!config.ShowHiddenVillagers && (npc.IsInvisible || !IsSocialVillager(npc)))
                return true;

            bool isMet = player.friendshipData.ContainsKey(npc.Name);
            if (config.OnlyMetNpcs && !isMet)
                return true;

            var loc = npc.currentLocation;
            if (loc == null)
                return true;

            Point tile = npc.TilePoint;
            ResolveMapPosition(loc, tile, out string? regionId, out Vector2? mapPixel);

            string locDisplay = GetFriendlyLocationName(loc);
            bool hasQuest = config.ShowQuests && _questTargets.Contains(npc.Name);
            bool isBirthday = npc.isBirthday();
            int hearts = isMet ? player.getFriendshipHeartLevelForNPC(npc.Name) : 0;

            _tracked.Add(new TrackedNpc(
                npc,
                loc,
                locDisplay,
                tile,
                regionId,
                mapPixel,
                hasQuest,
                isBirthday,
                isMet,
                hearts));

            return true;
        }, includeEventActors: false);

        _tracked.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
    }

    private void CollectQuestTargets()
    {
        var quests = Game1.player?.questLog;
        if (quests == null)
            return;

        foreach (var quest in quests)
        {
            if (quest == null || quest.completed.Value)
                continue;

            if (quest is ItemDeliveryQuest delivery && !string.IsNullOrWhiteSpace(delivery.target.Value))
            {
                _questTargets.Add(delivery.target.Value);
            }
        }
    }

    private static bool IsSocialVillager(NPC npc)
    {
        if (npc.CanSocialize)
            return true;

        if (Game1.characterData != null && Game1.characterData.TryGetValue(npc.Name, out var data))
        {
            if (string.Equals(data.CanSocialize, "FALSE", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        return npc.IsVillager;
    }

    private static void ResolveMapPosition(GameLocation location, Point tile, out string? regionId, out Vector2? mapPixel)
    {
        regionId = null;
        mapPixel = null;

        try
        {
            var pos = WorldMapManager.GetPositionData(location, tile);
            if (!pos.HasValue && !string.IsNullOrWhiteSpace(location.parentLocationName?.Value))
            {
                var parent = Game1.getLocationFromName(location.parentLocationName.Value);
                if (parent != null)
                    pos = WorldMapManager.GetPositionData(parent, Point.Zero);
            }

            if (pos.HasValue)
            {
                regionId = pos.Value.Data.Region.Id;
                mapPixel = pos.Value.GetMapPixelPosition();
            }
        }
        catch
        {
            // Ignore unmapped modded/generated locations cleanly.
        }
    }

    public static string GetFriendlyLocationName(GameLocation location)
    {
        string? display = location.DisplayName;
        if (!string.IsNullOrWhiteSpace(display))
            return display;

        string? fallback = location.GetDisplayName();
        if (!string.IsNullOrWhiteSpace(fallback))
            return fallback;

        return location.NameOrUniqueName ?? location.Name ?? "Unknown";
    }
}

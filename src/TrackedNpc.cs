using Microsoft.Xna.Framework;
using StardewValley;

namespace NPCMapLocations;

internal sealed class TrackedNpc
{
    public NPC Npc { get; }
    public string Name { get; }
    public string DisplayName { get; }
    public GameLocation Location { get; }
    public string LocationDisplayName { get; }
    public Point Tile { get; }
    public string? MapRegionId { get; }
    public Vector2? MapPixelPosition { get; }
    public bool HasActiveQuest { get; }
    public bool IsBirthday { get; }
    public bool IsMet { get; }
    public int Hearts { get; }

    public TrackedNpc(
        NPC npc,
        GameLocation location,
        string locationDisplayName,
        Point tile,
        string? mapRegionId,
        Vector2? mapPixelPosition,
        bool hasActiveQuest,
        bool isBirthday,
        bool isMet,
        int hearts)
    {
        Npc = npc;
        Name = npc.Name;
        DisplayName = string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName;
        Location = location;
        LocationDisplayName = locationDisplayName;
        Tile = tile;
        MapRegionId = mapRegionId;
        MapPixelPosition = mapPixelPosition;
        HasActiveQuest = hasActiveQuest;
        IsBirthday = isBirthday;
        IsMet = isMet;
        Hearts = hearts;
    }
}

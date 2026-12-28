using System.Text;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Quests;
using StardewValley.WorldMaps;

namespace NPCMapLocations;

internal sealed class NpcTracker
{
    private static readonly Dictionary<string, (string En, string Zh)> KnownInternalLocationNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SebastianRoom"] = ("Sebastian's Room", "塞巴斯蒂安的房间"),
        ["HarveyRoom"] = ("Harvey's Room", "哈维的房间"),
        ["Sunroom"] = ("Caroline's Sunroom", "卡洛琳的温室"),
        ["WizardHouseBasement"] = ("Wizard's Basement", "法师塔地下室"),
        ["BathHouse_Entry"] = ("Spa Entrance", "温泉入口"),
        ["BathHouse_Pool"] = ("Spa Pool", "温泉泳池"),
        ["BathHouse_MensLocker"] = ("Men's Locker Room", "温泉男更衣室"),
        ["BathHouse_WomensLocker"] = ("Women's Locker Room", "温泉女更衣室"),
        ["Cellar"] = ("Cellar", "地窖"),
        ["Backwoods"] = ("Backwoods", "深山小路"),
        ["Railroad"] = ("Railroad", "铁路"),
        ["Summit"] = ("The Summit", "山顶"),
        ["Tunnel"] = ("Tunnel", "隧道"),
        ["BusStop"] = ("Bus Stop", "巴士站"),
        ["Sewer"] = ("The Sewers", "下水道"),
        ["BugLand"] = ("Mutant Bug Lair", "变异虫穴"),
        ["WitchSwamp"] = ("Witch's Swamp", "女巫沼泽"),
        ["WitchHut"] = ("Witch's Hut", "女巫小屋"),
        ["WitchWarpCave"] = ("Witch's Cave", "女巫洞穴"),
        ["SkullCave"] = ("Skull Cavern", "头骨山洞"),
        ["Club"] = ("Casino", "赌场"),
        ["SandyHouse"] = ("Oasis", "绿洲商店"),
        ["Tent"] = ("Linus's Tent", "莱纳斯的帐篷"),
        ["Trailer"] = ("Trailer", "拖车"),
        ["Trailer_Big"] = ("Pam's House", "潘姆的家"),
        ["ScienceHouse"] = ("Carpenter's Shop", "木匠的商店"),
        ["AnimalShop"] = ("Marnie's Ranch", "玛妮的牧场"),
        ["SeedShop"] = ("Pierre's General Store", "皮埃尔的杂货店"),
        ["Saloon"] = ("Stardrop Saloon", "星之果实餐吧"),
        ["ArchaeologyHouse"] = ("Museum", "博物馆"),
        ["ManorHouse"] = ("Mayor's Manor", "镇长的庄园"),
        ["Hospital"] = ("Harvey's Clinic", "哈维的诊所"),
        ["Blacksmith"] = ("Blacksmith", "铁匠铺"),
        ["FishShop"] = ("Fish Shop", "鱼店"),
        ["AdventureGuild"] = ("Adventurer's Guild", "探险家公会"),
        ["JojaMart"] = ("JojaMart", "Joja超市"),
        ["CommunityCenter"] = ("Community Center", "社区中心"),
        ["MovieTheater"] = ("Movie Theater", "电影院"),
        ["Greenhouse"] = ("Greenhouse", "温室"),
        ["FarmCave"] = ("Farm Cave", "农场山洞"),
        ["FarmHouse"] = ("Farmhouse", "农舍"),
        ["BoatTunnel"] = ("Willy's Back Room", "船屋"),
        ["IslandHut"] = ("Leo's Hut", "雷欧的小屋"),
        ["LeoTreeHouse"] = ("Leo's Treehouse", "雷欧的树屋"),
        ["IslandFieldOffice"] = ("Island Field Office", "姜岛考古帐篷"),
        ["IslandFarmHouse"] = ("Island Farmhouse", "姜岛农舍"),
        ["IslandFarmCave"] = ("Island Cave", "姜岛山洞"),
        ["QiNutRoom"] = ("Qi's Walnut Room", "齐先生的核桃房"),
        ["Caldera"] = ("Volcano Caldera", "火山口"),
    };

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
            ResolveMapPosition(loc, tile, out string? regionId, out Vector2? mapPixel, out string? worldMapScrollText);

            string locDisplay = GetFriendlyLocationName(loc, worldMapScrollText);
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

    private static void ResolveMapPosition(
        GameLocation location,
        Point tile,
        out string? regionId,
        out Vector2? mapPixel,
        out string? worldMapScrollText)
    {
        regionId = null;
        mapPixel = null;
        worldMapScrollText = null;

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
                worldMapScrollText = pos.Value.GetScrollText();
            }
        }
        catch
        {
            // Ignore unmapped modded/generated locations cleanly.
        }
    }

    public static string GetFriendlyLocationName(GameLocation location, string? worldMapScrollText = null)
    {
        string? explicitDisplay = null;
        try
        {
            explicitDisplay = location.GetDisplayName();
        }
        catch
        {
            // Ignore unexpected content lookup failures on custom/modded locations.
        }

        string? rawName = !string.IsNullOrWhiteSpace(location.Name)
            ? location.Name
            : location.NameOrUniqueName;

        string? parentDisplay = null;
        try
        {
            GameLocation? parent = location.GetParentLocation();
            if (parent == null && !string.IsNullOrWhiteSpace(location.parentLocationName?.Value))
                parent = Game1.getLocationFromName(location.parentLocationName.Value);

            if (parent != null)
                parentDisplay = parent.GetDisplayName();
        }
        catch
        {
            // Ignore parent lookup issues.
        }

        if (string.IsNullOrWhiteSpace(explicitDisplay) && string.IsNullOrWhiteSpace(worldMapScrollText))
        {
            try
            {
                var pos = WorldMapManager.GetPositionData(location, Point.Zero);
                if (pos.HasValue)
                    worldMapScrollText = pos.Value.GetScrollText();
            }
            catch
            {
                // Ignore unmapped locations.
            }
        }

        string? fallbackDisplay = null;
        try
        {
            fallbackDisplay = location.DisplayName;
        }
        catch
        {
            // Ignore.
        }

        return ResolveFriendlyLocationName(
            explicitDisplay,
            rawName,
            parentDisplay,
            worldMapScrollText,
            fallbackDisplay,
            LocalizedContentManager.CurrentLanguageCode,
            LookupNpcDisplayName);
    }

    internal static string ResolveFriendlyLocationName(
        string? explicitDisplayName,
        string? rawName,
        string? parentDisplayName,
        string? worldMapScrollText,
        string? fallbackDisplayName,
        LocalizedContentManager.LanguageCode language,
        Func<string, string?>? characterDisplayNameLookup = null)
    {
        // 1. Stardew 1.6 Data/Locations explicit localized display name (authoritative across all languages).
        string? cleanExplicit = SanitizeSingleLine(explicitDisplayName);
        if (!string.IsNullOrWhiteSpace(cleanExplicit))
            return cleanExplicit;

        string trimmedRaw = (rawName ?? "").Trim();

        // 2. Curated localized mapping for internal Stardew sub-rooms (e.g. SebastianRoom, HarveyRoom)
        //    that have no Data/Locations DisplayName in zh/en; other locales prefer Stardew's WorldMap ScrollText below.
        if (!string.IsNullOrEmpty(trimmedRaw) && KnownInternalLocationNames.TryGetValue(trimmedRaw, out var mapped))
        {
            if (language == LocalizedContentManager.LanguageCode.zh)
                return mapped.Zh;
            if (language == LocalizedContentManager.LanguageCode.en)
                return mapped.En;
        }

        // 3. Dynamic "<NpcName>Room" resolution (covers modded/custom NPC rooms gracefully).
        if (trimmedRaw.Length > 4 && trimmedRaw.EndsWith("Room", StringComparison.OrdinalIgnoreCase))
        {
            string npcKey = trimmedRaw.Substring(0, trimmedRaw.Length - 4);
            string? npcDisplay = SanitizeSingleLine(characterDisplayNameLookup?.Invoke(npcKey));
            if (!string.IsNullOrWhiteSpace(npcDisplay))
            {
                if (language == LocalizedContentManager.LanguageCode.zh)
                    return $"{npcDisplay}的房间";
                if (language == LocalizedContentManager.LanguageCode.en)
                    return $"{npcDisplay}'s Room";
            }
        }

        // 4. Parent location's explicit localized display name (e.g. building interiors).
        string? cleanParent = SanitizeSingleLine(parentDisplayName);
        if (!string.IsNullOrWhiteSpace(cleanParent))
            return cleanParent;

        // 5. Stardew 1.6 WorldMap localized ScrollText (handles all 12+ game languages automatically).
        string? cleanScroll = SanitizeSingleLine(worldMapScrollText);
        if (!string.IsNullOrWhiteSpace(cleanScroll))
            return cleanScroll;

        // 6. Location.DisplayName when explicitly customized (differs from raw internal ID).
        string? cleanFallback = SanitizeSingleLine(fallbackDisplayName);
        if (!string.IsNullOrWhiteSpace(cleanFallback)
            && !string.Equals(cleanFallback, trimmedRaw, StringComparison.OrdinalIgnoreCase))
        {
            return cleanFallback;
        }

        // 7. Numbered dungeon floors or humanized internal identifier as last resort.
        if (TryFormatGeneratedDungeonName(trimmedRaw, language, out string dungeonName))
            return dungeonName;

        if (!string.IsNullOrEmpty(trimmedRaw))
            return HumanizeInternalName(trimmedRaw);

        return ModI18n.Get("common.unknown", "Unknown", language);
    }

    private static string? LookupNpcDisplayName(string npcName)
    {
        try
        {
            NPC? npc = Game1.getCharacterFromName(npcName);
            return string.IsNullOrWhiteSpace(npc?.displayName) ? null : npc.displayName;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryFormatGeneratedDungeonName(
        string rawName,
        LocalizedContentManager.LanguageCode language,
        out string formatted)
    {
        formatted = "";
        if (rawName.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase))
        {
            string suffix = rawName.Substring("UndergroundMine".Length);
            if (int.TryParse(suffix, out int floor) && floor > 0)
            {
                formatted = language == LocalizedContentManager.LanguageCode.zh
                    ? (floor > 120 ? $"头骨山洞 {floor - 120}层" : $"矿井 {floor}层")
                    : (floor > 120 ? $"Skull Cavern {floor - 120}F" : $"Mines {floor}F");
                return true;
            }
        }
        else if (rawName.StartsWith("VolcanoDungeon", StringComparison.OrdinalIgnoreCase))
        {
            string suffix = rawName.Substring("VolcanoDungeon".Length);
            if (int.TryParse(suffix, out int floor) && floor >= 0)
            {
                formatted = language == LocalizedContentManager.LanguageCode.zh
                    ? $"火山地牢 {floor}层"
                    : $"Volcano Dungeon {floor}F";
                return true;
            }
        }

        return false;
    }

    private static string? SanitizeSingleLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        int nl = normalized.IndexOf('\n');
        string line = nl >= 0 ? normalized.Substring(0, nl) : normalized;
        line = line.Trim();
        return string.IsNullOrEmpty(line) ? null : line;
    }

    internal static string HumanizeInternalName(string raw)
    {
        var sb = new StringBuilder(raw.Length + 6);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '_' || c == '-')
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    sb.Append(' ');
                continue;
            }

            if (i > 0 && char.IsUpper(c) && (char.IsLower(raw[i - 1]) || char.IsDigit(raw[i - 1])))
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    sb.Append(' ');
            }

            sb.Append(c);
        }

        return sb.ToString().Trim();
    }
}

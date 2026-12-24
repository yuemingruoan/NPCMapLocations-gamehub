using GameHub.ModRuntime;

namespace NPCMapLocations;

public sealed class ModConfig
{
    public bool ShowMinimap { get; set; } = true;
    public string ToggleKey { get; set; } = "Tab";
    public bool ShowQuests { get; set; } = true;
    public bool OnlyMetNpcs { get; set; } = false;
    public bool ShowHiddenVillagers { get; set; } = false;
    public bool UseSpriteMugshots { get; set; } = false;
    public int MinimapX { get; set; } = 16;
    public int MinimapY { get; set; } = 16;
    public int MaxMinimapEntries { get; set; } = 12;
    public string PrevPageKey { get; set; } = "OemOpenBrackets";
    public string NextPageKey { get; set; } = "OemCloseBrackets";

    public GhButton ResolveToggleButton()
    {
        return ResolveButton(ToggleKey, GhButton.Tab);
    }

    public GhButton ResolvePrevPageButton()
    {
        return ResolveButton(PrevPageKey, GhButton.OemOpenBrackets);
    }

    public GhButton ResolveNextPageButton()
    {
        return ResolveButton(NextPageKey, GhButton.OemCloseBrackets);
    }

    private static GhButton ResolveButton(string? keyName, GhButton fallback)
    {
        if (!string.IsNullOrWhiteSpace(keyName)
            && Enum.TryParse<GhButton>(keyName, ignoreCase: true, out var parsed)
            && parsed != GhButton.None)
        {
            return parsed;
        }

        return fallback;
    }
}

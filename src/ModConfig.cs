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
    public int MaxMinimapEntries { get; set; } = 10;

    public GhButton ResolveToggleButton()
    {
        if (Enum.TryParse<GhButton>(ToggleKey, ignoreCase: true, out var parsed) && parsed != GhButton.None)
            return parsed;
        return GhButton.Tab;
    }
}

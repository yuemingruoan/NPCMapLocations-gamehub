# NPC Map Locations (GameHub Edition)

Live villager map markers and a compact HUD NPC tracker for **Stardew Valley 1.6.15**, built natively on the **GameHub Mod Runtime (`GameHub.ModRuntime`)** with zero SMAPI dependencies.

Inspired by [Bouhm's NPC Map Locations](https://github.com/Bouhm/stardew-valley-mods) (MIT).

## Features

- **World Map Villager Portraits**: Uses Stardew Valley 1.6's `WorldMapManager` to draw framed live villager portraits directly on the in-game World Map (`GameMenu` Map tab and standalone `MapPage`), supporting both Pelican Town and Ginger Island map regions.
- **Anti-Overlap Clustering & Tooltips**: Automatically fans out villagers sharing the same building/area and shows hover tooltips with villager name, friendship hearts, current location, birthday badge, and active delivery quest badge.
- **Toggleable Compact HUD Tracker**: Press `Tab` (configurable via `config.json`) during gameplay to toggle a compact top-left HUD tracker showing villagers in your current location (with compass direction and tile distance) and high-priority villagers (quests/birthdays) across the valley.
- **Console Commands**: `npc_map_toggle` and `npc_map_find <name>`.

## Configuration (`config.json`)

| Key | Default | Description |
| :--- | :--- | :--- |
| `ShowMinimap` | `true` | Show the compact HUD NPC tracker overlay |
| `ToggleKey` | `"Tab"` | `GhButton` hotkey to toggle the HUD tracker |
| `ShowQuests` | `true` | Highlight villagers with active item delivery quests |
| `OnlyMetNpcs` | `false` | Hide villagers you have not met yet |
| `ShowHiddenVillagers` | `false` | Include non-social/hidden characters |
| `UseSpriteMugshots` | `false` | Draw sprite mugshots instead of framed portraits |
| `MinimapX` / `MinimapY` | `16` / `16` | HUD tracker top-left screen coordinates |
| `MaxMinimapEntries` | `10` | Maximum villager rows displayed in the HUD tracker |

## Building

```powershell
dotnet build src/NPCMapLocations.csproj -c Release -m
```

Output assembly: `NPCMapLocations.ghmod.dll` (`net6.0`, implementing `GameHub.ModRuntime.IGameHubMod`).

## License

MIT License — see [LICENSE](LICENSE). Credits Bouhm and GameHub Mod Adaptation Contributors.

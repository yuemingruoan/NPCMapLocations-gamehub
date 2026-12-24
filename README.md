# NPC Map Locations (GameHub Edition)

Live villager map markers and a compact HUD NPC tracker for **Stardew Valley 1.6.15**, built natively on the **GameHub Mod Runtime (`GameHub.ModRuntime`)** with zero SMAPI dependencies.

Inspired by [Bouhm's NPC Map Locations](https://github.com/Bouhm/stardew-valley-mods) (MIT).

## Features

- **World Map Villager Portraits**: Uses Stardew Valley 1.6's `WorldMapManager` to draw framed live villager portraits directly on the in-game World Map (`GameMenu` Map tab and standalone `MapPage`), supporting both Pelican Town and Ginger Island map regions.
- **Anti-Overlap Clustering & Tooltips**: Uses proximity-aware collision-free marker placement so villagers sharing a building or standing in adjacent areas stay clearly separated inside the map viewport, with hover tooltips showing name, friendship hearts, localized location, birthday badge, and active delivery quest badge.
- **Paginated Compact HUD Tracker**: Press `Tab` (configurable via `config.json`) during gameplay to toggle a responsive top-left HUD tracker showing villagers in your current location (with compass direction and tile distance) and across the valley. Browse all tracked villagers via `[` / `]`, `PageUp` / `PageDown`, mouse wheel over the panel, or clickable `<` / `>` footer buttons.
- **Console Commands**: `npc_map_toggle`, `npc_map_page <next|prev|n>`, and `npc_map_find <name>`.

## Configuration (`config.json`)

| Key | Default | Description |
| :--- | :--- | :--- |
| `ShowMinimap` | `true` | Show the compact HUD NPC tracker overlay |
| `ToggleKey` | `"Tab"` | `GhButton` hotkey to toggle the HUD tracker |
| `PrevPageKey` | `"OemOpenBrackets"` | `GhButton` hotkey for the previous HUD tracker page (`[` + `PageUp`) |
| `NextPageKey` | `"OemCloseBrackets"` | `GhButton` hotkey for the next HUD tracker page (`]` + `PageDown`) |
| `ShowQuests` | `true` | Highlight villagers with active item delivery quests |
| `OnlyMetNpcs` | `false` | Hide villagers you have not met yet |
| `ShowHiddenVillagers` | `false` | Include non-social/hidden characters |
| `UseSpriteMugshots` | `false` | Draw sprite mugshots instead of framed portraits |
| `MinimapX` / `MinimapY` | `16` / `16` | HUD tracker top-left screen coordinates |
| `MaxMinimapEntries` | `12` | Maximum villager rows displayed per HUD tracker page (responsive to viewport height) |

## Building

```powershell
dotnet build src/NPCMapLocations.csproj -c Release -m
```

Output assembly: `NPCMapLocations.ghmod.dll` (`net6.0`, implementing `GameHub.ModRuntime.IGameHubMod`).

## License

MIT License — see [LICENSE](LICENSE). Credits Bouhm and GameHub Mod Adaptation Contributors.

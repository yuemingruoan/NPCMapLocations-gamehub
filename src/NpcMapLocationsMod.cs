using GameHub.ModRuntime;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NPCMapLocations;

public sealed class NpcMapLocationsMod : IGameHubMod
{
    private IGameHubHost _host = null!;
    private ModConfig _config = new();
    private readonly NpcTracker _tracker = new();
    private readonly MapOverlayRenderer _mapRenderer = new();
    private readonly HudTrackerRenderer _hudRenderer = new();

    public void Initialize(IGameHubHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _config = _host.Config.Read<ModConfig>();

        _host.Events.SaveLoaded += OnSaveLoaded;
        _host.Events.ReturnedToTitle += OnReturnedToTitle;
        _host.Events.DayStarted += OnDayStarted;
        _host.Events.Warped += OnWarped;
        _host.Events.MenuChanged += OnMenuChanged;
        _host.Events.UpdateTicked += OnUpdateTicked;
        _host.Events.ButtonPressed += OnButtonPressed;
        _host.Events.RenderedActiveMenu += OnRenderedActiveMenu;
        _host.Events.RenderedHud += OnRenderedHud;

        _host.Console.RegisterCommand(
            "npc_map_toggle",
            "Toggles the compact NPC HUD tracker overlay.",
            (_, _) => ToggleMinimap());

        _host.Console.RegisterCommand(
            "npc_map_find",
            "Logs the live location and tile coordinates of a villager. Usage: npc_map_find <name>",
            (_, args) => HandleFindCommand(args));

        _host.Log.Info($"NPC Map Locations initialized (ToggleKey={_config.ToggleKey}, ShowMinimap={_config.ShowMinimap}, OnlyMetNpcs={_config.OnlyMetNpcs}).");
    }

    public void Shutdown()
    {
        if (_host == null)
            return;

        _host.Events.SaveLoaded -= OnSaveLoaded;
        _host.Events.ReturnedToTitle -= OnReturnedToTitle;
        _host.Events.DayStarted -= OnDayStarted;
        _host.Events.Warped -= OnWarped;
        _host.Events.MenuChanged -= OnMenuChanged;
        _host.Events.UpdateTicked -= OnUpdateTicked;
        _host.Events.ButtonPressed -= OnButtonPressed;
        _host.Events.RenderedActiveMenu -= OnRenderedActiveMenu;
        _host.Events.RenderedHud -= OnRenderedHud;
        _tracker.Clear();
    }

    private void OnSaveLoaded(object? sender, GhSaveLoadedEventArgs e)
    {
        _tracker.Refresh(_config);
    }

    private void OnReturnedToTitle(object? sender, GhReturnedToTitleEventArgs e)
    {
        _tracker.Clear();
    }

    private void OnDayStarted(object? sender, GhDayStartedEventArgs e)
    {
        _tracker.Refresh(_config);
    }

    private void OnWarped(object? sender, GhWarpedEventArgs e)
    {
        _tracker.Refresh(_config);
    }

    private void OnMenuChanged(object? sender, GhMenuChangedEventArgs e)
    {
        if (TryGetActiveMapPage(out _))
            _tracker.Refresh(_config);
    }

    private void OnUpdateTicked(object? sender, GhUpdateTickedEventArgs e)
    {
        if (!Game1.hasLoadedGame)
            return;

        // Refresh at 4 Hz (every 15 ticks) for smooth live map tracking without overhead.
        if (e.IsMultipleOf(15))
            _tracker.Refresh(_config);
    }

    private void OnButtonPressed(object? sender, GhButtonEventArgs e)
    {
        if (!Game1.hasLoadedGame || Game1.activeClickableMenu != null || Game1.eventUp)
            return;

        if (e.Button == _config.ResolveToggleButton())
        {
            ToggleMinimap();
            _host.Input.Suppress(e.Button);
        }
    }

    private void OnRenderedActiveMenu(object? sender, GhRenderedEventArgs e)
    {
        if (!Game1.hasLoadedGame || Game1.activeClickableMenu == null)
            return;

        if (!TryGetActiveMapPage(out var mapPage) || mapPage == null)
            return;

        SpriteBatch? sb = e.SpriteBatch as SpriteBatch ?? Game1.spriteBatch;
        if (sb == null)
            return;

        _mapRenderer.RenderOnMap(sb, Game1.activeClickableMenu, mapPage, _tracker.Tracked, _config);
    }

    private void OnRenderedHud(object? sender, GhRenderedEventArgs e)
    {
        if (!Game1.hasLoadedGame || !_config.ShowMinimap)
            return;

        SpriteBatch? sb = e.SpriteBatch as SpriteBatch ?? Game1.spriteBatch;
        if (sb == null)
            return;

        _hudRenderer.RenderHud(sb, _tracker.Tracked, _config);
    }

    private void ToggleMinimap()
    {
        _config.ShowMinimap = !_config.ShowMinimap;
        _host.Config.Write(_config);

        if (Game1.hasLoadedGame)
        {
            _tracker.Refresh(_config);
            Game1.addHUDMessage(HUDMessage.ForCornerTextbox(
                _config.ShowMinimap ? "NPC Tracker: Shown" : "NPC Tracker: Hidden"));
        }
    }

    private void HandleFindCommand(string[] args)
    {
        if (!Game1.hasLoadedGame)
        {
            _host.Log.Warn("Load a save before running npc_map_find.");
            return;
        }

        _tracker.Refresh(_config);
        string query = args.Length > 0 ? string.Join(" ", args) : "";
        var matches = string.IsNullOrWhiteSpace(query)
            ? _tracker.Tracked
            : _tracker.Tracked.Where(n =>
                n.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                n.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        if (matches.Count == 0)
        {
            _host.Log.Info($"No tracked villager matches '{query}'.");
            return;
        }

        foreach (var npc in matches)
        {
            _host.Log.Info($"{npc.DisplayName} ({npc.Name}): {npc.LocationDisplayName} @ tile ({npc.Tile.X}, {npc.Tile.Y})");
        }
    }

    private static bool TryGetActiveMapPage(out MapPage? mapPage)
    {
        mapPage = null;
        var menu = Game1.activeClickableMenu;
        if (menu is MapPage directMap)
        {
            mapPage = directMap;
            return true;
        }

        if (menu is GameMenu gameMenu && gameMenu.GetCurrentPage() is MapPage tabMap)
        {
            mapPage = tabMap;
            return true;
        }

        return false;
    }
}

using GameHub.ModRuntime;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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
    private bool _scrollInitialized;
    private int _lastScrollWheelValue;
    private string _capturedVanillaHoverText = string.Empty;

    public void Initialize(IGameHubHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        ModI18n.Initialize(_host.ModDirectory);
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
            "npc_map_page",
            "Navigates the NPC HUD tracker pages. Usage: npc_map_page <next|prev|pageNumber>",
            (_, args) => HandlePageCommand(args));

        _host.Console.RegisterCommand(
            "npc_map_find",
            "Logs the live location and tile coordinates of a villager. Usage: npc_map_find <name>",
            (_, args) => HandleFindCommand(args));

        _host.Log.Info($"NPC Map Locations initialized (ToggleKey={_config.ToggleKey}, PrevPageKey={_config.PrevPageKey}, NextPageKey={_config.NextPageKey}, ShowMinimap={_config.ShowMinimap}, OnlyMetNpcs={_config.OnlyMetNpcs}).");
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

        if (!string.IsNullOrEmpty(_capturedVanillaHoverText)
            && TryGetActiveMapPage(out var mapPage)
            && mapPage != null
            && string.IsNullOrEmpty(mapPage.hoverText))
        {
            mapPage.hoverText = _capturedVanillaHoverText;
        }

        _capturedVanillaHoverText = string.Empty;
        _tracker.Clear();
    }

    private void OnSaveLoaded(object? sender, GhSaveLoadedEventArgs e)
    {
        _hudRenderer.ResetPage();
        _scrollInitialized = false;
        _capturedVanillaHoverText = string.Empty;
        _tracker.Refresh(_config);
    }

    private void OnReturnedToTitle(object? sender, GhReturnedToTitleEventArgs e)
    {
        _hudRenderer.ResetPage();
        _scrollInitialized = false;
        _capturedVanillaHoverText = string.Empty;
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
        _capturedVanillaHoverText = string.Empty;
        if (TryGetActiveMapPage(out var mapPage) && mapPage != null)
        {
            _tracker.Refresh(_config);
            CaptureAndSuppressVanillaMapHoverText(mapPage);
        }
    }

    private void OnUpdateTicked(object? sender, GhUpdateTickedEventArgs e)
    {
        if (!Game1.hasLoadedGame)
        {
            _capturedVanillaHoverText = string.Empty;
            return;
        }

        if (TryGetActiveMapPage(out var mapPage) && mapPage != null)
            CaptureAndSuppressVanillaMapHoverText(mapPage);
        else
            _capturedVanillaHoverText = string.Empty;

        HandleHudScrollWheel();

        // Refresh at 4 Hz (every 15 ticks) for smooth live map tracking without overhead.
        if (e.IsMultipleOf(15))
            _tracker.Refresh(_config);
    }

    private void CaptureAndSuppressVanillaMapHoverText(MapPage mapPage)
    {
        // MapPage.performHoverAction() runs during Game1._update before UpdateTicked, whereas
        // MapPage.drawTooltip() runs during Game1._draw before RenderedActiveMenu. Capturing and
        // clearing hoverText here stops vanilla from drawing location tooltips beneath NPC icons
        // or colliding with our NPC hover tooltip; MapOverlayRenderer renders one unified tooltip.
        _capturedVanillaHoverText = mapPage.hoverText ?? string.Empty;
        mapPage.hoverText = string.Empty;
    }

    private void OnButtonPressed(object? sender, GhButtonEventArgs e)
    {
        if (!Game1.hasLoadedGame || Game1.activeClickableMenu != null || Game1.eventUp)
            return;

        if (e.Button == _config.ResolveToggleButton())
        {
            ToggleMinimap();
            _host.Input.Suppress(e.Button);
            return;
        }

        if (!_config.ShowMinimap || !Game1.displayHUD)
            return;

        if (e.Button == GhButton.MouseLeft)
        {
            int mx = (int)MathF.Round(e.Cursor.ScreenX);
            int my = (int)MathF.Round(e.Cursor.ScreenY);
            if (_hudRenderer.TryHandleClick(mx, my) != 0)
            {
                PlayPageSound();
                _host.Input.Suppress(GhButton.MouseLeft);
            }
            return;
        }

        if (e.Button == _config.ResolvePrevPageButton() || e.Button == GhButton.PageUp)
        {
            if (_hudRenderer.PreviousPage())
            {
                PlayPageSound();
                _host.Input.Suppress(e.Button);
            }
            return;
        }

        if (e.Button == _config.ResolveNextPageButton() || e.Button == GhButton.PageDown)
        {
            if (_hudRenderer.NextPage())
            {
                PlayPageSound();
                _host.Input.Suppress(e.Button);
            }
        }
    }

    private void HandleHudScrollWheel()
    {
        int scroll;
        try
        {
            scroll = Mouse.GetState().ScrollWheelValue;
        }
        catch
        {
            return;
        }

        if (!_scrollInitialized)
        {
            _lastScrollWheelValue = scroll;
            _scrollInitialized = true;
            return;
        }

        int delta = scroll - _lastScrollWheelValue;
        _lastScrollWheelValue = scroll;

        if (delta == 0 || !_config.ShowMinimap || !Game1.displayHUD || Game1.eventUp || Game1.activeClickableMenu != null)
            return;

        if (_hudRenderer.TotalPages <= 1)
            return;

        int mx = Game1.getMouseX(true);
        int my = Game1.getMouseY(true);
        if (!_hudRenderer.IsPointInPanel(mx, my))
            return;

        bool turned = delta < 0 ? _hudRenderer.NextPage() : _hudRenderer.PreviousPage();
        if (turned)
            PlayPageSound();
    }

    private static void PlayPageSound()
    {
        try
        {
            Game1.playSound("smallSelect");
        }
        catch
        {
            // Ignore audio playback issues.
        }
    }

    private void HandlePageCommand(string[] args)
    {
        if (!Game1.hasLoadedGame)
        {
            _host.Log.Warn("Load a save before running npc_map_page.");
            return;
        }

        string arg = args.Length > 0 ? args[0].Trim() : "next";
        if (string.Equals(arg, "next", StringComparison.OrdinalIgnoreCase))
            _hudRenderer.NextPage();
        else if (string.Equals(arg, "prev", StringComparison.OrdinalIgnoreCase))
            _hudRenderer.PreviousPage();
        else if (int.TryParse(arg, out int page))
            _hudRenderer.SetPage(page);

        _host.Log.Info($"NPC Tracker page: {_hudRenderer.CurrentPage + 1}/{_hudRenderer.TotalPages} ({_hudRenderer.LastTotalTracked} tracked).");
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

        bool suppressMapTooltip = Game1.activeClickableMenu is GameMenu gm && !string.IsNullOrEmpty(gm.hoverText);
        _mapRenderer.RenderOnMap(
            sb,
            Game1.activeClickableMenu,
            mapPage,
            _tracker.Tracked,
            _config,
            _capturedVanillaHoverText,
            suppressMapTooltip);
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
                _config.ShowMinimap
                    ? ModI18n.Get("hud.toast.shown", "NPC Tracker: Shown")
                    : ModI18n.Get("hud.toast.hidden", "NPC Tracker: Hidden")));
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
        if (menu == null || menu.GetChildMenu() != null)
            return false;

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

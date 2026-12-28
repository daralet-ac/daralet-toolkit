using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using DaraletPlayer.Feed;
using DaraletPlayer.Map;
using Decal.Adapter;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The World tab: a map of Dereth with the places from locations.xml, you, and your fellows. Point the destination arrow
    /// at a place, a spot or a fellow from the map's right-click menu or the search.
    /// </summary>
    /// <remarks>The arrow window is in <c>WorldTab.Arrow.cs</c>, the map's season in <c>WorldTab.Season.cs</c>.</remarks>
    internal partial class WorldTab : IDisposable {
        private static readonly TimeSpan FellowshipRefresh = TimeSpan.FromSeconds(1);
        private const int SearchResults = 12;

        private const string MapWindowTip = "The map in a window of its own, to keep on screen alongside the rest of the "
            + "plugin. Drag its corner to size it. What it shows is set by Show..., here or on the window itself.";

        private const string ArrowWindowTip = "A small window with an arrow pointing to your destination from the way "
            + "you're facing, and how far it is.";

        private readonly PlayerFeed feed;
        private readonly Settings settings;
        private readonly SelfPosition self;
        private readonly WorldData worldData;

        /// <summary>The map image both maps draw, loaded at login.</summary>
        private readonly MapImage mapImage = new MapImage();

        /// <summary>The tab's map, and the map window's, each with its own pan and zoom.</summary>
        private readonly MapView map;
        private readonly MapView windowMap;

        private readonly FloatingWindow arrowWindow;
        private readonly FloatingWindow mapWindow;
        private readonly DungeonWindow dungeonWindow;

        private int worldDataVersion;
        private List<Location> locations;
        private string locationsSource;

        private string search = "";
        private Location highlight;

        public WorldTab(PlayerFeed feed, Settings settings) {
            this.feed = feed;
            this.settings = settings;

            self = new SelfPosition(feed);
            map = new MapView(mapImage);
            windowMap = new MapView(mapImage);

            var files = new[] { Locations.FileName }.Concat(MapSeasonInfo.All.Select(s => s.FileName));
            worldData = new WorldData(DataFolder.For("world-data"), files, BuiltInWorldFile, CheckWorldFile);
            LoadLocations();
            worldDataVersion = worldData.Version;

            // once each time the plugin starts; the tab's Settings check again on demand
            worldData.Start();

            map.DestinationChosen += SetDestination;
            map.Panned += Map_Panned;
            windowMap.DestinationChosen += SetDestination;
            windowMap.Panned += WindowMap_Panned;

            arrowWindow = new FloatingWindow("arrow", "Destination", settings, new Vector2(500, 300), RenderArrowWindow,
                visibleByDefault: false, inUse: () => CurrentDestination());

            // a square 404 x 404 map, plus the title bar, button row and padding
            mapWindow = new FloatingWindow("map", "Map", settings, new Vector2(40, 80), RenderMapWindow,
                visibleByDefault: false, defaultSize: new Vector2(420, 456));

            dungeonWindow = new DungeonWindow(settings);

            // the Map window shows the dungeon map itself while it embeds it: the Dungeon window stays away meanwhile
            dungeonWindow.Window.Suppressed = () => DungeonEmbedded;

            CoreManager.Current.RenderFrame += Core_RenderFrame;
        }

        public FloatingWindow MapWindow => mapWindow;

        /// <summary>The Dungeon window, whose maps the Radar window draws under its blips.</summary>
        public DungeonWindow DungeonWindow => dungeonWindow;

        /// <summary>Where game panels whose settings are here say they are (GamePanel.SettingsTab).</summary>
        public const string SettingsTabName = "World tab's Settings";

        /// <summary>
        /// The Radar window's settings, a section of the tab's Settings: set by PlayerHud, since the radar (a GamePanel)
        /// is made after this tab, from its Dungeon window.
        /// </summary>
        public Action RadarSettings { get; set; }

        /// <summary>
        /// Every frame from login, whether or not a map is showing: loads the map image a tile a frame, so it's ready before
        /// the World tab or the Map window is first opened, and picks up a new one World data downloaded.
        /// </summary>
        private void Core_RenderFrame(object sender, EventArgs e) {
            try {
                if (CoreManager.Current.CharacterFilter.LoginStatus != 3) {
                    return;
                }

                ApplyWorldData();
                ApplySeason();
                mapImage.Step();
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        private void LoadLocations() {
            var downloaded = worldData.PathFor(Locations.FileName);
            locations = Locations.LoadDefault(PluginCore.AssemblyDirectory, downloaded, PluginCore.Log, out locationsSource);
        }

        private static Stream BuiltInWorldFile(string name) {
            string resource = null;

            if (name == Locations.FileName) {
                resource = Locations.ResourceName;
            }
            else if (name == MapView.ImageFileName) {
                resource = MapView.ImageResource;
            }

            return resource == null ? null : typeof(WorldTab).Assembly.GetManifestResourceStream(resource);
        }

        private static string CheckWorldFile(string name, byte[] bytes) {
            if (name == Locations.FileName) {
                return Locations.Check(bytes);
            }

            return MapSeasonInfo.All.Any(s => s.FileName == name) ? WorldData.CheckSquarePng(bytes) : null;
        }

        /// <summary>Loads whatever a world data check changed, on the game's thread.</summary>
        private void ApplyWorldData() {
            var version = worldData.Version;

            if (version == worldDataVersion) {
                return;
            }

            worldDataVersion = version;

            // loaded again from the new files by ApplySeason
            shownSeason = null;

            LoadLocations();
            highlight = null;
        }

        public void Render() {
            ApplyWorldData();

            if (settings.Data.MapShowFellows) {
                feed.RefreshFellowship(FellowshipRefresh);
            }

            var hasSelf = self.TryGet(out var x, out var y, out _);

            if (settings.Data.MapFollow && hasSelf) {
                map.Follow(new Vector2(x, y));
            }

            RenderToolbar(hasSelf, x, y);
            RenderDestinationLine();
            RenderSearchResults();
            RenderSettings();

            map.Render(ImGui.GetContentRegionAvail(), Scene(hasSelf, x, y));
        }

        /// <summary>What both maps show: the places, you, your fellows, the destination.</summary>
        private MapScene Scene(bool hasSelf, float x, float y) {
            return new MapScene {
                Locations = locations,
                ShowType = IsShown,
                ShowLabels = settings.Data.MapShowLabels,
                LabelOrder = LabelPriority.Order(settings.Data.MapLabelOrder),
                TextScale = settings.Data.MapTextScale,
                Fellows = settings.Data.MapShowFellows ? feed.Fellowship?.Members : null,
                SelfGuid = feed.Hello?.Guid ?? 0,
                Self = hasSelf ? new Vector2(x, y) : (Vector2?)null,
                Heading = self.Heading,
                Destination = CurrentDestination(),
                Highlight = highlight,
            };
        }

        /// <summary>The tab's map in a window of its own, sized however you like. Its Show... is the tab's, with the names'
        /// size and the Arrow and Dungeon windows too.</summary>
        private void RenderMapWindow() {
            ApplyWorldData();

            if (settings.Data.MapShowFellows) {
                feed.RefreshFellowship(FellowshipRefresh);
            }

            var hasSelf = self.TryGet(out var x, out var y, out _);

            if (settings.Data.MapWindowFollow && hasSelf) {
                windowMap.Follow(new Vector2(x, y));
            }

            RenderMapButtons(windowMap, hasSelf, x, y, small: true, settings.Data.MapWindowFollow, SetWindowFollow);

            ImGui.SameLine();
            if (ImGui.SmallButton("Show...##map-window")) {
                ImGui.OpenPopup("world-filters");
            }
            Widgets.Tip("Which kinds of places are on the map, names, fellows and their size, and the Arrow and Dungeon "
                + "windows: the same as the World tab's Show..., for both maps.");
            RenderFilters();

            RenderSharedButtons();

            var destination = CurrentDestination();

            if (destination != null) {
                ImGui.SameLine();
                Widgets.TextDisabled(destination.Name);
            }

            if (DungeonEmbedded && DungeonWindow.IsIndoors) {
                RenderEmbeddedDungeon();
            }

            windowMap.Render(ImGui.GetContentRegionAvail(), Scene(hasSelf, x, y));
        }

        /// <summary>
        /// The Map window shows the dungeon map in itself (MapEmbedDungeon), which it does only while it's one of the
        /// shared window's and on screen; the Dungeon window is hidden meanwhile (FloatingWindow.Suppressed).
        /// </summary>
        private bool DungeonEmbedded => settings.Data.MapEmbedDungeon && mapWindow.SharesNow?.Invoke() == true
            && mapWindow.Shown;

        /// <summary>
        /// While the Map window shares the shared window: Pop out, taking it into a window of its own, and Dungeon map,
        /// the dungeon map at its top (the user's call, November 2026).
        /// </summary>
        private void RenderSharedButtons() {
            if (mapWindow.SharesNow?.Invoke() != true) {
                return;
            }

            // after the row's other buttons, onto a line of their own when the window's too narrow (the first build ran
            // them off its right edge, out of sight)
            var first = false;

            if (Form.FlowSmallButton(ref first, "Pop out##map-window", "Takes the Map window out of the shared window, "
                + "into a window of its own just where it is. Share with the other panels in its right-click menu puts it "
                + "back.") && mapWindow.PopOut != null) {
                mapWindow.PopOut();
            }

            var embed = settings.Data.MapEmbedDungeon;
            Form.Flow(ref first, Form.CheckWidth("Dungeon map"));

            if (ImGui.Checkbox("Dungeon map##map-window-embed", ref embed)) {
                settings.Data.MapEmbedDungeon = embed;
                settings.Changed();
            }

            Widgets.Tip("Shows the dungeon map at the top of this window while you're indoors, the world map under it "
                + "(drag the line between them), in place of the Dungeon window.");
        }

        /// <summary>The dungeon map in the window's top part, the line under it dragged to share the room.</summary>
        private void RenderEmbeddedDungeon() {
            var avail = ImGui.GetContentRegionAvail().Y;
            var em = ImGui.GetFontSize();
            var least = em * 6;
            var height = Panes.Size("map-dungeon", avail / 2, avail, least, least);

            if (Widgets.BeginChild("map-dungeon", new Vector2(0, height), false)) {
                dungeonWindow.RenderEmbedded();
            }

            Widgets.EndChild();
            Panes.Divider("map-dungeon", false, height, avail, least, least,
                "Drag to share the window between the dungeon map and the world map.");
        }

        /// <summary>Me, Whole map and Follow me, for one of the maps.</summary>
        private static void RenderMapButtons(MapView view, bool hasSelf, float x, float y, bool small, bool following,
            Action<bool> setFollow) {
            var id = small ? "##map-window" : "";
            bool Button(string label) => small ? ImGui.SmallButton(label + id) : ImGui.Button(label + id);

            ImGui.BeginDisabled(!hasSelf);
            if (Button("Me")) {
                view.CenterOn(x, y);
            }
            ImGui.EndDisabled();
            Widgets.Tip(hasSelf ? "Centres the map on you." : "You're in a dungeon, which isn't on the map.");

            ImGui.SameLine();
            if (Button("Whole map")) {
                view.Fit();
                setFollow(false);
            }
            Widgets.Tip("Zooms out to all of Dereth.");

            ImGui.SameLine();
            var follow = following;
            if (ImGui.Checkbox("Follow me" + id, ref follow)) {
                setFollow(follow);
            }
            Widgets.Tip("Keeps the map centred on you as you move. Dragging the map turns it off.");
        }

        private void RenderToolbar(bool hasSelf, float x, float y) {
            ImGui.SetNextItemWidth(220);
            ImGui.InputTextWithHint("##world-search", "Search places, or 42.1N 33.6E", ref search, 100);
            Widgets.Tip($"Finds places by name ({locations.Count} of them, from {locationsSource}), or type coordinates the way the game writes them.");

            ImGui.SameLine();
            RenderMapButtons(map, hasSelf, x, y, small: false, settings.Data.MapFollow, SetFollow);

            ImGui.SameLine();
            if (ImGui.Button("Show...")) {
                ImGui.OpenPopup("world-filters");
            }
            Widgets.Tip("Which kinds of places are on the map, whether names and fellows are and the names' size, and the "
                + "Arrow and Dungeon windows. The Map window has the same.");

            ImGui.SameLine();
            var dungeon = dungeonWindow.Window.Visible;
            if (ImGui.Checkbox("Dungeon map", ref dungeon)) {
                dungeonWindow.Window.Visible = dungeon;
            }
            Widgets.Tip("Shows the Dungeon window: a map of the dungeon you're in, which this map can't show. Its settings "
                + "are under Settings.");

            RenderFilters();
        }

        private void RenderFilters() {
            if (!ImGui.BeginPopup("world-filters")) {
                return;
            }

            var data = settings.Data;
            Widgets.TextDisabled("Places");
            Widgets.Tip("Names never cover one another: where two would, the one higher in this list is written. Move a "
                + "kind up or down with its arrows. Zoom in for room for more.");

            var order = LabelPriority.Order(data.MapLabelOrder);
            (int Index, int Step)? move = null;

            for (var i = 0; i < order.Count; i++) {
                var type = order[i];
                var shown = IsShown(type);

                ImGui.BeginDisabled(i == 0);
                if (ImGui.ArrowButton($"##label-up-{type}", ImGuiDir.Up)) {
                    move = (i, -1);
                }
                ImGui.EndDisabled();
                Widgets.Tip("Its names win over the kind above where two would overlap.");

                ImGui.SameLine(0, 2);
                ImGui.BeginDisabled(i == order.Count - 1);
                if (ImGui.ArrowButton($"##label-down-{type}", ImGuiDir.Down)) {
                    move = (i, 1);
                }
                ImGui.EndDisabled();
                Widgets.Tip("The kind below's names win over these where two would overlap.");

                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.CheckMark, MapView.TypeColor(type));

                if (ImGui.Checkbox($"{Locations.Label(type)} ({locations.Count(l => l.Type == type)})##show-{type}", ref shown)) {
                    data.MapTypes[type] = shown;
                    settings.Changed();
                }

                ImGui.PopStyleColor();
            }

            // after the list, so it isn't reordered while it's drawn
            if (move.HasValue) {
                MoveLabelPriority(order, move.Value.Index, move.Value.Step);
            }

            if (ImGui.SmallButton("Usual order")) {
                data.MapLabelOrder = null;
                settings.Changed();
            }
            Widgets.Tip("Puts the kinds back in the order they start in: towns, dungeons and outposts first, vendors and NPCs last.");

            ImGui.Separator();
            Widgets.TextDisabled("Also on the map");

            if (ImGui.Checkbox("Fellowship members", ref data.MapShowFellows)) {
                settings.Changed();
            }
            Widgets.Tip("Shows your fellows on the map, updated every second, unless they're in a dungeon. A ring means they're inside a building.");

            if (ImGui.Checkbox("Names", ref data.MapShowLabels)) {
                settings.Changed();
            }
            Widgets.Tip("Writes town names on the map, and other places' names once you zoom in, as many as fit without "
                + "covering one another: the kinds higher in the list above first.");

            ImGui.SetNextItemWidth(ImGui.GetFontSize() * 8);
            var textPercent = (int)Math.Round(data.MapTextScale * 100);

            if (Sliders.SliderInt("Text size##map-filters-text", ref textPercent, 50, 250, "%d%%")) {
                data.MapTextScale = textPercent / 100f;
                settings.Changed();
            }
            Widgets.Tip("How big the names on the map are drawn: towns, places and your fellows, on both maps. Ctrl+click to "
                + "type a size.");

            ImGui.Separator();
            Widgets.TextDisabled("Windows");

            var arrow = arrowWindow.Visible;
            if (ImGui.Checkbox("Arrow window", ref arrow)) {
                arrowWindow.Visible = arrow;
            }
            Widgets.Tip("Shows the Destination window: an arrow pointing to your destination from the way you're facing, "
                + "and how far it is. Its settings are under the World tab's Settings.");

            var dungeon = dungeonWindow.Window.Visible;
            if (ImGui.Checkbox("Dungeon map##filters", ref dungeon)) {
                dungeonWindow.Window.Visible = dungeon;
            }
            Widgets.Tip("Shows the Dungeon window: a map of the dungeon you're in, which this map can't show. Its settings "
                + "are under the World tab's Settings.");

            ImGui.EndPopup();
        }

        private void RenderDestinationLine() {
            var destination = CurrentDestination();

            if (destination == null) {
                Widgets.TextDisabled("No destination. Right-click the map or a search result to point the arrow somewhere.");
            }
            else {
                Widgets.Text($"Destination: {destination.Name}");
                ImGui.SameLine();

                if (ImGui.SmallButton("Clear")) {
                    settings.Data.Destination = null;
                    settings.Changed();
                }
                Widgets.Tip("Stops pointing the arrow anywhere.");
            }

        }

        /// <summary>
        /// The map's names, its windows and its data, a row each, then the radar's section (the user's call, November
        /// 2026): six sections side by side before, each window's controls five lines.
        /// </summary>
        private void RenderSettings() {
            if (!Form.SettingsHeader("world-settings", "The map's season, the names' size, the map window, the arrow "
                + "window, the dungeon window and the radar, and checking for new map data.")) {
                return;
            }

            using var fold = Form.Folded();
            Form.Section("Map and its windows");

            if (Form.BeginForm("world-settings-rows")) {
                RenderSeasonRow();
                RenderMapRow();
                Form.Label("Map", MapWindowTip);
                mapWindow.RenderCompactControls(MapWindowTip);
                RenderArrowRow();
                dungeonWindow.RenderRow();
                RenderWorldDataRow();
                ImGui.EndTable();
            }

            RadarSettings?.Invoke();
            ImGui.Spacing();
        }

        private void RenderMapRow() {
            Form.Label("Names", "How big the names on the map are drawn: towns, places and your fellows, here and in the "
                + "map window.");
            var first = true;
            var textPercent = (int)Math.Round(settings.Data.MapTextScale * 100);

            if (Form.FlowSlider(ref first, "##map-text", ref textPercent, 50, 250, "%d%% size", "How big the names on "
                + "the map are drawn. Ctrl+click to type a size.")) {
                settings.Data.MapTextScale = textPercent / 100f;
                settings.Changed();
            }
        }

        private void RenderArrowRow() {
            Form.Label("Arrow", ArrowWindowTip);
            arrowWindow.RenderCompactControls(ArrowWindowTip);
            var first = false;

            if (Form.FlowCheck(ref first, "Details##arrow-details", ref settings.Data.ArrowShowDetails,
                "Shows the destination's name, distance and direction beside the arrow. Untick for the arrow alone; with "
                + "the window's Background at 0% and Locked on, only the arrow is left on screen.")) {
                settings.Changed();
            }
        }

        /// <summary>Where the places come from, whether the map and places are up to date, and checking again.</summary>
        private void RenderWorldDataRow() {
            Form.Label("Map data", "Where the places on the map come from. The map and places update without a new "
                + "plugin.");
            ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
            Widgets.TextWrapped($"{locations.Count} places, from {locationsSource}. {worldData.Status}");
            ImGui.PopStyleColor();

            ImGui.BeginDisabled(worldData.Busy);
            if (ImGui.SmallButton("Check for map updates")) {
                worldData.Start();
            }
            ImGui.EndDisabled();
            Widgets.Tip($"Downloads the newest map and places (locations.xml) if they've changed. This happens by itself "
                + $"each time the plugin starts. They're kept in {worldData.Folder}. A dereth-map.png or locations.xml next "
                + "to DaraletToolkit.dll is still used instead.");
        }
        private void RenderSearchResults() {
            if (search.Trim().Length == 0) {
                return;
            }

            if (MapProjection.TryParse(search, out var cx, out var cy)) {
                var coordinates = MapProjection.Format(cx, cy);

                if (ImGui.Selectable($"{coordinates}##coords")) {
                    map.CenterOn(cx, cy);
                    SetFollow(false);
                }

                SearchResultMenu("coords", coordinates, cx, cy);
                return;
            }

            var results = Locations.Search(locations, search, SearchResults);

            if (results.Count == 0) {
                Widgets.TextDisabled("No places by that name.");
                return;
            }

            var height = Math.Min(results.Count, 6) * ImGui.GetTextLineHeightWithSpacing() + 6;

            if (!Widgets.BeginChild("world-search-results", new Vector2(0, height), true)) {
                Widgets.EndChild();
                return;
            }

            foreach (var location in results) {
                if (ImGui.Selectable($"{location.Name}##result-{location.Id}", location == highlight)) {
                    highlight = location;
                    map.CenterOn(location.X, location.Y);
                    SetFollow(false);
                }

                SearchResultMenu($"result-{location.Id}", location.Name, location.X, location.Y);

                ImGui.SameLine(260);
                Widgets.TextDisabled($"{MapView.TypeName(location.Type)}  {MapProjection.Format(location.X, location.Y)}  {location.Notes}");
            }

            Widgets.EndChild();
        }

        /// <summary>The right-click menu on the search result just drawn.</summary>
        private void SearchResultMenu(string id, string name, float x, float y) {
            Widgets.Tip("Click to show it on the map. Right-click to point the arrow at it.");

            if (!ImGui.BeginPopupContextItem(id)) {
                return;
            }

            if (ImGui.MenuItem("Point the arrow here")) {
                SetDestination(new Destination { Name = name, X = x, Y = y });
            }

            ImGui.EndPopup();
        }

        private void SetFollow(bool follow) {
            if (settings.Data.MapFollow == follow) {
                return;
            }

            settings.Data.MapFollow = follow;
            settings.Changed();
        }

        private void SetWindowFollow(bool follow) {
            if (settings.Data.MapWindowFollow == follow) {
                return;
            }

            settings.Data.MapWindowFollow = follow;
            settings.Changed();
        }

        /// <summary>Dragging a map means you want to look somewhere else, so it stops following you.</summary>
        private void Map_Panned() {
            SetFollow(false);
        }

        private void WindowMap_Panned() {
            SetWindowFollow(false);
        }

        /// <summary>Swaps a kind of place with its neighbour in the names' priority, and saves the whole order.</summary>
        private void MoveLabelPriority(List<string> order, int index, int step) {
            var other = index + step;

            if (other < 0 || other >= order.Count) {
                return;
            }

            (order[index], order[other]) = (order[other], order[index]);
            settings.Data.MapLabelOrder = order;
            settings.Changed();
        }

        private bool IsShown(string type) {
            if (settings.Data.MapTypes.TryGetValue(type, out var shown)) {
                return shown;
            }

            foreach (var (name, _, shownByDefault) in Locations.Types) {
                if (name == type) {
                    return shownByDefault;
                }
            }

            return true;
        }

        public void Dispose() {
            CoreManager.Current.RenderFrame -= Core_RenderFrame;
            map.DestinationChosen -= SetDestination;
            map.Panned -= Map_Panned;
            arrowWindow.Dispose();
            windowMap.DestinationChosen -= SetDestination;
            windowMap.Panned -= WindowMap_Panned;
            mapWindow.Dispose();
            dungeonWindow.Dispose();
            mapImage.Dispose();
            worldData.Dispose();
        }
    }
}

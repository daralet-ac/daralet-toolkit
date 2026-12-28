using System.IO;
using DaraletPlayer.Map;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>The season the maps show: the game's own, or one picked in the tab's Settings.</summary>
    internal partial class WorldTab {
        /// <summary>The season whose map was loaded last, null to load it (again).</summary>
        private MapSeason? shownSeason;

        /// <summary>
        /// Loads the season's map when it isn't the one loaded: at login, another season picked, a profile with another,
        /// or new files downloaded. Once a frame, on the game's thread.
        /// </summary>
        private void ApplySeason() {
            var season = CurrentSeason();

            if (season.Season == shownSeason) {
                return;
            }

            shownSeason = season.Season;
            mapImage.Load(season.Files(PluginCore.AssemblyDirectory, worldData.Folder));
        }

        private MapSeasonInfo CurrentSeason() {
            return MapSeasonInfo.Picked(settings.Data.MapSeason) ?? MapSeasonInfo.For(SeasonReader.Current);
        }

        private void RenderSeasonRow() {
            var picked = MapSeasonInfo.Picked(settings.Data.MapSeason);
            var automatic = $"Automatic ({MapSeasonInfo.For(SeasonReader.Current).Name})";

            Form.Label("Season", "Which season's map to show. Automatic goes by the game's own season, read from the "
                + "client_portal.dat you're playing with, so it changes when the server's dats do.");
            ImGui.SetNextItemWidth(Form.ControlWidth);

            if (Combos.Begin("##map-season", picked?.Name ?? automatic)) {
                if (Combos.Item(automatic, picked == null)) {
                    PickSeason(null);
                }

                foreach (var season in MapSeasonInfo.All) {
                    if (Combos.Item(season.Name, picked == season)) {
                        PickSeason(season.Key);
                    }
                }

                Combos.End();
            }
            Widgets.Tip("The season the map here and in the map window shows.");

            if (!HasSeasonMap(CurrentSeason())) {
                Widgets.TextDisabled("Its map isn't downloaded yet, so the usual one shows.");
            }
        }

        private void PickSeason(string key) {
            settings.Data.MapSeason = key;
            settings.Changed();
        }

        /// <summary>Whether a season's own map is here to show; the usual one always is.</summary>
        private bool HasSeasonMap(MapSeasonInfo season) {
            return season.Season == MapSeason.SpringSummer || worldData.PathFor(season.FileName) != null
                || File.Exists(Path.Combine(PluginCore.AssemblyDirectory ?? "", season.FileName));
        }
    }
}

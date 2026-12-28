using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DaraletPlayer.Map {
    /// <summary>
    /// A season's map: its name, its image, and how it's kept in the settings. Spring and summer's is the usual map, built
    /// into the plugin; the others are only downloaded (WorldData), and the usual one stands in until they are.
    /// </summary>
    public class MapSeasonInfo {
        /// <summary>How many types of ground are under snow or ice in Winter Onset/Thaw's dat; the full winter has more.</summary>
        private const int OnsetWhiteGrounds = 3;

        // terrain types and their usual ground textures, from the region file (0x13000000)
        private const uint Grassland = 1;
        private const uint Ice = 2;
        private const uint Snow = 15;
        private const uint BlueIce = 27;
        private const uint SnowTexture = 0x05001464;
        private const uint IceTexture = 0x05001468;

        /// <summary>A tree texture every season but spring and summer changes, and what autumn's shows.</summary>
        public const uint TreeTexture = 0x050025F3;
        private const uint AutumnTree = 0x0600652B;

        public static readonly IReadOnlyList<MapSeasonInfo> All = new[] {
            new MapSeasonInfo(MapSeason.SpringSummer, "spring", "Spring/Summer", "dereth-map.png"),
            new MapSeasonInfo(MapSeason.Autumn, "autumn", "Autumn", "dereth-map-autumn.png"),
            new MapSeasonInfo(MapSeason.WinterOnset, "winter-onset", "Winter Onset/Thaw", "dereth-map-winter-onset.png"),
            new MapSeasonInfo(MapSeason.WinterFull, "winter-full", "Winter Full", "dereth-map-winter-full.png"),
        };

        private MapSeasonInfo(MapSeason season, string key, string name, string fileName) {
            Season = season;
            Key = key;
            Name = name;
            FileName = fileName;
        }

        public MapSeason Season { get; }

        /// <summary>What settings.json has for it.</summary>
        public string Key { get; }

        public string Name { get; }

        /// <summary>Its image, by the name it has in Resources, in the world data release and next to the dll.</summary>
        public string FileName { get; }

        public static MapSeasonInfo For(MapSeason season) {
            return All.First(s => s.Season == season);
        }

        /// <summary>The season picked in the settings, or null to go by the game's (null, or one it doesn't know).</summary>
        public static MapSeasonInfo Picked(string key) {
            return All.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The season a portal dat is made for. Winter puts the snow's texture on the grass, and the full winter on more
        /// kinds of ground than its onset does; autumn only changes the trees.
        /// </summary>
        /// <param name="grounds">Each terrain type's ground texture</param>
        /// <param name="tree">The picture TreeTexture shows</param>
        public static MapSeason Detect(IReadOnlyDictionary<uint, uint> grounds, uint tree) {
            if (grounds.TryGetValue(Grassland, out var grass) && grass == SnowTexture) {
                var white = grounds.Count(g => g.Key != Snow && g.Key != Ice && g.Key != BlueIce
                    && (g.Value == SnowTexture || g.Value == IceTexture));

                return white > OnsetWhiteGrounds ? MapSeason.WinterFull : MapSeason.WinterOnset;
            }

            return tree == AutumnTree ? MapSeason.Autumn : MapSeason.SpringSummer;
        }

        /// <summary>
        /// Where a season's map may be, best first: next to the dll (its own, then a dereth-map.png, which someone put there
        /// to see), then downloaded (its own, then the usual one). None of them there leaves the built-in one.
        /// </summary>
        public List<string> Files(string besideDll, string downloaded) {
            var usual = For(MapSeason.SpringSummer).FileName;
            var names = new[] { FileName, usual }.Distinct().ToList();

            return new[] { besideDll, downloaded }
                .Where(folder => !string.IsNullOrEmpty(folder))
                .SelectMany(folder => names.Select(name => Path.Combine(folder, name)))
                .ToList();
        }
    }
}

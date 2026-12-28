using System;
using System.Linq;
using ACE.DatLoader;
using ACE.DatLoader.FileTypes;
using DaraletPlayer.Ui;
using UtilityBelt.Service;

namespace DaraletPlayer.Map {
    /// <summary>
    /// The season the game is showing, from its own portal dat: the server changes seasons by sending out a new one. Read
    /// once, on the game's thread (the dat readers aren't safe on another): the dat can't change while the game runs.
    /// </summary>
    internal static class SeasonReader {
        /// <summary>Dereth's region file, which has each terrain type's ground texture.</summary>
        private const uint RegionFile = 0x13000000;

        private static MapSeason? season;

        /// <summary>The game's season, or spring and summer if its dat can't be read.</summary>
        public static MapSeason Current => season ?? (season = Read()).Value;

        private static MapSeason Read() {
            try {
                ItemIcons.EnsurePortalDat();
                var portalDat = UBService.PortalDat;

                if (portalDat == null) {
                    PluginCore.LogFile("[season] No portal dat to tell the season from, so the map is spring and summer's.");
                    return MapSeason.SpringSummer;
                }

                var found = Read(portalDat);
                PluginCore.LogFile($"[season] The portal dat's season is {MapSeasonInfo.For(found).Name}.");
                return found;
            }
            catch (Exception ex) {
                PluginCore.LogFile($"[season] Couldn't tell the season, so the map is spring and summer's: {ex}");
                return MapSeason.SpringSummer;
            }
        }

        private static MapSeason Read(PortalDatDatabase portalDat) {
            // not portalDat.RegionDesc, which UtilityBelt's reader leaves null
            var region = portalDat.ReadFromDat<RegionDesc>(RegionFile);
            var grounds = region.TerrainInfo.LandSurfaces.TexMerge.TerrainDesc
                .GroupBy(t => t.TerrainType)
                .ToDictionary(g => g.Key, g => g.First().TerrainTex.TexGID);
            var tree = portalDat.ReadFromDat<SurfaceTexture>(MapSeasonInfo.TreeTexture).Textures.FirstOrDefault();

            return MapSeasonInfo.Detect(grounds, tree);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using DaraletPlayer.Map;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class MapSeasonTests {
        private const uint Snow = 0x05001464;
        private const uint Ice = 0x05001468;
        private const uint UsualTree = 0x06001234;

        /// <summary>The ground textures out of season, for the terrain types that matter, with some changed.</summary>
        private static Dictionary<uint, uint> Grounds(params (uint Type, uint Texture)[] changed) {
            var grounds = new Dictionary<uint, uint> {
                [0] = 0x0500145C, [1] = 0x05001459, [2] = Ice, [3] = 0x05002F6F, [9] = 0x05001457, [15] = Snow,
                [21] = 0x05001466, [27] = 0x05001900,
            };

            foreach (var (type, texture) in changed) {
                grounds[type] = texture;
            }

            return grounds;
        }

        [TestMethod]
        public void UnchangedDatIsSpringOrSummer() {
            Assert.AreEqual(MapSeason.SpringSummer, MapSeasonInfo.Detect(Grounds(), UsualTree));
        }

        [TestMethod]
        public void AutumnIsToldByItsTrees() {
            Assert.AreEqual(MapSeason.Autumn, MapSeasonInfo.Detect(Grounds(), 0x0600652B));
        }

        [TestMethod]
        public void WinterOnsetHasTheGroundsItsDatHas() {
            var grounds = Grounds((0, Snow), (1, Snow), (9, Ice));
            Assert.AreEqual(MapSeason.WinterOnset, MapSeasonInfo.Detect(grounds, 0x06006295));
        }

        [TestMethod]
        public void MoreSnowIsTheFullWinter() {
            var grounds = Grounds((0, Snow), (1, Snow), (9, Ice), (3, Snow), (21, Snow));
            Assert.AreEqual(MapSeason.WinterFull, MapSeasonInfo.Detect(grounds, 0x06006295));
        }

        [TestMethod]
        public void PickedSeasonIsReadFromItsKeyElseAutomatic() {
            foreach (var season in MapSeasonInfo.All) {
                Assert.AreSame(season, MapSeasonInfo.Picked(season.Key));
            }

            Assert.IsNull(MapSeasonInfo.Picked(null));
            Assert.IsNull(MapSeasonInfo.Picked("monsoon"));
        }

        [TestMethod]
        public void SeasonsOwnMapComesFirstAndTheUsualOneStandsIn() {
            var files = MapSeasonInfo.For(MapSeason.Autumn).Files("dll", "data");

            CollectionAssert.AreEqual(new[] {
                Path.Combine("dll", "dereth-map-autumn.png"), Path.Combine("dll", "dereth-map.png"),
                Path.Combine("data", "dereth-map-autumn.png"), Path.Combine("data", "dereth-map.png"),
            }, files);
        }

        [TestMethod]
        public void UsualMapIsLookedForOnce() {
            var files = MapSeasonInfo.For(MapSeason.SpringSummer).Files(null, "data");
            Assert.AreEqual(Path.Combine("data", "dereth-map.png"), files.Single());
        }
    }
}

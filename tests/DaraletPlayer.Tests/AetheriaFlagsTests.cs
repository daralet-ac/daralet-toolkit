using System;
using System.IO;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class AetheriaFlagsTests {
        private const int Me = 0x50000001;

        [TestMethod]
        public void EachSigilSlotNeedsItsOwnFlag() {
            Assert.IsFalse(AetheriaFlags.Unlocked(EquipSlots.SigilOne, 0));
            Assert.IsTrue(AetheriaFlags.Unlocked(EquipSlots.SigilOne, AetheriaFlags.Blue));
            Assert.IsFalse(AetheriaFlags.Unlocked(EquipSlots.SigilTwo, AetheriaFlags.Blue));
            Assert.IsTrue(AetheriaFlags.Unlocked(EquipSlots.SigilTwo, AetheriaFlags.Blue | AetheriaFlags.Yellow));
            Assert.IsFalse(AetheriaFlags.Unlocked(EquipSlots.SigilThree, AetheriaFlags.Blue | AetheriaFlags.Yellow));
            Assert.IsTrue(AetheriaFlags.Unlocked(EquipSlots.SigilThree, 7));
        }

        [TestMethod]
        public void EveryOtherPlaceIsAlwaysThere() {
            Assert.IsTrue(AetheriaFlags.Unlocked(EquipSlots.TrinketOne, 0));
            Assert.IsTrue(AetheriaFlags.Unlocked(EquipSlots.HeadWear, 0));
        }

        [TestMethod]
        public void ReadsTheServersUpdateOfTheFlags() {
            Assert.AreEqual(3, AetheriaFlags.Read(Update(AetheriaFlags.Property, 3), Me));
        }

        [TestMethod]
        public void ReadsThePublicUpdateAnNpcsUnlockSendsButOnlyYours() {
            Assert.AreEqual(1, AetheriaFlags.Read(PublicUpdate(Me, AetheriaFlags.Property, 1), Me));
            Assert.IsNull(AetheriaFlags.Read(PublicUpdate(Me + 1, AetheriaFlags.Property, 1), Me), "someone else's");
            Assert.IsNull(AetheriaFlags.Read(PublicUpdate(Me, 25, 1), Me), "another property");
        }

        [TestMethod]
        public void IgnoresOtherPropertiesAndShortMessages() {
            Assert.IsNull(AetheriaFlags.Read(Update(25, 3), Me));
            Assert.IsNull(AetheriaFlags.Read(new byte[] { 0xCD, 0x02, 0, 0 }, Me));
            Assert.IsNull(AetheriaFlags.Read(null, Me));
        }

        /// <summary>A public int update as GameMessagePublicUpdatePropertyInt writes it.</summary>
        private static byte[] PublicUpdate(int guid, uint property, int value) {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream)) {
                writer.Write(AetheriaFlags.PublicUpdateInt);
                writer.Write((byte)1);
                writer.Write(guid);
                writer.Write(property);
                writer.Write(value);
                return stream.ToArray();
            }
        }

        /// <summary>A private int update as GameMessagePrivateUpdatePropertyInt writes it.</summary>
        private static byte[] Update(uint property, int value) {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream)) {
                writer.Write(AetheriaFlags.PrivateUpdateInt);
                writer.Write((byte)1);
                writer.Write(property);
                writer.Write(value);
                return stream.ToArray();
            }
        }
    }
}

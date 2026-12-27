using System.IO;
using System.Text;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class VendorMessageTests {
        private const int Vendor = 0x7A9B1001;

        /// <summary>daralet-ACE's GameEventApproachVendor, up to its items.</summary>
        private static byte[] Message(uint wcid, uint have, string plural, int items) {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream)) {
                writer.Write(CooldownMessages.GameEvent);
                writer.Write(0x50000001);
                writer.Write(3u);
                writer.Write(VendorMessage.ApproachVendor);
                writer.Write(Vendor);
                writer.Write(0x2u);
                writer.Write(0u);
                writer.Write(100000u);
                writer.Write(1u);
                writer.Write(0.5f);
                writer.Write(1.1f);
                writer.Write(wcid);
                writer.Write(have);
                writer.Write((ushort)plural.Length);
                writer.Write(Encoding.GetEncoding(1252).GetBytes(plural));

                for (var pad = (4 - (2 + plural.Length) % 4) % 4; pad > 0; pad--) {
                    writer.Write((byte)0);
                }

                writer.Write(items);
                writer.Flush();
                return stream.ToArray();
            }
        }

        [TestMethod]
        public void AVendorPaidInAnItemNamesIt() {
            foreach (var plural in new[] { "Gelidite Relics", "Small Olthoi Venom Sacs", "Sigil Dust", "Hides" }) {
                var read = VendorMessage.Read(Message(2037001, 500, plural, 7));

                Assert.AreEqual(Vendor, read.VendorId);
                Assert.IsFalse(read.Currency.IsPyreals);
                Assert.AreEqual(2037001u, read.Currency.Wcid);
                Assert.AreEqual("10 " + plural, read.Currency.Text(10));
                Assert.AreEqual(7, read.ItemCount, plural);
            }
        }

        [TestMethod]
        public void AVendorPaidInPyrealsAndAnEmptyShop() {
            var read = VendorMessage.Read(Message(0, 0, "", 0));

            Assert.IsTrue(read.Currency.IsPyreals);
            Assert.AreEqual("11,787p", read.Currency.Text(11787));
            Assert.AreEqual("11,787p", read.Currency.Short(11787));
            Assert.AreEqual(0, read.ItemCount);
        }

        [TestMethod]
        public void OtherMessagesAndShortOnesAreNotVendors() {
            var other = Message(0, 0, "", 0);
            other[12] = 0x63;

            Assert.IsNull(VendorMessage.Read(other));
            Assert.IsNull(VendorMessage.Read(null));
            Assert.IsNull(VendorMessage.Read(new byte[8]));

            var whole = Message(2037001, 5, "Gelidite Relics", 3);
            System.Array.Resize(ref whole, whole.Length - 8);
            Assert.IsNull(VendorMessage.Read(whole));
        }

        [TestMethod]
        public void OneOfACurrencyIsSingularWhereThatIsPlain() {
            Assert.AreEqual("1 Gelidite Relic", new VendorCurrency(1, "Gelidite Relics").Text(1));
            Assert.AreEqual("0 Gelidite Relics", new VendorCurrency(1, "Gelidite Relics").Text(0));
            Assert.AreEqual("1 Sigil Dust", new VendorCurrency(1, "Sigil Dust").Text(1));
            Assert.AreEqual("1,200", new VendorCurrency(1, "Gelidite Relics").Short(1200));
        }
    }
}

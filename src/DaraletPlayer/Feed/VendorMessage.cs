using System.IO;
using System.Text;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// What the plugin needs of the server's ApproachVendor event (0x0062, daralet-ACE's GameEventApproachVendor), which
    /// Decal's Vendor hasn't got: what the vendor is paid in, and how many items it lists. In order: the vendor's id, the
    /// kinds it buys, the least and most value, whether it buys magic, its BuyPrice and SellPrice, the currency's weenie
    /// class id (0 for pyreals), how many of it you have, its plural name, the item count, then the items. The count of
    /// what you have isn't kept: after a purchase the server adds what was just spent back on.
    /// </summary>
    public sealed class VendorMessage {
        public const uint ApproachVendor = 0x0062;

        public int VendorId { get; private set; }
        public VendorCurrency Currency { get; private set; }
        public int ItemCount { get; private set; }

        /// <summary>The event's vendor, or null for any other message or one too short to be one.</summary>
        public static VendorMessage Read(byte[] message) {
            if (message == null || message.Length < 20) {
                return null;
            }

            try {
                using (var reader = new BinaryReader(new MemoryStream(message))) {
                    if (reader.ReadUInt32() != CooldownMessages.GameEvent) {
                        return null;
                    }

                    reader.ReadUInt32(); // your guid
                    reader.ReadUInt32(); // the event's sequence number

                    if (reader.ReadUInt32() != ApproachVendor) {
                        return null;
                    }

                    var vendorId = reader.ReadInt32();
                    reader.ReadBytes(6 * 4); // kinds, least value, most value, magic, BuyPrice, SellPrice
                    var wcid = reader.ReadUInt32();
                    reader.ReadUInt32(); // how many you have (see above)
                    var plural = ReadString(reader);

                    return new VendorMessage {
                        VendorId = vendorId,
                        Currency = wcid == 0 ? VendorCurrency.Pyreals : new VendorCurrency(wcid, plural),
                        ItemCount = reader.ReadInt32(),
                    };
                }
            }
            catch (EndOfStreamException) {
                return null;
            }
        }

        /// <summary>A String16L: its length, its bytes (code page 1252), padded so the whole is a multiple of 4.</summary>
        private static string ReadString(BinaryReader reader) {
            int length = reader.ReadUInt16();
            var bytes = reader.ReadBytes(length);

            if (bytes.Length < length) {
                throw new EndOfStreamException();
            }

            reader.ReadBytes((4 - (2 + length) % 4) % 4);
            return Encoding.GetEncoding(1252).GetString(bytes);
        }
    }
}

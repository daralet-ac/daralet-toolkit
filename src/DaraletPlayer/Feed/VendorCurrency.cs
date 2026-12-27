using System.Globalization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// What a vendor is paid in: pyreals, or an item (Gelidite Relics, Small Olthoi Venom Sacs) by its weenie class id and
    /// the plural name the server sends. Only for buying: every vendor pays you in pyreals (Player_Commerce's
    /// CreatePayoutCoinStacks).
    /// </summary>
    public sealed class VendorCurrency {
        public static readonly VendorCurrency Pyreals = new VendorCurrency(0, null);

        private readonly string plural;

        public VendorCurrency(uint wcid, string plural) {
            Wcid = wcid;
            this.plural = string.IsNullOrWhiteSpace(plural) ? "of its currency" : plural;
        }

        /// <summary>The item's weenie class id, or 0 for pyreals.</summary>
        public uint Wcid { get; }

        public bool IsPyreals => Wcid == 0;

        /// <summary>
        /// "11,787p", or "10 Gelidite Relics". The server sends only the plural, so one of them loses its last s
        /// ("1 Gelidite Relic"); a name that doesn't end in one (Sigil Dust, Writs of Purchase) stays as it is.
        /// </summary>
        public string Text(long amount) {
            if (IsPyreals) {
                return VendorPrices.Pyreals(amount);
            }

            var name = amount == 1 && plural.EndsWith("s") && !plural.EndsWith("ss")
                ? plural.Substring(0, plural.Length - 1)
                : plural;
            return $"{Number(amount)} {name}";
        }

        /// <summary>The amount beside a price that has named the currency already: "11,787p", or "10".</summary>
        public string Short(long amount) => IsPyreals ? VendorPrices.Pyreals(amount) : Number(amount);

        private static string Number(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture);
    }
}

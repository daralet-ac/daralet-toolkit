using System;
using DaraletPlayer.Feed;
using Decal.Adapter;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// What the open vendor is paid in and how much of it you have, from the server's own message (VendorMessage), as
    /// Decal's Vendor doesn't say. Pyreals until a message for this vendor has been seen (the plugin reloaded with one open).
    /// </summary>
    internal sealed partial class VendorPanel {
        private VendorMessage message;

        /// <summary>The open vendor's message, or null if it hasn't been seen.</summary>
        private VendorMessage Message =>
            message != null && message.VendorId == CoreManager.Current.Actions.VendorId ? message : null;

        private VendorCurrency Currency => Message?.Currency ?? VendorCurrency.Pyreals;

        /// <summary>
        /// How much of the vendor's currency you carry. An item is counted in your packs, not taken from the message, whose
        /// count is from before the purchase when it comes after one.
        /// </summary>
        private long Have => Currency.IsPyreals ? Coins : HotbarItems.CountOf(Currency.Wcid);

        private void EchoFilter_ServerDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                var read = VendorMessage.Read(e.Message.RawData);

                if (read == null) {
                    return;
                }

                if (message?.VendorId != read.VendorId) {
                    PluginCore.LogFile($"[vendor] 0x{read.VendorId:X8} is paid in "
                        + (read.Currency.IsPyreals ? "pyreals" : $"{read.Currency.Text(2).Substring(2)} ({read.Currency.Wcid})")
                        + $", {read.ItemCount} items listed");
                }

                message = read;
            }
            catch (Exception ex) {
                PluginCore.LogFile("[vendor] " + ex);
            }
        }
    }
}

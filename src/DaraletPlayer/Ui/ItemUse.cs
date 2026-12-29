using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DaraletPlayer.Feed;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// An item's Use text and description, for the Appraisal window and the item tooltips. The server's description of
    /// an item doesn't carry them: they come only with the game's own appraisal, read from the server's message (ItemTexts),
    /// or Decal's copy of the item until then, so the first time one is wanted the appraisal is asked for
    /// (Actions.RequestId; the game's panel stays shut, as the client shows only appraisals it started).
    /// The tooltips show them for what you can't wear or wield, and for trinkets: gear's would make them too long. The
    /// Appraisal window shows every item's (AppraisalLines).
    /// </summary>
    internal static class ItemUse {
        /// <summary>The trinket and sigil slots: things worn for what they do, which their Use text explains.</summary>
        private const uint TrinketSlots = EquipSlots.TrinketOne | EquipSlots.SigilOne | EquipSlots.SigilTwo | EquipSlots.SigilThree;

        /// <summary>
        /// The items an appraisal's been asked for, once each: hovering over a bank of items asks for each only the first time,
        /// and one the server never answers isn't asked about again and again.
        /// </summary>
        private static readonly HashSet<int> asked = new HashSet<int>();

        /// <summary>Each item's texts, as its last appraisal had them.</summary>
        private static readonly Dictionary<uint, ItemTexts> texts = new Dictionary<uint, ItemTexts>();

        /// <summary>The mana each item holds; null while the plugin isn't running.</summary>
        private static StoredMana storedMana;

        /// <summary>Starts listening for the mana items hold (Appraisal.Start).</summary>
        public static void Start() {
            storedMana = new StoredMana();
            CoreManager.Current.EchoFilter.ServerDispatch += EchoFilter_ServerDispatch;
        }

        public static void Stop() {
            CoreManager.Current.EchoFilter.ServerDispatch -= EchoFilter_ServerDispatch;
            storedMana = null;
            texts.Clear();
            asked.Clear();
        }

        private static void EchoFilter_ServerDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                switch (unchecked((uint)e.Message.Type)) {
                    case StoredMana.CreateObject:
                    case StoredMana.UpdateObject:
                    case StoredMana.PublicUpdateInt:
                    case CooldownMessages.GameEvent:
                        storedMana?.Hear(e.Message.RawData);
                        HearTexts(e.Message.RawData);
                        break;
                }
            }
            catch (Exception ex) {
                PluginCore.LogFile("[mana] " + ex);
            }
        }

        /// <summary>Keeps an appraisal's texts; an item sent again (remade, moved into sight) can be asked about again.</summary>
        private static void HearTexts(byte[] message) {
            if (message == null || message.Length < 8) {
                return;
            }

            switch (BitConverter.ToUInt32(message, 0)) {
                case StoredMana.CreateObject:
                case StoredMana.UpdateObject:
                    // the texts stay till the new ones come
                    asked.Remove(BitConverter.ToInt32(message, 4));
                    break;
                case CooldownMessages.GameEvent:
                    var appraisal = CreatureAppraisal.Read(message);
                    var read = ItemTexts.Of(appraisal);

                    if (read != null) {
                        texts[appraisal.Guid] = read;
                    }

                    break;
            }
        }

        /// <summary>The item's texts: its last appraisal's, else what Decal has (item null for one it hasn't got).</summary>
        private static ItemTexts TextsOf(uint guid, WorldObject item) {
            return texts.TryGetValue(guid, out var known) ? known : new ItemTexts {
                Use = item?.Values(StringValueKey.UsageInstructions, "") ?? "",
                Short = item?.Values(StringValueKey.SimpleDescription, "") ?? "",
                Long = item?.Values(StringValueKey.FullDescription, "") ?? "",
            };
        }

        /// <summary>
        /// Has a mana stone's or charge's mana line say what it holds, asking for its appraisal when that isn't known; any
        /// other item's lines are left alone, unless gear is asked for. Safe to call every frame.
        /// </summary>
        /// <param name="gear">Any item's with mana, asked for every few seconds: the Appraisal window, not the tooltips.</param>
        public static void ShowStoredMana(List<ItemLine> lines, uint guid, bool gear = false) {
            var item = CoreManager.Current.WorldFilter[unchecked((int)guid)];

            if (storedMana == null || item == null || !(gear || item.ObjectClass == ObjectClass.ManaStone)) {
                return;
            }

            if (ItemLines.ShowStoredMana(lines, storedMana.Of(guid))
                && storedMana.ShouldAsk(guid, DateTime.UtcNow, gear ? StoredMana.Refresh : (TimeSpan?)null)) {
                CoreManager.Current.Actions.RequestId(item.Id);
            }
        }

        /// <summary>Whether the item gets a Use and Description: it isn't worn or wielded, or it's a trinket.</summary>
        public static bool Shows(WorldObject item) {
            if (item == null) {
                return false;
            }

            var slots = unchecked((uint)item.Values(LongValueKey.EquipableSlots, 0));
            return slots == 0 || (slots & ~TrinketSlots) == 0;
        }

        /// <summary>Asks for the item's appraisal if it gets a Use and Description and it hasn't been asked for.</summary>
        /// <param name="gear">Gear too: the Appraisal window shows every item's.</param>
        public static void Request(uint guid, bool gear = false) {
            var item = CoreManager.Current.WorldFilter[unchecked((int)guid)];

            if (!(gear ? CanAsk(guid) : Shows(item)) || !asked.Add(unchecked((int)guid))) {
                return;
            }

            CoreManager.Current.Actions.RequestId(unchecked((int)guid));
        }

        /// <summary>Asks for the item's appraisal even if Decal has one, as its texts can have changed since.</summary>
        public static void RequestAgain(uint guid) {
            if (CanAsk(guid)) {
                asked.Add(unchecked((int)guid));
                CoreManager.Current.Actions.RequestId(unchecked((int)guid));
            }
        }

        /// <summary>
        /// Whether the game knows the item, so it can be appraised: one Decal has, or the open vendor's, which Decal's
        /// WorldFilter hasn't. Not one linked in chat, which is somebody else's.
        /// </summary>
        private static bool CanAsk(uint guid) {
            var id = unchecked((int)guid);
            return CoreManager.Current.WorldFilter[id] != null || VendorStock.Find(id) != null;
        }

        /// <summary>
        /// The item's Use and Description as tooltip lines, each its own section; nothing for an item that has neither or
        /// doesn't get them. Asks for the appraisal the first time.
        /// </summary>
        /// <param name="waiting">Whether to say so, until the appraisal comes back.</param>
        public static List<ItemLine> Lines(uint guid, bool waiting = false) {
            var lines = new List<ItemLine>();
            var item = CoreManager.Current.WorldFilter[unchecked((int)guid)];

            if (!Shows(item)) {
                return lines;
            }

            Request(guid);

            var found = TextsOf(guid, item);
            var use = found.Use.Trim();
            var description = ItemTexts.Description(found.Long, found.Short);

            if (use.Length > 0) {
                lines.Add(new ItemLine("Use", ItemLineStyle.Heading));
                lines.Add(new ItemLine(use, ItemLineStyle.Text));
            }

            if (description.Length > 0) {
                lines.Add(new ItemLine("Description", ItemLineStyle.Heading));
                lines.Add(new ItemLine(description, ItemLineStyle.Detail));
            }

            if (lines.Count == 0 && waiting && !texts.ContainsKey(guid) && !item.HasIdData) {
                lines.Add(new ItemLine("Getting the description...", ItemLineStyle.Detail));
            }

            return lines;
        }

        /// <summary>
        /// For the Appraisal window: any item's Use and Description, gear's too, where the game's appraisal explains each
        /// property (weapon and armor mods in the Use text, "Property Descriptions:" atop the description). Those
        /// descriptions come back on their own, for the lines naming the properties to show on hover; any no line names
        /// stay in the Description. Too long for the item tooltips, which keep to Lines.
        /// </summary>
        /// <param name="named">The texts of the lines shown above, to find which descriptions they name.</param>
        /// <param name="ownUse">The item's own Use text from the server's description
        /// (CorpseItemInfo.UseInsteadOfAppraisals), shown for gear in place of the appraisal's, which adds to it what the
        /// lines above already show; null to show the appraisal's.</param>
        public static List<ItemLine> AppraisalLines(uint guid, IEnumerable<string> named, out PropertyDescriptions properties,
            string ownUse = null) {
            var lines = new List<ItemLine>();
            var id = unchecked((int)guid);
            var item = CoreManager.Current.WorldFilter[id];
            var slots = item?.Values(LongValueKey.EquipableSlots, 0) ?? VendorStock.Find(id)?.EquipableSlots ?? 0;

            Request(guid, gear: true);

            var found = TextsOf(guid, item);
            var use = ItemTexts.UseText(ownUse, found.Use, wearable: slots != 0);
            properties = PropertyDescriptions.Parse(found.Long);

            var description = ItemTexts.Description(properties.Rest, found.Short);
            var unnamed = properties.NotIn(named).Select(e => $"{e.Key}: {e.Value}").ToList();

            if (unnamed.Count > 0) {
                description = (string.Join("\n", unnamed) + "\n\n" + description).Trim();
            }

            if (use.Length > 0) {
                lines.Add(new ItemLine("Use", ItemLineStyle.Heading));
                lines.Add(new ItemLine(use, ItemLineStyle.Text));
            }

            if (description.Length > 0) {
                lines.Add(new ItemLine("Description", ItemLineStyle.Heading));
                lines.Add(new ItemLine(description, ItemLineStyle.Detail));
            }

            if (lines.Count == 0 && !texts.ContainsKey(guid) && item?.HasIdData == false) {
                lines.Add(new ItemLine("Getting the description...", ItemLineStyle.Detail));
            }

            return lines;
        }

        /// <summary>The lines with the item's Use and Description after them, and what a mana stone holds.</summary>
        public static List<ItemLine> With(List<ItemLine> lines, uint guid) {
            ShowStoredMana(lines, guid);
            lines.AddRange(Lines(guid));
            return lines;
        }
    }
}

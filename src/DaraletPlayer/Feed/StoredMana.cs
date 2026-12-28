using System;
using System.Collections.Generic;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// How much mana mana stones, charges and gear hold, from the server's own messages. The server's description of an item
    /// has only the most it can hold (ItemMaxMana), and Decal's copy goes stale: an emptied stone's appraisal leaves the
    /// stored mana out, and Decal likely keeps the old number, as it does an inscription. A value is forgotten when
    /// the stone is filled or emptied, which
    /// the server tells as its glow changing (ManaStone.SetUiEffect), so it's asked for again. Gear's drains
    /// while worn and is refilled without a word, so it's asked for again while it's being looked at (Refresh).
    /// </summary>
    public class StoredMana {
        public const uint CreateObject = 0xF745;
        public const uint UpdateObject = 0xF7DB;
        public const uint PublicUpdateInt = 0x02CE;

        // PropertyInt
        private const uint UiEffects = 18;
        private const uint ItemCurMana = 107;

        /// <summary>One the server hasn't answered about is asked about again after this long.</summary>
        private static readonly TimeSpan AskAgain = TimeSpan.FromSeconds(3);

        /// <summary>How often gear's is asked for again while its appraisal is open.</summary>
        public static readonly TimeSpan Refresh = TimeSpan.FromSeconds(5);

        private readonly Dictionary<uint, int> stored = new Dictionary<uint, int>();
        private readonly Dictionary<uint, DateTime> asked = new Dictionary<uint, DateTime>();

        /// <summary>The mana it holds, 0 for an empty one; null until an appraisal has said.</summary>
        public int? Of(uint guid) => stored.TryGetValue(guid, out var mana) ? mana : (int?)null;

        /// <summary>Whether to ask for its appraisal now: it isn't known, and wasn't asked about a moment ago.</summary>
        /// <param name="refresh">Ask again this long after the last time even when it's known; null not to.</param>
        public bool ShouldAsk(uint guid, DateTime now, TimeSpan? refresh = null) {
            var known = stored.ContainsKey(guid);

            if (known && refresh == null) {
                return false;
            }

            if (asked.TryGetValue(guid, out var at) && now - at < (known ? refresh.Value : AskAgain)) {
                return false;
            }

            asked[guid] = now;
            return true;
        }

        /// <summary>Takes in a message from the server; any it has no use for is ignored.</summary>
        public void Hear(byte[] message) {
            if (message == null || message.Length < 8) {
                return;
            }

            switch (BitConverter.ToUInt32(message, 0)) {
                case CreateObject:
                case UpdateObject:
                    Forget(BitConverter.ToUInt32(message, 4));
                    return;
                case PublicUpdateInt:
                    // the type, a sequence byte, the object, the property, its value
                    if (message.Length >= 17) {
                        var property = BitConverter.ToUInt32(message, 9);

                        if (property == UiEffects || property == ItemCurMana) {
                            Forget(BitConverter.ToUInt32(message, 5));
                        }
                    }

                    return;
                case CooldownMessages.GameEvent:
                    var appraisal = CreatureAppraisal.Read(message);

                    // a failed one leaves everything out, which isn't the same as empty
                    if (appraisal != null && appraisal.Success && appraisal.Creature == null) {
                        stored[appraisal.Guid] = appraisal.Int(ItemCurMana) ?? 0;
                    }

                    return;
            }
        }

        private void Forget(uint guid) {
            stored.Remove(guid);
            asked.Remove(guid);
        }
    }
}

namespace DaraletPlayer.Feed {
    /// <summary>
    /// An item's Use text and descriptions, from the server's own appraisal of it (CreatureAppraisal reads any). Decal hasn't
    /// got a vendor's items, so its copy can't be all there is.
    /// </summary>
    public class ItemTexts {
        // PropertyString
        private const uint UseKey = 14;
        private const uint ShortKey = 15;
        private const uint LongKey = 16;

        public string Use = "";
        public string Short = "";
        public string Long = "";

        /// <summary>The texts an appraisal carries; null for a failed one, which leaves them out, or a creature's.</summary>
        public static ItemTexts Of(CreatureAppraisal appraisal) {
            if (appraisal == null || !appraisal.Success || appraisal.Creature != null) {
                return null;
            }

            return new ItemTexts {
                Use = (appraisal.String(UseKey) ?? "").Trim(),
                Short = (appraisal.String(ShortKey) ?? "").Trim(),
                Long = (appraisal.String(LongKey) ?? "").Trim(),
            };
        }

        /// <summary>
        /// The description to show: the long one, else the short. Over a thousand items (healing kits, salvage, trinkets) have
        /// only a short one.
        /// </summary>
        /// <param name="longText">The long one, or what's left of it without its property descriptions.</param>
        public static string Description(string longText, string shortText) {
            return string.IsNullOrWhiteSpace(longText) ? (shortText ?? "").Trim() : longText.Trim();
        }

        /// <summary>
        /// The Use text to show. For something worn or wielded it's the item's own, as the appraisal adds to it what the
        /// item's lines show already. For anything else it's the appraisal's, which can be all there is: the server sends ""
        /// for an item with none of its own.
        /// </summary>
        /// <param name="own">The item's own (CorpseItemInfo.UseInsteadOfAppraisals), or null to go by the appraisal's.</param>
        public static string UseText(string own, string appraisals, bool wearable) {
            var useOwn = own != null && (wearable || string.IsNullOrWhiteSpace(appraisals));
            return ((useOwn ? own : appraisals) ?? "").Trim();
        }
    }
}

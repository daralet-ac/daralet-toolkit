using System;
using System.Collections.Generic;
using System.Linq;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// Brings a loot profile saved before the server renamed or removed something up to date. A filter the plugin no
    /// longer has is left out of a rule's checks, so without this a rule asking only for Thievery armor would take every
    /// piece of armor.
    /// </summary>
    public static class LootUpgrade {
        // the Thievery mod was added to the Deception mod, on items made before too (MigrateSkillReworkItem in daralet-ACE)
        private const string Thievery = "Armor:minArmorThieveryMod";
        private const string Deception = "Armor:minArmorDeceptionMod";

        public static void Apply(LootList list) {
            foreach (var rule in (list?.Rules ?? new List<LootRule>()).Where(r => r?.Values != null)) {
                if (rule.Values.TryGetValue(Thievery, out var thievery)) {
                    rule.Values.Remove(Thievery);

                    if (!rule.Values.TryGetValue(Deception, out var deception) || string.IsNullOrWhiteSpace(deception)) {
                        rule.Values[Deception] = thievery;

                        if (rule.RollFilters?.Contains(Thievery) == true && !rule.RollFilters.Contains(Deception)) {
                            rule.RollFilters.Add(Deception);
                        }
                    }
                }

                rule.RollFilters?.RemoveAll(k => k == Thievery);

                // the material Wood is Mattekar Hide now
                foreach (var key in new[] { "any:material", "Salvage:salvageMaterial" }) {
                    if (rule.Values.TryGetValue(key, out var materials) && materials != null) {
                        rule.Values[key] = string.Join(",", materials.Split(',').Select(m =>
                            m.Trim().Equals("Wood", StringComparison.OrdinalIgnoreCase) ? "MattekarHide" : m));
                    }
                }
            }
        }
    }
}

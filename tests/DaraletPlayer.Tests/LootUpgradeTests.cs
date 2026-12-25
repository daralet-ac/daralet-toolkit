using System.Collections.Generic;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    /// <summary>Loot profiles from before the server's skill rework and the material Wood's new name.</summary>
    [TestClass]
    public class LootUpgradeTests {
        private static LootRule Upgrade(params (string Key, string Value)[] values) {
            var rule = new LootRule { Values = new Dictionary<string, string>() };

            foreach (var (key, value) in values) {
                rule.Values[key] = value;
            }

            rule.RollFilters = new List<string> { "Armor:minArmorThieveryMod" };
            LootUpgrade.Apply(new LootList { Rules = new List<LootRule> { rule } });
            return rule;
        }

        [TestMethod]
        public void ThieveryIsDeceptionNow() {
            var rule = Upgrade(("Armor:minArmorThieveryMod", "50"));

            Assert.IsFalse(rule.Values.ContainsKey("Armor:minArmorThieveryMod"));
            Assert.AreEqual("50", rule.Values["Armor:minArmorDeceptionMod"]);
            CollectionAssert.AreEqual(new[] { "Armor:minArmorDeceptionMod" }, rule.RollFilters);
        }

        [TestMethod]
        public void ADeceptionFilterFilledInIsKept() {
            var rule = Upgrade(("Armor:minArmorThieveryMod", "50"), ("Armor:minArmorDeceptionMod", "20"));

            Assert.AreEqual("20", rule.Values["Armor:minArmorDeceptionMod"]);
            Assert.AreEqual(0, rule.RollFilters.Count);
        }

        [TestMethod]
        public void WoodIsMattekarHide() {
            Assert.AreEqual("Iron,MattekarHide", Upgrade(("any:material", "Iron,Wood")).Values["any:material"]);
            Assert.AreEqual("Ironwood", Upgrade(("any:material", "Ironwood")).Values["any:material"]);
        }

        [TestMethod]
        public void NothingToUpgradeIsFine() {
            LootUpgrade.Apply(null);
            LootUpgrade.Apply(new LootList());
        }
    }
}

using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class ItemTextsTests {
        [TestMethod]
        public void AnItemWithOnlyAShortDescriptionShowsIt() {
            Assert.AreEqual("A flaming arrow.", ItemTexts.Description("", "A flaming arrow."));
            Assert.AreEqual("The long one.", ItemTexts.Description("The long one.", "The short one."));
            Assert.AreEqual("", ItemTexts.Description(null, null));
        }

        [TestMethod]
        [DataRow("", "This bag contains 5 units.", false, "This bag contains 5 units.")]
        [DataRow("Use it.", "Use it.\nTrophy Quality: 3.", false, "Use it.\nTrophy Quality: 3.")]
        [DataRow("Use it.", "", false, "Use it.")]
        [DataRow("", "Ward Level: 10", true, "")]
        [DataRow("Wear it.", "Wear it.\nWard Level: 10", true, "Wear it.")]
        [DataRow(null, "Pace: Slow", true, "Pace: Slow")]
        [DataRow(null, null, false, "")]
        public void OnlyGearsOwnUseHidesTheAppraisals(string own, string appraisals, bool wearable, string shown) {
            Assert.AreEqual(shown, ItemTexts.UseText(own, appraisals, wearable));
        }

        [TestMethod]
        public void TheTextsComeFromASuccessfulAppraisal() {
            var appraisal = new CreatureAppraisal { Success = true };
            appraisal.Strings[14] = "Use it.\n";
            appraisal.Strings[15] = "Short.";

            var texts = ItemTexts.Of(appraisal);
            Assert.AreEqual("Use it.", texts.Use);
            Assert.AreEqual("Short.", texts.Short);
            Assert.AreEqual("", texts.Long);

            appraisal.Success = false;
            Assert.IsNull(ItemTexts.Of(appraisal), "a failed one leaves them out");
        }
    }
}

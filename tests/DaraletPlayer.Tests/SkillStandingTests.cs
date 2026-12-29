using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class SkillStandingTests {
        [TestMethod]
        [DataRow(null, null, SkillStanding.Untrained)]
        [DataRow(null, "Trained", SkillStanding.Trained)]
        [DataRow(SkillStanding.Unusable, "Untrained", SkillStanding.Untrained)]
        [DataRow(SkillStanding.Unusable, "Specialized", SkillStanding.Specialized)]
        [DataRow(SkillStanding.Unusable, null, SkillStanding.Unusable)]
        [DataRow(SkillStanding.Trained, "Untrained", SkillStanding.Trained)]
        [DataRow(SkillStanding.Specialized, null, SkillStanding.Specialized)]
        public void ASkillTheClientLacksIsNeverLost(int? local, string server, int standing) {
            Assert.AreEqual(standing, SkillStanding.Of(local, server));
        }

        [TestMethod]
        public void TheClientsNumbersOnlyCountWhenItHasTheSkillRight() {
            Assert.IsTrue(SkillStanding.Knows(SkillStanding.Trained, SkillStanding.Trained));
            Assert.IsFalse(SkillStanding.Knows(SkillStanding.Unusable, SkillStanding.Trained));
            Assert.IsFalse(SkillStanding.Knows(null, SkillStanding.Untrained));
        }
    }
}

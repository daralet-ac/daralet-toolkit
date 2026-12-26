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
        public void ASkillDecalLacksIsNeverLost(int? decal, string server, int standing) {
            Assert.AreEqual(standing, SkillStanding.Of(decal, server));
        }

        [TestMethod]
        public void DecalsNumbersOnlyCountWhenItHasTheSkillRight() {
            Assert.IsTrue(SkillStanding.DecalKnows(SkillStanding.Trained, SkillStanding.Trained));
            Assert.IsFalse(SkillStanding.DecalKnows(SkillStanding.Unusable, SkillStanding.Trained));
            Assert.IsFalse(SkillStanding.DecalKnows(null, SkillStanding.Untrained));
        }
    }
}

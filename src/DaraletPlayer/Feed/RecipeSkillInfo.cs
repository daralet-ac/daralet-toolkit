using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// A trade skill of yours (PlayerUiRecipeSkill in daralet-ACE): Level is what a recipe's difficulty is checked against,
    /// Training its SkillAdvancementClass (Untrained, Trained, Specialized).
    /// </summary>
    [DataContract]
    public class RecipeSkillInfo {
        [DataMember(Name = "skill")] public int Skill;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "level")] public int Level;
        [DataMember(Name = "training")] public string Training;

        public bool IsTrained => Training == "Trained" || Training == "Specialized";
    }
}

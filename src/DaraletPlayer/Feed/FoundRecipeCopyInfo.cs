using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>What a found recipe item would teach (PlayerUiFoundRecipeCopy, on the item's description).</summary>
    [DataContract]
    public class FoundRecipeCopyInfo {
        [DataMember(Name = "wcid")] public uint Wcid;
        [DataMember(Name = "quality")] public int Quality;
        [DataMember(Name = "trait")] public string Trait;
        [DataMember(Name = "skill")] public int Skill;

        /// <summary>Whether using it would teach you anything (FoundRecipe.Learn): its trait, better than you know it.</summary>
        public bool Teaches(LearnedRecipeInfo known) => Quality > (known?.Get(Trait) ?? 0);
    }
}

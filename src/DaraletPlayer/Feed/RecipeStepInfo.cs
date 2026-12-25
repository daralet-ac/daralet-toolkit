using System.Collections.Generic;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// One way to make a recipe's item (PlayerUiRecipeStep): Tier its place in RecipeRules.TierNames, for one made in
    /// tiers. Skill is only sent when it isn't the book's, Difficulty when there's a check, Varies when the chance goes by
    /// the item's workmanship too. Source is used on Target; they and Result are places in the book's Items. Amounts are
    /// left out for 1. Found is the found recipes that teach it.
    /// </summary>
    [DataContract]
    public class RecipeStepInfo {
        [DataMember(Name = "id")] public uint Id;
        [DataMember(Name = "tier")] public int? Tier;
        [DataMember(Name = "skill")] public int? Skill;
        [DataMember(Name = "difficulty")] public int? Difficulty;
        [DataMember(Name = "varies")] public bool Varies;
        [DataMember(Name = "source")] public int Source;
        [DataMember(Name = "sourceAmount")] public int? SourceAmount;
        [DataMember(Name = "target")] public int Target;
        [DataMember(Name = "targetAmount")] public int? TargetAmount;
        [DataMember(Name = "result")] public int? Result;
        [DataMember(Name = "makes")] public int? Makes;
        [DataMember(Name = "found")] public List<uint> Found;
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// What's yours of the recipes (@playerui recipes, PlayerUiRecipes in daralet-ACE): your trade skills and the found
    /// recipes you know. Version goes up when the server's recipes change, so a book asked for before is asked for again.
    /// </summary>
    [DataContract]
    public class RecipesInfo {
        [DataMember(Name = "version")] public long Version;
        [DataMember(Name = "skills")] public List<RecipeSkillInfo> Skills;
        [DataMember(Name = "learned")] public List<LearnedRecipeInfo> Learned;

        public RecipeSkillInfo Skill(int skill) => Skills?.FirstOrDefault(s => s.Skill == skill);

        public LearnedRecipeInfo Known(uint wcid) => Learned?.FirstOrDefault(l => l.Wcid == wcid);

        /// <summary>What you know of any of these found recipes together, or null if you know none.</summary>
        public LearnedRecipeInfo KnownOfAny(IEnumerable<uint> wcids) {
            LearnedRecipeInfo known = null;

            foreach (var wcid in wcids ?? Enumerable.Empty<uint>()) {
                var one = Known(wcid);

                if (one != null) {
                    known = one.Merge(known);
                }
            }

            return known;
        }

        /// <summary>The skill to show first: a specialized one, else a trained one, else whichever is first.</summary>
        public int UsualSkill() {
            var skills = Skills ?? new List<RecipeSkillInfo>();
            return (skills.FirstOrDefault(s => s.Training == "Specialized") ?? skills.FirstOrDefault(s => s.IsTrained)
                ?? skills.FirstOrDefault())?.Skill ?? 0;
        }
    }
}

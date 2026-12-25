using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// An entry of a Recipe Book (PlayerUiRecipe): one recipe, or every tier of one item. Apply: it makes nothing, but does
    /// something to its target (a bandage bound into a kit), which Effect describes.
    /// </summary>
    [DataContract]
    public class RecipeEntryInfo {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "apply")] public bool Apply;
        [DataMember(Name = "effect")] public string Effect;
        [DataMember(Name = "steps")] public List<RecipeStepInfo> Steps;

        /// <summary>The skill it takes: "50", or "1-150" over its tiers; empty for no check.</summary>
        public string DifficultyText() {
            var checks = (Steps ?? new List<RecipeStepInfo>()).Where(s => s.Difficulty.HasValue)
                .Select(s => s.Difficulty.Value).ToList();

            if (checks.Count == 0) {
                return "";
            }

            return checks.Min() == checks.Max() ? $"{checks[0]}" : $"{checks.Min()}-{checks.Max()}";
        }
    }
}

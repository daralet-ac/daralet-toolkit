using System;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// A found recipe you know (PlayerUiLearnedRecipe): the best quality you've learned in each trait, 0 for none. Knowing
    /// one with no trait at all is possible (learned before there were traits), and still opens its recipes.
    /// </summary>
    [DataContract]
    public class LearnedRecipeInfo {
        [DataMember(Name = "wcid")] public uint Wcid;
        [DataMember(Name = "bountiful")] public int Bountiful;
        [DataMember(Name = "thrifty")] public int Thrifty;
        [DataMember(Name = "deft")] public int Deft;

        public int Get(string trait) {
            switch (trait) {
                case FoundRecipes.Bountiful: return Bountiful;
                case FoundRecipes.Thrifty: return Thrifty;
                case FoundRecipes.Deft: return Deft;
                default: return 0;
            }
        }

        /// <summary>The best of both, trait by trait, for a recipe two found recipes teach (LearnedRecipe.Merge).</summary>
        public LearnedRecipeInfo Merge(LearnedRecipeInfo other) {
            return other == null ? this : new LearnedRecipeInfo {
                Wcid = Wcid,
                Bountiful = Math.Max(Bountiful, other.Bountiful),
                Thrifty = Math.Max(Thrifty, other.Thrifty),
                Deft = Math.Max(Deft, other.Deft),
            };
        }
    }
}

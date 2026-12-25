using System;
using System.Collections.Generic;
using System.Linq;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// daralet-ACE's crafting sums (RecipeManager.GetRecipeChance, SkillCheck.GetSkillChance, FoundRecipe.ApplyDeft), for
    /// the Recipes window to say your chance before you try. The server rolls it itself; these only tell.
    /// </summary>
    public static class RecipeRules {
        /// <summary>The tiers of an item made in several (RecipeBookService.TierNames), by a step's Tier.</summary>
        public static readonly string[] TierNames = {
            "Plain", "Refined", "Superior", "Superb", "Exquisite", "Grand", "Masterwork",
        };

        public static string TierName(int? tier) {
            return tier >= 0 && tier < TierNames.Length ? TierNames[tier.Value] : null;
        }

        /// <summary>
        /// The chance a step works, 0 to 1: sure with no difficulty, else by how far your skill is over it, less Deft's
        /// share of the chance to fail. Null when it can't be said: the skill isn't known, or the item used counts too.
        /// </summary>
        public static double? Chance(RecipeStepInfo step, RecipeSkillInfo skill, LearnedRecipeInfo known) {
            if (step.Varies) {
                return null;
            }

            if (!step.Difficulty.HasValue || step.Difficulty == 0) {
                return 1;
            }

            if (skill == null) {
                return null;
            }

            var chance = 1 - 1 / (1 + Math.Exp(0.03 * (skill.Level - step.Difficulty.Value)));
            return chance + (1 - chance) * FoundRecipes.Strength(known?.Deft ?? 0);
        }

        /// <summary>A chance as a percent, never rounded up to a certainty or down to none: "98%", "over 99%".</summary>
        public static string ChanceText(double chance) {
            if (chance >= 1) {
                return "100%";
            }

            var percent = chance * 100;
            return percent > 99 ? "over 99%" : percent < 1 ? "under 1%" : $"{Math.Round(percent):0}%";
        }

        /// <summary>
        /// The found recipes a step needs one of (FoundRecipeRegistry.GetGates): every one that teaches it but those that
        /// only improve it. None: anyone trained can make it.
        /// </summary>
        public static List<FoundRecipeInfo> Gates(RecipeStepInfo step, RecipeBookInfo book) {
            return (step.Found ?? new List<uint>()).Select(book.FoundRecipe).Where(f => f != null && !f.TraitOnly).ToList();
        }

        /// <summary>Whether a step needs a found recipe you don't know.</summary>
        public static bool IsLocked(RecipeStepInfo step, RecipeBookInfo book, RecipesInfo yours) {
            var gates = Gates(step, book);
            return gates.Count > 0 && gates.All(g => yours?.Known(g.Wcid) == null);
        }

        /// <summary>
        /// Whether you carry enough of both ingredients for one, by a count of what you carry of a WCID; null when that
        /// can't be told (an ingredient that's any of too many items).
        /// </summary>
        public static bool? HasIngredients(RecipeStepInfo step, RecipeBookInfo book, Func<uint, int> carried) {
            var source = Carried(book.Item(step.Source), carried);
            var target = Carried(book.Item(step.Target), carried);
            var sourceNeeds = step.SourceAmount ?? 1;
            var targetNeeds = step.TargetAmount ?? 1;

            if (source < sourceNeeds || target < targetNeeds) {
                return false;
            }

            if (source == null || target == null) {
                return null;
            }

            // one item used on another of its kind takes both from the same pile
            return step.Source != step.Target || source >= sourceNeeds + targetNeeds;
        }

        /// <summary>How many you carry of an item, any of its kinds together; null when that's too many kinds.</summary>
        public static int? Carried(RecipeItemInfo item, Func<uint, int> carried) {
            return item?.Wcids?.Sum(carried);
        }

        /// <summary>Whether text has every word of a search in it, case aside.</summary>
        public static bool HasWords(string text, string search) {
            return (search ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .All(word => (text ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}

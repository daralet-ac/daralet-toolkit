using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// A trade skill's Recipe Book as data (@playerui recipebook, PlayerUiRecipeBook in daralet-ACE), the same for
    /// everyone: its recipes, easiest first, the items they name, the found recipes that teach them and the tinkering
    /// guide's blocks. Problem says why there's none.
    /// </summary>
    [DataContract]
    public class RecipeBookInfo {
        [DataMember(Name = "version")] public long Version;
        [DataMember(Name = "skill")] public int Skill;
        [DataMember(Name = "problem")] public string Problem;
        [DataMember(Name = "recipes")] public List<RecipeEntryInfo> Recipes;
        [DataMember(Name = "items")] public List<RecipeItemInfo> Items;
        [DataMember(Name = "found")] public List<FoundRecipeInfo> Found;
        [DataMember(Name = "tinkering")] public List<string> Tinkering;

        /// <summary>Which entry makes an item, by the item's WCID, worked out the first time it's asked.</summary>
        private Dictionary<uint, int> makers;

        /// <summary>The lists the server leaves out when empty, so nothing that reads them has to check.</summary>
        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) {
            Recipes = Recipes ?? new List<RecipeEntryInfo>();
            Items = Items ?? new List<RecipeItemInfo>();
            Found = Found ?? new List<FoundRecipeInfo>();
            Tinkering = Tinkering ?? new List<string>();

            foreach (var recipe in Recipes) {
                recipe.Steps = recipe.Steps ?? new List<RecipeStepInfo>();
            }
        }

        public RecipeItemInfo Item(int? index) {
            return index >= 0 && index < Items.Count ? Items[index.Value] : null;
        }

        public FoundRecipeInfo FoundRecipe(uint wcid) => Found.FirstOrDefault(f => f.Wcid == wcid);

        /// <summary>The item an entry is shown by: what it makes, else what's used to apply it.</summary>
        public RecipeItemInfo Face(RecipeEntryInfo recipe) {
            var step = recipe.Steps.FirstOrDefault();
            return step == null ? null : Item(step.Result ?? step.Source);
        }

        /// <summary>The place in Recipes of the entry that makes this item, or -1 for one this book doesn't make.</summary>
        public int MakerOf(RecipeItemInfo item) {
            if (makers == null) {
                makers = new Dictionary<uint, int>();

                for (var i = 0; i < Recipes.Count; i++) {
                    foreach (var wcid in Recipes[i].Steps.SelectMany(s => Item(s.Result)?.Wcids ?? new List<uint>())) {
                        if (!makers.ContainsKey(wcid)) {
                            makers[wcid] = i;
                        }
                    }
                }
            }

            foreach (var wcid in item?.Wcids ?? new List<uint>()) {
                if (makers.TryGetValue(wcid, out var maker)) {
                    return maker;
                }
            }

            return -1;
        }

        /// <summary>Whether an entry has every word in its name, its items' or its found recipes'.</summary>
        public bool Matches(RecipeEntryInfo recipe, string search) {
            if (string.IsNullOrWhiteSpace(search)) {
                return true;
            }

            var names = new List<string> { recipe.Name };

            foreach (var step in recipe.Steps) {
                names.Add(Item(step.Source)?.Name);
                names.Add(Item(step.Target)?.Name);
                names.Add(Item(step.Result)?.Name);
                names.AddRange((step.Found ?? new List<uint>()).Select(f => FoundRecipe(f)?.Name));
            }

            return RecipeRules.HasWords(string.Join("\n", names), search);
        }

        /// <summary>The entries a found recipe teaches, or improves.</summary>
        public List<RecipeEntryInfo> TaughtBy(uint wcid) {
            return Recipes.Where(r => r.Steps.Any(s => s.Found?.Contains(wcid) == true)).ToList();
        }
    }
}

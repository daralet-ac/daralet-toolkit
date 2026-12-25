using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DaraletPlayer.Feed;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The Recipes page: a list of what the skill makes, and under it the picked one, a block a tier with its ingredients,
    /// how many of each you carry, and your chance. An ingredient this book makes is a link to its own recipe.
    /// </summary>
    internal sealed partial class RecipesPanel {
        private void RenderRecipesPage(RecipesOptions data, RecipeBookInfo book, RecipesInfo yours, RecipeSkillInfo skill,
            bool retail) {
            RenderSearch("Find a recipe or an ingredient", "Lists the recipes with these words in what they make, what goes "
                + "into them, or the found recipe that teaches them.");

            var first = true;

            if (Form.FlowCheck(ref first, "Have the ingredients##recipes-ready", ref data.OnlyReady,
                "Only recipes you carry both ingredients of, for at least one tier. Ones that take any of a great many items "
                + "are left out: the plugin can't tell whether you have one.")) {
                settings.Changed();
            }

            if (Form.FlowCheck(ref first, "Hide unlearned##recipes-hide-locked", ref data.HideLocked,
                "Leaves out recipes that need a found recipe you haven't learned.")) {
                settings.Changed();
            }

            var listed = new List<(int Index, bool Ready, bool Locked)>();

            for (var i = 0; i < book.Recipes.Count; i++) {
                var recipe = book.Recipes[i];

                if (!book.Matches(recipe, search)) {
                    continue;
                }

                var ready = recipe.Steps.Any(s => RecipeRules.HasIngredients(s, book, HotbarItems.CountOf) == true);
                var locked = recipe.Steps.Count > 0 && recipe.Steps.All(s => RecipeRules.IsLocked(s, book, yours));

                if ((!data.OnlyReady || ready) && (!data.HideLocked || !locked)) {
                    listed.Add((i, ready, locked));
                }
            }

            if (listed.Count == 0) {
                Widgets.TextDisabled(book.Recipes.Count == 0 ? $"No {skill.Name} recipes are known yet."
                    : "No recipes match.");
                return;
            }

            if (listed.All(l => l.Index != pickedRecipe)) {
                pickedRecipe = listed[0].Index;
            }

            ListAndDetails("recipes-list", () => RenderRecipeList(book, listed),
                () => RenderRecipe(book, book.Recipes[pickedRecipe], yours, skill), retail);
        }

        private void RenderRecipeList(RecipeBookInfo book, List<(int Index, bool Ready, bool Locked)> listed) {
            if (!Widgets.BeginTable("recipes-table", 3, Widgets.TableFlags | ImGuiTableFlags.ScrollY)) {
                return;
            }

            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("Recipe", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Skill", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("000-000").X);
            ImGui.TableSetupColumn("You", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("Unlearned").X);
            Widgets.HeadersRow("What it makes, easiest first. Click one for its ingredients and your chance of it.",
                "The skill it's checked against, over its tiers. Empty for one that always works.",
                "Ready: you carry the ingredients for at least one tier. Unlearned: it needs a found recipe you haven't "
                + "learned.");

            foreach (var (index, ready, locked) in listed) {
                var recipe = book.Recipes[index];
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var picked = index == pickedRecipe;

                if (ImGui.Selectable($"##recipe-{index}", picked, ImGuiSelectableFlags.SpanAllColumns
                    | ImGuiSelectableFlags.AllowOverlap, new Vector2(0, ImGui.GetFrameHeight()))) {
                    pickedRecipe = index;
                }

                if (picked && scrollToPicked) {
                    ImGui.SetScrollHereY();
                    scrollToPicked = false;
                }

                ImGui.SameLine(0, 0);
                icons.Draw(book.Face(recipe)?.Layers);
                Widgets.TextColored(locked ? Colors.Muted : Colors.Text,
                    recipe.Apply ? recipe.Name + " (apply)" : recipe.Name);
                ImGui.TableNextColumn();
                Widgets.TextDisabled(recipe.DifficultyText());
                ImGui.TableNextColumn();

                if (locked) {
                    Widgets.TextColored(Colors.Warning, "Unlearned");
                }
                else if (ready) {
                    Widgets.TextColored(Colors.Good, "Ready");
                }
            }

            Widgets.EndScrollingTable();
        }

        private void RenderRecipe(RecipeBookInfo book, RecipeEntryInfo recipe, RecipesInfo yours, RecipeSkillInfo skill) {
            Widgets.TextColored(ItemTooltip.Title, recipe.Name ?? "");

            if (!string.IsNullOrEmpty(recipe.Effect)) {
                Widgets.TextWrapped(recipe.Effect);
            }

            RenderTeachers(book, recipe, yours);
            ImGui.Spacing();

            for (var i = 0; i < recipe.Steps.Count; i++) {
                if (i > 0) {
                    ImGui.Separator();
                }

                RenderStep(book, recipe, recipe.Steps[i], yours, skill, i);
            }
        }

        /// <summary>
        /// The found recipes the entry's steps are taught or improved by, each a link to it on the Found recipes page, with
        /// how well you know it.
        /// </summary>
        private void RenderTeachers(RecipeBookInfo book, RecipeEntryInfo recipe, RecipesInfo yours) {
            var teachers = recipe.Steps.SelectMany(s => s.Found ?? new List<uint>()).Distinct().Select(book.FoundRecipe)
                .Where(f => f != null).ToList();

            foreach (var teacher in teachers) {
                var known = yours.Known(teacher.Wcid);

                if (ImGui.SmallButton($"{teacher.Name}##recipe-teacher-{teacher.Wcid}")) {
                    PickFound(teacher.Wcid);
                }

                Widgets.Tip((teacher.TraitOnly ? "Anyone can make this; learning this found recipe makes you better at it."
                    : "This found recipe teaches it.") + " Click to see it on the Found recipes page.");
                ImGui.SameLine();

                if (known != null) {
                    Widgets.TextColored(Colors.Good, FoundRecipes.Describe(known));
                }
                else if (teacher.TraitOnly) {
                    Widgets.TextDisabled("not learned (improves it)");
                }
                else {
                    Widgets.TextColored(Colors.Warning, "not learned (needed)");
                }
            }
        }

        /// <summary>One tier: what it makes and your chance on one line, then each ingredient on a line of its own.</summary>
        private void RenderStep(RecipeBookInfo book, RecipeEntryInfo recipe, RecipeStepInfo step, RecipesInfo yours,
            RecipeSkillInfo bookSkill, int index) {
            ImGui.PushID(index);
            var result = book.Item(step.Result);
            var makes = step.Makes > 1 ? $" x{step.Makes:N0}" : "";

            if (result != null) {
                icons.Draw(result.Layers);
                Widgets.Text(result.Name + makes);
                Widgets.Tip(Carrying(result));
            }
            else {
                Widgets.Text(RecipeRules.TierName(step.Tier) ?? (recipe.Apply ? "Apply" : recipe.Name));
            }

            // the skill named only when it isn't the book's
            var skill = step.Skill.HasValue ? yours.Skill(step.Skill.Value) : bookSkill;
            var known = yours.KnownOfAny(step.Found);
            RenderChance(step, skill, known, RecipeRules.IsLocked(step, book, yours), step.Skill.HasValue);
            ImGui.Indent();
            RenderIngredient(book, "Use", step.Source, step.SourceAmount ?? 1, "source");
            RenderIngredient(book, "on", step.Target, step.TargetAmount ?? 1, "target");
            ImGui.Unindent();
            ImGui.PopID();
        }

        private static void RenderChance(RecipeStepInfo step, RecipeSkillInfo skill, LearnedRecipeInfo known, bool locked,
            bool otherSkill) {
            var needs = step.Difficulty > 0
                ? $"{(otherSkill && skill != null ? skill.Name : "Skill")} {step.Difficulty}" : "No skill check";
            Widgets.TextDisabled(needs);
            Widgets.Tip("What your skill is checked against. At the same skill the chance is half; each point over or under "
                + "it moves it less the further you are.");
            ImGui.SameLine();

            if (locked) {
                Widgets.TextColored(Colors.Warning, "Unlearned");
                Widgets.Tip("It needs a found recipe you haven't learned: the ones above.");
                return;
            }

            if (skill != null && !skill.IsTrained) {
                Widgets.TextColored(Colors.Danger, "Untrained");
                Widgets.Tip($"You have to be trained in {skill.Name} to make it.");
                return;
            }

            var chance = RecipeRules.Chance(step, skill, known);

            if (!chance.HasValue) {
                Widgets.TextDisabled("Chance depends on the item");
                Widgets.Tip("It goes by the item's workmanship as well as your skill. The game says your chance before you "
                    + "go ahead.");
                return;
            }

            Widgets.TextColored(chance >= 0.9 ? Colors.Good : chance >= 0.5 ? Colors.Warning : Colors.Danger,
                $"Your chance: {RecipeRules.ChanceText(chance.Value)}");
            Widgets.Tip(chance >= 1 ? "It always works."
                : $"With your {skill?.Name} of {skill?.Level}"
                    + (known?.Deft > 0 ? $" and Deft {known.Deft}" : "") + ". The server rolls it when you try.");
        }

        /// <summary>
        /// "Use [icon] 12/4 Refined Thread": an ingredient, how many you carry of how many it takes, and a link to its
        /// recipe when this book makes it.
        /// </summary>
        private void RenderIngredient(RecipeBookInfo book, string word, int index, int needs, string id) {
            var item = book.Item(index);

            if (item == null) {
                return;
            }

            Widgets.TextDisabled(word);
            ImGui.SameLine();
            icons.Draw(item.Layers);
            var carried = RecipeRules.Carried(item, HotbarItems.CountOf);
            var maker = book.MakerOf(item);

            // before the name, which may wrap: how many you carry of how many it takes
            Widgets.TextColored(carried >= needs ? Colors.Good : Colors.Muted,
                carried.HasValue ? $"{carried:N0}/{needs:N0}" : $"{needs:N0}");
            Widgets.Tip(carried.HasValue ? "How many you carry, in all your packs, of how many it takes."
                : "How many it takes.");
            ImGui.SameLine();

            if (maker >= 0 && maker != pickedRecipe) {
                if (ImGui.SmallButton($"{item.Name}##ingredient-{id}")) {
                    PickRecipe(maker);
                }

                Widgets.Tip($"{Carrying(item)} Click for how it's made.");
            }
            else {
                Widgets.TextWrapped(item.Name);
                Widgets.Tip(Carrying(item));
            }
        }

        private static string Carrying(RecipeItemInfo item) {
            var carried = RecipeRules.Carried(item, HotbarItems.CountOf);
            return !carried.HasValue ? "Any of a great many items, so the plugin can't say whether you carry one."
                : carried == 0 ? $"You carry no {item.Name}." : $"You carry {carried:N0}.";
        }

        /// <summary>Goes to a recipe from a link: the filters that could hide it are cleared.</summary>
        private void PickRecipe(int index) {
            pickedRecipe = index;
            search = "";
            scrollToPicked = true;

            if (Data.OnlyReady || Data.HideLocked) {
                Data.OnlyReady = false;
                Data.HideLocked = false;
                settings.Changed();
            }

            OpenPage(RecipesOptions.RecipesPage);
        }
    }
}

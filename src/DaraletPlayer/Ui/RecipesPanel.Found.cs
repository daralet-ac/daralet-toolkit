using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DaraletPlayer.Feed;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The Found recipes page: every found recipe that teaches or improves something in the book, with the quality you know
    /// each trait at; and under the list the picked one, what each trait does for you, what it teaches, and the copies you
    /// carry, with whether each would teach you more and a button to learn it.
    /// </summary>
    internal sealed partial class RecipesPanel {
        private static readonly (string Value, string Label)[] FoundShows = {
            (RecipesOptions.FoundAll, "All"),
            (RecipesOptions.FoundKnown, "Learned"),
            (RecipesOptions.FoundUnknown, "Not learned"),
        };

        private static readonly Vector4 SuperiorBand = new Vector4(0.4f, 0.9f, 0.45f, 1);
        private static readonly Vector4 ExquisiteBand = new Vector4(0.35f, 0.6f, 1, 1);

        private void RenderFoundPage(RecipesOptions data, RecipeBookInfo book, RecipesInfo yours, RecipeSkillInfo skill,
            bool retail) {
            RenderSearch("Find a found recipe or what it teaches", "Lists the found recipes with these words in their name, "
                + "or in the name of something they teach.");

            if (Form.Segmented("recipes-found-show", FoundShows, ref data.FoundShow)) {
                settings.Changed();
            }

            ImGui.SameLine();
            Widgets.TextDisabled($"{book.Found.Count(f => yours.Known(f.Wcid) != null)} of {book.Found.Count} learned");

            var listed = book.Found.Where(f => data.FoundShow == RecipesOptions.FoundAll
                    || data.FoundShow == RecipesOptions.FoundKnown == (yours.Known(f.Wcid) != null))
                .Where(f => RecipeRules.HasWords(f.Name + "\n"
                    + string.Join("\n", book.TaughtBy(f.Wcid).Select(r => r.Name)), search))
                .ToList();

            if (listed.Count == 0) {
                Widgets.TextDisabled(book.Found.Count == 0 ? $"There are no found recipes for {skill.Name}."
                    : "No found recipes match.");
                return;
            }

            if (listed.All(f => f.Wcid != pickedFound)) {
                pickedFound = listed[0].Wcid;
            }

            ListAndDetails("recipes-found", () => RenderFoundList(listed, yours),
                () => RenderFound(book, listed.First(f => f.Wcid == pickedFound), yours), retail);
        }

        private void RenderFoundList(List<FoundRecipeInfo> listed, RecipesInfo yours) {
            if (!Widgets.BeginTable("recipes-found-table", 4, Widgets.TableFlags | ImGuiTableFlags.ScrollY)) {
                return;
            }

            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("Found recipe", ImGuiTableColumnFlags.WidthStretch);

            foreach (var trait in FoundRecipes.Traits) {
                ImGui.TableSetupColumn(trait, ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize(trait).X);
            }

            Widgets.HeadersRow("Dropped by humanoids and found in chests; using one learns it. Greyed until you have.",
                FoundRecipes.TraitTip(FoundRecipes.Bountiful), FoundRecipes.TraitTip(FoundRecipes.Thrifty),
                FoundRecipes.TraitTip(FoundRecipes.Deft));

            foreach (var found in listed) {
                var known = yours.Known(found.Wcid);
                var picked = found.Wcid == pickedFound;
                var carried = HotbarItems.CountOf(found.Wcid);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();

                if (ImGui.Selectable($"##found-{found.Wcid}", picked, ImGuiSelectableFlags.SpanAllColumns
                    | ImGuiSelectableFlags.AllowOverlap, new Vector2(0, ImGui.GetFrameHeight()))) {
                    pickedFound = found.Wcid;
                }

                if (picked && scrollToPicked) {
                    ImGui.SetScrollHereY();
                    scrollToPicked = false;
                }

                ImGui.SameLine(0, 0);
                icons.Draw(found.Layers);
                Widgets.TextColored(known == null ? Colors.Muted : Colors.Text,
                    carried > 0 ? $"{found.Name} (carrying {carried:N0})" : found.Name);

                foreach (var trait in FoundRecipes.Traits) {
                    ImGui.TableNextColumn();
                    var quality = known?.Get(trait) ?? 0;

                    if (quality > 0) {
                        Widgets.TextColored(BandColor(quality), $"{quality}");
                        Widgets.Tip($"{trait} {quality} ({FoundRecipes.Band(quality)}): "
                            + $"{FoundRecipes.Effect(trait, quality)}.");
                    }
                    else {
                        Widgets.TextDisabled("-");
                    }
                }
            }

            Widgets.EndScrollingTable();
        }

        private void RenderFound(RecipeBookInfo book, FoundRecipeInfo found, RecipesInfo yours) {
            var known = yours.Known(found.Wcid);
            Widgets.TextColored(ItemTooltip.Title, found.Name ?? "");

            if (known == null) {
                Widgets.TextColored(found.TraitOnly ? Colors.Muted : Colors.Warning, "Not learned");
            }
            else {
                Widgets.TextColored(Colors.Good, "Learned");
            }

            if (!found.Drops) {
                ImGui.SameLine();
                Widgets.TextDisabled("(can't be found at the moment)");
                Widgets.Tip("Nothing drops it for now.");
            }

            RenderCopies(found, known);
            ImGui.Spacing();

            foreach (var trait in FoundRecipes.Traits) {
                RenderTrait(trait, known?.Get(trait) ?? 0);
            }

            ImGui.Spacing();
            Widgets.TextColored(ItemTooltip.Heading, found.TraitOnly ? "Improves" : "Teaches");
            Widgets.Tip(found.TraitOnly ? "Anyone trained can make these; learning this found recipe makes you "
                + "better at them."
                : "What you can make once you've learned it.");

            var taught = book.TaughtBy(found.Wcid);

            foreach (var recipe in taught) {
                icons.Draw(book.Face(recipe)?.Layers);
                var index = book.Recipes.IndexOf(recipe);

                if (ImGui.SmallButton($"{recipe.Name}##taught-{index}")) {
                    PickRecipe(index);
                }

                Widgets.Tip("Click for its ingredients and your chance of it.");
            }

            if (taught.Count == 0) {
                Widgets.TextDisabled("Nothing in this book.");
            }
        }

        /// <summary>A trait as a bar of its quality, with what that does; the bar in its band's colour.</summary>
        private static void RenderTrait(string trait, int quality) {
            var text = quality > 0 ? $"{trait} {quality}: {FoundRecipes.Effect(trait, quality)}" : $"{trait}: not learned";
            var width = System.Math.Max(ImGui.CalcTextSize(text).X + ImGui.GetFontSize(), Widgets.Scaled(300));
            var color = BandColor(quality);

            // darker than the band's text colour, for the words over it
            Widgets.Bar(quality / (float)FoundRecipes.MaxQuality, new Vector4(color.X * 0.5f, color.Y * 0.5f,
                color.Z * 0.5f, 1), text, System.Math.Min(width, ImGui.GetContentRegionAvail().X), ImGui.GetFrameHeight());
            Widgets.Tip(FoundRecipes.TraitTip(trait) + " A better copy raises it. Qualities: Common to 40, Superior to 70, "
                + "Exquisite to 90, Masterwork to 100.");
        }

        /// <summary>The copies you carry, best first: what each would teach, and Learn for one that would.</summary>
        private void RenderCopies(FoundRecipeInfo found, LearnedRecipeInfo known) {
            var ids = HotbarItems.Carried().Where(o => unchecked((uint)o.Type) == found.Wcid).Select(o => o.Id).ToList();

            foreach (var id in ids) {
                var guid = unchecked((uint)id);
                feed.Describe(guid);

                if (!feed.Described.TryGetValue(guid, out var described) || described.FoundRecipe == null) {
                    Widgets.TextDisabled("You carry one: " + feed.DescribeWaitText(guid));
                    continue;
                }

                var copy = described.FoundRecipe;
                var teaches = copy.Teaches(known);

                if (Widgets.Button($"Learn##found-copy-{guid}", teaches, teaches
                    ? "Uses this copy up to learn it, as using it from your pack does. The server checks you're trained."
                    : $"You know {copy.Trait} as well or better already, so it's only worth keeping to trade.")) {
                    CoreManager.Current.Actions.UseItem(id, 0);
                    feed.RefreshRecipesSoon();
                }

                ImGui.SameLine();
                Widgets.TextColored(BandColor(copy.Quality),
                    $"{copy.Trait} {copy.Quality} ({FoundRecipes.Band(copy.Quality)})");
                Widgets.Tip($"A copy you carry: {FoundRecipes.Effect(copy.Trait, copy.Quality)}.");
            }
        }

        /// <summary>A quality's band as a colour, as the items' roll colours go: grey, green, blue, gold.</summary>
        private static Vector4 BandColor(int quality) {
            switch (FoundRecipes.Band(quality)) {
                case "Masterwork": return ItemTooltip.Title;
                case "Exquisite": return ExquisiteBand;
                case "Superior": return SuperiorBand;
                default: return Colors.Detail;
            }
        }

        /// <summary>Goes to a found recipe from a link, the filters that could hide it cleared.</summary>
        private void PickFound(uint wcid) {
            pickedFound = wcid;
            search = "";
            scrollToPicked = true;
            Data.FoundShow = RecipesOptions.FoundAll;
            settings.Changed();
            OpenPage(RecipesOptions.FoundPage);
        }
    }
}

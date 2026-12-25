using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DaraletPlayer.Feed;
using Decal.Adapter;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The trade skills' Recipe Books as a window to look things up in, and the same as the Recipes tab: every recipe with
    /// your chance of it and what you carry for it (RecipesPanel.Recipes.cs), the found recipes you've learned and still
    /// could (RecipesPanel.Found.cs), and the tinkering guide. The books come from the server as data (@playerui
    /// recipebook), what's yours beside them (@playerui recipes). With Replace on, using a Recipe Book opens this window at
    /// its skill instead of the book's pages (RecipesPanel.Book.cs).
    /// </summary>
    internal sealed partial class RecipesPanel : GamePanel {
        /// <summary>How often your skills and learned recipes are asked for while they show.</summary>
        public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

        private const string SettingsTabName = "Recipes tab's Settings";

        private readonly ItemIcons icons;
        private readonly PlayerFeed feed;
        private readonly BookReader reader;
        private readonly GamePanelInterceptor interceptor;
        private readonly BookPanelTaker taker;

        private string search = "";

        /// <summary>The book the picked entries are of: another skill's, or a newer one, starts again.</summary>
        private RecipeBookInfo shown;
        private int pickedRecipe;
        private uint pickedFound;

        /// <summary>The list scrolls to the picked row the next time it's drawn, for one picked by a link.</summary>
        private bool scrollToPicked;

        public RecipesPanel(Settings settings, ItemIcons icons, PlayerFeed feed, BookReader reader)
            : base("recipes", "Recipes", settings, new uint[0], new Vector2(420, 120), hideWhen: () => false,
                defaultSize: new Vector2(480, 560)) {
            this.icons = icons;
            this.feed = feed;
            this.reader = reader;
            reader.TakenBy = Takes;
            interceptor = new GamePanelInterceptor("Recipes", BookPanel.GamePanelId, () => reader.Taken, Window,
                onceDrawn: true);
            taker = new BookPanelTaker("Recipes", Window);
            CoreManager.Current.RenderFrame += Core_RenderFrame;
            StartReplace();
            settings.Swapped += StartReplace;
            CoreManager.Current.EchoFilter.ClientDispatch += EchoFilter_ClientDispatch;
        }

        public override string SettingsTab => SettingsTabName;

        private RecipesOptions Data => settings.Data.Recipes ?? (settings.Data.Recipes = new RecipesOptions());

        protected override string ReplaceTip => "Using a trade skill's Recipe Book opens the plugin's Recipes window at that "
            + "skill instead of the book's pages. Read as a book, in the window, still shows the pages.";

        protected override string WindowTip => "Shows the Recipes tab in a window of its own, to keep on screen while you "
            + "craft.";

        /// <summary>The Recipes tab: its settings folded at the top, then what the window shows.</summary>
        public void RenderTab() {
            if (Form.SettingsHeader("recipes-settings", "The Recipes window: whether it's on screen, whether it opens in "
                + "place of a Recipe Book's pages, its look, size and background.")) {
                using var fold = Form.Folded();
                RenderSettings();
                ImGui.Spacing();
            }

            Render(retail: false);
        }

        protected override void RenderContents() {
            Render(Retail);
        }

        protected override void RenderOwnSettings() {
            if (!Form.BeginForm("recipes-window-rows")) {
                return;
            }

            Form.Label("Place", "Whether the window has a place of its own, or shares the one the Inventory, Quests and "
                + "other panels take turns in.");
            var shares = Window.SharesNow?.Invoke() ?? false;
            ImGui.BeginDisabled(!settings.Data.SharedWindow);

            if (ImGui.Checkbox("Share with the other panels##recipes-shares", ref shares)) {
                Window.SetShares?.Invoke(shares);
            }

            ImGui.EndDisabled();
            Widgets.Tip("Shows the Recipes window in the shared window, in place of whichever panel was open there, with a "
                + "tab for it. Unticked, it's a window of its own, to keep beside your packs. Also in its right-click "
                + "menu. Needs Shared window, under Client UI Override.");

            Form.Label("Last book", "What happened the last time a Recipe Book was used, for when one doesn't open this "
                + "window. Also in log.txt.");
            Widgets.TextWrapped(taker.Status ?? "None used yet.");
            ImGui.EndTable();
        }

        private void Render(bool retail) {
            if (CoreManager.Current.CharacterFilter.LoginStatus != 3) {
                Widgets.TextDisabled("Not in the world yet.");
                return;
            }

            if (!feed.Supports(PlayerFeed.KindRecipeBook)) {
                Widgets.TextColored(Colors.Warning, "This server is too old for the Recipes tab.");
                return;
            }

            feed.Refresh(PlayerFeed.KindRecipes, RefreshInterval);
            var yours = feed.Recipes;

            if (yours?.Skills == null || yours.Skills.Count == 0) {
                Widgets.TextDisabled("Loading...");
                return;
            }

            OpenWantedSkill(yours);
            var data = Data;
            var skill = yours.Skill(data.Skill) ?? yours.Skill(yours.UsualSkill());
            skill = RenderSkillPicker(yours, skill);
            var book = feed.RecipeBook(skill.Skill);

            if (!skill.IsTrained) {
                Widgets.TextColored(Colors.Warning, $"You aren't trained in {skill.Name}, so you can't make these.");
            }

            if (book == null) {
                Widgets.TextDisabled("Loading the recipes...");
                return;
            }

            if (book.Problem != null) {
                Widgets.TextWrapped(book.Problem);
                return;
            }

            if (!ReferenceEquals(book, shown)) {
                // the same skill's book, newer, keeps its search; its places may have moved, so the picks start again
                shown = book;
                pickedRecipe = -1;
                pickedFound = 0;
            }

            var page = RenderPageTabs(data, book, retail);

            if (page == RecipesOptions.FoundPage) {
                RenderFoundPage(data, book, yours, skill, retail);
            }
            else if (page == RecipesOptions.TinkeringPage) {
                RenderTinkering(book);
            }
            else {
                RenderRecipesPage(data, book, yours, skill, retail);
            }
        }

        /// <summary>The trade skill, picked from a list with your level in each, and Read as a book beside it.</summary>
        private RecipeSkillInfo RenderSkillPicker(RecipesInfo yours, RecipeSkillInfo skill) {
            var asBook = CanReadAsBook(skill);
            const string bookLabel = "Read as a book";
            var width = ImGui.GetContentRegionAvail().X;

            if (asBook) {
                width -= ImGui.CalcTextSize(bookLabel).X + ImGui.GetStyle().FramePadding.X * 2
                    + ImGui.GetStyle().ItemSpacing.X;
            }

            ImGui.SetNextItemWidth(Math.Max(Widgets.Scaled(100), Math.Min(width, Widgets.Scaled(260))));

            if (Combos.Begin("##recipes-skill", SkillLabel(skill), ImGuiComboFlags.HeightLarge)) {
                foreach (var one in yours.Skills) {
                    if (Combos.Item($"{SkillLabel(one)}##recipes-skill-{one.Skill}", one.Skill == skill.Skill)) {
                        PickSkill(one.Skill);
                        skill = one;
                    }
                }

                Combos.End();
            }

            Widgets.Tip("The trade skill whose recipes to show, and your skill in it now.");

            if (asBook) {
                ImGui.SameLine();

                if (ImGui.Button(bookLabel)) {
                    ReadAsBook();
                }

                Widgets.Tip("Opens the Recipe Book you used at its pages, in the Book window or the game's.");
            }

            return skill;
        }

        private static string SkillLabel(RecipeSkillInfo skill) {
            return skill.IsTrained ? $"{skill.Name} {skill.Level}" : $"{skill.Name} (untrained)";
        }

        private void PickSkill(int skill) {
            if (Data.Skill != skill) {
                Data.Skill = skill;
                settings.Changed();
            }
        }

        /// <summary>The pages' tabs, and which one shows: Tinkering only for a skill that tinkers.</summary>
        private string RenderPageTabs(RecipesOptions data, RecipeBookInfo book, bool retail) {
            var tabs = new List<(string, string, string)> {
                ("Recipes", RecipesOptions.RecipesPage, "What the skill makes, easiest first."),
                ("Found recipes", RecipesOptions.FoundPage, "The recipes found on humanoids and in chests: what each "
                    + "teaches or improves, and how well you know it."),
            };

            if (book.Tinkering.Count > 0) {
                tabs.Add(("Tinkering", RecipesOptions.TinkeringPage, "What each kind of salvage does to an item."));
            }

            var page = tabs.Any(t => t.Item2 == data.Page) ? data.Page : RecipesOptions.RecipesPage;
            var clicked = GamePanelArt.Tabs("recipes", tabs.ToArray(), page, retail, 90);

            if (clicked == null) {
                return page;
            }

            OpenPage(clicked);
            return clicked;
        }

        private void OpenPage(string page) {
            if (Data.Page != page) {
                Data.Page = page;
                settings.Changed();
            }
        }

        private void RenderSearch(string hint, string tip) {
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##recipes-search", hint, ref search, 100);
            Widgets.Tip(tip);
        }

        /// <summary>A list over what's picked in it, with the divider between them.</summary>
        private static void ListAndDetails(string id, Action list, Action details, bool retail) {
            var avail = ImGui.GetContentRegionAvail().Y;
            var least = ImGui.GetFrameHeightWithSpacing() * 4;
            var listHeight = Panes.Size(id, Math.Max(least, avail * 0.5f), avail, least, least);

            if (Widgets.BeginChild(id, new Vector2(0, listHeight), false)) {
                list();
            }

            Widgets.EndChild();
            Panes.Divider(id, false, listHeight, avail, least, least, "Drag to make the list taller or shorter.");

            if (retail) {
                GamePanelArt.Separator(true);
            }

            if (Widgets.BeginChild(id + "-details", Vector2.Zero, false)) {
                details();
            }

            Widgets.EndChild();
        }

        /// <summary>The tinkering guide: a heading and its words for each salvage, those with the search's words.</summary>
        private void RenderTinkering(RecipeBookInfo book) {
            RenderSearch("Find a salvage or what it does", "Lists the salvage whose name or effect has these words: "
                + "\"ward\", say, or \"linen\".");

            if (Widgets.BeginChild("recipes-tinkering", Vector2.Zero, false)) {
                var any = false;

                foreach (var block in book.Tinkering.Where(b => RecipeRules.HasWords(b, search))) {
                    var end = block.IndexOf('\n');
                    any = true;
                    Widgets.TextColored(ItemTooltip.Heading, end < 0 ? block : block.Substring(0, end));

                    if (end >= 0) {
                        Widgets.TextWrapped(block.Substring(end + 1).Trim());
                    }

                    ImGui.Spacing();
                }

                if (!any) {
                    Widgets.TextDisabled("Nothing matches.");
                }
            }

            Widgets.EndChild();
        }

        public override void Dispose() {
            CoreManager.Current.EchoFilter.ClientDispatch -= EchoFilter_ClientDispatch;
            settings.Swapped -= StartReplace;
            reader.TakenBy = book => false;
            CoreManager.Current.RenderFrame -= Core_RenderFrame;
            taker.Dispose();
            interceptor.Dispose();
            base.Dispose();
        }
    }
}

using System;
using System.Linq;
using DaraletPlayer.Feed;
using Decal.Adapter;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Using a Recipe Book: with Replace on, the window opens at its skill the moment the client asks to use it (its use
    /// message, from the game's pack or the plugin's lists), without waiting for the server's pages. When those come the
    /// book's kept shut (BookReader.Taken, which the Book window leaves alone; the game's own book panel is closed by the
    /// interceptor as it opens). `[recipes]` lines in log.txt.
    /// </summary>
    internal sealed partial class RecipesPanel {
        private const int ClientAction = 0xF7B1;
        private const int UseAction = 0x0036;

        /// <summary>How long after Read as a book the book has to open, or the next one's taken as ever.</summary>
        private const int ReadAsBookMs = 3000;

        /// <summary>The Recipe Book last used, and its skill's name; 0 for none.</summary>
        private uint bookId;
        private string bookSkill;

        /// <summary>The skill to open at, by name, once the server's said which number it has.</summary>
        private string wantedSkill;

        private int? readAsBookAt;

        /// <summary>The game's panel open last frame (BookPanelTaker.OpenPanel).</summary>
        private uint? panelWas;

        /// <summary>Whether a book used now was asked for as pages (Read as a book).</summary>
        private bool AsPages => readAsBookAt.HasValue && Environment.TickCount - readAsBookAt.Value < ReadAsBookMs;

        /// <summary>Replace on, once for any settings: the other panels' start off.</summary>
        private void StartReplace() {
            if (Data.ReplaceStarted) {
                return;
            }

            Data.ReplaceStarted = true;
            Options.Replace = true;
            settings.Changed();
        }

        /// <summary>The client asking to use something (game action 0x0036: a sequence number, the action, the item).</summary>
        private void EchoFilter_ClientDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                if (e.Message.Type != ClientAction) {
                    return;
                }

                var data = e.Message.RawData;

                if (data == null || data.Length < 16 || BitConverter.ToInt32(data, 8) != UseAction) {
                    return;
                }

                var id = BitConverter.ToInt32(data, 12);
                var item = CoreManager.Current.WorldFilter[id];
                var skill = item == null ? 0 : RecipeBooks.SkillOfItem(item.Type);

                if (skill == 0) {
                    if (item?.Name?.IndexOf("Recipe", StringComparison.OrdinalIgnoreCase) >= 0) {
                        taker.Say($"{item.Name} used, which isn't known as a Recipe Book (kind {item.Type})");
                    }

                    return;
                }

                var opens = Options.Replace && !AsPages && feed.Supports(PlayerFeed.KindRecipeBook);
                var why = $"{item.Name} used: " + (opens ? "the Recipes window opened"
                    : AsPages ? "read as a book" : !Options.Replace ? "Recipes is off under Client UI Override, so its pages"
                    : "this server has no recipes for the plugin, so its pages");

                if (opens) {
                    PickSkill(skill);
                    taker.Begin(why);
                }
                else {
                    taker.Say(why);
                }
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        /// <summary>Whether a book just opened is this window's to show, not the Book window's.</summary>
        private bool Takes(BookData book) {
            var skill = RecipeBooks.SkillOf(book);

            if (skill == null || !feed.Supports(PlayerFeed.KindRecipeBook)) {
                return false;
            }

            bookId = book.BookId;
            bookSkill = skill;

            if (AsPages || !Options.Replace) {
                return false;
            }

            wantedSkill = skill;
            taker.Begin($"the {skill} book's pages came");
            return true;
        }

        /// <summary>
        /// In case neither message was heard: a game panel opening that isn't one of the others known, with a Recipe Book
        /// selected (as a double-click leaves it), is that book's.
        /// </summary>
        private void Core_RenderFrame(object sender, EventArgs e) {
            try {
                if (CoreManager.Current.CharacterFilter.LoginStatus != 3) {
                    return;
                }

                var open = BookPanelTaker.OpenPanel();
                var opened = open.HasValue && open != panelWas;
                panelWas = open;

                if (!opened || BookPanelTaker.OtherPanels.Contains(open.Value) || !Options.Replace || AsPages
                    || !feed.Supports(PlayerFeed.KindRecipeBook)) {
                    return;
                }

                var item = CoreManager.Current.WorldFilter[CoreManager.Current.Actions.CurrentSelection];
                var skill = item == null ? 0 : RecipeBooks.SkillOfItem(item.Type);

                if (skill != 0) {
                    PickSkill(skill);
                    taker.Begin($"{item.Name} selected as the game's panel {open} opened");
                }
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        private void OpenWantedSkill(RecipesInfo yours) {
            if (wantedSkill == null) {
                return;
            }

            var skill = yours.Skills.FirstOrDefault(s => s.Name == wantedSkill);
            wantedSkill = null;

            if (skill != null) {
                PickSkill(skill.Skill);
            }
        }

        /// <summary>Whether the Recipe Book last used is this skill's, and still yours to open.</summary>
        private bool CanReadAsBook(RecipeSkillInfo skill) {
            return bookId != 0 && bookSkill == skill.Name && HotbarItems.IsMine(unchecked((int)bookId));
        }

        /// <summary>The book used again, and left to the Book window, or the game's, when it opens.</summary>
        private void ReadAsBook() {
            readAsBookAt = Environment.TickCount;
            CoreManager.Current.Actions.UseItem(unchecked((int)bookId), 0);
        }
    }
}

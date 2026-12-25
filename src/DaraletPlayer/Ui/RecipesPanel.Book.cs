using System;
using System.Linq;
using DaraletPlayer.Feed;
using Decal.Adapter;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Using a Recipe Book: with Replace on, the window opens at its skill and the book's pages stay shut (BookReader.Taken,
    /// which the Book window leaves alone; the game's own book panel is closed by the interceptor as it opens).
    /// </summary>
    internal sealed partial class RecipesPanel {
        /// <summary>How long after Read as a book the book has to open, or the next one's taken as ever.</summary>
        private const int ReadAsBookMs = 3000;

        /// <summary>The Recipe Book last used, and its skill's name; 0 for none.</summary>
        private uint bookId;
        private string bookSkill;

        /// <summary>The skill to open at, by name, once the server's said which number it has.</summary>
        private string wantedSkill;

        private int? readAsBookAt;

        /// <summary>Whether a book just opened is this window's to show, not the Book window's.</summary>
        private bool Takes(BookData book) {
            var skill = RecipeBooks.SkillOf(book);

            if (skill == null || !feed.Supports(PlayerFeed.KindRecipeBook)) {
                return false;
            }

            bookId = book.BookId;
            bookSkill = skill;
            var asPages = readAsBookAt.HasValue && Environment.TickCount - readAsBookAt.Value < ReadAsBookMs;
            readAsBookAt = null;

            if (asPages || !Options.Replace) {
                return false;
            }

            wantedSkill = skill;
            Window.Visible = true;
            Window.BringToFront();
            return true;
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

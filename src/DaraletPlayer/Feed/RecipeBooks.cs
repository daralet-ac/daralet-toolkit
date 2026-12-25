using System;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// Tells a trade skill's Recipe Book from any other book opened (RecipeBookService in daralet-ACE, which writes its
    /// pages as it's opened): no author, and a first page headed "Weaving Recipes". A book with pages of its own, like the
    /// Spellcrafter's Tome, isn't one.
    /// </summary>
    public static class RecipeBooks {
        private const string Heading = " Recipes";

        /// <summary>The trade skill the book is of, by name, or null for any other book.</summary>
        public static string SkillOf(BookData book) {
            if (book == null || book.Pages.Count == 0 || book.Pages[0].AuthorId != 0 || book.Pages[0].Text == null) {
                return null;
            }

            var line = book.Pages[0].Text.Split('\n')[0].TrimEnd('\r');

            // the heading alone on its line, over a blank one, as the server writes it
            return line.Length > Heading.Length && line.Length < 40 && line.EndsWith(Heading, StringComparison.Ordinal)
                && book.Pages[0].Text.Replace("\r", "").StartsWith(line + "\n\n", StringComparison.Ordinal)
                ? line.Substring(0, line.Length - Heading.Length)
                : null;
        }
    }
}

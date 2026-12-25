using System;
using System.Collections.Generic;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// Tells a trade skill's Recipe Book from any other book opened (RecipeBookService in daralet-ACE, which writes its
    /// pages as it's opened): no author, and a first page headed "Weaving Recipes". A book with pages of its own, like the
    /// Spellcrafter's Tome, isn't one.
    /// </summary>
    public static class RecipeBooks {
        private const string Heading = " Recipes";

        /// <summary>
        /// The Recipe Books in the world database (its Crafting/Recipe Books) and the trade skill of each, by weenie class id:
        /// known the moment one's used, before the server's sent its pages.
        /// </summary>
        private static readonly Dictionary<int, int> Books = new Dictionary<int, int> {
            [1053991] = 38, // Alchemy
            [1053992] = 39, // Cooking
            [1053993] = 28, // Weaponsmithing
            [1053994] = 29, // Leatherworking
            [1053995] = 26, // Weaving
            [1053996] = 37, // Woodworking
            [1053997] = 18, // Jewelcrafting
            [1053998] = 17, // Armorsmithing
            [1053999] = 42, // Gearcrafting
        };

        /// <summary>The trade skill of a Recipe Book by its weenie class id, or 0 for anything else.</summary>
        public static int SkillOfItem(int wcid) {
            return Books.TryGetValue(wcid, out var skill) ? skill : 0;
        }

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

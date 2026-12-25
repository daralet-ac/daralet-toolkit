using System;
using System.Collections.Generic;
using System.Linq;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// The found recipes' rules, as daralet-ACE has them (FoundRecipe.cs), to explain them: a found recipe has a quality
    /// from 1 to 100 and one trait, whose strength is half the quality as a percent. The server decides what happens; these
    /// only tell.
    /// </summary>
    public static class FoundRecipes {
        public const string Bountiful = "Bountiful";
        public const string Thrifty = "Thrifty";
        public const string Deft = "Deft";

        public const int MaxQuality = 100;

        public static readonly string[] Traits = { Bountiful, Thrifty, Deft };

        /// <summary>
        /// What you know of a found recipe, for the item tooltips, set by PlayerHud: whether the server's said yet, and
        /// what you know (null for nothing).
        /// </summary>
        public static Func<uint, (bool Told, LearnedRecipeInfo Known)> Learned = wcid => (false, null);

        /// <summary>A quality's band (GetBand), which its parchment's colour shows too.</summary>
        public static string Band(int quality) {
            return quality >= 91 ? "Masterwork" : quality >= 71 ? "Exquisite" : quality >= 41 ? "Superior" : "Common";
        }

        /// <summary>A trait's strength at a quality, 0 to 0.5 (GetStrength).</summary>
        public static double Strength(int quality) => Math.Max(0, Math.Min(MaxQuality, quality)) / 200.0;

        /// <summary>What a trait does at a quality: "30% chance of one more", worded as the server's messages are.</summary>
        public static string Effect(string trait, int quality) {
            var percent = (int)Math.Round(Strength(quality) * 100);

            switch (trait) {
                case Bountiful: return $"{percent}% chance of one more";
                case Thrifty: return $"{percent}% chance an ingredient isn't used up";
                case Deft: return $"{percent}% less chance to fail";
                default: return "";
            }
        }

        /// <summary>What a trait is, for its tooltips.</summary>
        public static string TraitTip(string trait) {
            switch (trait) {
                case Bountiful:
                    return "A chance of making one more than the recipe makes: half its quality, so up to 50%.";
                case Thrifty:
                    return "A chance that an ingredient that would be used up isn't: half its quality, so up to 50%.";
                case Deft:
                    return "Takes away part of your chance to fail: half its quality, so up to 50% of it.";
                default:
                    return "";
            }
        }

        /// <summary>"Bountiful 60, Deft 12", or "no trait yet" for one learned before there were traits.</summary>
        public static string Describe(LearnedRecipeInfo known) {
            var parts = Traits.Where(t => known.Get(t) > 0).Select(t => $"{t} {known.Get(t)}").ToList();
            return parts.Count == 0 ? "no trait yet" : string.Join(", ", parts);
        }

        /// <summary>A found recipe item's lines for its tooltip: its quality and trait, and whether it teaches you more.</summary>
        public static List<ItemLine> Lines(FoundRecipeCopyInfo copy) {
            var lines = new List<ItemLine> {
                new ItemLine("Found Recipe", ItemLineStyle.Heading),
                new ItemLine($"Quality: {copy.Quality} ({Band(copy.Quality)})", ItemLineStyle.Text),
                new ItemLine($"{copy.Trait}: {Effect(copy.Trait, copy.Quality)}", ItemLineStyle.Text),
            };

            var (told, known) = Learned(copy.Wcid);

            if (!told) {
                return lines;
            }

            if (known == null) {
                lines.Add(new ItemLine("You don't know this recipe yet.", ItemLineStyle.Good));
            }
            else {
                lines.Add(new ItemLine($"You know it with {Describe(known)}.", ItemLineStyle.Detail));
                lines.Add(copy.Teaches(known)
                    ? new ItemLine($"Better {copy.Trait} than you know.", ItemLineStyle.Good)
                    : new ItemLine("Teaches you nothing new.", ItemLineStyle.Bad));
            }

            return lines;
        }
    }
}

using System;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// How far a skill's trained, numbered as the server's SkillAdvancementClass, from the two places that may say: the game
    /// on this computer (the client's own copy, else Decal's, which can lack one of Daralet's or have it wrong), and
    /// the server's word on your trade skills (RecipeSkillInfo). A skill neither says anything about is untrained, not missing.
    /// </summary>
    public static class SkillStanding {
        public const int Unusable = 0;
        public const int Untrained = 1;
        public const int Trained = 2;
        public const int Specialized = 3;

        /// <summary>
        /// The further of the two, as either can be a moment behind when you've just trained it. An Unusable stands
        /// only while the server says nothing.
        /// </summary>
        public static int Of(int? local, string server) {
            return local == null && server == null ? Untrained : Math.Max(local ?? Unusable, Parse(server) ?? Unusable);
        }

        /// <summary>Whether the client's (or Decal's) numbers can be shown: it has the skill, as far trained as it really is.</summary>
        public static bool Knows(int? local, int standing) {
            return local == standing;
        }

        private static int? Parse(string training) {
            switch (training) {
                case null:
                    return null;
                case "Specialized":
                    return Specialized;
                case "Trained":
                    return Trained;
                default:
                    return Untrained;
            }
        }
    }
}

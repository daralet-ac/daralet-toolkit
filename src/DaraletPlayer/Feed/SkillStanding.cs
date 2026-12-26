using System;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// How far a skill's trained, numbered as the server's SkillAdvancementClass, from the two places that may say: Decal,
    /// which goes by retail's skills and can lack one of Daralet's, and the server's word on your trade skills
    /// (RecipeSkillInfo). A skill neither says anything about is untrained, not missing.
    /// </summary>
    public static class SkillStanding {
        public const int Unusable = 0;
        public const int Untrained = 1;
        public const int Trained = 2;
        public const int Specialized = 3;

        /// <summary>
        /// The further of the two, as either can be a moment behind when you've just trained it. Decal's Unusable stands
        /// only while the server says nothing.
        /// </summary>
        public static int Of(int? decal, string server) {
            return decal == null && server == null ? Untrained : Math.Max(decal ?? Unusable, Parse(server) ?? Unusable);
        }

        /// <summary>Whether Decal's numbers can be shown: it has the skill, as far trained as it really is.</summary>
        public static bool DecalKnows(int? decal, int standing) {
            return decal == standing;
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

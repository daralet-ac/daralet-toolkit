using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>The Recipes tab's and window's own choices (Ui/RecipesPanel.cs), in settings.json as "recipes".</summary>
    [DataContract]
    public class RecipesOptions {
        public const string RecipesPage = "recipes";
        public const string FoundPage = "found";
        public const string TinkeringPage = "tinkering";

        public const string FoundAll = "all";
        public const string FoundKnown = "known";
        public const string FoundUnknown = "unknown";

        /// <summary>Which page shows (RecipesPage, FoundPage, TinkeringPage).</summary>
        [DataMember(Name = "page")] public string Page;
        /// <summary>The trade skill showing, by its number; 0 for one you've specialized or trained.</summary>
        [DataMember(Name = "skill")] public int Skill;
        /// <summary>Only recipes you carry the ingredients of.</summary>
        [DataMember(Name = "onlyReady")] public bool OnlyReady;
        /// <summary>Leaves out recipes that need a found recipe you don't know.</summary>
        [DataMember(Name = "hideLocked")] public bool HideLocked;
        /// <summary>Which found recipes are listed (FoundAll, FoundKnown, FoundUnknown).</summary>
        [DataMember(Name = "foundShow")] public string FoundShow;

        /// <summary>
        /// Replace has been switched on once: a Recipe Book opens the window unless the player says otherwise (the user's
        /// call, December 2026), where the other panels' Replace starts off.
        /// </summary>
        [DataMember(Name = "replaceStarted")] public bool ReplaceStarted;

        public RecipesOptions() {
            SetDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) {
            SetDefaults();
        }

        private void SetDefaults() {
            Page = RecipesPage;
            FoundShow = FoundAll;
        }
    }
}

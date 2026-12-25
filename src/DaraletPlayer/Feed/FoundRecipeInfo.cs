using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// A found recipe a book's recipes are taught by (PlayerUiFoundRecipe): Skill is only sent when it isn't the book's.
    /// TraitOnly: its recipes need no found recipe, and learning it only improves them. Drops: whether it can be found.
    /// </summary>
    [DataContract]
    public class FoundRecipeInfo {
        [DataMember(Name = "wcid")] public uint Wcid;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "icon")] public uint Icon;
        [DataMember(Name = "skill")] public int? Skill;
        [DataMember(Name = "traitOnly")] public bool TraitOnly;
        [DataMember(Name = "drops")] public bool Drops;

        public IconLayers Layers => new IconLayers(IconLayers.Underlays["Misc"], Icon, 0);
    }
}

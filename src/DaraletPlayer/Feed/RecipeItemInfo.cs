using System.Collections.Generic;
using System.Runtime.Serialization;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// An item a recipe names, or several any of which will do ("any of 12 items (e.g. ...)"): Wcids is all of them, for
    /// counting what you carry, or null when there are too many to send.
    /// </summary>
    [DataContract]
    public class RecipeItemInfo {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "icon")] public uint Icon;
        [DataMember(Name = "underlay")] public uint Underlay;
        [DataMember(Name = "overlay")] public uint Overlay;
        [DataMember(Name = "wcids")] public List<uint> Wcids;

        public IconLayers Layers => new IconLayers(Underlay != 0 ? Underlay : IconLayers.Underlays["Misc"], Icon, Overlay);
    }
}

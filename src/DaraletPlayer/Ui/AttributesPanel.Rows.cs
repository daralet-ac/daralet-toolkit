using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DaraletPlayer.Feed;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using ImGuiNET;
using UtilityBelt.Service;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The list, as the game's (layout 0x21000045's rows, template 0x10000248, 282x20: a 20x20 icon, the name, the value at
    /// the right; picked, the gold-framed bar 06000F93): attributes then vitals, or skills under the game's coloured group
    /// bars (0x10000249-4C: 06000F90 specialized, 06000F86 trained, 06000F98 untrained, 06000F89 unusable). A value above
    /// its base is green, below it red. Icons are the portal dat's: attributes by DID mapper 0x25000006, vitals by
    /// 0x25000007, skills their skill table entry's.
    /// </summary>
    internal sealed partial class AttributesPanel {
        private const float RowHeight = 20;

        private static readonly CharFilterAttributeType[] AttributeTypes = {
            CharFilterAttributeType.Strength, CharFilterAttributeType.Endurance, CharFilterAttributeType.Coordination,
            CharFilterAttributeType.Quickness, CharFilterAttributeType.Focus, CharFilterAttributeType.Self,
        };

        private static readonly CharFilterVitalType[] VitalTypes = {
            CharFilterVitalType.Health, CharFilterVitalType.Stamina, CharFilterVitalType.Mana,
        };

        /// <summary>The attributes' icons, from the portal dat's DID mapper 0x25000006 (by STypeAttribute, 1 to 6).</summary>
        private static readonly Dictionary<CharFilterAttributeType, uint> AttributeIcons =
            new Dictionary<CharFilterAttributeType, uint> {
                [CharFilterAttributeType.Strength] = 0x060002C8,
                [CharFilterAttributeType.Endurance] = 0x060002C4,
                [CharFilterAttributeType.Quickness] = 0x060002C6,
                [CharFilterAttributeType.Coordination] = 0x060002C9,
                [CharFilterAttributeType.Focus] = 0x060002C5,
                [CharFilterAttributeType.Self] = 0x060002C7,
            };

        /// <summary>The vitals' icons, from the DID mapper 0x25000007 (a vital and its maximum share one).</summary>
        private static readonly Dictionary<CharFilterVitalType, uint> VitalIcons = new Dictionary<CharFilterVitalType, uint> {
            [CharFilterVitalType.Health] = 0x06004C3B,
            [CharFilterVitalType.Stamina] = 0x06004C3C,
            [CharFilterVitalType.Mana] = 0x06004C3D,
        };

        // packed by hand: ImGui.GetColorU32 crashes before ImGui has a context
        private static readonly uint HeaderText = PackedColor.Pack(235, 230, 210);

        private List<StatRow> AttributeRows() {
            var character = CoreManager.Current.CharacterFilter;
            var actions = CoreManager.Current.Actions;
            var rows = new List<StatRow>();

            foreach (var type in AttributeTypes) {
                var attribute = character.Attributes[type];
                var stype = (uint)type;
                rows.Add(new StatRow {
                    Key = $"a{(int)type}",
                    Name = attribute.Name,
                    Icon = new IconLayers(0, AttributeIcons[type], 0),
                    Value = character.EffectiveAttribute[type],
                    Base = attribute.Base,
                    Spent = (long)(uint)attribute.Exp,
                    Table = ClientTraining.Attributes,
                    Raise = xp => ClientTraining.RaiseAttribute(stype, xp),
                    Tip = $"Innate {attribute.Creation}, raised to {attribute.Base}.",
                });
            }

            foreach (var type in VitalTypes) {
                var vital = character.Vitals[type];
                // STypeAttribute2nd numbers the maximums 1, 3 and 5; Decal's vitals are 2, 4 and 6, as are its
                // VitalType's current values
                var stype = (uint)type - 1;
                // Decal's XP spent stays as it was at login, so every raise asked the first one's price
                var client = ClientVital.Read(character.Id, stype);
                var plain = client?.Base ?? vital.Base;
                // the client's own maximum, buffs and all (VitalType.MaximumHealth is one below CurrentHealth), as the
                // game's panel shows it: CharacterFilter.EffectiveVital gave the unbuffed base
                var max = actions.Vital[(VitalType)((int)type - 1)];
                var current = actions.Vital[(VitalType)(int)type];
                rows.Add(new StatRow {
                    Key = $"v{(int)type}",
                    Name = type.ToString(),
                    Icon = new IconLayers(0, VitalIcons[type], 0),
                    Value = max,
                    Base = plain,
                    ValueText = $"{current}/{max}",
                    Spent = client?.Spent ?? (uint)vital.XP,
                    Table = ClientTraining.Vitals,
                    Raise = xp => ClientTraining.RaiseVital(stype, xp),
                    Tip = $"Base maximum {plain}, from your attributes and what you've raised it.",
                });
            }

            return rows;
        }

        private List<StatRow> SkillRows(AttributesOptions data) {
            var character = CoreManager.Current.CharacterFilter;
            var groups = new Dictionary<TrainingType, List<StatRow>> {
                [TrainingType.Specialized] = new List<StatRow>(),
                [TrainingType.Trained] = new List<StatRow>(),
                [TrainingType.Untrained] = new List<StatRow>(),
                [TrainingType.Unusable] = new List<StatRow>(),
            };

            // the server's word on your trade skills, for those Decal can't say (or gets wrong)
            if (feed.Supports(PlayerFeed.KindRecipes)) {
                feed.Refresh(PlayerFeed.KindRecipes, RecipesPanel.RefreshInterval);
            }

            var trades = feed.Recipes?.Skills;
            var types = SkillTypes(out var retail);

            foreach (var type in types.Union((trades ?? new List<RecipeSkillInfo>()).Select(t => (CharFilterSkillType)t.Skill))) {
                var client = ClientSkills.Read(character.Id, (int)type);
                var info = ClientSkills.Get(character, (int)type);
                var trade = feed.Recipes?.Skill((int)type);

                // from Decal's own list, a retired skill the character's description didn't have
                if (retail && client == null && info == null && trade == null) {
                    continue;
                }

                var decal = (int?)info?.Training;
                // the client's own first, as the game's panel shows it: Decal had a specialized Bow as Unusable
                var local = client?.Training ?? decal;
                var standing = SkillStanding.Of(local, trade?.Training);
                var known = SkillStanding.Knows(local, standing);
                // TrainingType has SkillStanding's numbers
                var training = (TrainingType)standing;
                ClientSkills.Note((int)type, client?.Training, decal, trade?.Training);

                var stype = (uint)type;
                var raised = standing >= SkillStanding.Trained;
                var skill = SkillBase(type);
                var icon = skill?.IconId ?? 0;
                var name = !string.IsNullOrEmpty(skill?.Name) ? skill.Name : trade?.Name ?? info?.Name ?? $"Skill {(int)type}";
                var value = !known ? trade?.Level ?? 0
                    : client?.Value ?? ClientSkills.Effective(character, (int)type, info);
                var plain = !known ? value : client?.Base ?? info.Base;
                var valued = standing != SkillStanding.Unusable && (known || trade != null);

                groups[training].Add(new StatRow {
                    Key = $"s{(int)type}",
                    Name = name,
                    Icon = icon == 0 ? null : new IconLayers(0, icon < 0x01000000 ? icon | 0x06000000 : icon, 0),
                    Value = value,
                    Base = plain,
                    ValueText = valued ? null : "-",
                    Spent = known ? client?.Spent ?? (uint)info.XP : 0,
                    // from the server alone the XP spent isn't known, so nor is what a raise costs
                    Table = !known ? null : training == TrainingType.Specialized ? ClientTraining.SpecializedSkills
                        : training == TrainingType.Trained ? ClientTraining.TrainedSkills : null,
                    Raise = raised && known ? xp => ClientTraining.RaiseSkill(stype, xp) : (Func<long, bool>)null,
                    Untrained = !raised,
                    Skill = type,
                    TrainCost = skill?.TrainedCost ?? 0,
                    Tip = $"{name}: {training}{(known ? $", base {plain}" : "")}."
                        + (string.IsNullOrEmpty(skill?.Description) ? "" : "\n\n" + skill.Description),
                });
            }

            var rows = new List<StatRow>();
            AddGroup(rows, "Specialized Skills", "skill-group-specialized", groups[TrainingType.Specialized]);
            AddGroup(rows, "Trained Skills", "skill-group-trained", groups[TrainingType.Trained]);

            if (data.ShowUntrained) {
                AddGroup(rows, "Untrained Skills", "skill-group-untrained", groups[TrainingType.Untrained]);
            }

            if (data.ShowUnusable) {
                AddGroup(rows, "Unusable Skills", "skill-group-unusable", groups[TrainingType.Unusable]);
            }

            return rows;
        }

        private static void AddGroup(List<StatRow> rows, string title, string art, List<StatRow> group) {
            if (group.Count == 0) {
                return;
            }

            rows.Add(new StatRow { Key = "h" + art, Name = title, HeaderArt = art });
            rows.AddRange(group.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));
        }

        private void RenderList(string tab, List<StatRow> rows, StatRow picked, bool retail) {
            var height = Math.Max(Widgets.Scaled(RowHeight), ImGui.GetTextLineHeight() + 2);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 0));

            foreach (var row in rows) {
                if (row.IsHeader) {
                    RenderGroupBar(row, height, retail);
                }
                else {
                    RenderRow(tab, row, row == picked, height, retail);
                }
            }

            ImGui.PopStyleVar();
        }

        /// <summary>A group's coloured bar, its name on it.</summary>
        private static void RenderGroupBar(StatRow row, float height, bool retail) {
            var min = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var max = min + new Vector2(width, height);
            var drawList = ImGui.GetWindowDrawList();

            if (!retail || !ItemIcons.DrawArtBox(drawList, row.HeaderArt, min, max)) {
                drawList.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.TableHeaderBg));
            }

            drawList.AddText(new Vector2(min.X + Widgets.Scaled(6), (float)Math.Round(min.Y + (height
                - ImGui.GetTextLineHeight()) / 2)), HeaderText, row.Name);
            ImGui.Dummy(new Vector2(width, height));
        }

        /// <summary>One row: picked with a click, its icon, its name and its value, green above its base and red below.</summary>
        private void RenderRow(string tab, StatRow row, bool isPicked, float height, bool retail) {
            var min = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var max = min + new Vector2(width, height);

            if (ImGui.InvisibleButton($"##stat-{row.Key}", new Vector2(width, height))) {
                Pick(tab, row);
            }

            var hovered = ImGui.IsItemHovered();
            Widgets.Tip(row.Tip);

            var drawList = ImGui.GetWindowDrawList();

            if (isPicked) {
                if (!retail || !ItemIcons.DrawArtBox(drawList, "stat-row-selected", min, max)) {
                    drawList.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.Header));
                }
            }
            else if (hovered) {
                drawList.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.HeaderHovered, 0.5f));
            }

            if (row.Icon != null) {
                icons.DrawAt(drawList, row.Icon, min, height);
            }

            var textY = (float)Math.Round(min.Y + (height - ImGui.GetTextLineHeight()) / 2);
            drawList.AddText(new Vector2(min.X + height + Widgets.Scaled(5), textY), ImGui.GetColorU32(ImGuiCol.Text), row.Name);

            var value = row.ValueText ?? row.Value.ToString();
            var valueSize = ImGui.CalcTextSize(value).X;
            drawList.AddText(new Vector2(max.X - valueSize - Widgets.Scaled(5), textY), ImGui.GetColorU32(ValueColor(row)),
                value);
        }

        /// <summary>Green while buffed above its base, red while debuffed below it, else the plain text colour.</summary>
        private static Vector4 ValueColor(StatRow row) {
            if (row.ValueText == "-" || row.Buff == 0) {
                return ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
            }

            return row.Buff > 0 ? Colors.Good : Colors.Danger;
        }

        // ---- Daralet's skills ----

        /// <summary>
        /// Daralet's skills: those in the client's portal dat skill table, which leaves out the retired and unused ones
        /// (Axe, Sword, Mace...) that Decal's list still has. Decal's whole list (retail) when the table can't be read.
        /// Daralet's own (Armorsmithing, Weaving) have no name in Decal's list: only the number's used. Names are the
        /// table's too (Physical Defense, Martial Weapons...), as the game's panel shows; Decal's are retail's.
        /// </summary>
        private static List<CharFilterSkillType> SkillTypes(out bool retail) {
            Dictionary<uint, ACE.DatLoader.Entity.SkillBase> table = null;

            try {
                table = UBService.PortalDat?.SkillTable?.SkillBaseHash;
            }
            catch {
                // UtilityBelt without its portal dat: Decal's list below
            }

            retail = table == null || table.Count == 0;
            return retail ? Enum.GetValues(typeof(CharFilterSkillType)).Cast<CharFilterSkillType>().ToList()
                : table.Keys.Select(id => (CharFilterSkillType)(int)id).ToList();
        }

        private static ACE.DatLoader.Entity.SkillBase SkillBase(CharFilterSkillType type) {
            try {
                var table = UBService.PortalDat?.SkillTable?.SkillBaseHash;
                return table != null && table.TryGetValue((uint)type, out var skill) ? skill : null;
            }
            catch {
                return null;
            }
        }
    }
}

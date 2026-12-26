using System;
using System.Collections.Generic;
using System.Reflection;
using Decal.Adapter.Wrappers;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Your skills by number, Daralet's own included. Decal's CharacterFilter.Skills throws for a number its
    /// CharFilterSkillType doesn't name, which Armorsmithing (17) and Weaving (26) are, though the filter under it takes any
    /// (ICharacterStats.get_Skill). Its interop dll isn't referenced, so that's reached by reflection, as Decal does it:
    /// the filter's SkillInfo in a SkillInfoWrapper, the last one of that skill let go of first. `[skills]` lines in
    /// log.txt.
    /// </summary>
    internal static class ClientSkills {
        private static readonly Dictionary<int, SkillInfoWrapper> last = new Dictionary<int, SkillInfoWrapper>();

        /// <summary>Numbers that gave an error, not asked for again until the plugin next starts.</summary>
        private static readonly HashSet<int> failed = new HashSet<int>();

        /// <summary>Skills whose lack in Decal has been logged.</summary>
        private static readonly HashSet<int> noted = new HashSet<int>();

        private static ConstructorInfo wrap;
        private static MethodInfo getSkill;
        private static Type skillId;

        /// <summary>A skill, or null for one Decal hasn't got.</summary>
        public static SkillInfoWrapper Get(CharacterFilter character, int skill) {
            if (failed.Contains(skill)) {
                return null;
            }

            var named = Enum.IsDefined(typeof(CharFilterSkillType), skill);

            try {
                return named ? character.Skills[(CharFilterSkillType)skill] : Unnamed(character, skill);
            }
            catch (Exception ex) {
                if (!named) {
                    failed.Add(skill);
                    PluginCore.LogFile($"[skills] couldn't read skill {skill}: {(ex.InnerException ?? ex).Message}");
                }

                return null;
            }
        }

        /// <summary>Logs, once a skill, one Decal has nothing (or only Unusable) for, and what the server says of it.</summary>
        public static void Note(int skill, int? decal, string server) {
            if ((decal ?? 0) == 0 && noted.Add(skill)) {
                PluginCore.LogFile($"[skills] {skill}: Decal says {(decal == null ? "nothing" : "unusable")}, the server "
                    + (server ?? "nothing"));
            }
        }

        /// <summary>A skill's value now, buffs and all: the effective one, else what the skill itself says.</summary>
        public static int Effective(CharacterFilter character, int skill, SkillInfoWrapper info) {
            try {
                return character.EffectiveSkill[(CharFilterSkillType)skill];
            }
            catch {
                return info.Buffed;
            }
        }

        private static SkillInfoWrapper Unnamed(CharacterFilter character, int skill) {
            if (getSkill == null) {
                const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic;
                wrap = typeof(SkillInfoWrapper).GetConstructors(inside)[0];
                var interop = wrap.GetParameters()[0].ParameterType.Assembly;
                skillId = interop.GetType("Decal.Interop.Filters.eSkillID", true);
                getSkill = interop.GetType("Decal.Interop.Filters.ICharacterStats", true)
                    .GetMethod("get_Skill", new[] { skillId }) ?? throw new MissingMethodException("get_Skill");
            }

            var filter = typeof(CharacterFilter).GetProperty("Underlying").GetValue(character);
            var info = getSkill.Invoke(filter, new[] { Enum.ToObject(skillId, skill) });

            if (info == null) {
                return null;
            }

            if (last.TryGetValue(skill, out var before)) {
                last.Remove(skill);
                before.Dispose();
            }

            var wrapped = (SkillInfoWrapper)wrap.Invoke(new[] { info });
            last[skill] = wrapped;
            return wrapped;
        }
    }
}

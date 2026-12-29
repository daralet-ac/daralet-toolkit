using System;
using System.Collections.Generic;
using System.Reflection;
using Decal.Adapter.Wrappers;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Your skills by number, Daralet's own included, from the client's own copy (Read), as the game's skills panel has
    /// them, else from Decal (Get), which said Unusable of a specialized Bow (a skill retail retired). Decal's
    /// CharacterFilter.Skills throws for a number its CharFilterSkillType doesn't name, which Armorsmithing (17) and Weaving (26) are, though the filter under it takes any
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

        /// <summary>The client's Skill: a vtable, then its SKILL_ADVANCEMENT_CLASS, XP spent and four more, to 0x20.</summary>
        private const int SkillSize = 0x20;

        private static bool broken;

        private static ConstructorInfo wrap;
        private static MethodInfo getSkill;
        private static Type skillId;

        /// <summary>
        /// A skill from the client's own copy (ClientQualities), or null when it hasn't got it. CACQualities::InqSkill copies the skill out (0x592AF0) and gives its
        /// level (0x593380: 1 for the base, 0 with buffs), the calls the game's skill rows make (0x4F2740). Game thread
        /// only, once logged in.
        /// </summary>
        public static unsafe ClientSkill Read(int character, int skill) {
            if (broken) {
                return null;
            }

            try {
                var qualities = ClientQualities.Of(character);

                if (qualities == null) {
                    return null;
                }

                var copy = stackalloc byte[SkillSize];
                int value = 0, plain = 0;

                if (((delegate* unmanaged[Thiscall]<void*, uint, byte*, int>)0x592AF0)(qualities, (uint)skill, copy) == 0) {
                    return null;
                }

                var level = (delegate* unmanaged[Thiscall]<void*, uint, int*, int, int>)0x593380;

                if (level(qualities, (uint)skill, &plain, 1) == 0 || level(qualities, (uint)skill, &value, 0) == 0) {
                    return null;
                }

                return new ClientSkill {
                    Training = *(int*)(copy + 4),
                    Spent = *(uint*)(copy + 8),
                    Value = value,
                    Base = plain,
                };
            }
            catch (Exception ex) {
                broken = true;
                PluginCore.LogFile($"[skills] couldn't read the client's skills, so they're Decal's: {ex}");
                return null;
            }
        }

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

        /// <summary>Logs, once a skill, one Decal has differently from the client, or has nothing (or Unusable) for.</summary>
        public static void Note(int skill, int? client, int? decal, string server) {
            if (((decal ?? 0) == 0 || (client != null && client != decal)) && noted.Add(skill)) {
                PluginCore.LogFile($"[skills] {skill}: training {client?.ToString() ?? "none"} by the client, "
                    + $"{decal?.ToString() ?? "none"} by Decal, {server ?? "none"} by the server");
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

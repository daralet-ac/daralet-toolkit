using System;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// What's been spent on a vital, as the client itself has it: Decal's CharacterFilter.Vitals kept the XP it had at login,
    /// so the Attributes window went on asking the first raise's price.
    /// </summary>
    internal sealed class ClientVital {
        /// <summary>The client's SecondaryAttribute: a vtable, its raises, start, XP spent and current value, to 0x14.</summary>
        private const int VitalSize = 0x14;

        private static bool broken;

        /// <summary>The XP spent on it.</summary>
        public long Spent;

        /// <summary>Its maximum without buffs.</summary>
        public int Base;

        /// <summary>
        /// A vital by its maximum's STypeAttribute2nd (1 health, 3 stamina, 5 mana), or null when it can't be read:
        /// CACQualities::InqAttribute2nd, which copies it out (0x5927F0, as the game's raise buttons do, 0x49CEB1) and
        /// gives its level (0x592D20: 1 for the base).
        /// </summary>
        public static unsafe ClientVital Read(int character, uint vital) {
            if (broken) {
                return null;
            }

            try {
                var qualities = ClientQualities.Of(character);

                if (qualities == null) {
                    return null;
                }

                var copy = stackalloc byte[VitalSize];
                var plain = 0;

                if (((delegate* unmanaged[Thiscall]<void*, uint, byte*, int>)0x5927F0)(qualities, vital, copy) == 0
                    || ((delegate* unmanaged[Thiscall]<void*, uint, int*, int, int>)0x592D20)(qualities, vital, &plain, 1)
                        == 0) {
                    return null;
                }

                return new ClientVital { Spent = *(uint*)(copy + 0xC), Base = plain };
            }
            catch (Exception ex) {
                broken = true;
                PluginCore.LogFile($"[training] couldn't read the client's vitals, so they're Decal's: {ex}");
                return null;
            }
        }
    }
}

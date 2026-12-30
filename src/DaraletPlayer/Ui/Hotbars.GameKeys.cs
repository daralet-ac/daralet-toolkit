using System;
using System.Collections.Generic;
using Decal.Adapter;
using DaraletPlayer.Feed;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Keep keys from the game (HotbarKeysOnly): a key that uses a hotbar slot doesn't reach the game as well. The game's
    /// keymap gives 1 to 9 to its shortcut bar, but in spellcasting mode to its spell bar, so a kit on 2 also tried to cast
    /// the second spell. The key message is eaten, as UtilityBelt.Service does for a text box; the hotbars read their keys
    /// from Windows (Hotkeys), so they still hear it. A key on an empty slot is left to the game.
    /// </summary>
    internal partial class Hotbars {
        private const int WM_KILLFOCUS = 0x0008;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        /// <summary>The key was already down (bit 30 of a key message's lParam): it's repeating.</summary>
        private const long RepeatBit = 1L << 30;

        /// <summary>How lately the bars must have read their keys for one to count: with none drawn, none is used.</summary>
        private static readonly TimeSpan KeysReadWithin = TimeSpan.FromSeconds(1);

        /// <summary>The keys whose press the game wasn't given, so it isn't given their repeats and release either.</summary>
        private readonly HashSet<int> keptKeys = new HashSet<int>();

        private DateTime keysReadAt;

        private void Core_WindowMessage(object sender, WindowMessageEventArgs e) {
            try {
                switch (e.Msg) {
                    case WM_KEYDOWN:
                    case WM_SYSKEYDOWN: {
                        var key = (int)((long)e.WParam & 0xFF);
                        var repeat = ((long)e.LParam & RepeatBit) != 0;

                        if (!repeat) {
                            keptKeys.Remove(key);

                            if (KeepFromGame(key)) {
                                keptKeys.Add(key);
                            }
                        }

                        if (keptKeys.Contains(key)) {
                            e.Eat = true;
                        }

                        return;
                    }

                    case WM_KEYUP:
                    case WM_SYSKEYUP:
                        if (keptKeys.Remove((int)((long)e.WParam & 0xFF))) {
                            e.Eat = true;
                        }

                        return;

                    case WM_KILLFOCUS:
                        keptKeys.Clear();
                        return;
                }
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        /// <summary>Whether a key going down now is one a bar showing will use.</summary>
        private bool KeepFromGame(int key) {
            if (!settings.Data.HotbarKeysOnly || captureInto != null || bindMode
                || DateTime.UtcNow - keysReadAt > KeysReadWithin || !Hotkeys.ForTheGame()) {
                return false;
            }

            var ctrl = Hotkeys.IsDown(Feed.Keys.Control);
            var shift = Hotkeys.IsDown(Feed.Keys.Shift);
            var alt = Hotkeys.IsDown(Feed.Keys.Alt);

            foreach (var window in windows) {
                if (window.Window.Visible && window.Bar.HotkeysOn && window.Bar.Uses(Character, key, ctrl, shift, alt)) {
                    return true;
                }
            }

            return false;
        }
    }
}

using System;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// Whether an Enter the game did nothing with should start typing in the plugin's chat. After a login the game doesn't
    /// open its chat bar for Enter until the screen's been clicked, so there was nothing to take the keyboard from. Enter
    /// is watched here until the game has opened its bar once, after which the bar alone is followed, so a player who has
    /// put chat on another key keeps that.
    /// </summary>
    public class ChatEnterKey {
        /// <summary>How long the game has to open its own chat bar before its Enter counts as unanswered.</summary>
        public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(100);

        /// <summary>An Enter this soon after a text box was typed in is the one that sent or left it.</summary>
        public static readonly TimeSpan AfterTyping = TimeSpan.FromMilliseconds(250);

        // held to begin with: an Enter that chose the character may still be down when the world comes up
        private bool wasDown = true;
        private bool answered;
        private DateTime? pressedAt;
        private DateTime typedAt = DateTime.MinValue;

        /// <summary>Back to how it is at a login.</summary>
        public void Reset() {
            wasDown = true;
            answered = false;
            pressedAt = null;
            typedAt = DateTime.MinValue;
        }

        /// <summary>The game opened its chat bar: it hears Enter by itself now.</summary>
        public void GameAnswered() {
            answered = true;
            pressedAt = null;
        }

        /// <summary>
        /// Call every frame. True when typing should start now. ready is whether an Enter now would be the chat's (the
        /// game in front, Alt not held), typing whether any text box, the game's or a plugin's, has the keyboard.
        /// </summary>
        public bool Step(DateTime now, bool down, bool ready, bool typing) {
            var pressed = down && !wasDown;
            wasDown = down;

            if (typing) {
                typedAt = now;
            }

            if (answered || !ready || typing) {
                pressedAt = null;
                return false;
            }

            if (pressed && now - typedAt > AfterTyping) {
                pressedAt = now;
            }

            if (pressedAt == null || now - pressedAt.Value < Wait) {
                return false;
            }

            pressedAt = null;
            return true;
        }
    }
}

using System.Collections.Generic;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// What you've sent from the chat windows, for Up and Down in their box: one history for all of them, so a line sent
    /// from one tab can be brought back in another. Up goes to older lines, Down to newer ones, and past the newest back
    /// to what was being typed.
    /// </summary>
    public class ChatHistory {
        public const int Max = 50;

        private readonly List<string> sent = new List<string>();

        /// <summary>The line showing, or -1 for what was being typed.</summary>
        private int at = -1;
        private string draft = "";

        public int Count => sent.Count;

        /// <summary>Notes a line sent (once, if it's the same as the last), and goes back to the newest.</summary>
        public void Add(string text) {
            Reset();

            if (string.IsNullOrEmpty(text) || (sent.Count > 0 && sent[sent.Count - 1] == text)) {
                return;
            }

            sent.Add(text);

            if (sent.Count > Max) {
                sent.RemoveAt(0);
            }
        }

        /// <summary>The box was left: the next Up starts from the newest line again.</summary>
        public void Reset() {
            at = -1;
            draft = "";
        }

        /// <summary>The line before the one showing, or null when there's none. What's typed is kept for Down.</summary>
        public string Older(string current) {
            if (sent.Count == 0 || at == 0) {
                return null;
            }

            if (at < 0) {
                draft = current ?? "";
                at = sent.Count;
            }

            return sent[--at];
        }

        /// <summary>The line after the one showing, then what was being typed; null when that's what is showing.</summary>
        public string Newer() {
            if (at < 0) {
                return null;
            }

            if (++at < sent.Count) {
                return sent[at];
            }

            at = -1;
            return draft;
        }
    }
}

using System;
using System.Linq;
using Decal.Adapter;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Shows a plugin window in place of the game's book window for a book just used, told by the use, not by the game
    /// panel's number: whichever game panel opens in the panel frame in the next few seconds is taken to be the book's, and
    /// closed once the plugin's window is on screen. GamePanelInterceptor alone went by the number (2, read from the panel
    /// frame's layout, never seen in the game), and the game's window was reported to stay open with the plugin's closed
    /// (December 2026). Made after the window's interceptor, whose TakingGamePanel it adds to. `[book-panel]` in log.txt.
    /// </summary>
    internal sealed class BookPanelTaker : IDisposable {
        /// <summary>How long the game has to open its window after the book's used.</summary>
        private const int WaitMs = 4000;

        /// <summary>The game's panels known not to be the book's (CLAUDE.md's Indicators has what each is).</summary>
        public static readonly uint[] OtherPanels = {
            0x1, 0x3, 0x4, 0x5, 0x7, 0x8, 0x9, 0xA, 0xB, 0xC, 0xD, 0xE, 0xF, 0x10, 0x19,
        };

        private readonly string name;
        private readonly FloatingWindow window;

        private int? startedAt;

        /// <summary>The game's panel that was open before the book's: 0 for none, null for the frame not shown.</summary>
        private uint? before;

        /// <summary>The panel told to close, to see that it did.</summary>
        private uint? closing;

        public BookPanelTaker(string name, FloatingWindow window) {
            this.name = name;
            this.window = window;
            CoreManager.Current.RenderFrame += Core_RenderFrame;
        }

        /// <summary>What came of the last book, in words, for the window's settings; null for none yet.</summary>
        public string Status { get; private set; }

        /// <summary>A book was used: the window shown, and the game's closed when it opens.</summary>
        /// <param name="how">How it was noticed, for the log.</param>
        public void Begin(string how) {
            if (!startedAt.HasValue) {
                before = OpenPanel();
                closing = null;
            }

            startedAt = Environment.TickCount;
            window.Visible = true;
            window.BringToFront();
            Say($"{how}; waiting for the game's window");
        }

        /// <summary>The game's panel open now: null when the frame's hidden, 0 when it can't be told which.</summary>
        public static uint? OpenPanel() {
            return ClientElements.IsShown(ClientElements.PanelFrame) == true ? ClientElements.OpenGamePanel() : (uint?)null;
        }

        private void Core_RenderFrame(object sender, EventArgs e) {
            try {
                if (!startedAt.HasValue) {
                    return;
                }

                if (CoreManager.Current.CharacterFilter.LoginStatus != 3 || HideGameUi.On) {
                    startedAt = null;
                    return;
                }

                var open = OpenPanel();

                if (closing.HasValue && open != closing) {
                    Say($"the game's window (panel {closing}) closed, the {name} window shown");
                    startedAt = null;
                    return;
                }

                if (Environment.TickCount - startedAt.Value > WaitMs) {
                    Say(open.HasValue ? $"the game's panel {open} is still open: {name} window on {window.Visible}, shown "
                        + $"{window.Shown}, drawn {window.DrawnBox != null}" : "the game opened no window");
                    startedAt = null;
                    return;
                }

                if (!open.HasValue) {
                    before = null;
                    return;
                }

                // the inventory, say, open since before the book was used; the last book's window left open is this one's too
                if (open == before && OtherPanels.Contains(open.Value)) {
                    return;
                }

                window.TakingGamePanel = true;
                window.Visible = true;

                if (window.DrawnBox != null) {
                    closing = open;
                    ClientElements.SetGamePanel(open == 0 ? BookPanel.GamePanelId : open.Value, false);
                }
            }
            catch (Exception ex) {
                startedAt = null;
                PluginCore.Log(ex);
            }
        }

        /// <summary>Notes what happened, for Status and log.txt.</summary>
        public void Say(string status) {
            if (Status == status) {
                return;
            }

            Status = status;
            PluginCore.LogFile($"[book-panel] {name}: {status}");
        }

        public void Dispose() {
            CoreManager.Current.RenderFrame -= Core_RenderFrame;
        }
    }
}

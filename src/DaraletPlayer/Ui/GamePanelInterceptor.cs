using System;
using Decal.Adapter;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// For a game panel that opens in the panel frame (Character Detail, Spell Management...), which shares the frame with
    /// every other, so has no element of its own to hide: while it's wanted, the panel is closed the moment it opens
    /// (ClientElements.OpenGamePanel, SetGamePanel), from the toolbar, the game's key or anywhere, and the plugin's window
    /// shown instead. LetOpen opens the game's own panel and leaves it alone until it's closed (for a page the plugin
    /// hasn't got). Nothing is done while Hide game UI is on.
    /// </summary>
    internal sealed class GamePanelInterceptor : IDisposable {
        /// <summary>How long after the game's panel was last seen open a LetOpen stops counting.</summary>
        private const int LetOpenGraceMs = 1000;

        private readonly string name;
        private readonly uint panel;
        private readonly Func<bool> wanted;
        private readonly FloatingWindow window;
        private readonly bool onceDrawn;

        /// <summary>How long the plugin's window has to be drawn before log.txt says it wasn't (onceDrawn).</summary>
        private const int DrawWaitMs = 1000;

        /// <summary>When the game's panel was first left open for the plugin's window to be drawn; null for not.</summary>
        private int? waitingSince;
        private bool waitLogged;

        private bool letOpen;
        private int seenOpenAt;

        /// <param name="name">What it is, for log.txt.</param>
        /// <param name="panel">The game's panel id (ClientElements.OpenGamePanel's).</param>
        /// <param name="wanted">Whether to take the panel's place now (its Replace).</param>
        /// <param name="onceDrawn">
        /// The game's panel is only closed once the plugin's window is on screen, so if that can't be drawn there's still
        /// the game's to read (the book panel).
        /// </param>
        public GamePanelInterceptor(string name, uint panel, Func<bool> wanted, FloatingWindow window,
            bool onceDrawn = false) {
            this.onceDrawn = onceDrawn;
            this.name = name;
            this.panel = panel;
            this.wanted = wanted;
            this.window = window;
            CoreManager.Current.RenderFrame += Core_RenderFrame;
        }

        /// <summary>The game's own panel, opened and left alone until it closes.</summary>
        public void LetOpen() {
            letOpen = true;
            seenOpenAt = Environment.TickCount;
            ClientElements.SetGamePanel(panel, true);
            PluginCore.LogFile($"[game-panels] {name}: the game's panel opened from the plugin's window");
        }

        /// <summary>
        /// Leaves the game's own panel alone the next time it opens (the game opening it itself, after a Use of a book),
        /// and until it's closed, as LetOpen does; given up on if it hasn't opened within a few seconds.
        /// </summary>
        public void LetNextOpen() {
            letOpen = true;
            seenOpenAt = Environment.TickCount + 3000;
            PluginCore.LogFile($"[game-panels] {name}: the game's panel left alone the next time it opens");
        }

        /// <summary>The game's own panel is being left alone (LetOpen, LetNextOpen).</summary>
        public bool LettingOpen => letOpen;

        private void Core_RenderFrame(object sender, EventArgs e) {
            try {
                window.TakingGamePanel = false;

                if (CoreManager.Current.CharacterFilter.LoginStatus != 3 || !wanted() || HideGameUi.On) {
                    return;
                }

                var open = ClientElements.OpenGamePanel() == panel;

                if (letOpen) {
                    if (open) {
                        seenOpenAt = Environment.TickCount;
                    }
                    else if (Environment.TickCount - seenOpenAt > LetOpenGraceMs) {
                        letOpen = false;
                    }

                    return;
                }

                if (!open) {
                    waitingSince = null;
                    waitLogged = false;
                    return;
                }

                window.TakingGamePanel = true;

                if (onceDrawn && window.DrawnBox == null) {
                    WaitForWindow();
                    return;
                }

                waitingSince = null;
                ClientElements.SetGamePanel(panel, false);
                window.Visible = true;
                window.BringToFront();
                PluginCore.LogFile($"[game-panels] {name}: the game's panel 0x{panel:X} opened: the plugin's window instead");
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        /// <summary>Shows the plugin's window, the game's panel left open till it's drawn; says in log.txt if it never is.</summary>
        private void WaitForWindow() {
            if (waitingSince == null) {
                waitingSince = Environment.TickCount;
                window.BringToFront();
            }

            // every frame till then, not once: anything that closed it meanwhile would leave the game's open for good
            window.Visible = true;

            if (!waitLogged && Environment.TickCount - waitingSince.Value > DrawWaitMs) {
                waitLogged = true;
                PluginCore.LogFile($"[game-panels] {name}: the plugin's window hasn't been drawn, so the game's stays open "
                    + $"(on {window.Visible}, shown {window.Shown}, nothing to show {window.NothingToShow}, "
                    + $"shares {window.SharesNow?.Invoke()}, at {window.OwnPlacement.X}, {window.OwnPlacement.Y})");
            }
        }

        public void Dispose() {
            CoreManager.Current.RenderFrame -= Core_RenderFrame;
        }
    }
}

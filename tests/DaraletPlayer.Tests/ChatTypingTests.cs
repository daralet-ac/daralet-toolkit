using System;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    /// <summary>Up and Down in the chat box (ChatHistory), and Enter after a login (ChatEnterKey).</summary>
    [TestClass]
    public class ChatTypingTests {
        private static readonly DateTime Start = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

        private static DateTime At(int milliseconds) => Start.AddMilliseconds(milliseconds);

        [TestMethod]
        public void UpAndDownGoThroughWhatWasSentAndBackToTheDraft() {
            var history = new ChatHistory();
            history.Add("one");
            history.Add("two");

            Assert.AreEqual("two", history.Older("half typed"));
            Assert.AreEqual("one", history.Older("two"));
            Assert.IsNull(history.Older("one"));
            Assert.AreEqual("two", history.Newer());
            Assert.AreEqual("half typed", history.Newer());
            Assert.IsNull(history.Newer());
        }

        [TestMethod]
        public void NothingSentLeavesTheBoxAlone() {
            var history = new ChatHistory();
            Assert.IsNull(history.Older("typing"));
            Assert.IsNull(history.Newer());
        }

        [TestMethod]
        public void LeavingTheBoxStartsAgainFromTheNewest() {
            var history = new ChatHistory();
            history.Add("one");
            history.Add("two");
            history.Older("");
            history.Older("");
            history.Reset();
            Assert.AreEqual("two", history.Older(""));
        }

        [TestMethod]
        public void RepeatsAreKeptOnceAndTheOldestDropped() {
            var history = new ChatHistory();
            history.Add("same");
            history.Add("same");
            Assert.AreEqual(1, history.Count);

            for (var i = 0; i < ChatHistory.Max + 5; i++) {
                history.Add("line " + i);
            }

            Assert.AreEqual(ChatHistory.Max, history.Count);
        }

        [TestMethod]
        public void AnUnansweredEnterStartsTypingOnce() {
            var key = new ChatEnterKey();
            Assert.IsFalse(key.Step(At(0), false, true, false));
            Assert.IsFalse(key.Step(At(16), true, true, false));
            Assert.IsTrue(key.Step(At(130), true, true, false));
            Assert.IsFalse(key.Step(At(300), true, true, false));
        }

        [TestMethod]
        public void TheEnterThatChoseTheCharacterDoesNotCount() {
            var key = new ChatEnterKey();
            Assert.IsFalse(key.Step(At(0), true, true, false));
            Assert.IsFalse(key.Step(At(500), true, true, false));
        }

        [TestMethod]
        public void TheGameOpeningItsBarEndsIt() {
            var key = new ChatEnterKey();
            key.Step(At(0), false, true, false);
            key.Step(At(16), true, true, false);
            key.GameAnswered();
            Assert.IsFalse(key.Step(At(200), false, true, false));
            Assert.IsFalse(key.Step(At(216), true, true, false));
            Assert.IsFalse(key.Step(At(400), true, true, false));
        }

        [TestMethod]
        public void TheEnterThatSendsALineDoesNotOpenTheBoxAgain() {
            var key = new ChatEnterKey();
            key.Step(At(0), false, true, true);
            // the box closed the frame before the key is seen
            Assert.IsFalse(key.Step(At(16), true, true, false));
            Assert.IsFalse(key.Step(At(200), true, true, false));
            // but the next one does
            Assert.IsFalse(key.Step(At(1000), false, true, false));
            Assert.IsFalse(key.Step(At(1016), true, true, false));
            Assert.IsTrue(key.Step(At(1130), false, true, false));
        }

        [TestMethod]
        public void AltEnterAndAnotherWindowDoNotCount() {
            var key = new ChatEnterKey();
            key.Step(At(0), false, true, false);
            Assert.IsFalse(key.Step(At(16), true, false, false));
            Assert.IsFalse(key.Step(At(200), true, true, false));
        }
    }
}

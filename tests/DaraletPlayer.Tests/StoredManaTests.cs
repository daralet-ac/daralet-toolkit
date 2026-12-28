using System;
using System.IO;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    [TestClass]
    public class StoredManaTests {
        private const uint Stone = 0x80001234;

        private static byte[] Bytes(Action<BinaryWriter> write) {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream)) {
                write(writer);
                return stream.ToArray();
            }
        }

        /// <summary>An item's appraisal (AppraiseInfo.Write) with its capacity, and what it holds unless it's empty.</summary>
        private static byte[] Appraisal(int? holds, bool success = true) => Bytes(w => {
            w.Write(0xF7B0u);
            w.Write(0x50000001u);
            w.Write(7u);
            w.Write(0xC9u);
            w.Write(Stone);
            w.Write(0x1u); // ints
            w.Write(success ? 1u : 0u);
            w.Write((ushort)(holds.HasValue ? 2 : 1));
            w.Write((ushort)16);
            w.Write(108u);
            w.Write(10000);

            if (holds.HasValue) {
                w.Write(107u);
                w.Write(holds.Value);
            }
        });

        /// <summary>GameMessagePublicUpdatePropertyInt.</summary>
        private static byte[] IntUpdate(uint guid, uint property) => Bytes(w => {
            w.Write(StoredMana.PublicUpdateInt);
            w.Write((byte)3);
            w.Write(guid);
            w.Write(property);
            w.Write(0);
        });

        [TestMethod]
        public void WhatItHoldsComesFromTheAppraisal() {
            var mana = new StoredMana();
            Assert.IsNull(mana.Of(Stone));

            mana.Hear(Appraisal(3200));
            Assert.AreEqual(3200, mana.Of(Stone));

            mana.Hear(Appraisal(null));
            Assert.AreEqual(0, mana.Of(Stone), "an empty one's appraisal leaves it out");
        }

        [TestMethod]
        public void AFailedAppraisalIsntAnEmptyStone() {
            var mana = new StoredMana();
            mana.Hear(Appraisal(null, success: false));
            Assert.IsNull(mana.Of(Stone));
        }

        [TestMethod]
        public void GearsIsAskedForAgainWhileLookedAt() {
            var mana = new StoredMana();
            var now = new DateTime(2026, 12, 27);

            Assert.IsTrue(mana.ShouldAsk(Stone, now, StoredMana.Refresh));
            mana.Hear(Appraisal(200));
            Assert.IsFalse(mana.ShouldAsk(Stone, now.AddSeconds(4), StoredMana.Refresh));
            Assert.IsTrue(mana.ShouldAsk(Stone, now.AddSeconds(5), StoredMana.Refresh));
            Assert.AreEqual(200, mana.Of(Stone), "still shown while the new one's on its way");
        }

        [TestMethod]
        public void FillingOrEmptyingItAsksAgain() {
            var mana = new StoredMana();
            var now = new DateTime(2026, 12, 27);

            Assert.IsTrue(mana.ShouldAsk(Stone, now));
            Assert.IsFalse(mana.ShouldAsk(Stone, now.AddSeconds(1)), "already asked");
            Assert.IsTrue(mana.ShouldAsk(Stone, now.AddSeconds(4)), "no answer");

            mana.Hear(Appraisal(3200));
            Assert.IsFalse(mana.ShouldAsk(Stone, now.AddMinutes(5)));

            mana.Hear(IntUpdate(Stone, 19));
            mana.Hear(IntUpdate(Stone + 1, 18));
            Assert.AreEqual(3200, mana.Of(Stone), "another property, or another item");

            mana.Hear(IntUpdate(Stone, 18));
            Assert.IsNull(mana.Of(Stone));
            Assert.IsTrue(mana.ShouldAsk(Stone, now.AddMinutes(5)));
        }
    }
}

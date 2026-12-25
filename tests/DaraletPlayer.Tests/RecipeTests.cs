using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using DaraletPlayer.Feed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DaraletPlayer.Tests {
    /// <summary>The JSON is what PlayerUiRecipeTests in daralet-ACE pins, and the sums are its RecipeManager's.</summary>
    [TestClass]
    public class RecipeTests {
        private const string Yours = "{\"version\":5,\"skills\":[{\"skill\":38,\"name\":\"Alchemy\",\"level\":10,"
            + "\"training\":\"Untrained\"},{\"skill\":26,\"name\":\"Weaving\",\"level\":120,\"training\":\"Trained\"}],"
            + "\"learned\":[{\"wcid\":7,\"bountiful\":60,\"thrifty\":0,\"deft\":12},{\"wcid\":8,\"bountiful\":10,"
            + "\"thrifty\":30,\"deft\":0}]}";

        // thread from wool, in two tiers, then cloth from thread, which needs found recipe 9
        private const string Book = "{\"version\":5,\"skill\":26,\"recipes\":["
            + "{\"name\":\"Thread\",\"apply\":false,\"steps\":["
            + "{\"id\":1,\"tier\":0,\"difficulty\":1,\"source\":0,\"target\":1,\"result\":2,\"found\":[7,8]},"
            + "{\"id\":2,\"tier\":1,\"difficulty\":50,\"source\":0,\"target\":1,\"targetAmount\":4,\"result\":3,\"makes\":10}]},"
            + "{\"name\":\"Cloth\",\"apply\":false,\"steps\":[{\"id\":3,\"difficulty\":120,\"source\":3,\"target\":4,"
            + "\"result\":5,\"found\":[9]}]}],"
            + "\"items\":[{\"name\":\"Loom\",\"icon\":100670070,\"wcids\":[100]},"
            + "{\"name\":\"Wool\",\"icon\":1,\"underlay\":2,\"overlay\":3,\"wcids\":[101,102]},"
            + "{\"name\":\"Plain Thread\",\"icon\":1,\"wcids\":[103]},{\"name\":\"Refined Thread\",\"icon\":1,\"wcids\":[104]},"
            + "{\"name\":\"any of 150 items\",\"icon\":1},{\"name\":\"Cloth\",\"icon\":1,\"wcids\":[105]}],"
            + "\"found\":[{\"wcid\":7,\"name\":\"Pattern: Thread\",\"icon\":1,\"traitOnly\":true,\"drops\":true},"
            + "{\"wcid\":8,\"name\":\"Pattern: Spinning\",\"icon\":1,\"traitOnly\":true,\"drops\":true},"
            + "{\"wcid\":9,\"name\":\"Pattern: Cloth\",\"icon\":1,\"traitOnly\":false,\"drops\":false}]}";

        private static RecipesInfo ReadYours() => Json.Read<RecipesInfo>(Yours);

        private static RecipeBookInfo ReadBook() => PackedReplyInfo.Read<RecipeBookInfo>(Pack(Book));

        private static string Pack(string json) {
            using (var packed = new MemoryStream()) {
                using (var zip = new GZipStream(packed, CompressionMode.Compress, true)) {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    zip.Write(bytes, 0, bytes.Length);
                }

                return "{\"gz\":\"" + Convert.ToBase64String(packed.ToArray()) + "\"}";
            }
        }

        [TestMethod]
        public void ReadsAPackedBook() {
            var book = ReadBook();

            Assert.AreEqual(2, book.Recipes.Count);
            Assert.AreEqual("1-50", book.Recipes[0].DifficultyText());
            Assert.AreEqual("120", book.Recipes[1].DifficultyText());
            Assert.AreEqual("Refined Thread", book.Item(book.Recipes[0].Steps[1].Result).Name);
            Assert.AreEqual(10, book.Recipes[0].Steps[1].Makes);
            Assert.AreEqual("Plain Thread", book.Face(book.Recipes[0]).Name);
            // left out of the reply when empty
            Assert.AreEqual(0, book.Tinkering.Count);
            Assert.IsNull(book.Item(null));
            Assert.IsNull(book.Item(99));
        }

        [TestMethod]
        public void AnIngredientLeadsToItsOwnRecipe() {
            var book = ReadBook();

            Assert.AreEqual(0, book.MakerOf(book.Items[3]));
            Assert.AreEqual(-1, book.MakerOf(book.Items[0]));
            Assert.AreEqual(-1, book.MakerOf(book.Items[4]));
        }

        [TestMethod]
        public void SearchesIngredientsAndFoundRecipesToo() {
            var book = ReadBook();

            Assert.IsTrue(book.Matches(book.Recipes[0], "wool"));
            Assert.IsTrue(book.Matches(book.Recipes[1], "PATTERN cloth"));
            Assert.IsFalse(book.Matches(book.Recipes[1], "wool"));
            Assert.IsTrue(book.Matches(book.Recipes[1], " "));
            CollectionAssert.AreEqual(new[] { "Cloth" }, book.TaughtBy(9).Select(r => r.Name).ToArray());
        }

        [TestMethod]
        public void OnlyAGatingFoundRecipeLocks() {
            var book = ReadBook();
            var yours = ReadYours();

            Assert.IsFalse(RecipeRules.IsLocked(book.Recipes[0].Steps[0], book, new RecipesInfo()));
            Assert.IsTrue(RecipeRules.IsLocked(book.Recipes[1].Steps[0], book, yours));
            yours.Learned.Add(new LearnedRecipeInfo { Wcid = 9 });
            Assert.IsFalse(RecipeRules.IsLocked(book.Recipes[1].Steps[0], book, yours));
        }

        [TestMethod]
        public void TheChanceIsTheServers() {
            var skill = ReadYours().Skill(26);

            Assert.AreEqual(0.5, RecipeRules.Chance(new RecipeStepInfo { Difficulty = 120 }, skill, null).Value, 0.0001);
            // 1 - 1 / (1 + e^(0.03 * 70))
            Assert.AreEqual(0.8909, RecipeRules.Chance(new RecipeStepInfo { Difficulty = 50 }, skill, null).Value, 0.0001);
            // Deft 100 takes away half the chance to fail
            Assert.AreEqual(0.75, RecipeRules.Chance(new RecipeStepInfo { Difficulty = 120 }, skill,
                new LearnedRecipeInfo { Deft = 100 }).Value, 0.0001);
            Assert.AreEqual(1, RecipeRules.Chance(new RecipeStepInfo(), null, null));
            Assert.IsNull(RecipeRules.Chance(new RecipeStepInfo { Difficulty = 50, Varies = true }, skill, null));
            Assert.AreEqual("over 99%", RecipeRules.ChanceText(0.9999));
            Assert.AreEqual("100%", RecipeRules.ChanceText(1));
            Assert.AreEqual("under 1%", RecipeRules.ChanceText(0.001));
        }

        [TestMethod]
        public void CountsEveryKindOfAnIngredient() {
            var book = ReadBook();
            var thread = book.Recipes[0].Steps[1];
            int Carried(uint wcid) => wcid == 100 ? 1 : wcid == 101 ? 3 : wcid == 102 ? 1 : wcid == 104 ? 5 : 0;

            Assert.AreEqual(true, RecipeRules.HasIngredients(thread, book, Carried));
            Assert.AreEqual(false, RecipeRules.HasIngredients(thread, book, w => w == 101 ? 3 : w == 102 ? 0 : 1));
            // any of 150 items: can't say, unless the other's missing
            Assert.IsNull(RecipeRules.HasIngredients(book.Recipes[1].Steps[0], book, Carried));
            Assert.AreEqual(false, RecipeRules.HasIngredients(book.Recipes[1].Steps[0], book, w => 0));
            // one on another of its kind takes two
            var same = new RecipeStepInfo { Source = 0, Target = 0 };
            Assert.AreEqual(false, RecipeRules.HasIngredients(same, book, Carried));
            Assert.AreEqual(true, RecipeRules.HasIngredients(same, book, w => 2));
        }

        [TestMethod]
        public void WhatYouKnowIsTheBestOfEachTrait() {
            var known = ReadYours().KnownOfAny(new uint[] { 7, 8, 9 });

            Assert.AreEqual("Bountiful 60, Thrifty 30, Deft 12", FoundRecipes.Describe(known));
            Assert.IsNull(ReadYours().KnownOfAny(new uint[] { 9 }));
            Assert.IsNull(ReadYours().KnownOfAny(null));
            Assert.AreEqual("no trait yet", FoundRecipes.Describe(new LearnedRecipeInfo()));
        }

        [TestMethod]
        public void OpensAtASkillYoureTrainedIn() {
            Assert.AreEqual(26, ReadYours().UsualSkill());
            Assert.AreEqual(0, new RecipesInfo().UsualSkill());
        }

        [DataTestMethod]
        [DataRow(1, "Common")]
        [DataRow(40, "Common")]
        [DataRow(41, "Superior")]
        [DataRow(70, "Superior")]
        [DataRow(71, "Exquisite")]
        [DataRow(90, "Exquisite")]
        [DataRow(91, "Masterwork")]
        public void BandsAreTheServers(int quality, string band) {
            Assert.AreEqual(band, FoundRecipes.Band(quality));
        }

        [TestMethod]
        public void AFoundRecipesTooltipSaysWhetherItTeachesMore() {
            var item = Json.Read<CorpseItemInfo>("{\"guid\":1,\"name\":\"Pattern: Thread\",\"foundRecipe\":{\"wcid\":7,"
                + "\"quality\":62,\"trait\":\"Bountiful\",\"skill\":26},\"crafted\":[\"Oiled: 3 hits left\"]}");

            try {
                FoundRecipes.Learned = wcid => (true, new LearnedRecipeInfo { Wcid = wcid, Bountiful = 60 });
                var texts = ItemLines.Build(item).Select(l => l.Text).ToList();
                CollectionAssert.Contains(texts, "Quality: 62 (Superior)");
                CollectionAssert.Contains(texts, "Bountiful: 31% chance of one more");
                CollectionAssert.Contains(texts, "Better Bountiful than you know.");
                CollectionAssert.Contains(texts, "Crafted");
                CollectionAssert.Contains(texts, "Oiled: 3 hits left");

                FoundRecipes.Learned = wcid => (true, new LearnedRecipeInfo { Wcid = wcid, Bountiful = 62 });
                CollectionAssert.Contains(ItemLines.Build(item).Select(l => l.Text).ToList(), "Teaches you nothing new.");
            }
            finally {
                FoundRecipes.Learned = wcid => (false, null);
            }
        }

        [TestMethod]
        public void TellsARecipeBookFromOtherBooks() {
            Assert.AreEqual("Weaving", RecipeBooks.SkillOf(BookOf("Weaving Recipes\n\nEasiest first.")));
            // written by someone, or not headed as the server heads one
            Assert.IsNull(RecipeBooks.SkillOf(BookOf("Weaving Recipes\n\nMy own notes.", 0x50000001)));
            Assert.IsNull(RecipeBooks.SkillOf(BookOf("Weaving Recipes and other tales\n\nOnce")));
            Assert.IsNull(RecipeBooks.SkillOf(BookOf("Weaving Recipes")));
            Assert.IsNull(RecipeBooks.SkillOf(new BookData()));
            Assert.IsNull(RecipeBooks.SkillOf(null));
        }

        [DataTestMethod]
        [DataRow(1053991, 38)]
        [DataRow(1053994, 29)]
        [DataRow(1053997, 18)]
        [DataRow(1053999, 42)]
        // the Spellcrafter's Tome has pages of its own to read
        [DataRow(1053989, 0)]
        [DataRow(273, 0)]
        public void KnowsARecipeBookByItsItem(int wcid, int skill) {
            Assert.AreEqual(skill, RecipeBooks.SkillOfItem(wcid));
        }

        private static BookData BookOf(string text, uint author = 0) {
            var book = new BookData { BookId = 1 };
            book.Pages.Add(new BookPage { AuthorId = author, Text = text });
            return book;
        }

        [TestMethod]
        public void TheWindowsChoicesStartOnTheRecipes() {
            var data = Json.Read<SettingsData>("{}");
            Assert.AreEqual(RecipesOptions.RecipesPage, data.Recipes.Page);
            Assert.AreEqual(RecipesOptions.FoundAll, data.Recipes.FoundShow);
        }
    }
}

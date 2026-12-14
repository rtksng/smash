using System;
using DominoSmash.Levels;
using NUnit.Framework;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    public sealed class LevelSerializerTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void Json_RoundTrip_PreservesTheLevel(bool pretty)
        {
            LevelDefinition original = TestData.SampleLevel();
            string json = LevelSerializer.ToJson(original, pretty);

            Assert.IsTrue(LevelSerializer.TryParse(json, out LevelDefinition parsed, out string error), error);

            Assert.AreEqual("test-level", parsed.id);
            Assert.AreEqual("Test Level", parsed.name);
            Assert.AreEqual(2, parsed.world);
            Assert.AreEqual(5, parsed.index);
            Assert.AreEqual(LevelModes.Precision, parsed.mode);
            Assert.AreEqual(-12.5f, parsed.gravity);
            Assert.AreEqual(new Vector3(1f, 0.5f, -12f), parsed.cannon.position);
            Assert.AreEqual(3, parsed.objects.Count);
            Assert.AreEqual(new Vector3(0f, 45f, 0f), parsed.FindObject("target-1").rotation);

            LevelObjectDefinition plate = parsed.FindObject("plate-1");
            Assert.IsNotNull(plate);
            Assert.IsTrue(plate.isStatic);
            Assert.AreEqual(1.25f, plate.GetFloat("radius", 0f));
            Assert.AreEqual("go", plate.GetText("label", null));

            Assert.AreEqual(1, parsed.links.Count);
            Assert.AreEqual("plate-1", parsed.links[0].from);
            Assert.AreEqual("toggle", parsed.links[0].action);
            Assert.AreEqual(0.25f, parsed.links[0].delay);
            Assert.IsTrue(parsed.solution.hasSolution);
            Assert.AreEqual(12.25f, parsed.solution.pitch);
            Assert.AreEqual("0123456789abcdef", parsed.validation.contentHash);
            Assert.AreEqual(JsonUtility.ToJson(original), JsonUtility.ToJson(parsed), "Every serialized field should survive the round trip");
        }

        [Test]
        public void Clone_IsAnIndependentDeepCopy()
        {
            LevelDefinition original = TestData.SampleLevel();
            LevelDefinition copy = original.Clone();
            Assert.AreEqual(JsonUtility.ToJson(original), JsonUtility.ToJson(copy));

            copy.objects[0].position = Vector3.zero;
            copy.objects.RemoveAt(1);
            copy.cannon.speed = 10f;

            Assert.AreEqual(3, original.objects.Count);
            Assert.AreEqual(new Vector3(0f, 1.5f, 2f), original.objects[0].position);
            Assert.AreEqual(30f, original.cannon.speed);
        }

        [TestCase("{\"id\":\"broken\",\"objects\":[")]
        [TestCase("{\"id\":\"x\"")]
        [TestCase("{\"id\": }")]
        [TestCase("this is not json")]
        public void TryParse_MalformedJson_FailsWithAnError(string json)
        {
            bool ok = true;
            LevelDefinition level = null;
            string error = null;

            Assert.DoesNotThrow(() => ok = LevelSerializer.TryParse(json, out level, out error));

            Assert.IsFalse(ok);
            Assert.IsNull(level);
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void TryParse_EmptyInput_Fails()
        {
            foreach (string json in new[] { null, "", "   \n\t" })
            {
                Assert.IsFalse(LevelSerializer.TryParse(json, out LevelDefinition level, out string error), "Input '" + json + "'");
                Assert.IsNull(level);
                Assert.IsNotEmpty(error);
            }
        }

        [Test]
        public void TryParse_NewerSchemaVersion_IsRejected()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.schemaVersion = LevelSchema.CurrentVersion + 1;

            Assert.IsFalse(LevelSerializer.TryParse(LevelSerializer.ToJson(level), out _, out string error));
            StringAssert.Contains("newer", error);
        }

        [Test]
        public void TryParse_MinimalJson_FillsMissingSections()
        {
            Assert.IsTrue(LevelSerializer.TryParse("{\"schemaVersion\":0,\"id\":\"mini\",\"name\":\"Mini\"}", out LevelDefinition level, out string error), error);

            Assert.AreEqual("mini", level.id);
            Assert.AreEqual(LevelSchema.CurrentVersion, level.schemaVersion);
            Assert.GreaterOrEqual(level.ballLimit, 2);
            Assert.IsNotNull(level.cannon);
            Assert.IsNotNull(level.camera);
            Assert.IsNotNull(level.arena);
            Assert.IsNotNull(level.objectives);
            Assert.IsNotNull(level.objects);
            Assert.IsNotNull(level.links);
            Assert.IsNotNull(level.solution);
            Assert.IsNotNull(level.validation);
        }

        [Test]
        public void Parse_MalformedJson_ThrowsFormatException()
        {
            Assert.Throws<FormatException>(() => LevelSerializer.Parse("{ nope"));
        }

        // ------------------------------------------------------------------ catalog

        [Test]
        public void Catalog_RoundTrip_PreservesWorldsLevelsAndDailyPool()
        {
            LevelCatalog original = TestData.Catalog(3, 4);
            original.contentVersion = "1.2.3";
            original.worlds[1].name = "Frost Peaks";
            original.worlds[1].theme = "glacier";
            original.worlds[1].tagline = "Slippery ice and fragile glass.";
            original.worlds[1].mechanic = "Ice slides";
            original.dailyPool.Add(TestData.LevelId(2, 1));
            original.dailyPool.Add(TestData.LevelId(3, 4));

            LevelCatalog parsed = LevelSerializer.ParseCatalog(LevelSerializer.CatalogToJson(original));

            Assert.AreEqual("1.2.3", parsed.contentVersion);
            Assert.AreEqual(original.schemaVersion, parsed.schemaVersion);
            Assert.AreEqual(3, parsed.worlds.Count);
            for (int w = 0; w < original.worlds.Count; w++)
            {
                Assert.AreEqual(original.worlds[w].number, parsed.worlds[w].number);
                CollectionAssert.AreEqual(original.worlds[w].levels, parsed.worlds[w].levels, "World " + original.worlds[w].number);
            }

            Assert.AreEqual("Frost Peaks", parsed.worlds[1].name);
            Assert.AreEqual("glacier", parsed.worlds[1].theme);
            Assert.AreEqual("Slippery ice and fragile glass.", parsed.worlds[1].tagline);
            CollectionAssert.AreEqual(original.dailyPool, parsed.dailyPool);
            Assert.AreEqual(LevelSerializer.CatalogToJson(original), LevelSerializer.CatalogToJson(parsed));
        }

        [Test]
        public void ParseCatalog_MalformedJson_Throws()
        {
            Assert.Catch(() => LevelSerializer.ParseCatalog("{\"worlds\":[{\"number\":1,"));
        }

        [Test]
        public void Catalog_Lookups_FollowPlayOrder()
        {
            LevelCatalog catalog = TestData.Catalog(2, 3);

            Assert.AreEqual(6, catalog.TotalLevels);
            CollectionAssert.AreEqual(new[] { "w1-01", "w1-02", "w1-03", "w2-01", "w2-02", "w2-03" }, catalog.OrderedLevelIds());
            Assert.IsTrue(catalog.TryLocate("w2-02", out int world, out int index));
            Assert.AreEqual(2, world);
            Assert.AreEqual(1, index);
            Assert.IsFalse(catalog.TryLocate("missing", out _, out int missingIndex));
            Assert.AreEqual(-1, missingIndex);
            Assert.AreEqual("w2-01", catalog.NextLevelId("w1-03"), "The next level crosses into the next world");
            Assert.IsNull(catalog.NextLevelId("w2-03"), "The last level has no successor");
            Assert.IsNotNull(catalog.FindWorld(2));
            Assert.IsNull(catalog.FindWorld(9));
        }
    }
}

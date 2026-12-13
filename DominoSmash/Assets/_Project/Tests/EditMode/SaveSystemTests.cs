using System;
using System.IO;
using System.Text.RegularExpressions;
using DominoSmash.Core;
using DominoSmash.Meta;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DominoSmash.Tests.EditMode
{
    public sealed class SaveSystemTests
    {
        /// <summary>Same field names as the (internal) SaveEnvelope, for writing hand-made save files.</summary>
        [Serializable]
        private sealed class RawEnvelope
        {
            public string format;
            public int version;
            public string checksum;
            public string payload;
        }

        private sealed class FailingStorage : ISaveStorage
        {
            public bool TryRead(string slot, out string text)
            {
                text = null;
                return false;
            }

            public void WriteAtomic(string slot, string text) => throw new IOException("disk full");
            public bool Exists(string slot) => false;
            public void Delete(string slot) { }
        }

        /// <summary>A schema v1 payload: coins and booster counts at the root, sound/vibration flags instead of settings.</summary>
        private const string V1Payload =
            "{\"version\":1,\"createdUtc\":\"2025-11-02T10:00:00Z\",\"installId\":\"legacy-install\"," +
            "\"coins\":250,\"heavyBalls\":2,\"longSights\":1,\"secondShots\":0,\"sound\":false,\"vibration\":false," +
            "\"levels\":[{\"id\":\"w1-01\",\"completed\":true,\"stars\":2}]}";

        private string _directory;
        private ManualClock _clock;
        private LogLevel _previousLogLevel;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "DominoSmashSaveTests_" + Guid.NewGuid().ToString("N"));
            _clock = new ManualClock { UtcNow = new DateTime(2026, 4, 2, 8, 30, 0, DateTimeKind.Utc) };
            // Some tests expect the error lines SaveSystem logs, so make sure they are not filtered out.
            _previousLogLevel = Log.MinimumLevel;
            Log.MinimumLevel = LogLevel.Info;
        }

        [TearDown]
        public void TearDown()
        {
            Log.MinimumLevel = _previousLogLevel;
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void Save_RoundTrip_PreservesProgress()
        {
            var system = new SaveSystem(new FileSaveStorage(_directory), _clock);
            SaveData data = system.Load();
            Populate(data);
            Assert.IsTrue(system.Save(), "Save failed: " + system.LastError);

            var reloaded = new SaveSystem(new FileSaveStorage(_directory), _clock);
            SaveData loaded = reloaded.Load();

            Assert.AreEqual(SaveLoadSource.Primary, reloaded.LoadedFrom, "Load error: " + reloaded.LastError);
            Assert.AreEqual(1234, loaded.wallet.coins);
            Assert.AreEqual(3, loaded.FindLevel("w1-01").stars);
            Assert.AreEqual(SaveSchema.Current, loaded.version);
            Assert.AreEqual(JsonUtility.ToJson(data), JsonUtility.ToJson(loaded), "Every persisted field should survive a save/load cycle");
        }

        [Test]
        public void Save_ToFiles_LeavesNoTempFile_AndKeepsABackup()
        {
            var storage = new FileSaveStorage(_directory);
            var system = new SaveSystem(storage, _clock);
            system.Load();
            Assert.IsTrue(system.Save());
            Assert.IsTrue(system.Save());

            string primary = storage.PathFor(SaveSystem.PrimarySlot);
            Assert.IsTrue(File.Exists(primary));
            Assert.IsFalse(File.Exists(primary + ".tmp"), "The temporary file should have replaced the live save");
            Assert.IsTrue(storage.Exists(SaveSystem.BackupSlot), "The previous save should be kept as the backup");
        }

        [Test]
        public void Load_WithoutAnySave_StartsFresh()
        {
            var storage = new MemorySaveStorage();
            var system = new SaveSystem(storage, _clock);

            SaveData data = system.Load();

            Assert.IsNotNull(data);
            Assert.AreEqual(SaveLoadSource.Fresh, system.LoadedFrom);
            Assert.IsNull(system.LastError);
            Assert.AreEqual(SaveSchema.Current, data.version);
            Assert.AreEqual("2026-04-02T08:30:00Z", data.createdUtc);
            Assert.IsNotEmpty(data.installId);
            Assert.AreEqual(0, storage.Writes, "Loading alone should not write anything");
        }

        [Test]
        public void Save_KeepsThePreviousGoodSaveAsBackup()
        {
            var storage = new MemorySaveStorage();
            var system = new SaveSystem(storage, _clock);
            system.Load();
            system.Data.wallet.coins = 100;
            system.Save();
            string first = storage.Files[SaveSystem.PrimarySlot];

            system.Data.wallet.coins = 200;
            system.Save();

            Assert.AreEqual(first, storage.Files[SaveSystem.BackupSlot]);
        }

        [Test]
        public void Load_TruncatedPrimary_FallsBackToBackup_AndRepairsPrimary()
        {
            var storage = new FileSaveStorage(_directory);
            SaveTwice(storage, 100, 200);
            string primaryPath = storage.PathFor(SaveSystem.PrimarySlot);
            string text = File.ReadAllText(primaryPath);
            File.WriteAllText(primaryPath, text.Substring(0, text.Length / 2));

            var system = new SaveSystem(new FileSaveStorage(_directory), _clock);
            SaveData data = null;
            Assert.DoesNotThrow(() => data = system.Load());

            Assert.AreEqual(SaveLoadSource.Backup, system.LoadedFrom);
            Assert.AreEqual(100, data.wallet.coins);
            Assert.IsNotNull(system.LastError);
            Assert.IsTrue(system.TryDecode(File.ReadAllText(primaryPath), out SaveData repaired, out string error), "Primary not repaired: " + error);
            Assert.AreEqual(100, repaired.wallet.coins);
        }

        [TestCase("")]
        [TestCase("{\"format\":\"DSMASH-SAVE\",\"version\":2,\"checks")]
        [TestCase("not json at all {{{")]
        public void Load_UnreadablePrimaryWithoutBackup_RecoversFresh(string content)
        {
            var storage = new FileSaveStorage(_directory);
            File.WriteAllText(storage.PathFor(SaveSystem.PrimarySlot), content);
            var system = new SaveSystem(storage, _clock);

            LogAssert.Expect(LogType.Error, new Regex("Save data unreadable"));
            SaveData data = null;
            Assert.DoesNotThrow(() => data = system.Load());

            Assert.AreEqual(SaveLoadSource.RecoveredFresh, system.LoadedFrom);
            Assert.IsNotNull(data);
            Assert.AreEqual(0, data.wallet.coins);
            Assert.IsNotNull(system.LastError);
        }

        [Test]
        public void TryDecode_EditedPayload_FailsTheChecksum()
        {
            var system = new SaveSystem(new MemorySaveStorage(), _clock);
            SaveData data = system.Load();
            data.wallet.coins = 4321;
            string text = system.Encode(data);
            Assert.IsTrue(system.TryDecode(text, out _, out string error), "Control decode failed: " + error);

            string tampered = Tamper(text, "\"coins\":4321", "\"coins\":999999");

            Assert.IsFalse(system.TryDecode(tampered, out SaveData decoded, out error));
            Assert.IsNull(decoded);
            StringAssert.Contains("checksum", error);
        }

        [Test]
        public void Load_TamperedPrimary_RestoresTheBackup()
        {
            var storage = new MemorySaveStorage();
            SaveTwice(storage, 100, 200);
            storage.Files[SaveSystem.PrimarySlot] = Tamper(storage.Files[SaveSystem.PrimarySlot], "\"coins\":200", "\"coins\":999999");

            var system = new SaveSystem(storage, _clock);
            SaveData data = system.Load();

            Assert.AreEqual(SaveLoadSource.Backup, system.LoadedFrom);
            Assert.AreEqual(100, data.wallet.coins);
            StringAssert.Contains("checksum", system.LastError);
        }

        [Test]
        public void Load_Version1Save_MigratesToCurrentSchema()
        {
            var storage = new MemorySaveStorage();
            storage.Files[SaveSystem.PrimarySlot] = Envelope(1, V1Payload);
            var system = new SaveSystem(storage, _clock);

            SaveData data = system.Load();

            Assert.AreEqual(SaveLoadSource.Primary, system.LoadedFrom, "Load error: " + system.LastError);
            Assert.AreEqual(SaveSchema.Current, data.version);
            Assert.AreEqual(250 + BoosterIds.LongSightRefundCoins, data.wallet.coins, "Root-level v1 coins move into the wallet; the retired Long Sight is refunded");
            Assert.AreEqual(2, CountOf(data, BoosterIds.HeavyBall));
            Assert.AreEqual(0, CountOf(data, BoosterIds.LongSight));
            Assert.AreEqual(1, data.notices.Count, "The refund is explained to the player");
            Assert.AreEqual(0, CountOf(data, BoosterIds.SecondShot));
            Assert.AreEqual(0f, data.settings.sfxVolume, "v1 sound=false mutes effects");
            Assert.AreEqual(0f, data.settings.musicVolume, "v1 sound=false mutes music");
            Assert.IsFalse(data.settings.haptics, "v1 vibration=false disables haptics");
            Assert.IsFalse(data.consent.answered, "v1 had no consent record, so the player must be asked again");
            Assert.AreEqual("legacy-install", data.installId);
            Assert.IsTrue(data.FindLevel("w1-01").completed);
            Assert.AreEqual(2, data.FindLevel("w1-01").stars);
        }

        [Test]
        public void Load_MigratedSave_IsNotMigratedAgainAfterSaving()
        {
            var storage = new MemorySaveStorage();
            storage.Files[SaveSystem.PrimarySlot] = Envelope(1, V1Payload);
            var first = new SaveSystem(storage, _clock);
            first.Load();
            Assert.IsTrue(first.Save());

            var second = new SaveSystem(storage, _clock);
            SaveData data = second.Load();

            Assert.AreEqual(SaveLoadSource.Primary, second.LoadedFrom);
            Assert.AreEqual(250 + BoosterIds.LongSightRefundCoins, data.wallet.coins, "Legacy coins must be converted exactly once");
            Assert.AreEqual(2, CountOf(data, BoosterIds.HeavyBall), "Legacy boosters must be converted exactly once");
        }

        [Test]
        public void Load_Version2SaveWithLongSights_RefundsThemExactlyOnce()
        {
            var old = new SaveData { version = 2 };
            old.wallet.coins = 100;
            old.inventory.Add(new InventoryEntry { id = BoosterIds.LongSight, count = 3 });
            old.inventory.Add(new InventoryEntry { id = BoosterIds.HeavyBall, count = 1 });
            var storage = new MemorySaveStorage();
            storage.Files[SaveSystem.PrimarySlot] = Envelope(2, JsonUtility.ToJson(old));

            var first = new SaveSystem(storage, _clock);
            SaveData data = first.Load();

            Assert.AreEqual(SaveLoadSource.Primary, first.LoadedFrom, "Load error: " + first.LastError);
            Assert.AreEqual(SaveSchema.Current, data.version);
            Assert.AreEqual(100 + 3 * BoosterIds.LongSightRefundCoins, data.wallet.coins);
            Assert.AreEqual(0, CountOf(data, BoosterIds.LongSight));
            Assert.AreEqual(1, CountOf(data, BoosterIds.HeavyBall), "Other boosters are untouched");
            Assert.AreEqual(1, data.notices.Count);
            StringAssert.Contains((3 * BoosterIds.LongSightRefundCoins) + " coins", data.notices[0]);
            Assert.IsFalse(data.settings.fireWithButton, "Existing players get release-to-fire, with a lesson");

            data.notices.Clear();
            Assert.IsTrue(first.Save());
            SaveData reloaded = new SaveSystem(storage, _clock).Load();
            Assert.AreEqual(100 + 3 * BoosterIds.LongSightRefundCoins, reloaded.wallet.coins, "The refund happens once");
            Assert.AreEqual(0, reloaded.notices.Count);
        }

        [Test]
        public void Load_Version2SaveWithoutLongSights_ChangesNothingAndAddsNoNotice()
        {
            var old = new SaveData { version = 2 };
            old.wallet.coins = 75;
            var storage = new MemorySaveStorage();
            storage.Files[SaveSystem.PrimarySlot] = Envelope(2, JsonUtility.ToJson(old));

            SaveData data = new SaveSystem(storage, _clock).Load();

            Assert.AreEqual(SaveSchema.Current, data.version);
            Assert.AreEqual(75, data.wallet.coins);
            Assert.AreEqual(0, data.notices.Count);
        }

        [Test]
        public void TryDecode_SaveFromANewerGameVersion_IsRejected()
        {
            var system = new SaveSystem(new MemorySaveStorage(), _clock);

            Assert.IsFalse(system.TryDecode(Envelope(SaveSchema.Current + 1, "{}"), out SaveData data, out string error));
            Assert.IsNull(data);
            StringAssert.Contains("newer", error);
        }

        [Test]
        public void TryDecode_ForeignFormat_IsRejected()
        {
            var system = new SaveSystem(new MemorySaveStorage(), _clock);
            string text = JsonUtility.ToJson(new RawEnvelope { format = "SOMETHING-ELSE", version = 2, payload = "{}", checksum = SaveSystem.Checksum("{}") });

            Assert.IsFalse(system.TryDecode(text, out _, out string error));
            StringAssert.Contains("format", error);
        }

        [Test]
        public void Sanitize_ClampsValuesAHandEditedFileCouldBreak()
        {
            var data = new SaveData();
            data.settings.musicVolume = 3f;
            data.settings.sfxVolume = -1f;
            data.settings.qualityTier = 9;
            data.settings.targetFrameRate = 144;
            data.settings.aimSensitivity = 10f;
            data.wallet.coins = -50;
            data.GetOrAddLevel("w1-01").stars = 7;
            data.GetOrAddLevel("w1-01").bestDestruction = 1.5f;
            data.inventory.Add(new InventoryEntry { id = "", count = 5 });
            data.inventory.Add(new InventoryEntry { id = BoosterIds.HeavyBall, count = 5000 });
            data.daily.trackPosition = 42;
            data.achievements = null;
            data.ads = null;

            SaveSystem.Sanitize(data);

            Assert.AreEqual(1f, data.settings.musicVolume);
            Assert.AreEqual(0f, data.settings.sfxVolume);
            Assert.AreEqual(2, data.settings.qualityTier);
            Assert.AreEqual(60, data.settings.targetFrameRate);
            Assert.AreEqual(2f, data.settings.aimSensitivity);
            Assert.AreEqual(0, data.wallet.coins, "Balances never go negative");
            Assert.AreEqual(3, data.levels[0].stars);
            Assert.AreEqual(1f, data.levels[0].bestDestruction);
            Assert.AreEqual(1, data.inventory.Count, "Entries without an id are dropped");
            Assert.That(data.inventory[0].count, Is.InRange(0, 999));
            Assert.AreEqual(DailyRewards.TrackLength - 1, data.daily.trackPosition);
            Assert.IsNotNull(data.achievements);
            Assert.IsNotNull(data.ads);
        }

        [Test]
        public void Save_WhenStorageFails_ReturnsFalseAndReportsTheError()
        {
            var system = new SaveSystem(new FailingStorage(), _clock);
            system.Load();
            string reported = null;
            system.WriteFailed += message => reported = message;

            LogAssert.Expect(LogType.Error, new Regex("Write failed"));
            Assert.IsFalse(system.Save());

            Assert.AreEqual(1, system.FailedWrites);
            Assert.AreEqual("disk full", system.LastError);
            Assert.AreEqual("disk full", reported);
        }

        [Test]
        public void ResetAll_LeavesNoBackupOfThePreviousProgress()
        {
            var storage = new MemorySaveStorage();
            var system = new SaveSystem(storage, _clock);
            system.Load();
            system.Data.wallet.coins = 500;
            system.Save();
            system.Save();
            string oldInstallId = system.Data.installId;

            system.ResetAll();

            Assert.AreEqual(0, system.Data.wallet.coins);
            Assert.AreNotEqual(oldInstallId, system.Data.installId);
            Assert.IsTrue(system.TryDecode(storage.Files[SaveSystem.PrimarySlot], out SaveData primary, out _));
            Assert.AreEqual(0, primary.wallet.coins);
            // ResetAll deletes the backup on purpose; a later corrupt primary must not resurrect the old progress.
            bool backupHoldsOldSave = storage.TryRead(SaveSystem.BackupSlot, out string backupText)
                                      && system.TryDecode(backupText, out SaveData backup, out _)
                                      && backup.installId == oldInstallId;
            Assert.IsFalse(backupHoldsOldSave, "After ResetAll the backup slot still holds the pre-reset save");
        }

        private void SaveTwice(ISaveStorage storage, int firstCoins, int secondCoins)
        {
            var system = new SaveSystem(storage, _clock);
            system.Load();
            system.Data.wallet.coins = firstCoins;
            Assert.IsTrue(system.Save());
            system.Data.wallet.coins = secondCoins;
            Assert.IsTrue(system.Save());
        }

        private static string Envelope(int version, string payload)
        {
            return JsonUtility.ToJson(new RawEnvelope
            {
                format = SaveSystem.Format, version = version, payload = payload, checksum = SaveSystem.Checksum(payload)
            });
        }

        /// <summary>Edits the payload inside an encoded save but keeps the old checksum, like a hand edit would.</summary>
        private static string Tamper(string encoded, string find, string replace)
        {
            var envelope = JsonUtility.FromJson<RawEnvelope>(encoded);
            string edited = envelope.payload.Replace(find, replace);
            Assert.AreNotEqual(envelope.payload, edited, "Test setup: payload should contain " + find);
            envelope.payload = edited;
            return JsonUtility.ToJson(envelope);
        }

        private static int CountOf(SaveData data, string boosterId)
        {
            return new InventoryService(data).Count(boosterId);
        }

        private static void Populate(SaveData data)
        {
            data.wallet.coins = 1234;
            data.wallet.lifetimeEarned = 2000;
            data.wallet.lifetimeSpent = 766;
            data.inventory.Add(new InventoryEntry { id = BoosterIds.HeavyBall, count = 3 });
            data.inventory.Add(new InventoryEntry { id = BoosterIds.SecondShot, count = 1 });
            LevelProgress level = data.GetOrAddLevel("w1-01");
            level.completed = true;
            level.stars = 3;
            level.bestDestruction = 0.75f;
            level.attempts = 4;
            level.wins = 2;
            level.bestSeconds = 6.5f;
            level.firstCompletedUtc = "2026-04-01T10:00:00Z";
            data.GetOrAddLevel("w1-02").attempts = 1;
            data.settings.musicVolume = 0.25f;
            data.settings.sfxVolume = 0.5f;
            data.settings.haptics = false;
            data.settings.qualityTier = 1;
            data.settings.targetFrameRate = 30;
            data.settings.aimSensitivity = 1.5f;
            data.settings.language = "de";
            data.consent.answered = true;
            data.consent.analytics = true;
            data.consent.policyVersion = 1;
            data.daily.lastClaimDay = 9587;
            data.daily.trackPosition = 3;
            data.daily.totalClaims = 10;
            data.achievements.Add(new AchievementState { id = "first_win", unlocked = true, claimed = true, unlockedUtc = "2026-04-01T10:00:00Z" });
            data.stats.levelsWon = 5;
            data.stats.playSeconds = 1234.5;
            data.ownedProducts.Add(ProductCatalog.RemoveAds);
            data.processedTransactions.Add("tx-1");
            data.challenges.dailyStreak = 4;
            data.challenges.dailyLastCompletedDay = 9586;
            data.ads.levelsSinceInterstitial = 2;
            data.ads.lastInterstitialUnixSeconds = 1775118600L;
            data.ads.rewardedDay = 9587;
            data.ads.rewardedToday = 5;
            data.tutorial.aimShown = true;
        }
    }
}

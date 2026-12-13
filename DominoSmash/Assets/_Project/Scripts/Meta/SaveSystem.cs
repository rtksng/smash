using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Meta
{
    public interface IClock
    {
        DateTime UtcNow { get; }
    }

    public sealed class SystemClock : IClock
    {
        public static readonly SystemClock Instance = new SystemClock();
        public DateTime UtcNow => DateTime.UtcNow;
    }

    public sealed class ManualClock : IClock
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);

        public void Advance(TimeSpan span)
        {
            UtcNow += span;
        }
    }

    public static class DayIndex
    {
        private static readonly DateTime Epoch = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static int From(DateTime utc)
        {
            return (int)Math.Floor((utc.ToUniversalTime() - Epoch).TotalDays);
        }

        public static long UnixSeconds(DateTime utc)
        {
            return (long)(utc.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        public static string Iso(DateTime utc)
        {
            return utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Where save files live. Implementations must make <see cref="WriteAtomic"/> all-or-nothing.</summary>
    public interface ISaveStorage
    {
        bool TryRead(string slot, out string text);
        void WriteAtomic(string slot, string text);
        bool Exists(string slot);
        void Delete(string slot);
    }

    public sealed class MemorySaveStorage : ISaveStorage
    {
        public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
        public int Writes;

        public bool TryRead(string slot, out string text)
        {
            return Files.TryGetValue(slot, out text);
        }

        public void WriteAtomic(string slot, string text)
        {
            Writes++;
            Files[slot] = text;
        }

        public bool Exists(string slot)
        {
            return Files.ContainsKey(slot);
        }

        public void Delete(string slot)
        {
            Files.Remove(slot);
        }
    }

    /// <summary>
    /// Files under a directory. A write goes to "slot.tmp" (flushed to disk), then replaces the live file, so a
    /// crash mid-write leaves the previous save intact.
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string _directory;

        public FileSaveStorage(string directory)
        {
            _directory = directory;
            Directory.CreateDirectory(directory);
        }

        public string PathFor(string slot)
        {
            return Path.Combine(_directory, slot + ".json");
        }

        public bool TryRead(string slot, out string text)
        {
            text = null;
            string path = PathFor(slot);
            try
            {
                if (!File.Exists(path)) return false;
                text = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("Save", "Read failed for " + slot + ": " + e.Message);
                return false;
            }
        }

        public void WriteAtomic(string slot, string text)
        {
            string path = PathFor(slot);
            string temp = path + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temp, path, null, true);
                    return;
                }
                catch (Exception)
                {
                    // Some file systems do not support Replace; fall back to delete + move.
                }

                File.Delete(path);
            }

            File.Move(temp, path);
        }

        public bool Exists(string slot)
        {
            return File.Exists(PathFor(slot));
        }

        public void Delete(string slot)
        {
            string path = PathFor(slot);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Serializable]
    internal sealed class SaveEnvelope
    {
        public string format = SaveSystem.Format;
        public int version;
        public string checksum = "";
        public string payload = "";
    }

    public enum SaveLoadSource
    {
        Fresh,
        Primary,
        Backup,
        RecoveredFresh
    }

    /// <summary>
    /// Versioned, checksummed, atomically written saves with a rolling backup and forward migrations.
    /// The checksum detects corruption and casual edits; it is not tamper-proof (a client cannot be),
    /// so nothing purchasable is trusted from it without server-side receipt validation.
    /// </summary>
    public sealed class SaveSystem
    {
        public const string Format = "DSMASH-SAVE";
        public const string PrimarySlot = "save";
        public const string BackupSlot = "save_backup";

        /// <summary>
        /// Where an unreadable primary save is kept before it is replaced (for example a save written by a newer
        /// game version after a downgrade), so recovering or replacing it never destroys the player's data.
        /// </summary>
        public const string QuarantineSlot = "save_unreadable";
        private const string ChecksumSalt = "domino-smash/save/v1";

        private readonly ISaveStorage _storage;
        private readonly IClock _clock;
        private readonly List<ISaveMigration> _migrations = new List<ISaveMigration>();
        private bool _dirty;
        private float _dirtySince;

        public SaveData Data { get; private set; }
        public SaveLoadSource LoadedFrom { get; private set; }
        public string LastError { get; private set; }
        public int FailedWrites { get; private set; }
        public event Action<string> WriteFailed;

        public SaveSystem(ISaveStorage storage, IClock clock = null)
        {
            _storage = storage;
            _clock = clock ?? SystemClock.Instance;
            _migrations.Add(new MigrationV1ToV2());
            _migrations.Add(new MigrationV2ToV3());
        }

        public SaveData Load()
        {
            LastError = null;
            if (TryLoadSlot(PrimarySlot, out SaveData primary, out string primaryError))
            {
                Data = primary;
                LoadedFrom = SaveLoadSource.Primary;
                return Data;
            }

            bool primaryExisted = _storage.Exists(PrimarySlot);
            if (primaryExisted) Quarantine();
            if (TryLoadSlot(BackupSlot, out SaveData backup, out string backupError))
            {
                Log.Warn("Save", "Primary save unreadable (" + primaryError + "); restored backup.");
                Data = backup;
                LoadedFrom = SaveLoadSource.Backup;
                LastError = primaryError;
                Save();
                return Data;
            }

            Data = CreateFresh();
            LoadedFrom = primaryExisted ? SaveLoadSource.RecoveredFresh : SaveLoadSource.Fresh;
            if (primaryExisted)
            {
                LastError = primaryError + " / backup: " + backupError;
                Log.Error("Save", "Save data unreadable, starting fresh: " + LastError);
            }

            return Data;
        }

        public SaveData CreateFresh()
        {
            string now = DayIndex.Iso(_clock.UtcNow);
            var data = new SaveData
            {
                createdUtc = now,
                updatedUtc = now,
                installId = Guid.NewGuid().ToString("N")
            };
            return data;
        }

        private bool TryLoadSlot(string slot, out SaveData data, out string error)
        {
            data = null;
            error = null;
            if (!_storage.TryRead(slot, out string text) || string.IsNullOrEmpty(text))
            {
                error = "missing";
                return false;
            }

            return TryDecode(text, out data, out error);
        }

        public bool TryDecode(string text, out SaveData data, out string error)
        {
            data = null;
            error = null;
            SaveEnvelope envelope;
            try
            {
                envelope = JsonUtility.FromJson<SaveEnvelope>(text);
            }
            catch (Exception e)
            {
                error = "envelope parse: " + e.Message;
                return false;
            }

            if (envelope == null || envelope.format != Format)
            {
                error = "unknown format";
                return false;
            }

            if (!string.Equals(envelope.checksum, Checksum(envelope.payload), StringComparison.Ordinal))
            {
                error = "checksum mismatch";
                return false;
            }

            if (envelope.version > SaveSchema.Current)
            {
                error = "save is from a newer game version (" + envelope.version + ")";
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<SaveData>(envelope.payload);
                if (data == null)
                {
                    error = "empty payload";
                    return false;
                }

                data.version = envelope.version;
                Migrate(data, envelope.payload);
                Sanitize(data);
                return true;
            }
            catch (Exception e)
            {
                error = "payload: " + e.Message;
                data = null;
                return false;
            }
        }

        private void Migrate(SaveData data, string rawPayload)
        {
            while (data.version < SaveSchema.Current)
            {
                ISaveMigration step = null;
                for (int i = 0; i < _migrations.Count; i++)
                {
                    if (_migrations[i].FromVersion == data.version) step = _migrations[i];
                }

                if (step == null) throw new InvalidOperationException("No migration from save version " + data.version);
                step.Apply(data, rawPayload);
                data.version = step.FromVersion + 1;
                Log.Info("Save", "Migrated save to v" + data.version);
            }
        }

        /// <summary>Clamps values a corrupted or hand-edited file could make invalid.</summary>
        public static void Sanitize(SaveData data)
        {
            if (data.settings == null) data.settings = new GameSettings();
            if (data.consent == null) data.consent = new ConsentState();
            if (data.levels == null) data.levels = new List<LevelProgress>();
            if (data.wallet == null) data.wallet = new Wallet();
            if (data.inventory == null) data.inventory = new List<InventoryEntry>();
            if (data.daily == null) data.daily = new DailyRewardState();
            if (data.achievements == null) data.achievements = new List<AchievementState>();
            if (data.stats == null) data.stats = new PlayerStats();
            if (data.ownedProducts == null) data.ownedProducts = new List<string>();
            if (data.processedTransactions == null) data.processedTransactions = new List<string>();
            if (data.challenges == null) data.challenges = new ChallengeState();
            if (data.ads == null) data.ads = new AdPacingState();
            if (data.tutorial == null) data.tutorial = new TutorialState();
            if (data.notices == null) data.notices = new List<string>();
            for (int i = data.notices.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(data.notices[i])) data.notices.RemoveAt(i);
            }

            if (data.notices.Count > 8) data.notices.RemoveRange(0, data.notices.Count - 8);
            GameSettings s = data.settings;
            s.musicVolume = Mathf.Clamp01(s.musicVolume);
            s.sfxVolume = Mathf.Clamp01(s.sfxVolume);
            s.qualityTier = Mathf.Clamp(s.qualityTier, -1, 2);
            s.targetFrameRate = s.targetFrameRate >= 60 ? 60 : 30;
            s.aimSensitivity = Mathf.Clamp(s.aimSensitivity, 0.4f, 2f);
            data.wallet.coins = Mathf.Clamp(data.wallet.coins, 0, 9999999);
            for (int i = 0; i < data.levels.Count; i++)
            {
                data.levels[i].stars = Mathf.Clamp(data.levels[i].stars, 0, 3);
                data.levels[i].bestDestruction = Mathf.Clamp01(data.levels[i].bestDestruction);
            }

            for (int i = data.inventory.Count - 1; i >= 0; i--)
            {
                if (data.inventory[i] == null || string.IsNullOrEmpty(data.inventory[i].id)) data.inventory.RemoveAt(i);
                else data.inventory[i].count = Mathf.Clamp(data.inventory[i].count, 0, InventoryService.MaxStack);
            }

            data.daily.trackPosition = Mathf.Clamp(data.daily.trackPosition, 0, DailyRewards.TrackLength - 1);
            // Bound the transaction log so it cannot grow forever.
            if (data.processedTransactions.Count > 500) data.processedTransactions.RemoveRange(0, data.processedTransactions.Count - 500);
        }

        public string Encode(SaveData data)
        {
            string payload = JsonUtility.ToJson(data);
            var envelope = new SaveEnvelope { version = data.version, payload = payload, checksum = Checksum(payload) };
            return JsonUtility.ToJson(envelope);
        }

        public bool Save()
        {
            if (Data == null) return false;
            Data.version = SaveSchema.Current;
            Data.saveCounter++;
            Data.updatedUtc = DayIndex.Iso(_clock.UtcNow);
            string text = Encode(Data);
            try
            {
                // Keep the previous good file as the backup before replacing it.
                if (_storage.TryRead(PrimarySlot, out string previous) && TryDecode(previous, out _, out _))
                {
                    _storage.WriteAtomic(BackupSlot, previous);
                }

                _storage.WriteAtomic(PrimarySlot, text);
                _dirty = false;
                return true;
            }
            catch (Exception e)
            {
                FailedWrites++;
                LastError = e.Message;
                Log.Error("Save", "Write failed: " + e.Message);
                WriteFailed?.Invoke(e.Message);
                return false;
            }
        }

        /// <summary>Marks data changed; <see cref="Tick"/> writes it after a short debounce.</summary>
        public void MarkDirty()
        {
            if (!_dirty) _dirtySince = Time.realtimeSinceStartup;
            _dirty = true;
        }

        public bool IsDirty => _dirty;

        public void Tick()
        {
            if (_dirty && Time.realtimeSinceStartup - _dirtySince > 0.75f) Save();
        }

        public void Flush()
        {
            if (_dirty) Save();
        }

        public void ResetAll()
        {
            Data = CreateFresh();
            // Delete both files first: Save() keeps the current primary as the backup, which would otherwise
            // preserve the very progress the player asked to erase.
            _storage.Delete(BackupSlot);
            _storage.Delete(PrimarySlot);
            _storage.Delete(QuarantineSlot);
            Save();
        }

        private void Quarantine()
        {
            try
            {
                if (_storage.TryRead(PrimarySlot, out string raw) && !string.IsNullOrEmpty(raw)) _storage.WriteAtomic(QuarantineSlot, raw);
            }
            catch (Exception e)
            {
                Log.Warn("Save", "Could not keep the unreadable save aside: " + e.Message);
            }
        }

        public static string Checksum(string payload)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(ChecksumSalt + "|" + payload));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }
    }

    public interface ISaveMigration
    {
        int FromVersion { get; }
        void Apply(SaveData data, string rawPayload);
    }

    /// <summary>v1 kept coins and booster counts at the root; v2 moved them into wallet/inventory.</summary>
    public sealed class MigrationV1ToV2 : ISaveMigration
    {
        [Serializable]
        private sealed class V1Fields
        {
            public int coins;
            public int heavyBalls;
            public int longSights;
            public int secondShots;
            public bool sound = true;
            public bool vibration = true;
        }

        public int FromVersion => 1;

        public void Apply(SaveData data, string rawPayload)
        {
            V1Fields legacy = JsonUtility.FromJson<V1Fields>(rawPayload) ?? new V1Fields();
            if (data.wallet == null) data.wallet = new Wallet();
            data.wallet.coins += Mathf.Max(0, legacy.coins);
            AddLegacy(data, BoosterIds.HeavyBall, legacy.heavyBalls);
            AddLegacy(data, BoosterIds.LongSight, legacy.longSights);
            AddLegacy(data, BoosterIds.SecondShot, legacy.secondShots);
            if (data.settings == null) data.settings = new GameSettings();
            if (!legacy.sound)
            {
                data.settings.sfxVolume = 0f;
                data.settings.musicVolume = 0f;
            }

            data.settings.haptics = legacy.vibration;
            // v1 had no consent record: ask again rather than assume anything.
            data.consent = new ConsentState();
        }

        private static void AddLegacy(SaveData data, string id, int count)
        {
            if (count <= 0) return;
            if (data.inventory == null) data.inventory = new List<InventoryEntry>();
            data.inventory.Add(new InventoryEntry { id = id, count = count });
        }
    }

    /// <summary>
    /// v3 retired the Long Sight booster (everyone now sees the full aim path). Any the player still owns are
    /// refunded at their last shop price, and a notice tells them why their coins went up.
    /// </summary>
    public sealed class MigrationV2ToV3 : ISaveMigration
    {
        public int FromVersion => 2;

        public void Apply(SaveData data, string rawPayload)
        {
            if (data.inventory == null) return;
            int owned = 0;
            for (int i = data.inventory.Count - 1; i >= 0; i--)
            {
                InventoryEntry entry = data.inventory[i];
                if (entry == null || entry.id != BoosterIds.LongSight) continue;
                owned += Mathf.Max(0, entry.count);
                data.inventory.RemoveAt(i);
            }

            if (owned <= 0) return;
            int refund = owned * BoosterIds.LongSightRefundCoins;
            if (data.wallet == null) data.wallet = new Wallet();
            data.wallet.coins += refund;
            data.wallet.lifetimeEarned += refund;
            if (data.notices == null) data.notices = new List<string>();
            data.notices.Add("Everyone now sees the full aim path, so Long Sight is retired. Your " + owned +
                             (owned == 1 ? " Long Sight was" : " Long Sights were") + " exchanged for " + refund + " coins.");
        }
    }
}

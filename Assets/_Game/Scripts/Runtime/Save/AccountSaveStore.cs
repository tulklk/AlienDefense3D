using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AlienDefense.Save
{
    /// <summary>Where the profile currently being played lives.</summary>
    public enum AccountSlotKind
    {
        /// <summary>The pre-v12 single save (persistentDataPath/profile.json), not yet assigned to a Player ID.</summary>
        Legacy = 0,

        /// <summary>A fresh save created before this environment's first sign-in on this device (no owner yet).</summary>
        Pending = 1,

        /// <summary>Saves/&lt;env&gt;/players/&lt;key&gt; - owned by one authenticated Unity Player ID.</summary>
        Account = 2
    }

    public enum AccountBindResult
    {
        /// <summary>The slot already belongs to this Player ID - nothing changed.</summary>
        AlreadyBound,

        /// <summary>The legacy save was assigned to this Player ID (copied + verified, journal written, legacy kept).</summary>
        ClaimedLegacy,

        /// <summary>The pre-sign-in pending save was assigned to this Player ID.</summary>
        ClaimedPending,

        /// <summary>Another account was active: this Player ID's own existing save was loaded.</summary>
        LoadedExisting,

        /// <summary>This Player ID had no save on this device: a fresh profile was created for it.</summary>
        CreatedNew,

        /// <summary>The save found for this Player ID belongs to someone else / could not be verified. Nothing was
        /// overwritten; the caller keeps the current data and must not write it into this slot.</summary>
        RecoveryRequired,

        /// <summary>Invalid call (no Player ID).</summary>
        Refused
    }

    /// <summary>ACCOUNT-BOUND LOCAL SAVE (save v12). Every profile belongs to (UGS environment, authenticated Unity Player ID):
    ///
    /// &lt;persistentDataPath&gt;/Saves/&lt;env&gt;/players/&lt;key&gt;/profile.json (+ backup / tmp - SaveFileRepository's atomic write)
    /// &lt;persistentDataPath&gt;/Saves/&lt;env&gt;/pending/profile.json   - before this environment's first sign-in
    /// &lt;persistentDataPath&gt;/Saves/&lt;env&gt;/account_journal.json - active account + legacy migration record
    ///
    /// key = first 20 hex of SHA-256("env|playerId") (no Player ID in file paths). The owner Player ID is also written
    /// INTO the save (AccountSaveData) and checked on every load - a save whose owner differs is never used.
    ///
    /// LEGACY MIGRATION (the old shared persistentDataPath/profile.json): only ONE environment may claim it
    /// (legacyOwnerEnvironment, "production" - the real game; development QA builds never take it, so one save is never
    /// copied to two Player IDs). It is claimed by the first Player ID of that environment that signs in on this device;
    /// the claim copies + verifies + journals, backs the legacy files up and NEVER deletes them. Idempotent: a journaled
    /// claim is never repeated. Never an e-mail, Google id or commander name as a key.</summary>
    public sealed class AccountSaveStore
    {
        public const string DefaultLegacyOwnerEnvironment = "production";
        private const string JournalFileName = "account_journal.json";

        [Serializable]
        private sealed class Journal
        {
            public int Version = 1;
            public string ActivePlayerKey;
            public string ActiveOwnerPlayerId;
            public string LegacyClaimOwnerKey;
            public string LegacyClaimOwnerPlayerId;
            public string LegacyClaimSourceHash;
            public long LegacyClaimUtcTicks;
            public string LegacyClaimBackupFolder;
        }

        private readonly string _baseDirectory;
        private readonly string _environment;
        private readonly string _legacyOwnerEnvironment;
        private readonly Func<DateTime> _utcNow;
        private readonly Action<string> _log;
        private Journal _journal;

        public AccountSaveStore(string baseDirectory, string environment, string legacyOwnerEnvironment = DefaultLegacyOwnerEnvironment,
            Func<DateTime> utcNow = null, Action<string> log = null)
        {
            _baseDirectory = string.IsNullOrEmpty(baseDirectory) ? Application.persistentDataPath : baseDirectory;
            _environment = string.IsNullOrEmpty(environment) ? "unknown" : environment;
            _legacyOwnerEnvironment = legacyOwnerEnvironment;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = log;
            _journal = ReadJournal();
        }

        public string Environment => _environment;
        public AccountSlotKind CurrentKind { get; private set; }
        public string CurrentOwnerPlayerId { get; private set; }
        public string CurrentDirectory { get; private set; }

        /// <summary>True once the legacy save has been assigned (in this environment's journal).</summary>
        public bool LegacyClaimed => !string.IsNullOrEmpty(_journal.LegacyClaimOwnerKey);

        public string EnvironmentDirectory => Path.Combine(_baseDirectory, "Saves", Sanitize(_environment));
        public string PendingDirectory => Path.Combine(EnvironmentDirectory, "pending");
        public string LegacyDirectory => _baseDirectory;
        public string DirectoryFor(string playerId) => Path.Combine(EnvironmentDirectory, "players", PlayerKey(_environment, playerId));

        public static string PlayerKey(string environment, string playerId)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes((environment ?? string.Empty) + "|" + (playerId ?? string.Empty)));
                var sb = new StringBuilder(20);
                for (int i = 0; i < 10; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>The slot to play from before authentication finishes (offline play keeps working): the last active
        /// account of this environment, else the unclaimed legacy save (legacy-owner environment only), else pending.</summary>
        public SaveService OpenStartup()
        {
            if (!string.IsNullOrEmpty(_journal.ActivePlayerKey) && !string.IsNullOrEmpty(_journal.ActiveOwnerPlayerId))
            {
                string dir = DirectoryFor(_journal.ActiveOwnerPlayerId);
                if (HasSave(dir)) return Use(AccountSlotKind.Account, _journal.ActiveOwnerPlayerId, dir);
            }

            if (MayClaimLegacy() && HasSave(LegacyDirectory)) return Use(AccountSlotKind.Legacy, null, LegacyDirectory);
            return Use(AccountSlotKind.Pending, null, PendingDirectory);
        }

        /// <summary>Assigns / switches the active save to <paramref name="playerId"/>. <paramref name="current"/> is the
        /// in-memory profile of the current slot (already flushed by the caller). On LoadedExisting / CreatedNew the
        /// returned service + data replace the current ones; on the claim results the same data object is returned with
        /// its owner set.</summary>
        public AccountBindResult Bind(string playerId, PlayerProfileSaveData current, Func<PlayerProfileSaveData> createDefault,
            out SaveService service, out PlayerProfileSaveData data)
        {
            service = null;
            data = null;
            if (string.IsNullOrEmpty(playerId)) return AccountBindResult.Refused;

            if (CurrentKind == AccountSlotKind.Account && CurrentOwnerPlayerId == playerId)
            {
                data = current;
                service = new SaveService(new SaveFileRepository(CurrentDirectory));
                Stamp(current, playerId, false);
                return AccountBindResult.AlreadyBound;
            }

            string target = DirectoryFor(playerId);
            var targetService = new SaveService(new SaveFileRepository(target));
            if (HasSave(target))
            {
                if (!targetService.TryLoadExisting(out PlayerProfileSaveData existing)) return Recovery("the save for this account could not be read");
                string owner = existing.Account != null ? existing.Account.OwnerPlayerId : null;
                if (!string.IsNullOrEmpty(owner) && owner != playerId) return Recovery("the save in this account's folder belongs to another Player ID");
                Stamp(existing, playerId, true);
                targetService.RequestSave(existing);
                Activate(playerId, target);
                service = targetService;
                data = existing;
                _log?.Invoke("[AccountSave] Loaded the existing save of this account.");
                return AccountBindResult.LoadedExisting;
            }

            if (current != null && CurrentKind == AccountSlotKind.Legacy && MayClaimLegacy())
            {
                if (!ClaimInto(current, playerId, target, targetService, legacy: true)) return Recovery("legacy migration could not be verified");
                service = targetService;
                data = current;
                return AccountBindResult.ClaimedLegacy;
            }

            if (current != null && CurrentKind == AccountSlotKind.Pending && string.IsNullOrEmpty(current.Account?.OwnerPlayerId))
            {
                if (!ClaimInto(current, playerId, target, targetService, legacy: false)) return Recovery("the pre-sign-in save could not be assigned");
                service = targetService;
                data = current;
                return AccountBindResult.ClaimedPending;
            }

            // Another account was active (or nothing to claim): this Player ID starts with its own fresh profile.
            PlayerProfileSaveData fresh = createDefault != null ? createDefault() : null;
            if (fresh == null) return Recovery("no default profile available");
            Stamp(fresh, playerId, true);
            if (!targetService.RequestSave(fresh)) return Recovery("the new account save could not be written");
            Activate(playerId, target);
            service = targetService;
            data = fresh;
            _log?.Invoke("[AccountSave] Created a fresh save for this account.");
            return AccountBindResult.CreatedNew;
        }

        // ------------------------------------------------------------------ internals

        private bool MayClaimLegacy() =>
            !LegacyClaimed && !string.IsNullOrEmpty(_legacyOwnerEnvironment) && string.Equals(_environment, _legacyOwnerEnvironment, StringComparison.Ordinal);

        private bool ClaimInto(PlayerProfileSaveData current, string playerId, string target, SaveService targetService, bool legacy)
        {
            string sourceHash = legacy ? HashFile(Path.Combine(LegacyDirectory, SaveConstants.ProfileFileName)) : null;
            string backupFolder = null;
            if (legacy)
            {
                backupFolder = BackupLegacy();
                if (backupFolder == null) return false; // never migrate without a backup
            }

            string ownerBefore = current.Account?.OwnerPlayerId;
            long ticksBefore = current.Account != null ? current.Account.OwnerAssignedUtcTicks : 0;
            string envBefore = current.Account?.OwnerEnvironment;
            Stamp(current, playerId, true);
            if (!targetService.RequestSave(current) || !VerifyCopy(targetService, current, playerId))
            {
                // roll the in-memory owner back: nothing was assigned
                current.Account.OwnerPlayerId = ownerBefore;
                current.Account.OwnerEnvironment = envBefore;
                current.Account.OwnerAssignedUtcTicks = ticksBefore;
                TryDeleteDirectory(target);
                return false;
            }

            if (legacy)
            {
                _journal.LegacyClaimOwnerKey = PlayerKey(_environment, playerId);
                _journal.LegacyClaimOwnerPlayerId = playerId;
                _journal.LegacyClaimSourceHash = sourceHash;
                _journal.LegacyClaimUtcTicks = _utcNow().Ticks;
                _journal.LegacyClaimBackupFolder = backupFolder;
                _log?.Invoke("[AccountSave] Legacy save assigned to this account (verified, backup kept, legacy file not deleted).");
            }
            else
            {
                TryDeleteFiles(PendingDirectory); // moved, verified: the pending copy must not be claimed twice
                _log?.Invoke("[AccountSave] Pre-sign-in save assigned to this account.");
            }

            Activate(playerId, target);
            return true;
        }

        private static bool VerifyCopy(SaveService service, PlayerProfileSaveData expected, string playerId)
        {
            if (!service.TryLoadExisting(out PlayerProfileSaveData reread) || reread?.Account == null) return false;
            if (reread.Account.OwnerPlayerId != playerId) return false;
            return reread.ProfileId == expected.ProfileId && reread.MetaCurrency == expected.MetaCurrency && reread.Gems == expected.Gems
                   && reread.PlayerExperience == expected.PlayerExperience && reread.LevelProgress.Count == expected.LevelProgress.Count
                   && reread.Inventory.Count == expected.Inventory.Count && reread.RewardTransactions.Count == expected.RewardTransactions.Count;
        }

        private void Stamp(PlayerProfileSaveData data, string playerId, bool assign)
        {
            if (data == null) return;
            data.Account ??= new AccountSaveData();
            if (!assign && !string.IsNullOrEmpty(data.Account.OwnerPlayerId)) return;
            data.Account.OwnerPlayerId = playerId;
            data.Account.OwnerEnvironment = _environment;
            if (data.Account.OwnerAssignedUtcTicks <= 0) data.Account.OwnerAssignedUtcTicks = _utcNow().Ticks;
        }

        private void Activate(string playerId, string directory)
        {
            CurrentKind = AccountSlotKind.Account;
            CurrentOwnerPlayerId = playerId;
            CurrentDirectory = directory;
            _journal.ActivePlayerKey = PlayerKey(_environment, playerId);
            _journal.ActiveOwnerPlayerId = playerId;
            WriteJournal();
        }

        private SaveService Use(AccountSlotKind kind, string owner, string directory)
        {
            CurrentKind = kind;
            CurrentOwnerPlayerId = owner;
            CurrentDirectory = directory;
            return new SaveService(new SaveFileRepository(directory));
        }

        private AccountBindResult Recovery(string why)
        {
            _log?.Invoke("[AccountSave] RECOVERY REQUIRED: " + why + ". Nothing was overwritten.");
            return AccountBindResult.RecoveryRequired;
        }

        private string BackupLegacy()
        {
            try
            {
                string folder = Path.Combine(EnvironmentDirectory, "legacy_backup", _utcNow().ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(folder);
                foreach (string name in new[] { SaveConstants.ProfileFileName, SaveConstants.BackupFileName })
                {
                    string src = Path.Combine(LegacyDirectory, name);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(folder, name), true);
                }

                return folder;
            }
            catch (Exception e)
            {
                _log?.Invoke("[AccountSave] Legacy backup failed: " + e.GetType().Name);
                return null;
            }
        }

        private static bool HasSave(string directory) =>
            !string.IsNullOrEmpty(directory) && (File.Exists(Path.Combine(directory, SaveConstants.ProfileFileName))
                                                 || File.Exists(Path.Combine(directory, SaveConstants.BackupFileName))
                                                 || File.Exists(Path.Combine(directory, SaveConstants.TempFileName)));

        private static string HashFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(File.ReadAllBytes(path));
                    return BitConverter.ToString(hash, 0, 12).Replace("-", string.Empty).ToLowerInvariant();
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private string JournalPath => Path.Combine(EnvironmentDirectory, JournalFileName);

        private Journal ReadJournal()
        {
            try
            {
                if (File.Exists(JournalPath))
                {
                    Journal j = JsonUtility.FromJson<Journal>(File.ReadAllText(JournalPath));
                    if (j != null) return j;
                }
            }
            catch (Exception e)
            {
                _log?.Invoke("[AccountSave] Journal unreadable (" + e.GetType().Name + ") - starting a new one; no save is touched.");
            }

            return new Journal();
        }

        private void WriteJournal()
        {
            try
            {
                Directory.CreateDirectory(EnvironmentDirectory);
                string tmp = JournalPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(_journal));
                if (File.Exists(JournalPath)) File.Delete(JournalPath);
                File.Move(tmp, JournalPath);
            }
            catch (Exception e)
            {
                _log?.Invoke("[AccountSave] Journal write failed: " + e.GetType().Name);
            }
        }

        private static void TryDeleteFiles(string directory)
        {
            try
            {
                foreach (string name in new[] { SaveConstants.ProfileFileName, SaveConstants.BackupFileName, SaveConstants.TempFileName })
                {
                    string p = Path.Combine(directory, name);
                    if (File.Exists(p)) File.Delete(p);
                }
            }
            catch (Exception)
            {
                // best effort: a leftover pending copy is harmless (it is never claimed while an account is active)
            }
        }

        private static void TryDeleteDirectory(string directory)
        {
            try
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
            catch (Exception)
            {
                // best effort cleanup of a failed, unverified copy
            }
        }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }
    }
}

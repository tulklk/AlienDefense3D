using System;
using System.IO;
using System.Text;
using AlienDefense.Core;
using AlienDefense.Mail;
using AlienDefense.Online;
using AlienDefense.UI.Mail;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Editor-only QA driver for the Mail 3.0 DEVELOPMENT test (never part of a player build).
    ///
    /// Isolation: Unity Authentication caches its session per PROFILE, not per environment, and the Editor's "default"
    /// profile holds the PRODUCTION session. Prepare() therefore points Play mode at development AND at a separate QA
    /// profile that already holds the QA player's development session (seeded from a REST anonymous sign-up), so the
    /// production token is never read or cleared. Development saves live in Saves/development/players/... (account-bound
    /// store), never in the production profile.json. Restore() puts every changed Editor / Player pref back.
    ///
    /// Run(): enters nothing by itself - call it while Play mode is starting. It aborts Play at once when the signed-in
    /// environment is not development or the Player ID is not the expected QA player.</summary>
    [InitializeOnLoad]
    public static class MailDevQaDriver
    {
        // the run survives the domain reload of entering Play mode (SessionState lives for the Editor session)
        static MailDevQaDriver()
        {
            string pending = SessionState.GetString("MailDevQa.Run", string.Empty);
            if (string.IsNullOrEmpty(pending)) return;
            string[] p = pending.Split('|');
            if (p.Length < 3) return;
            _expected = p[0];
            _mode = p[1];
            _target = p[2];
            _step = SessionState.GetInt("MailDevQa.Step", 0);
            _reportPath = "Logs/MailQa/run_" + _mode + ".txt";
            Report.Clear();
            if (File.Exists(_reportPath)) Report.Append(File.ReadAllText(_reportPath));
            _at = EditorApplication.timeSinceStartup + 3.0;
            _deadline = EditorApplication.timeSinceStartup + 150.0;
            EditorApplication.update += Tick;
        }

        public const string Profile = "mailqaa";
        private const string RestoreFile = "Logs/MailQa/restore_prefs.txt";
        private const string GuestKey = "AlienDefense.Auth.GuestProfile.development";
        private const string ActiveKey = "AlienDefense.Auth.ActiveProfile.development";

        public static string TokenKey(string profile) => Application.cloudProjectId + "." + profile + ".unity.services.authentication.session_token";

        [MenuItem("AlienDefense/LiveOps/Mail/QA - Play as Development QA Player A")]
        private static void PrepareMenu()
        {
            string r = Prepare(null);
            Debug.Log("[MailQa] " + r);
            EditorUtility.DisplayDialog("Mail QA", r + "\n\nPress Play to play as the development QA player. Use 'QA - Back to normal' afterwards.", "OK");
        }

        [MenuItem("AlienDefense/LiveOps/Mail/QA - Back to normal (restore environment)")]
        private static void RestoreMenu()
        {
            string r = Restore();
            Debug.Log("[MailQa] " + r);
            EditorUtility.DisplayDialog("Mail QA", r, "OK");
        }

        /// <param name="sessionToken">The QA player's development session token, or null to reuse the one already seeded.</param>
        public static string Prepare(string sessionToken) => PrepareProfile(Profile, sessionToken);

        /// <summary>Points Editor Play mode at DEVELOPMENT with the given isolated auth profile (it must already hold a session,
        /// or one is seeded). The production "default" profile is never read or written here.</summary>
        public static string PrepareProfile(string profile, string sessionToken)
        {
            if (EditorApplication.isPlaying) return "refused: Play mode";
            if (string.IsNullOrEmpty(profile) || profile == "default" || profile.StartsWith("default_", System.StringComparison.Ordinal))
            {
                return "refused: development QA never uses the production profile family 'default'";
            }

            if (string.IsNullOrEmpty(sessionToken) && !PlayerPrefs.HasKey(TokenKey(profile))) return "refused: profile '" + profile + "' holds no session yet";
            Directory.CreateDirectory("Logs/MailQa");
            if (!File.Exists(RestoreFile))
            {
                File.WriteAllText(RestoreFile, string.Join("\n", EditorPrefs.GetString(UgsEnvironment.EditorOverrideKey, string.Empty),
                    PlayerPrefs.GetString(GuestKey, string.Empty), PlayerPrefs.GetString(ActiveKey, string.Empty)));
            }

            if (!string.IsNullOrEmpty(sessionToken)) PlayerPrefs.SetString(TokenKey(profile), sessionToken);
            PlayerPrefs.SetString(GuestKey, profile);
            PlayerPrefs.SetString(ActiveKey, profile);
            PlayerPrefs.Save();
            EditorPrefs.SetString(UgsEnvironment.EditorOverrideKey, UgsEnvironment.Development);
            return "prepared: Play mode -> development, auth profile '" + profile + "' (production 'default' profile untouched)";
        }

        public static string Restore()
        {
            if (EditorApplication.isPlaying) return "refused: Play mode";
            string[] saved = File.Exists(RestoreFile) ? File.ReadAllText(RestoreFile).Split('\n') : new[] { string.Empty, string.Empty, string.Empty };
            if (string.IsNullOrEmpty(saved[0])) EditorPrefs.DeleteKey(UgsEnvironment.EditorOverrideKey);
            else EditorPrefs.SetString(UgsEnvironment.EditorOverrideKey, saved[0]);
            if (saved.Length > 1 && !string.IsNullOrEmpty(saved[1])) PlayerPrefs.SetString(GuestKey, saved[1]); else PlayerPrefs.DeleteKey(GuestKey);
            if (saved.Length > 2 && !string.IsNullOrEmpty(saved[2])) PlayerPrefs.SetString(ActiveKey, saved[2]); else PlayerPrefs.DeleteKey(ActiveKey);
            PlayerPrefs.Save();
            if (File.Exists(RestoreFile)) File.Delete(RestoreFile);
            return "restored: Editor environment override = '" + EditorPrefs.GetString(UgsEnvironment.EditorOverrideKey, string.Empty) +
                   "', development profile prefs restored (QA session of '" + Profile + "' kept for later runs)";
        }

        // ------------------------------------------------------------------ Play-mode run

        private static string _expected, _mode, _target, _reportPath;
        private static int _step;
        private static double _at, _deadline;
        private static readonly StringBuilder Report = new StringBuilder();
        private static System.Diagnostics.Stopwatch _perfWatch;
        private static int _gemsBefore;
        private static System.Threading.Tasks.Task<AlienDefense.Mail.MailClaimDataDto>[] _rawClaims;
        private static System.Threading.Tasks.Task<MailClaimOutcome>[] _serviceClaims;
        private static System.Threading.Tasks.Task _walletRefresh;
        private static System.Threading.Tasks.Task _perfTask;
        private static System.Threading.Tasks.Task _task;
        private static AlienDefense.Economy.ResourceRefillService _refill;
        private static AlienDefense.Economy.GalacticWalletBackend _realWallet;
        private static LossyWalletBackend _lossy;
        private static AlienDefense.Economy.ServerWalletService _testWallet, _restarted;
        private static System.Threading.Tasks.Task<AlienDefense.Economy.WalletSpendResult> _spend, _spend2;
        private static System.Threading.Tasks.Task<AlienDefense.Economy.WalletSpendDataDto>[] _dups;
        private static System.Threading.Tasks.Task<AlienDefense.Online.Social.SocialAnswer>[] _evDups;
        private static int _energyBefore;

        /// <summary>Controlled QA fault: forwards every call to the REAL development wallet, but throws away the answer of the next
        /// spend (the server has charged; the client never hears it) - exactly a dropped response.</summary>
        private sealed class LossyWalletBackend : AlienDefense.Economy.IServerWalletBackend
        {
            private readonly AlienDefense.Economy.IServerWalletBackend _inner;
            public bool LoseNextSpendAnswer;
            public string LastTxId;

            public LossyWalletBackend(AlienDefense.Economy.IServerWalletBackend inner) { _inner = inner; }

            public System.Threading.Tasks.Task<AlienDefense.Economy.WalletDataDto> GetAsync() => _inner.GetAsync();

            public async System.Threading.Tasks.Task<AlienDefense.Economy.WalletSpendDataDto> SpendAsync(string op, string txId)
            {
                LastTxId = txId;
                var answer = await _inner.SpendAsync(op, txId);
                if (LoseNextSpendAnswer) { LoseNextSpendAnswer = false; throw new AlienDefense.Economy.WalletBackendException("qa_answer_lost", true); }
                return answer;
            }

            public System.Threading.Tasks.Task<AlienDefense.Economy.DailyLoginDataDto> DailyLoginAsync() => _inner.DailyLoginAsync();

            public System.Threading.Tasks.Task<AlienDefense.Economy.EnergySpendDataDto> EnergySpendAsync(string op, string txId) => _inner.EnergySpendAsync(op, txId);
        }

        /// <param name="mode">"baseline": sync + open inbox + screenshot. "readdelete": also open the target mail (read),
        /// go back, delete it, screenshots at each step.</param>
        public static void Run(string expectedPlayerId, string mode, string targetMailId)
        {
            _expected = expectedPlayerId;
            _mode = mode;
            _target = targetMailId;
            _step = 0;
            _at = EditorApplication.timeSinceStartup + 2.0;
            _deadline = EditorApplication.timeSinceStartup + 120.0;
            _reportPath = "Logs/MailQa/run_" + mode + ".txt";
            Report.Clear();
            Directory.CreateDirectory("Logs/MailQa");
            File.Delete(_reportPath);
            SessionState.SetString("MailDevQa.Run", expectedPlayerId + "|" + mode + "|" + (targetMailId ?? string.Empty));
            SessionState.SetInt("MailDevQa.Step", 0);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static void Log(string line)
        {
            Report.AppendLine(DateTime.UtcNow.ToString("HH:mm:ss") + "  " + line);
            File.WriteAllText(_reportPath, Report.ToString());
        }

        private static void Finish(string line)
        {
            Log(line);
            Log("DONE");
            SessionState.EraseString("MailDevQa.Run");
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        private static void Shot(string name)
        {
            ScreenCapture.CaptureScreenshot("Docs/Mail/Review/Mail3Dev_" + name + ".png");
            Log("screenshot Mail3Dev_" + name + ".png");
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now > _deadline) { Finish("TIMEOUT at step " + _step); return; }
            if (!EditorApplication.isPlaying || now < _at) return;
            var root = UnityEngine.Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            ApplicationServices services = root != null ? root.Services : null;
            if (services == null || services.PlayerAuthentication == null || services.Mail == null) return;
            var auth = services.PlayerAuthentication;
            MailService mail = services.Mail;
            var presenter = UnityEngine.Object.FindFirstObjectByType<MailCenterPresenter>(FindObjectsInactive.Include);
            switch (_step)
            {
                case 0: // isolation gate: development + the expected QA player, otherwise stop at once
                    if (string.IsNullOrEmpty(auth.PlayerId)) return;
                    if (auth.EnvironmentName != UgsEnvironment.Development || auth.PlayerId != _expected)
                    {
                        Finish("ABORT: signed in to '" + auth.EnvironmentName + "' as ..." + Tail(auth.PlayerId) + " (expected development ..." + Tail(_expected) + ")");
                        return;
                    }

                    Log("signed in: environment=" + auth.EnvironmentName + " player=..." + Tail(auth.PlayerId) + " mailOnline=" + mail.IsOnline);
                    _step = 1;
                    return;
                case 1:
                    if (mail.SyncStatus != MailSyncStatus.Ready) return;
                    DismissOnboarding();
                    Log("mail sync " + mail.SyncStatus + "; unread=" + mail.UnreadCount + "; entries=" + Describe(mail));
                    Log("menu: shortcut badge " + Badge() + "; enabled cameras " + Cameras());
                    if (presenter == null) { Finish("no MailCenterPresenter in the scene"); return; }
                    if (_mode == "perf")
                    {
                        _step = 20;
                        return;
                    }

                    if (_mode == "verify")
                    {
                        _step = 40;
                        return;
                    }

                    if (_mode == "fly")
                    {
                        _step = 50;
                        return;
                    }

                    if (_mode == "spend") { _step = 60; return; }
                    if (_mode == "evverify") { _step = 70; return; }
                    if (_mode == "mailrecover") { _step = 80; return; }
                    if (_mode == "mailrecover2") { _step = 85; return; }

                    if (_mode == "wallet" || _mode == "claim")
                    {
                        _step = 30;
                        return;
                    }

                    presenter.Open();
                    _step = 2;
                    _at = now + 1.5;
                    return;
                case 40: // duplicate + concurrent claims of an already-claimed wallet mail, through the REAL client backend
                {
                    if (services.Wallet != null && services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading) return;
                    _gemsBefore = services.PlayerProfileService.Gems;
                    MailEntry e = mail.Find(_target);
                    Log("before: wallet " + (services.Wallet != null ? services.Wallet.Status + " SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision : "none") +
                        ", profile.Gems " + _gemsBefore + ", device-save Gems " + services.PlayerProfileService.LocalSaveGems + ", target claimed " + (e != null && e.IsClaimed) +
                        ", ledger has tx " + services.PlayerProfileService.HasRewardTransaction("mail:9a323732d63860ae"));
                    var raw = new AlienDefense.Mail.GalacticMailBackend(new AlienDefense.LiveOps.CloudCodeModuleBackend(AlienDefense.Mail.GalacticMailBackend.Endpoint));
                    _rawClaims = new[] { raw.ClaimAsync(_target), raw.ClaimAsync(_target), raw.ClaimAsync(_target) }; // 3 concurrent server claims
                    _serviceClaims = new[] { mail.ClaimAsync(_target), mail.ClaimAsync(_target) }; // 2 concurrent taps through MailService
                    _step = 41;
                    return;
                }
                case 41:
                {
                    foreach (var t in _rawClaims) if (!t.IsCompleted) return;
                    foreach (var t in _serviceClaims) if (!t.IsCompleted) return;
                    var sb = new StringBuilder("3 concurrent raw server claims -> ");
                    foreach (var t in _rawClaims)
                    {
                        if (t.IsFaulted) sb.Append(t.Exception.InnerException is AlienDefense.Mail.MailBackendException mb ? mb.Reason : t.Exception.InnerException.GetType().Name);
                        else sb.Append(t.Result != null && t.Result.hasGrant ? "GRANT(" + t.Result.grant.tx + ")" : "no grant");
                        sb.Append("; ");
                    }

                    sb.Append("| 2 concurrent MailService claims -> ");
                    foreach (var t in _serviceClaims) sb.Append(t.Result.Result).Append(" (granted ").Append(t.Result.GrantedToSave.Count).Append("); ");
                    Log(sb.ToString());
                    _walletRefresh = services.Wallet != null ? services.Wallet.RefreshAsync() : System.Threading.Tasks.Task.CompletedTask;
                    _step = 42;
                    return;
                }
                case 42:
                    if (!_walletRefresh.IsCompleted) return;
                    Log("after: wallet " + services.Wallet.Status + " SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + ", profile.Gems " +
                        services.PlayerProfileService.Gems + " (before " + _gemsBefore + ", delta " + (services.PlayerProfileService.Gems - _gemsBefore) + ")");
                    Shot("verify_menu");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 30: // server wallet (Mail 4.0): wait for the wallet answer, then prove the local paths are closed
                {
                    var wallet = services.Wallet;
                    var profile = services.PlayerProfileService;
                    if (wallet == null) { Finish("no wallet in this environment"); return; }
                    if (wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading) return;
                    Log("wallet: status " + wallet.Status + ", authoritative " + wallet.IsAuthoritative + ", server Gems " + wallet.Gems + " (rev " + wallet.Revision +
                        "), profile.Gems " + profile.Gems + ", device-save Gems " + profile.LocalSaveGems);
                    Log("energy: server-owned " + wallet.IsEnergyAuthoritative + ", shown " + services.PlayEnergy.GetCurrent(DateTime.UtcNow) + "/" + services.PlayEnergy.Max +
                        " (server " + wallet.GetEnergy(DateTime.UtcNow) + "), device-save energy " + profile.StoredPlayEnergy + "; local TrySpendForLevel -> " + services.PlayEnergy.TrySpendForLevel(DateTime.UtcNow) +
                        ", local AddGiftEnergy(30) -> " + services.PlayEnergy.AddGiftEnergy(30, DateTime.UtcNow) + ", shown after " + services.PlayEnergy.GetCurrent(DateTime.UtcNow));
                    if (_mode == "wallet")
                    {
                        int g0 = profile.Gems;
                        profile.AddGems(10);
                        bool spent = profile.TrySpendGems(1);
                        Log("local AddGems(10) -> profile.Gems " + profile.Gems + " (before " + g0 + "); local TrySpendGems(1) -> " + spent +
                            "; refused grants " + wallet.RefusedLocalGrants + ", refused spends " + wallet.RefusedLocalSpends);
                        Shot("wallet_menu");
                        _step = 99;
                        _at = now + 1.0;
                        return;
                    }

                    _gemsBefore = profile.Gems;
                    presenter.Open();
                    _step = 31;
                    _at = now + 1.5;
                    return;
                }
                case 31:
                {
                    MailCardView card = null;
                    foreach (MailCardView c in UnityEngine.Object.FindObjectsByType<MailCardView>(FindObjectsSortMode.None)) if (c.MailId == _target && c.isActiveAndEnabled) card = c;
                    if (card == null) { Finish("target mail " + _target + " not in the inbox"); return; }
                    card.Button.onClick.Invoke();
                    _step = 32;
                    _at = now + 2.0;
                    return;
                }
                case 32:
                {
                    Shot("claim_1_detail");
                    MailCenterView view = UnityEngine.Object.FindFirstObjectByType<MailCenterView>(FindObjectsInactive.Include);
                    Log("before claim: profile.Gems " + services.PlayerProfileService.Gems + ", server Gems " + services.Wallet.Gems);
                    view.ClaimButton.onClick.Invoke();
                    _step = 33;
                    _at = now + 5.0;
                    return;
                }
                case 33:
                {
                    Shot("claim_2_after_claim");
                    MailEntry e = mail.Find(_target);
                    Log("after claim: profile.Gems " + services.PlayerProfileService.Gems + " (before " + _gemsBefore + ", delta " + (services.PlayerProfileService.Gems - _gemsBefore) +
                        "), server Gems " + services.Wallet.Gems + " rev " + services.Wallet.Revision + ", mail claimed " + (e != null && e.IsClaimed) + ", device-save Gems " + services.PlayerProfileService.LocalSaveGems);
                    MailCenterView view = UnityEngine.Object.FindFirstObjectByType<MailCenterView>(FindObjectsInactive.Include);
                    if (view.SummaryDialog != null && view.SummaryDialog.activeInHierarchy) view.SummaryDialog.SetActive(false);
                    view.ClaimButton.onClick.Invoke(); // a second tap
                    _step = 34;
                    _at = now + 3.0;
                    return;
                }
                case 34:
                    Log("after a second claim tap: profile.Gems " + services.PlayerProfileService.Gems + " (must be unchanged)");
                    presenter.Close(); // the confirmed Gems fly into the TopHUD now
                    _step = 35;
                    _at = now + 0.6;
                    return;
                case 35:
                    Shot("claim_3_reward_fly");
                    _step = 36;
                    _at = now + 3.0;
                    return;
                case 36:
                    Shot("claim_4_menu_after");
                    Log("menu after fly: profile.Gems " + services.PlayerProfileService.Gems);
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 20: // Editor timing only (NOT a device measurement): cold open, warm open, server refresh latency
                {
                    long a0 = GC.GetAllocatedBytesForCurrentThread();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    presenter.Open();
                    Canvas.ForceUpdateCanvases();
                    sw.Stop();
                    long a1 = GC.GetAllocatedBytesForCurrentThread();
                    int cards = 0;
                    foreach (MailCardView c in UnityEngine.Object.FindObjectsByType<MailCardView>(FindObjectsSortMode.None)) if (c.isActiveAndEnabled) cards++;
                    Log("perf cold open: " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, managed alloc " + ((a1 - a0) / 1024f).ToString("0.0") + " KB, visible cards " + cards + ", entries " + mail.Entries.Count);
                    presenter.Close();
                    _step = 21;
                    _at = now + 1.0;
                    return;
                }
                case 21:
                {
                    long a0 = GC.GetAllocatedBytesForCurrentThread();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    presenter.Open();
                    Canvas.ForceUpdateCanvases();
                    sw.Stop();
                    long a1 = GC.GetAllocatedBytesForCurrentThread();
                    Log("perf warm open: " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, managed alloc " + ((a1 - a0) / 1024f).ToString("0.0") + " KB");
                    _perfWatch = System.Diagnostics.Stopwatch.StartNew();
                    _perfTask = mail.RefreshOnlineAsync();
                    _step = 22;
                    return;
                }
                case 22:
                    if (_perfTask != null && !_perfTask.IsCompleted) return;
                    Log("perf server refresh (1 inbox call incl. network): " + _perfWatch.Elapsed.TotalMilliseconds.ToString("0") + " ms, status " + mail.SyncStatus);
                    Log("perf idle: MailCenterPresenter.Update ticks once per second only while a detail is open; no per-frame Find / GetComponent");
                    Shot("perf_inbox");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 2:
                    Log("mailbox open: enabled cameras " + Cameras());
                    Shot(_mode + "_1_inbox");
                    _step = _mode == "readdelete" || _mode == "read" ? 3 : 99;
                    _at = now + 1.0;
                    return;
                case 3:
                {
                    MailCardView card = null;
                    foreach (MailCardView c in UnityEngine.Object.FindObjectsByType<MailCardView>(FindObjectsSortMode.None)) if (c.MailId == _target && c.isActiveAndEnabled) card = c;
                    if (card == null) { Finish("target mail " + _target + " not in the inbox list"); return; }
                    Log("before open: unread=" + mail.UnreadCount + " targetRead=" + IsRead(mail, _target));
                    card.Button.onClick.Invoke();
                    _step = 4;
                    _at = now + 3.0; // the read is sent to the server in the background
                    return;
                }
                case 4:
                    Shot(_mode + "_2_detail");
                    Log("after open: unread=" + mail.UnreadCount + " targetRead=" + IsRead(mail, _target));
                    _step = _mode == "read" ? 8 : 5;
                    _at = now + 1.0;
                    return;
                case 5:
                {
                    MailCenterView view = presenter.GetComponent<MailCenterView>() ?? UnityEngine.Object.FindFirstObjectByType<MailCenterView>(FindObjectsInactive.Include);
                    if (view == null || view.DeleteButton == null) { Finish("no delete button"); return; }
                    view.DeleteButton.onClick.Invoke();
                    _step = 6;
                    _at = now + 1.0;
                    return;
                }
                case 6:
                {
                    MailCenterView view = presenter.GetComponent<MailCenterView>() ?? UnityEngine.Object.FindFirstObjectByType<MailCenterView>(FindObjectsInactive.Include);
                    Shot(_mode + "_3_confirm_delete");
                    if (view != null && view.ConfirmDialog != null && view.ConfirmDialog.activeInHierarchy) view.ConfirmOk.onClick.Invoke();
                    _step = 7;
                    _at = now + 4.0;
                    return;
                }
                case 7:
                    Shot(_mode + "_4_after_delete");
                    Log("after delete: target present=" + (mail.Find(_target) != null) + " unread=" + mail.UnreadCount + "; entries=" + Describe(mail));
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 8:
                    presenter.Close();
                    _step = 9;
                    _at = now + 1.5;
                    return;
                case 9:
                    Log("mailbox closed: shortcut badge " + Badge() + "; unread=" + mail.UnreadCount);
                    Shot(_mode + "_3_menu_after_read");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 50: // reward fly VISUAL FIXTURE (SIMULATION): replays an already-confirmed amount; presentation only, grants nothing
                {
                    if (services.Wallet != null && services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading) return;
                    int amount = int.TryParse(_target, out int n) && n > 0 ? n : 3000;
                    _gemsBefore = services.PlayerProfileService.Gems;
                    Log("SIMULATION reward fly: replay of a confirmed Gems x" + amount + " (no claim, no grant). Before: profile.Gems " + _gemsBefore +
                        ", wallet " + (services.Wallet != null ? services.Wallet.Status + " SERVER " + services.Wallet.Gems : "none"));
                    var flags = (System.Reflection.BindingFlags)36; // Instance | NonPublic
                    var list = new System.Collections.Generic.List<MailAttachment> { new MailAttachment(MailAttachmentType.Gems, amount) };
                    typeof(MailCenterPresenter).GetMethod("QueueFly", flags).Invoke(presenter, new object[] { list });
                    typeof(MailCenterPresenter).GetMethod("PlayQueuedFly", flags).Invoke(presenter, null);
                    _step = 51;
                    _at = now + 0.35;
                    return;
                }
                case 51: case 52: case 53: case 54: case 55:
                    Shot("fly_SIMULATION_" + (_step - 50));
                    _step++;
                    _at = now + (_step == 52 ? 0.45 : 0.7);
                    return;
                case 56:
                    Log("after: profile.Gems " + services.PlayerProfileService.Gems + " (before " + _gemsBefore + ", delta " + (services.PlayerProfileService.Gems - _gemsBefore) +
                        " = the fly changed nothing)");
                    _step = 99;
                    _at = now + 0.5;
                    return;
                case 60: // 50 Gems spend (owner-approved, ONE purchase): the approved energy refill through the real client path
                {
                    if (services.Wallet == null || services.Wallet.Status != AlienDefense.Economy.WalletSyncStatus.Ready) return;
                    var presenter60 = UnityEngine.Object.FindFirstObjectByType<AlienDefense.UI.MainMenu.ResourceRefillPresenter>(FindObjectsInactive.Include);
                    _refill = presenter60 != null ? presenter60.Service : null;
                    if (_refill == null) { Finish("STOP: no ResourceRefillPresenter / service in the menu"); return; }
                    DateTime now60 = DateTime.UtcNow;
                    _energyBefore = services.PlayEnergy.GetCurrent(now60);
                    _gemsBefore = services.Wallet.Gems;
                    Log("BEFORE: wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + "; energy " + _energyBefore + "/" + services.PlayEnergy.Max +
                        "; gem refill state " + _refill.GetGemRefillState(now60) + " (trusted server price: SPEND_OPS energy_refill = 50 Gems, 3 per UTC day)");
                    if (!_refill.CanRefillEnergyWithGems(now60)) { Finish("BLOCKED: the refill is not available now (" + _refill.GetGemRefillState(now60) + ") - nothing spent"); return; }
                    // controlled lost answer: the request REALLY reaches the development server, only its answer is discarded
                    _realWallet = new AlienDefense.Economy.GalacticWalletBackend(new AlienDefense.LiveOps.CloudCodeModuleBackend(AlienDefense.Economy.GalacticWalletBackend.Endpoint));
                    _lossy = new LossyWalletBackend(_realWallet) { LoseNextSpendAnswer = true };
                    _testWallet = new AlienDefense.Economy.ServerWalletService(_lossy, services.PlayerProfileService, () => UgsEnvironment.Development);
                    _task = _testWallet.RefreshAsync();
                    _step = 61;
                    return;
                }
                case 61:
                    if (!_task.IsCompleted) return;
                    _refill.UseServerWallet(_testWallet);
                    _spend = _refill.TryRefillEnergyWithGemsServerAsync(DateTime.UtcNow); // = tap "50 Gems -> +30 Energy"
                    _step = 62;
                    return;
                case 62:
                {
                    if (!_spend.IsCompleted) return;
                    Log("1) purchase with the answer LOST: client result " + _spend.Result + " (Offline expected), tx " + _lossy.LastTxId +
                        ", energy now " + services.PlayEnergy.GetCurrent(DateTime.UtcNow) + " (nothing delivered yet), pending kept: " + _testWallet.HasPendingSpend("energy_refill"));
                    _testWallet.Dispose(); // "app closed"
                    _restarted = new AlienDefense.Economy.ServerWalletService(_realWallet, services.PlayerProfileService, () => UgsEnvironment.Development);
                    Log("2) restart: a new wallet service reads the pending transaction from storage: " + _restarted.HasPendingSpend("energy_refill"));
                    _task = _restarted.RefreshAsync();
                    _step = 63;
                    return;
                }
                case 63:
                    if (!_task.IsCompleted) return;
                    _refill.UseServerWallet(_restarted);
                    _spend = _refill.RecoverPendingRefillAsync(); // what opening the Energy panel does after a restart
                    _step = 64;
                    return;
                case 64:
                {
                    if (!_spend.IsCompleted) return;
                    Log("3) recovery from the server ledger (no request re-sent): " + _spend.Result + " (AlreadyApplied expected); energy " + _energyBefore + " -> " +
                        services.PlayEnergy.GetCurrent(DateTime.UtcNow) + "; server " + _restarted.Gems + " rev " + _restarted.Revision);
                    _spend2 = _refill.RecoverPendingRefillAsync();
                    // duplicates of the SAME transaction id straight to the server (lost-answer retries / concurrent taps)
                    _dups = new[] { _realWallet.SpendAsync("energy_refill", _lossy.LastTxId), _realWallet.SpendAsync("energy_refill", _lossy.LastTxId), _realWallet.SpendAsync("energy_refill", _lossy.LastTxId) };
                    _step = 65;
                    return;
                }
                case 65:
                {
                    if (!_spend2.IsCompleted) return;
                    foreach (var t in _dups) if (!t.IsCompleted) return;
                    var sb = new StringBuilder("4) second recovery: " + _spend2.Result + " (Refused = nothing left); 3 concurrent duplicates of " + _lossy.LastTxId + " -> ");
                    foreach (var t in _dups) sb.Append(t.IsFaulted ? t.Exception.InnerException.Message : t.Result.result + " gems " + t.Result.gems).Append("; ");
                    Log(sb.ToString());
                    _refill.UseServerWallet(services.Wallet);
                    _task = services.Wallet.RefreshAsync();
                    _step = 66;
                    return;
                }
                case 66:
                    if (!_task.IsCompleted) return;
                    Log("AFTER: app wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + " (before " + _gemsBefore + ", delta " + (services.Wallet.Gems - _gemsBefore) +
                        "); profile.Gems " + services.PlayerProfileService.Gems + "; energy " + services.PlayEnergy.GetCurrent(DateTime.UtcNow) + "/" + services.PlayEnergy.Max +
                        "; device-save Gems " + services.PlayerProfileService.LocalSaveGems);
                    _restarted.Dispose();
                    Shot("spend_after");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 70: // event result duplicates: the same finished session sent again (3 concurrent) -> nothing new
                {
                    if (services.Wallet == null || services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading) return;
                    _gemsBefore = services.Wallet.Gems;
                    Log("BEFORE: wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + ", coins " + services.PlayerProfileService.MetaCurrency + "; resending session " + _target);
                    var ev = new AlienDefense.LiveOps.CloudCodeModuleBackend("galactic_events");
                    string payload = "{\"sessionId\":\"" + _target + "\",\"outcome\":\"victory\",\"waves\":15,\"kills\":999,\"bosses\":1,\"bossHpPct\":0,\"seconds\":100,\"baseHpPct\":100,\"towersBuilt\":20,\"upgrades\":20,\"objectives\":[\"ct_boss\",\"ct_upgrade6\"]}";
                    _evDups = new[] { ev.CallAsync("finish", payload), ev.CallAsync("finish", payload), ev.CallAsync("finish", payload) };
                    _step = 71;
                    return;
                }
                case 71:
                {
                    foreach (var t in _evDups) if (!t.IsCompleted) return;
                    var sb = new StringBuilder("3 concurrent re-sends of the finished session (with INFLATED numbers) -> ");
                    foreach (var t in _evDups) sb.Append(t.IsFaulted ? t.Exception.InnerException.GetType().Name : t.Result.status + "/" + t.Result.reason).Append("; ");
                    Log(sb.ToString());
                    _task = services.Wallet.RefreshAsync();
                    _step = 72;
                    return;
                }
                case 72:
                    if (!_task.IsCompleted) return;
                    Log("AFTER: wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + " (delta " + (services.Wallet.Gems - _gemsBefore) + "); TopHUD/profile.Gems " +
                        services.PlayerProfileService.Gems + "; device-save Gems " + services.PlayerProfileService.LocalSaveGems);
                    Shot("evverify_menu");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 80: // mail lost response, part 1: the server COMMITS the claim, the client never sees the answer, then the app closes
                {
                    if (services.Wallet == null || services.Wallet.Status != AlienDefense.Economy.WalletSyncStatus.Ready) return;
                    _gemsBefore = services.Wallet.Gems;
                    MailEntry e80 = mail.Find(_target);
                    Log("BEFORE: wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + "; mail " + _target + " found " + (e80 != null) +
                        ", claimed " + (e80 != null && e80.IsClaimed));
                    var raw80 = new AlienDefense.Mail.GalacticMailBackend(new AlienDefense.LiveOps.CloudCodeModuleBackend(AlienDefense.Mail.GalacticMailBackend.Endpoint));
                    _rawClaims = new[] { raw80.ClaimAsync(_target) };
                    _step = 81;
                    return;
                }
                case 81:
                    if (!_rawClaims[0].IsCompleted) return;
                    Log("1) claim sent through the real backend: " + (_rawClaims[0].IsFaulted ? "FAULT " + _rawClaims[0].Exception.InnerException.Message
                        : "server answered (grant " + (_rawClaims[0].Result != null && _rawClaims[0].Result.hasGrant ? _rawClaims[0].Result.grant.tx : "none") + ")") +
                        " -> answer DISCARDED (lost response): nothing applied, nothing acknowledged; the app now closes (restart)");
                    _step = 99;
                    _at = now + 0.5;
                    return;
                case 85: // part 2 (new Play session = restart): the inbox sync finds the pending grant and settles it once
                {
                    if (services.Wallet == null || services.Wallet.Status != AlienDefense.Economy.WalletSyncStatus.Ready) return;
                    MailEntry e85 = mail.Find(_target);
                    Log("2) after restart: mail claimed " + (e85 != null && e85.IsClaimed) + "; wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision +
                        "; profile.Gems " + services.PlayerProfileService.Gems + "; device-save Gems " + services.PlayerProfileService.LocalSaveGems);
                    _gemsBefore = services.Wallet.Gems;
                    _serviceClaims = new[] { mail.ClaimAsync(_target), mail.ClaimAsync(_target), mail.ClaimAsync(_target) };
                    _step = 86;
                    return;
                }
                case 86:
                {
                    foreach (var t in _serviceClaims) if (!t.IsCompleted) return;
                    var sb = new StringBuilder("3) 3 concurrent retries of the same entitlement -> ");
                    foreach (var t in _serviceClaims) sb.Append(t.Result.Result).Append(" (granted ").Append(t.Result.GrantedToSave.Count).Append("); ");
                    Log(sb.ToString());
                    _task = services.Wallet.RefreshAsync();
                    _step = 87;
                    return;
                }
                case 87:
                    if (!_task.IsCompleted) return;
                    Log("AFTER: wallet SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + " (delta since restart " + (services.Wallet.Gems - _gemsBefore) + ")");
                    Shot("mailrecover_after");
                    _step = 99;
                    _at = now + 1.0;
                    return;
                case 99:
                    Finish("environment=" + auth.EnvironmentName + " player=..." + Tail(auth.PlayerId));
                    return;
            }
        }

        /// <summary>A fresh QA account shows first-run popups ("GOT IT") over the menu: close them before the screenshots.</summary>
        private static void DismissOnboarding()
        {
            foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var label = b.GetComponentInChildren<TMPro.TMP_Text>();
                if (b.isActiveAndEnabled && label != null && label.text.Trim().ToUpperInvariant() == "GOT IT")
                {
                    b.onClick.Invoke();
                    Log("closed first-run popup");
                }
            }
        }

        private static string Badge()
        {
            var shortcut = UnityEngine.Object.FindFirstObjectByType<MailShortcutView>(FindObjectsInactive.Include);
            if (shortcut == null) return "(no shortcut)";
            var badge = shortcut.GetComponentInChildren<AlienDefense.UI.MainMenu.NotificationBadgeView>(true);
            if (badge == null) return "(no badge)";
            var label = badge.GetComponentInChildren<TMPro.TMP_Text>(true);
            return badge.gameObject.activeInHierarchy ? "shown '" + (label != null ? label.text : "?") + "'" : "hidden";
        }

        private static string Cameras()
        {
            var sb = new StringBuilder();
            foreach (Camera c in Camera.allCameras) sb.Append(c.name).Append(c.targetTexture != null ? "(RT) " : " ");
            return Camera.allCamerasCount + (Camera.allCamerasCount > 0 ? " [" + sb.ToString().Trim() + "]" : "");
        }

        private static bool IsRead(MailService mail, string id)
        {
            MailEntry e = mail.Find(id);
            return e != null && e.IsRead;
        }

        private static string Describe(MailService mail)
        {
            var sb = new StringBuilder();
            foreach (MailEntry e in mail.Entries) sb.Append(e.Id).Append('(').Append(e.Message.Origin).Append(e.IsRead ? ",read" : ",unread").Append(") ");
            return sb.ToString();
        }

        private static string Tail(string s) => string.IsNullOrEmpty(s) ? "?" : s.Substring(Math.Max(0, s.Length - 6));
    }
}

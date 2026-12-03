using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Online.Accounts;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;
using NUnit.Framework;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>GALACTIC IDENTITY 10 cloud-progress prototype (client side) against a fake server with the same
    /// revision / conflict rules as cloud_progress.js. Progression only - economy is never synced.</summary>
    public sealed class CloudProgressTests
    {
        private string _dir;
        private SynchronizationContext _previous;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ad_cloud_" + Guid.NewGuid().ToString("N"));
            _previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(_previous);
            try { Directory.Delete(_dir, true); } catch (Exception) { /* temp */ }
        }

        /// <summary>One server shared by "devices" (same Player ID).</summary>
        private sealed class FakeServer : ICloudProgressBackend
        {
            public int Revision;
            public string Payload;
            public int SchemaVersion = 1;
            public int Puts;
            public Action BeforeNextPut;
            public Action AfterGet;

            public Task<CloudProgressAnswer> GetAsync()
            {
                CloudProgressAnswer a = Answer("ok");
                AfterGet?.Invoke();
                AfterGet = null;
                return Task.FromResult(a);
            }

            public Task<CloudProgressAnswer> PutAsync(int expectedRevision, int schemaVersion, string payloadJson)
            {
                Action before = BeforeNextPut;
                BeforeNextPut = null;
                before?.Invoke();
                Puts++;
                if (expectedRevision != Revision) return Task.FromResult(Answer("conflict"));
                StringAssert.DoesNotContain("MetaCurrency", payloadJson, "economy is never uploaded");
                StringAssert.DoesNotContain("Gems", payloadJson);
                Revision++;
                Payload = payloadJson;
                return Task.FromResult(Answer("ok"));
            }

            private CloudProgressAnswer Answer(string status) => new CloudProgressAnswer
            {
                status = status, exists = Payload != null, revision = Revision, schemaVersion = SchemaVersion, payloadJson = Payload ?? string.Empty,
            };
        }

        private sealed class Auth : IPlayerAuthenticationService
        {
            public string PlayerId { get; set; } = "player-A";
            public PlayerAuthState State => PlayerAuthState.AuthenticatedLinked;
            public bool IsAuthorized => PlayerId != null;
            public string EnvironmentName => "development";
            public bool HasCachedSession => true;
            public bool IsAnonymous => false;
            public bool IsBusy => false;
            public AuthError LastError => AuthError.None;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged { add { } remove { } }
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => true;
            public bool IsLinkedTo(string providerKey) => true;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.AlreadyLinkedToThisPlayer);
        }

        private PlayerProfileService Device(string name, string owner = "player-A")
        {
            var d = new PlayerProfileSaveData { SaveVersion = SaveConstants.CurrentSaveVersion, ProfileId = name, DisplayName = "UFO_Pilot_" + name, MetaCurrency = 100 };
            SaveValidator.ValidateAndRepair(d);
            d.Account.OwnerPlayerId = owner;
            return new PlayerProfileService(new SaveService(new SaveFileRepository(Path.Combine(_dir, name))), d);
        }

        private static void Win(PlayerProfileService p, string level, int stars)
        {
            p.SetLevelCompleted(new LevelCompletedResult(level, stars, 100, 100));
            p.SetHighestUnlockedLevel(level);
        }

        private static CloudProgressService Sync(Auth auth, PlayerProfileService p, FakeServer server, Func<int> epoch = null) =>
            new CloudProgressService(auth, p, epoch ?? (() => 0), server, true);

        [Test]
        public void FirstSync_UploadsProgression_SecondDeviceRestoresIt_EconomyStaysLocal()
        {
            var server = new FakeServer();
            var auth = new Auth();
            PlayerProfileService phoneA = Device("A");
            Win(phoneA, "level_01", 3);
            Win(phoneA, "level_02", 2);
            phoneA.AddMetaCurrency(5000);
            Assert.AreEqual(CloudSyncOutcome.Uploaded, Sync(auth, phoneA, server).SyncAsync().Result);
            Assert.AreEqual(1, server.Revision);

            PlayerProfileService phoneB = Device("B"); // new phone, same Commander
            Assert.AreEqual(CloudSyncOutcome.Restored, Sync(auth, phoneB, server).SyncAsync().Result);
            Assert.IsTrue(phoneB.GetLevelProgress("level_02").IsCompleted);
            Assert.AreEqual(3, phoneB.GetLevelProgress("level_01").BestStars);
            Assert.AreEqual("level_02", phoneB.HighestUnlockedLevelId);
            Assert.AreEqual(100, phoneB.MetaCurrency, "coins are NOT synced (no server authority yet)");
            Assert.AreEqual(1, phoneB.CloudRevision);
        }

        [Test]
        public void TwoDevices_ProgressIsMergedMonotonically_NothingLost()
        {
            var server = new FakeServer();
            var auth = new Auth();
            PlayerProfileService a = Device("A");
            PlayerProfileService b = Device("B");
            Win(a, "level_01", 3);
            Sync(auth, a, server).SyncAsync().Wait();
            Win(b, "level_03", 1); // offline progress on the other phone
            Assert.AreEqual(CloudSyncOutcome.Merged, Sync(auth, b, server).SyncAsync().Result);
            Assert.IsTrue(b.GetLevelProgress("level_01").IsCompleted, "A's level arrived");
            Assert.IsTrue(b.GetLevelProgress("level_03").IsCompleted, "B's own level kept");
            Assert.AreEqual(CloudSyncOutcome.Restored, Sync(auth, a, server).SyncAsync().Result);
            Assert.IsTrue(a.GetLevelProgress("level_03").IsCompleted);
            Assert.AreEqual(CloudSyncOutcome.InSync, Sync(auth, a, server).SyncAsync().Result, "idempotent");
        }

        [Test]
        public void WriteConflict_IsMergedAndRetriedOnce_NeverOverwritten()
        {
            var server = new FakeServer();
            var auth = new Auth();
            PlayerProfileService a = Device("A");
            Win(a, "level_01", 1);
            server.BeforeNextPut = () =>
            {
                // another device writes between our read and our write
                server.Revision = 5;
                server.Payload = JsonUtility.ToJson(new CloudProgressPayload { HighestUnlockedLevelId = "level_04", PlayerExperience = 900,
                    Levels = { new CloudLevelProgress { LevelId = "level_04", IsCompleted = true, BestStars = 2, CompletionCount = 1, BestRemainingHpPercent = 80 } } });
            };
            Assert.AreEqual(CloudSyncOutcome.Merged, Sync(auth, a, server).SyncAsync().Result);
            Assert.AreEqual(6, server.Revision);
            StringAssert.Contains("level_04", server.Payload, "the other device's progress survived");
            StringAssert.Contains("level_01", server.Payload);
        }

        [Test]
        public void AccountSwitchDuringSync_DropsTheAnswer()
        {
            var server = new FakeServer { Revision = 2, Payload = JsonUtility.ToJson(new CloudProgressPayload { PlayerExperience = 777 }) };
            var auth = new Auth();
            PlayerProfileService a = Device("A");
            int epoch = 0;
            server.AfterGet = () => { epoch++; auth.PlayerId = "player-B"; };
            Assert.AreEqual(CloudSyncOutcome.AccountChanged, Sync(auth, a, server, () => epoch).SyncAsync().Result);
            Assert.AreEqual(0, a.ExportCloudProgress().PlayerExperience, "A's answer never lands after the switch");
        }

        [Test]
        public void SaveOfAnotherOwner_IsNeverSynced()
        {
            var server = new FakeServer();
            var auth = new Auth { PlayerId = "player-A" };
            PlayerProfileService foreign = Device("X", owner: "player-X");
            Assert.AreEqual(CloudSyncOutcome.Skipped, Sync(auth, foreign, server).SyncAsync().Result);
            Assert.AreEqual(0, server.Puts);
        }

        [Test]
        public void NewerCloudSchema_IsNotApplied()
        {
            var server = new FakeServer { Revision = 3, SchemaVersion = 9, Payload = JsonUtility.ToJson(new CloudProgressPayload { PlayerExperience = 1 }) };
            PlayerProfileService a = Device("A");
            Assert.AreEqual(CloudSyncOutcome.FutureSchema, Sync(new Auth(), a, server).SyncAsync().Result);
            Assert.AreEqual(0, server.Puts);
        }

        [Test]
        public void Disabled_WhenTheGateIsOff()
        {
            var server = new FakeServer();
            Assert.AreEqual(CloudSyncOutcome.Disabled, new CloudProgressService(new Auth(), Device("A"), () => 0, server, false).SyncAsync().Result);
            Assert.AreEqual(0, server.Puts);
        }

        [Test]
        public void Merge_NeverLowersProgress()
        {
            PlayerProfileService a = Device("A");
            Win(a, "level_05", 3);
            bool changed = a.MergeCloudProgress(new CloudProgressPayload { HighestUnlockedLevelId = "level_02",
                Levels = { new CloudLevelProgress { LevelId = "level_05", IsCompleted = false, BestStars = 1 } } });
            Assert.IsFalse(changed);
            Assert.AreEqual(3, a.GetLevelProgress("level_05").BestStars);
            Assert.AreEqual("level_05", a.HighestUnlockedLevelId);
        }
    }
}

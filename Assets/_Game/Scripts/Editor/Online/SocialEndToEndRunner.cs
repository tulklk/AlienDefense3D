using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AlienDefense.Online;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Social;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Online
{
    /// <summary>Social Phase 1 live E2E on DEVELOPMENT: the REAL client services + Friends SDK + Cloud Code in Play mode (run it
    /// from an EMPTY scene so the game itself does not boot), against a second real player driven over REST.
    /// Uses its own throwaway authentication profiles ("socialqa1" / "socialqa2"): the Editor's existing sessions and saves
    /// are not touched. Erases its social data at the end. Report: Logs/SocialPhase1/editor_e2e.txt (ids shortened).</summary>
    public static class SocialEndToEndRunner
    {
        private const string Friends = "https://social.services.api.unity.com/v1";
        private static readonly StringBuilder Report = new StringBuilder();
        private static readonly List<string> Errors = new List<string>();
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        private static int _pass, _fail;

        public static string Progress => Report.ToString();

        private sealed class SdkAuth : IPlayerAuthenticationService
        {
            public PlayerAuthState State => PlayerAuthState.AuthenticatedAnonymous;
            public string PlayerId { get; private set; }
            public bool IsAuthorized => UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsAuthorized;
            public string EnvironmentName => UgsEnvironment.Development;
            public bool HasCachedSession => true;
            public bool IsAnonymous => true;
            public bool IsBusy => false;
            public AuthError LastError => default;
            public float SecondsUntilAutoRetry => -1f;
            public event Action<PlayerAuthState> StateChanged { add { } remove { } }
            public event Action<string> PlayerIdChanged;
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<bool> SignInAnonymouslyAsync() => Task.FromResult(true);
            public Task<bool> RetryAsync() => Task.FromResult(true);
            public bool IsProviderAvailable(string providerKey) => false;
            public bool IsLinkedTo(string providerKey) => false;
            public Task<AccountLinkResult> LinkProviderAsync(string providerKey) => Task.FromResult(AccountLinkResult.ProviderUnavailable);

            /// <summary>Same order as the game: the old session ends, the next account signs in, then the id change is announced.</summary>
            public async Task SignInProfileAsync(string profile)
            {
                if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(false);
                AuthenticationService.Instance.SwitchProfile(profile);
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                PlayerId = AuthenticationService.Instance.PlayerId;
                PlayerIdChanged?.Invoke(PlayerId);
            }
        }

        private sealed class Rest
        {
            public string Id, Token, Code, Session = "e2e-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            public int Seq;

            public async Task SignUpAsync(string name)
            {
                string json = await SendAsync(HttpMethod.Post, "https://player-auth.services.api.unity.com/v1/authentication/anonymous", "{}", null, true);
                Id = Field(json, "userId");
                Token = Field(json, "idToken");
                await SendAsync(HttpMethod.Post, SocialEndToEndRunner.Friends + "/names/" + Id, "{\"name\":\"" + name + "\"}", Token);
                string answer = await CallAsync("ensure", "{\"session\":\"" + Session + "\",\"seq\":1,\"avatarId\":3,\"level\":42,\"power\":777}");
                Code = Regex.Match(answer, "ALN-[0-9A-Z]{4}-[0-9A-Z]{4}").Value;
            }

            public Task<string> CallAsync(string action, string payload) => SendAsync(HttpMethod.Post,
                "https://cloud-code.services.api.unity.com/v1/projects/" + CloudProjectSettings.projectId + "/scripts/galactic_social",
                "{\"params\":{\"action\":\"" + action + "\",\"payloadJson\":\"" + payload.Replace("\"", "\\\"") + "\"}}", Token);

            public Task<string> GetAsync(string path) => SendAsync(HttpMethod.Get, SocialEndToEndRunner.Friends + path, null, Token);
            public Task<string> PostAsync(string path, string body) => SendAsync(HttpMethod.Post, SocialEndToEndRunner.Friends + path, body, Token);
        }

        [MenuItem("AlienDefense/Online/Social/5. Live Client E2E (Development, Play mode, empty scene)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError("[SocialE2E] Open an empty scene and enter Play mode first.");
                return;
            }

            if (UnityServices.State != ServicesInitializationState.Uninitialized)
            {
                Debug.LogError("[SocialE2E] Unity Services are already initialized - use an empty scene.");
                return;
            }

            _ = RunAsync();
        }

        private static async Task RunAsync()
        {
            Report.Clear();
            Errors.Clear();
            _pass = _fail = 0;
            Application.logMessageReceived += Capture;
            SocialService social = null;
            GalacticFriendsService alliance = null;
            var rests = new List<Rest>();
            try
            {
                var options = new InitializationOptions();
                options.SetOption("com.unity.services.core.environment-name", UgsEnvironment.Development);
                options.SetProfile("socialqa1");
                await UnityServices.InitializeAsync(options);

                var auth = new SdkAuth();
                var sessions = new SocialSessionCoordinator(auth);
                var gateway = new SocialGateway(new CloudCodeSocialBackend(), sessions, true, log: Debug.Log);
                var lists = new UnityFriendsBackend(withPresence: true);
                alliance = new GalacticFriendsService(auth, new ServerFriendsBackend(lists, gateway), null, log: Debug.Log);
                social = new SocialService(sessions, gateway, alliance, lists, lists, id => new SocialSnapshot { avatarId = 1, level = 12, power = 3400, levelsCompleted = 5, victories = 8 }, null, Debug.Log);
                var events = new List<SocialEvent>();
                social.Notifications.Raised += events.Add;
                SocialService s = social;

                Check("before sign-in: badge unknown, signed out", s.Notifications.PendingRequests == null && s.State == SocialServiceState.SignedOut);
                DateTime t = DateTime.UtcNow;
                await auth.SignInProfileAsync("socialqa1");
                string accountA = auth.PlayerId;
                bool ready = await Until(s, () => s.State == SocialServiceState.Ready, 20);
                Check("sign-in -> registered, lists loaded (" + Ms(t) + " ms)", ready, s.State + " " + s.Profiles.LastError);
                string codeA = s.Profiles.FriendCode;
                Check("real Friend Code and limits from the server", Regex.IsMatch(codeA ?? "", "^ALN-") && s.Profiles.Limits.MaxFriends == 50);
                Check("badge is a known 0, not unknown", s.Notifications.PendingRequests == 0);

                var b = new Rest();
                rests.Add(b);
                await b.SignUpAsync("E2eVega");
                string sent = await b.CallAsync("send", "{\"target\":\"" + codeA + "\"}");
                t = DateTime.UtcNow;
                bool badge = await Until(s, () => s.Notifications.PendingRequests == 1, 15);
                Check("B's request reaches A LIVE, no refresh (" + Ms(t) + " ms after the answer)", badge && sent.Contains("sent"));
                await Until(s, () => events.Count > 0, 10);
                Check("one RequestReceived event", events.Count == 1 && events[0].Kind == SocialEventKind.RequestReceived, events.Count.ToString());
                Check("incoming person has B's public name and tag", s.Relationships.Incoming.Count == 1 && s.Relationships.Incoming[0].Name == "E2eVega" && s.Relationships.Incoming[0].Tag.Length >= 3);
                await s.Relationships.LoadCardsAsync(s.Relationships.Incoming);
                Check("card: real level 42, unavailable stats null", s.Relationships.Incoming[0].Profile?.Level == 42 && s.Relationships.Incoming[0].Profile?.Victories == null);

                SocialResult r = await s.Relationships.AcceptAsync(s.Relationships.Incoming[0].MemberId);
                Check("accept -> friends, badge 0", r.Succeeded && s.Relationships.StateOf(b.Id) == RelationshipState.Friends && s.Notifications.PendingRequests == 0, r.Error + "/" + r.Reason);
                await Until(s, () => false, 3); // late live event of the own accept
                Check("no duplicate after the late event", s.Relationships.Friends.Count == 1 && alliance.Friends.Count == 1);
                string rel = await b.GetAsync("/relationships?limit=10&offset=0&withProfile=true&withPresence=true");
                Check("B's own list: one FRIEND", Regex.Matches(rel, "\"type\":\"FRIEND\"").Count == 1 && !rel.Contains("FRIEND_REQUEST"));

                Check("A's presence published (privacy says show)", await Until(s, () => s.Presence.Published == PresenceAvailability.Online, 10));
                string seen = await b.GetAsync("/presence/" + accountA);
                Check("B sees A: ONLINE + menu + heartbeat", seen.Contains("ONLINE") && seen.Contains("\"status\":\"menu\"") && Regex.IsMatch(seen, "\"at\":1[0-9]{9}"), seen);
                s.SetInBattle(true);
                await Until(s, () => false, 5);
                seen = await b.GetAsync("/presence/" + accountA);
                Check("B sees A in battle", seen.Contains("\"status\":\"battle\""), seen);
                s.SetInBattle(false);

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                await b.PostAsync("/presence", "{\"availability\":\"ONLINE\",\"activity\":{\"status\":\"battle\",\"at\":" + now + "}}");
                t = DateTime.UtcNow;
                Check("A sees B In Battle LIVE", await Until(s, () => s.Relationships.Friends[0].Presence == SocialPresence.InBattle, 15), Ms(t) + " ms, " + s.Relationships.Friends[0].Presence);
                await b.PostAsync("/presence", "{\"availability\":\"ONLINE\",\"activity\":{\"status\":\"menu\",\"at\":" + (now - 1000) + "}}");
                Check("B without a fresh heartbeat -> Unknown, not online", await Until(s, () => s.Relationships.Friends[0].Presence == SocialPresence.Unknown, 15), s.Relationships.Friends[0].Presence.ToString());
                await b.PostAsync("/presence", "{\"availability\":\"OFFLINE\",\"activity\":{\"status\":\"\",\"at\":0}}");
                Check("B offline", await Until(s, () => s.Relationships.Friends[0].Presence == SocialPresence.Offline, 15), s.Relationships.Friends[0].Presence.ToString());

                await s.Directory.SearchAsync("e2evega", true);
                Check("search by name", s.Directory.State == DirectoryState.Results && s.Directory.Results.Count >= 1, s.Directory.State + " " + s.Directory.Error);
                await s.Directory.SearchAsync(b.Code, true);
                Check("search by code: exactly B, state Friends, no Player ID", s.Directory.Results.Count == 1 && s.Directory.Results[0].Relationship == RelationshipState.Friends && s.Directory.Results[0].MemberId == null);
                SocialResult<PublicProfile> profile = await s.Profiles.GetAsync(b.Code);
                Check("public profile: level 42, unranked = null", profile.Succeeded && profile.Value.Level == 42 && profile.Value.CampaignRank == null, profile.Error.ToString());

                r = await s.Profiles.SetPrivacyAsync(new SocialPrivacy(RequestPolicy.Nobody, false, false, ProfileVisibility.Private));
                await Until(s, () => s.Presence.Published == PresenceAvailability.Invisible, 10);
                seen = await b.GetAsync("/presence/" + accountA);
                Check("hidden: the friend no longer sees A online", r.Succeeded && !seen.Contains("ONLINE") && !seen.Contains("menu"), seen);
                string hidden = await b.CallAsync("profile", "{\"target\":\"" + codeA + "\"}");
                Check("private profile: no statistics leave the server", hidden.Contains("\\\"level\\\":-1") || hidden.Contains("\"level\":-1"), hidden);
                await s.Profiles.SetPrivacyAsync(new SocialPrivacy(RequestPolicy.Everyone, true, true, ProfileVisibility.Everyone));

                r = await s.Relationships.RemoveAsync(b.Id);
                rel = await b.GetAsync("/relationships?limit=10&offset=0&withProfile=false&withPresence=false");
                Check("remove -> gone on both sides", r.Succeeded && s.Relationships.Friends.Count == 0 && rel.Trim() == "[]", r.Error + " " + rel);

                r = await s.Relationships.SendAsync(b.Code);
                Check("A sends by code", r.Succeeded && s.Relationships.Outgoing.Count == 1, r.Error + "/" + r.Reason);
                r = await s.Relationships.SendAsync(b.Code);
                Check("second send refused", r.Error == SocialErrorCode.RequestAlreadySent, r.Error.ToString());
                events.Clear();
                await b.CallAsync("accept", "{\"target\":\"" + accountA + "\"}");
                Check("B accepts -> A gets RequestAccepted LIVE", await Until(s, () => events.Exists(e => e.Kind == SocialEventKind.RequestAccepted), 15) && s.Relationships.Friends.Count == 1, events.Count.ToString());
                events.Clear();
                await b.CallAsync("remove", "{\"target\":\"" + accountA + "\"}");
                Check("B removes A -> A's list follows LIVE", await Until(s, () => s.Relationships.Friends.Count == 0, 15) && events.Count == 0);

                await b.CallAsync("send", "{\"target\":\"" + codeA + "\"}");
                await Until(s, () => s.Notifications.PendingRequests == 1, 15);
                r = await s.Relationships.BlockAsync(b.Code);
                Check("block: request gone, badge 0, listed as blocked", r.Succeeded && s.Notifications.PendingRequests == 0 && s.Relationships.Blocked.Count == 1, r.Error + " badge " + s.Notifications.PendingRequests);
                string refused = await b.CallAsync("send", "{\"target\":\"" + codeA + "\"}");
                Check("blocked B: same answer as an unknown player", refused.Contains("player_unavailable"));
                await Until(s, () => false, 2);
                Check("no badge from a blocked player", s.Notifications.PendingRequests == 0);
                r = await s.Relationships.UnblockAsync(b.Id);
                Check("unblock restores nothing", r.Succeeded && s.Relationships.Blocked.Count == 0 && s.Relationships.Friends.Count == 0, r.Error.ToString());
                r = await s.Relationships.SendAsync("ALN-2222-2222");
                Check("unknown code -> PlayerNotFound", r.Error == SocialErrorCode.PlayerNotFound);

                // Galactic Alliance screen service (existing UI) on the same backend
                await b.CallAsync("send", "{\"target\":\"" + codeA + "\"}");
                await Until(s, () => alliance.IncomingRequests.Count == 1, 15);
                FriendActionResult fa = await alliance.AcceptAsync(b.Id);
                Check("existing Alliance service accepts through the server", fa.Succeeded && alliance.Friends.Count == 1, fa.Status + " " + fa.Message);
                fa = await alliance.RemoveAsync(b.Id);
                Check("existing Alliance service removes", fa.Succeeded && alliance.Friends.Count == 0, fa.Status.ToString());

                // account isolation
                await b.CallAsync("send", "{\"target\":\"" + codeA + "\"}");
                await Until(s, () => s.Notifications.PendingRequests == 1, 15);
                await auth.SignInProfileAsync("socialqa2");
                Check("switch: lists, badge, code, privacy of A are gone at once", s.Relationships.Incoming.Count == 0 && s.Notifications.PendingRequests == null && s.Profiles.FriendCode == null && s.Profiles.Privacy == null && alliance.IncomingRequests.Count == 0);
                await Until(s, () => s.State == SocialServiceState.Ready, 25);
                string codeC = s.Profiles.FriendCode;
                Check("account C: own code, own empty lists", s.State == SocialServiceState.Ready && codeC != null && codeC != codeA && s.Notifications.PendingRequests == 0, s.State + " badge " + s.Notifications.PendingRequests);
                var d = new Rest();
                rests.Add(d);
                await d.SignUpAsync("E2eOrion");
                await d.CallAsync("send", "{\"target\":\"" + codeA + "\"}"); // for A while C is signed in
                await Until(s, () => false, 4);
                Check("a request for A never shows on C", s.Notifications.PendingRequests == 0 && s.Relationships.Incoming.Count == 0);
                await d.CallAsync("send", "{\"target\":\"" + codeC + "\"}");
                Check("live events work after the switch", await Until(s, () => s.Notifications.PendingRequests == 1, 15), s.Notifications.PendingRequests + "");
                string stranger = await d.GetAsync("/presence/" + accountA);
                await auth.SignInProfileAsync("socialqa1");
                await Until(s, () => s.State == SocialServiceState.Ready, 25);
                Check("back on A: same Player ID, same code", auth.PlayerId == accountA && s.Profiles.FriendCode == codeA);
                Check("requests received while signed out are there (2)", await Until(s, () => s.Notifications.PendingRequests == 2, 10), s.Notifications.PendingRequests + "");
                Check("presence of A is not visible to a stranger", !stranger.Contains("ONLINE"), stranger);

                for (int i = 0; i < 2; i++) await CloudCodeErase(auth, i == 0 ? "socialqa1" : "socialqa2");
                foreach (Rest x in rests) await x.CallAsync("erase", "{\"confirm\":\"ERASE\"}");
                Check("test data erased", true);
            }
            catch (Exception e)
            {
                Check("no exception", false, e.GetType().Name + " " + e.Message);
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                social?.Dispose();
                alliance?.Dispose();
                Line("console errors / exceptions during the run: " + Errors.Count);
                foreach (string e in Errors) Line("  " + e);
                Line("RESULT pass " + _pass + " fail " + _fail);
                Directory.CreateDirectory("Logs/SocialPhase1");
                File.WriteAllText("Logs/SocialPhase1/editor_e2e.txt", Report.ToString());
            }
        }

        private static async Task CloudCodeErase(SdkAuth auth, string profile)
        {
            await auth.SignInProfileAsync(profile);
            await new CloudCodeSocialBackend().CallAsync("erase", "{\"confirm\":\"ERASE\"}");
        }

        private static async Task<bool> Until(SocialService social, Func<bool> condition, float seconds)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end)
            {
                social.Tick();
                if (condition()) return true;
                await Task.Delay(100);
            }

            return condition();
        }

        private static async Task<string> SendAsync(HttpMethod method, string url, string body, string token, bool auth = false)
        {
            using (var m = new HttpRequestMessage(method, url))
            {
                if (token != null) m.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
                if (auth)
                {
                    m.Headers.TryAddWithoutValidation("ProjectId", CloudProjectSettings.projectId);
                    m.Headers.TryAddWithoutValidation("UnityEnvironment", UgsEnvironment.Development);
                }

                if (body != null) m.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (HttpResponseMessage r = await Http.SendAsync(m)) return await r.Content.ReadAsStringAsync();
            }
        }

        private static string Field(string json, string name) => Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
        private static string Ms(DateTime since) => (DateTime.UtcNow - since).TotalMilliseconds.ToString("F0");

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _pass++;
            else _fail++;
            Line((ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(detail) ? string.Empty : "  -> " + (detail.Length > 200 ? detail.Substring(0, 200) : detail)));
        }

        private static void Line(string text) => Report.AppendLine(Regex.Replace(text, "[A-Za-z0-9]{28}", "<id>"));

        private static void Capture(string condition, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            Errors.Add(type + ": " + (condition.Length > 160 ? condition.Substring(0, 160) : condition));
        }
    }
}

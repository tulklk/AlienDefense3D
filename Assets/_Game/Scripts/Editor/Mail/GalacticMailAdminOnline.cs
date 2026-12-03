using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Mail;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>"Online Admin" tab of the Galactic Mail Center window. A thin client of the LOCAL admin server
    /// (Backend/UGS/MailAdmin/server.js) - the same trusted operations the Web Admin Portal uses. It signs in with an admin
    /// account (role decided by the server), keeps the session token in memory only and never sees UGS credentials.</summary>
    [Serializable]
    internal sealed class GalacticMailAdminOnline
    {
        [Serializable] private sealed class LoginRequest { public string user; public string password; }
        [Serializable] private sealed class LoginAnswer { public string token; public string name; public string role; public string environment; public string error; }
        [Serializable] private sealed class Att { public int t; public string id; public int n; }

        [Serializable]
        private sealed class Draft
        {
            public int cat;
            public string sender = "Galactic Command";
            public string subject;
            public string preview;
            public string body;
            public long deliverAt;
            public long expiresAt;
            public string srcType = "admin";
            public string srcId;
            public string reason;
            public string ticketId;
            public string sourceRef;
            public List<Att> att = new List<Att>();
        }

        [Serializable]
        private sealed class SendRequest
        {
            public string kind;
            public string requestId;
            public List<string> recipients = new List<string>();
            public Draft draft;
            public string confirm;
        }

        [Serializable] private sealed class LookupRequest { public string playerId; public string handle; }
        [Serializable] private sealed class ValidateRequest { public Draft draft; public string kind; public List<string> recipients = new List<string>(); }

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        private static readonly string[] Tabs = { "Overview", "Player Lookup", "Compose", "Sent / Status", "Claims", "Audit", "Connection" };

        private string _url = "http://127.0.0.1:8787";
        private string _user = "";
        [NonSerialized] private string _password = "";
        [NonSerialized] private string _token;
        private string _who = "";
        private string _environment = "";
        private int _tab;
        private string _output = "";
        private bool _busy;
        private Vector2 _scroll;

        // compose state
        private int _kind;
        private string _recipients = "";
        private int _category = (int)MailCategory.Compensation;
        private string _sender = "Galactic Command";
        private string _subject = "";
        private string _preview = "";
        private string _body = "";
        private string _deliver = "";
        private string _expires = "";
        private string _note = "";
        private string _reason = "";
        private string _ticket = "";
        private readonly List<Att> _att = new List<Att>();
        private int _attType = 1;
        private string _attItem = "";
        private int _attAmount = 1;
        private string _confirm = "";
        private string _requestId = "";
        private string _lookup = "";
        private string _statusRequest = "";
        private string _claimsPlayer = "";
        private string _smokePlayer = "";

        public void Draw(Action repaint)
        {
            EditorGUILayout.HelpBox("Online Admin talks to the LOCAL admin server (node Backend/UGS/MailAdmin/server.js). Its mode (LOCAL mock or DEVELOPMENT) is set on the admin machine; PRODUCTION is refused by the server. No credential is stored in Unity.", MessageType.Info);
            if (string.IsNullOrEmpty(_token))
            {
                _url = EditorGUILayout.TextField("Admin server", _url);
                _user = EditorGUILayout.TextField("User", _user);
                _password = EditorGUILayout.PasswordField("Password", _password);
                using (new EditorGUI.DisabledScope(_busy))
                {
                    if (GUILayout.Button("Sign in")) Run(Login, repaint);
                }

                Output();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Signed in: " + _who + "   Environment: " + _environment.ToUpperInvariant(), EditorStyles.boldLabel);
            if (GUILayout.Button("Sign out", GUILayout.Width(80f)))
            {
                Run(async () => { await Call("POST", "/api/logout", "{}"); _token = null; _output = "Signed out."; }, repaint);
            }

            EditorGUILayout.EndHorizontal();
            _tab = GUILayout.Toolbar(_tab, Tabs);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUI.DisabledScope(_busy))
            {
                switch (_tab)
                {
                    case 0:
                        if (GUILayout.Button("Refresh overview")) Run(async () => _output = await Call("GET", "/api/overview", null), repaint);
                        break;
                    case 1:
                        _lookup = EditorGUILayout.TextField("Player ID or Name#1234", _lookup);
                        if (GUILayout.Button("Search"))
                        {
                            var q = _lookup.Contains("#") ? new LookupRequest { handle = _lookup.Trim() } : new LookupRequest { playerId = _lookup.Trim() };
                            Run(async () => _output = await Call("POST", "/api/players/lookup", JsonUtility.ToJson(q)), repaint);
                        }

                        if (GUILayout.Button("Copy Player ID") && !string.IsNullOrEmpty(_lookup)) EditorGUIUtility.systemCopyBuffer = _lookup.Trim();
                        break;
                    case 2:
                        DrawCompose(repaint);
                        break;
                    case 3:
                        if (GUILayout.Button("Load sent mail")) Run(async () => _output = await Call("GET", "/api/mail/history", null), repaint);
                        _statusRequest = EditorGUILayout.TextField("Request ID", _statusRequest);
                        EditorGUILayout.BeginHorizontal();
                        if (GUILayout.Button("Delivery status")) Run(async () => _output = await Call("GET", "/api/mail/status?requestId=" + Uri.EscapeDataString(_statusRequest.Trim()), null), repaint);
                        if (GUILayout.Button("Cancel (scheduled only)") && EditorUtility.DisplayDialog("Cancel scheduled mail", "Players will never receive request " + _statusRequest + ".", "Cancel mail", "Keep"))
                        {
                            Run(async () => _output = await Call("POST", "/api/mail/cancel", "{\"requestId\":\"" + _statusRequest.Trim().Replace("\"", "") + "\"}"), repaint);
                        }

                        if (GUILayout.Button("Retry failed recipients")) Run(async () => _output = await Call("POST", "/api/mail/retry", "{\"requestId\":\"" + _statusRequest.Trim().Replace("\"", "") + "\"}"), repaint);
                        EditorGUILayout.EndHorizontal();
                        break;
                    case 4:
                        _claimsPlayer = EditorGUILayout.TextField("Player ID", _claimsPlayer);
                        if (GUILayout.Button("Load reward transactions")) Run(async () => _output = await Call("GET", "/api/players/claims?playerId=" + Uri.EscapeDataString(_claimsPlayer.Trim()), null), repaint);
                        break;
                    case 5:
                        if (GUILayout.Button("Load audit log")) Run(async () => _output = await Call("GET", "/api/audit", null), repaint);
                        break;
                    case 6:
                        EditorGUILayout.HelpBox("Read-only checks of the admin server's backend. LOCAL mock is never reported as Connected.", MessageType.None);
                        if (GUILayout.Button("Check connection")) Run(async () => _output = await Call("GET", "/api/health", null), repaint);
                        if (GUILayout.Button("Show settings")) Run(async () => _output = await Call("GET", "/api/settings", null), repaint);
                        EditorGUILayout.Space();
                        EditorGUILayout.HelpBox("QA smoke: sends ONE informational mail (no rewards) to the Player ID below with this session, then checks duplicate Request ID, payload conflict, status, history and a refused invalid reward.", MessageType.None);
                        _smokePlayer = EditorGUILayout.TextField("QA Player ID", _smokePlayer);
                        if (GUILayout.Button("Run QA smoke (informational, no rewards)") && !string.IsNullOrWhiteSpace(_smokePlayer))
                        {
                            Run(async () =>
                            {
                                _output = await SmokeTestAsync(_url, _user, null, _smokePlayer.Trim());
                                Directory.CreateDirectory("Logs/TestRuns");
                                File.WriteAllText("Logs/TestRuns/mail3_editor_online_smoke_" + _environment + ".txt", _output);
                            }, repaint);
                        }

                        break;
                }
            }

            Output();
            EditorGUILayout.EndScrollView();
        }

        private void DrawCompose(Action repaint)
        {
            _kind = EditorGUILayout.Popup("Recipient type", _kind, new[] { "Individual player", "Multiple players", "All eligible players" });
            if (_kind != 2) _recipients = EditorGUILayout.TextField(_kind == 0 ? "Player ID" : "Player IDs (space separated)", _recipients);
            _category = (int)(MailCategory)EditorGUILayout.EnumPopup("Category", (MailCategory)_category);
            _sender = EditorGUILayout.TextField("Sender", _sender);
            _subject = EditorGUILayout.TextField("Subject", _subject);
            _preview = EditorGUILayout.TextField("Preview text", _preview);
            EditorGUILayout.LabelField("Body (rich text: b, i, u, color #hex, size %)");
            _body = EditorGUILayout.TextArea(_body, GUILayout.MinHeight(80f));
            _deliver = EditorGUILayout.TextField("Delivery UTC (empty = now)", _deliver);
            _expires = EditorGUILayout.TextField("Expiry UTC (required for rewards)", _expires);
            _note = EditorGUILayout.TextField("Source reference", _note);
            _reason = EditorGUILayout.TextField("Internal reason (rewards)", _reason);
            _ticket = EditorGUILayout.TextField("Related ticket ID", _ticket);

            EditorGUILayout.LabelField("Rewards", EditorStyles.boldLabel);
            for (int i = 0; i < _att.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(((MailAttachmentType)_att[i].t) + (_att[i].t == 3 ? " " + _att[i].id : "") + " x " + _att[i].n);
                if (GUILayout.Button("x", GUILayout.Width(22f))) _att.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _attType = (int)(MailAttachmentType)EditorGUILayout.EnumPopup((MailAttachmentType)_attType, GUILayout.Width(110f));
            if (_attType == (int)MailAttachmentType.Item) _attItem = EditorGUILayout.TextField(_attItem);
            _attAmount = EditorGUILayout.IntField(_attAmount, GUILayout.Width(90f));
            if (GUILayout.Button("Add", GUILayout.Width(50f)) && _attAmount > 0 && !_att.Exists(a => a.t == _attType && a.id == (_attType == 3 ? _attItem : "")))
            {
                _att.Add(new Att { t = _attType, id = _attType == 3 ? _attItem.Trim() : "", n = _attAmount });
            }

            EditorGUILayout.EndHorizontal();
            _confirm = EditorGUILayout.TextField("Typed confirmation (high value / global)", _confirm);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate")) Run(async () => _output = await Call("POST", "/api/mail/validate", JsonUtility.ToJson(new ValidateRequest { draft = BuildDraft(), kind = KindName(), recipients = Recipients() })), repaint);
            if (GUILayout.Button("Confirm & Send..."))
            {
                if (string.IsNullOrEmpty(_requestId)) _requestId = "req_" + Guid.NewGuid().ToString("N").Substring(0, 20);
                Draft d = BuildDraft();
                string rewards = _att.Count == 0 ? "none" : string.Join(", ", _att.ConvertAll(a => ((MailAttachmentType)a.t) + (a.t == 3 ? " " + a.id : "") + " x " + a.n));
                string msg = "Environment: " + _environment.ToUpperInvariant() + "\nAudience: " + (_kind == 2 ? "ALL eligible players" : string.Join(", ", Recipients())) +
                             "\nSubject: " + d.subject + "\nRewards per recipient: " + rewards + "\nDelivery: " + (d.deliverAt > 0 ? _deliver : "now") +
                             "\nExpiry: " + (d.expiresAt > 0 ? _expires : "never") + "\nRequest ID: " + _requestId + "\n\nRetrying with the same Request ID never sends twice.";
                if (EditorUtility.DisplayDialog("Confirm & Send", msg, "Send", "Cancel"))
                {
                    var req = new SendRequest { kind = KindName(), requestId = _requestId, recipients = Recipients(), draft = d, confirm = _confirm };
                    Run(async () =>
                    {
                        _output = await Call("POST", "/api/mail/send", JsonUtility.ToJson(req));
                        if (_output.Contains("\"mailId\"")) _requestId = ""; // done: the next mail gets a new request id
                    }, repaint);
                }
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Request ID (kept until a send succeeds)", string.IsNullOrEmpty(_requestId) ? "-" : _requestId);
        }

        /// <summary>QA smoke of THIS window's HTTP path against a running admin server (LOCAL mock recommended): sign in,
        /// health, lookup, validate, send an informational test mail, status, duplicate retry, sign out. Returns a report.</summary>
        internal async Task<string> SmokeTestAsync(string url, string user, string password, string playerId)
        {
            var report = new StringBuilder();
            bool reuse = password == null && !string.IsNullOrEmpty(_token); // the window's own signed-in session
            if (!reuse)
            {
                _url = url;
                _user = user;
                _password = password;
                await Login();
            }

            report.AppendLine("login: " + (_token != null ? (reuse ? "reused session of " : "OK as ") + _who + " env " + _environment : "FAILED " + _output));
            if (_token == null) return report.ToString();
            string health = await Call("GET", "/api/health", null);
            report.AppendLine("health: " + (health.Contains("\"local_mock\"") ? "local_mock (not connected - correct for LOCAL)" : health.Contains("\"connected\"") ? "connected" : "OTHER " + health));
            string lookup = await Call("POST", "/api/players/lookup", JsonUtility.ToJson(new LookupRequest { playerId = playerId }));
            report.AppendLine("lookup: " + (lookup.Contains(playerId) ? "OK" : "FAILED " + lookup));
            _kind = 0;
            _recipients = playerId;
            _category = (int)MailCategory.System;
            _subject = "Editor smoke test";
            _preview = "Online Admin smoke test";
            _body = "Informational test mail from the Unity Online Admin smoke test.";
            _att.Clear();
            string v = await Call("POST", "/api/mail/validate", JsonUtility.ToJson(new ValidateRequest { draft = BuildDraft(), kind = KindName(), recipients = Recipients() }));
            report.AppendLine("validate: " + (System.Text.RegularExpressions.Regex.IsMatch(v, "\"problems\":\\s*\\[\\s*\\]") && !v.StartsWith("HTTP") ? "OK" : "PROBLEMS " + v));
            string requestId = "req_editor_smoke_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            var req = new SendRequest { kind = KindName(), requestId = requestId, recipients = Recipients(), draft = BuildDraft() };
            string sent = await Call("POST", "/api/mail/send", JsonUtility.ToJson(req));
            report.AppendLine("send: " + (sent.Contains("\"mailId\"") && !sent.StartsWith("HTTP") ? "OK" : "FAILED " + sent));
            string dup = await Call("POST", "/api/mail/send", JsonUtility.ToJson(req));
            report.AppendLine("same request again: " + (System.Text.RegularExpressions.Regex.IsMatch(dup, "\"duplicate\":\\s*true") ? "duplicate (nothing new) OK" : "UNEXPECTED " + dup));
            string status = await Call("GET", "/api/mail/status?requestId=" + Uri.EscapeDataString(requestId), null);
            report.AppendLine("status: " + (status.Contains("\"delivered\"") ? "delivered OK" : "FAILED " + status));
            string history = await Call("GET", "/api/mail/history", null);
            report.AppendLine("history: " + (history.Contains(requestId) ? "OK" : "FAILED"));
            var other = new SendRequest { kind = KindName(), requestId = requestId, recipients = Recipients(), draft = BuildDraft() };
            other.draft.subject = "Editor smoke test (changed)";
            string conflict = await Call("POST", "/api/mail/send", JsonUtility.ToJson(other));
            report.AppendLine("same request id + other content: " + (conflict.StartsWith("HTTP 409") ? "409 conflict OK" : "UNEXPECTED " + conflict));
            string bad = await Call("POST", "/api/mail/send", "{\"kind\":\"targeted\",\"requestId\":\"req_editor_bad_1\",\"recipients\":[\"" + playerId + "\"],\"draft\":{\"cat\":7,\"subject\":\"x\",\"body\":\"x\",\"att\":[{\"t\":1,\"id\":\"\",\"n\":-5}]}}");
            report.AppendLine("invalid reward refused: " + (bad.StartsWith("HTTP 400") ? "OK" : "UNEXPECTED " + bad));
            string audit = await Call("GET", "/api/audit", null);
            report.AppendLine("audit: " + (audit.Contains(requestId) ? "send recorded OK" : audit.StartsWith("HTTP 403") ? "not visible to this role" : "FAILED"));
            report.AppendLine("mail id: " + Extract(sent, "\"mailId\":") + "   request id: " + requestId + "   environment: " + _environment);
            if (reuse) return report.ToString(); // keep the owner's window signed in
            await Call("POST", "/api/logout", "{}");
            string after = await Call("GET", "/api/overview", null);
            report.AppendLine("after logout: " + (after.StartsWith("HTTP 401") ? "401 OK" : "UNEXPECTED " + after));
            _token = null;
            return report.ToString();
        }

        private static string Extract(string json, string key)
        {
            int i = json.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return "?";
            int a = json.IndexOf('"', i + key.Length);
            int b = a >= 0 ? json.IndexOf('"', a + 1) : -1;
            return a >= 0 && b > a ? json.Substring(a + 1, b - a - 1) : "?";
        }

        private string KindName() => _kind == 0 ? "targeted" : _kind == 1 ? "multi" : "global";

        private List<string> Recipients()
        {
            var list = new List<string>();
            if (_kind == 2) return list;
            foreach (string s in _recipients.Split(new[] { ' ', ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)) list.Add(s.Trim());
            return list;
        }

        private Draft BuildDraft()
        {
            MailDefinition.TryParseUtc(_deliver, out long d);
            MailDefinition.TryParseUtc(_expires, out long e);
            return new Draft
            {
                cat = _category, sender = _sender, subject = _subject, preview = _preview, body = _body, srcId = _note, sourceRef = _note,
                reason = _reason, ticketId = _ticket.Trim(),
                deliverAt = d > 0 ? new DateTimeOffset(new DateTime(d, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : 0,
                expiresAt = e > 0 ? new DateTimeOffset(new DateTime(e, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : 0,
                att = new List<Att>(_att),
            };
        }

        private async Task Login()
        {
            string json = await Call("POST", "/api/login", JsonUtility.ToJson(new LoginRequest { user = _user, password = _password }), false);
            var a = JsonUtility.FromJson<LoginAnswer>(json);
            _password = "";
            if (a == null || string.IsNullOrEmpty(a.token))
            {
                _output = "Sign-in failed: " + (a != null ? a.error : "no answer");
                return;
            }

            _token = a.token;
            _who = a.name + " (" + a.role + ")";
            _environment = a.environment ?? "";
            _output = "Signed in.";
        }

        private async Task<string> Call(string method, string path, string body, bool auth = true)
        {
            var req = new HttpRequestMessage(new HttpMethod(method), _url.TrimEnd('/') + path);
            if (auth && !string.IsNullOrEmpty(_token)) req.Headers.Add("Authorization", "Bearer " + _token);
            if (body != null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
            HttpResponseMessage res = await Http.SendAsync(req);
            string text = await res.Content.ReadAsStringAsync();
            if ((int)res.StatusCode == 401 && auth) _token = null;
            return ((int)res.StatusCode >= 400 ? "HTTP " + (int)res.StatusCode + "\n" : "") + Pretty(text);
        }

        private async void Run(Func<Task> work, Action repaint)
        {
            _busy = true;
            try
            {
                await work();
            }
            catch (Exception e)
            {
                _output = "Admin server not reachable (" + e.GetType().Name + "). Start it with: node Backend/UGS/MailAdmin/server.js";
            }
            finally
            {
                _busy = false;
                repaint?.Invoke();
            }
        }

        private void Output()
        {
            if (string.IsNullOrEmpty(_output)) return;
            EditorGUILayout.LabelField("Result", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(_output, EditorStyles.wordWrappedLabel);
        }

        /// <summary>Indents JSON for reading (no parsing: the server is the source of truth).</summary>
        private static string Pretty(string json)
        {
            var sb = new StringBuilder();
            int indent = 0;
            bool inString = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\')) inString = !inString;
                if (inString) { sb.Append(c); continue; }
                switch (c)
                {
                    case '{':
                    case '[':
                        sb.Append(c).Append('\n').Append(' ', ++indent * 2);
                        break;
                    case '}':
                    case ']':
                        sb.Append('\n').Append(' ', Math.Max(0, --indent) * 2).Append(c);
                        break;
                    case ',':
                        sb.Append(c).Append('\n').Append(' ', indent * 2);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }
    }
}

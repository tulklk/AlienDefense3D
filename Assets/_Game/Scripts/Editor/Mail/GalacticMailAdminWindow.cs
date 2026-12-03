using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Mail;
using AlienDefense.Meta;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>AlienDefense/LiveOps/Galactic Mail Center: the developer's mail desk (Editor only - never in a player build).
    /// Dashboard by status, create / edit drafts, attachment picker from the real MetaItemCatalog, validation, inbox-card and
    /// detail preview (no reward is ever granted), local publish / schedule / cancel with a confirmation that lists the
    /// environment, audience and rewards, and an append-only audit log. Published payloads are frozen: a change needs a new
    /// mail id. Server delivery (galactic_mail.js) is not deployed - PRODUCTION is always blocked, DEVELOPMENT sending is
    /// disabled until the module is approved and deployed.</summary>
    public sealed class GalacticMailAdminWindow : EditorWindow
    {
        private const string AuditPath = "Logs/MailAdmin/audit.jsonl";
        private enum Env { Local = 0, Development = 1, Production = 2 }

        private MailCatalog _catalog;
        private MetaItemCatalog _items;
        private MailDefinition _selected;
        private Vector2 _listScroll, _editScroll;
        private Env _env = Env.Local;
        private string _newId = "mail_";
        private string _validation;
        private int _itemPick;
        private int _mode;
        [SerializeField] private GalacticMailAdminOnline _online = new GalacticMailAdminOnline();

        [MenuItem("AlienDefense/LiveOps/Galactic Mail Center")]
        private static void Open() => GetWindow<GalacticMailAdminWindow>("Galactic Mail Center").minSize = new Vector2(900f, 560f);

        /// <summary>QA: runs the Online Admin tab's own HTTP path against a running admin server (use a LOCAL mock one).</summary>
        public static System.Threading.Tasks.Task<string> RunOnlineSmokeAsync(string url, string user, string password, string playerId) =>
            new GalacticMailAdminOnline().SmokeTestAsync(url, user, password, playerId);

        private void OnEnable()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(MailCenterBuilder.CatalogPath);
            _items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
        }

        private void OnGUI()
        {
            if (_catalog == null)
            {
                EditorGUILayout.HelpBox("MailCatalog missing. Run AlienDefense/LiveOps/Build Galactic Mail Center (UI + data) first.", MessageType.Warning);
                return;
            }

            _mode = GUILayout.Toolbar(_mode, new[] { "Bundled Mail (in build)", "Online Admin (admin server)" });
            if (_mode == 1)
            {
                _online ??= new GalacticMailAdminOnline();
                _online.Draw(Repaint);
                return;
            }

            DrawEnvironmentBar();
            EditorGUILayout.BeginHorizontal();
            DrawDashboard();
            DrawEditor();
            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ environment

        private void DrawEnvironmentBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Environment:", GUILayout.Width(90f));
            _env = (Env)GUILayout.Toolbar((int)_env, new[] { "LOCAL", "DEVELOPMENT", "PRODUCTION" }, EditorStyles.toolbarButton, GUILayout.Width(330f));
            GUILayout.FlexibleSpace();
            GUILayout.Label("Local rewards approved: " + (_catalog.LocalRewardsApproved ? "YES" : "NO") + "   Online mail: " +
                            (_catalog.IsOnlineEnabledFor("development") ? "development" : "off"), EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            switch (_env)
            {
                case Env.Production:
                    EditorGUILayout.HelpBox("PRODUCTION is blocked. Nothing can be sent to real players from this tool.", MessageType.Error);
                    break;
                case Env.Development:
                    EditorGUILayout.HelpBox("Bundled mail ships inside the app build. Use the Online Admin tab (local admin server) to send without an app update.", MessageType.Warning);
                    break;
                default:
                    EditorGUILayout.HelpBox("LOCAL: bundled catalog mail. Publishing makes it visible in this build; reward mail pays only when MailCatalog 'Local Rewards Approved' is on.", MessageType.Info);
                    break;
            }
        }

        // ------------------------------------------------------------------ dashboard

        private void DrawDashboard()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(330f));
            EditorGUILayout.BeginHorizontal();
            _newId = EditorGUILayout.TextField(_newId);
            using (new EditorGUI.DisabledScope(_env == Env.Production))
            {
                if (GUILayout.Button("New draft", GUILayout.Width(80f))) CreateDraft();
            }

            EditorGUILayout.EndHorizontal();
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
            DateTime now = DateTime.UtcNow;
            foreach (MailDefinitionStatus status in (MailDefinitionStatus[])Enum.GetValues(typeof(MailDefinitionStatus)))
            {
                List<MailDefinition> group = _catalog.Mails.Where(d => d != null && d.Status == status).ToList();
                EditorGUILayout.LabelField(status + " (" + group.Count + ")", EditorStyles.boldLabel);
                foreach (MailDefinition d in group)
                {
                    MailMessage m = d.ToMessage();
                    string tag = (d.IsDevSample ? "[QA] " : "") + (m.IsExpiredAt(now) ? "[expired] " : "") + (m.HasAttachments ? "[gift] " : "");
                    GUIStyle style = d == _selected ? EditorStyles.helpBox : EditorStyles.label;
                    if (GUILayout.Button(tag + d.MailId + "  -  " + d.Subject, style))
                    {
                        _selected = d;
                        _validation = Validate(d);
                    }
                }
            }

            EditorGUILayout.HelpBox("Delivered / read / claimed statistics need the server (not deployed): none are shown.", MessageType.None);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void CreateDraft()
        {
            string id = (_newId ?? string.Empty).Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_-]{3,64}$") || _catalog.Mails.Any(d => d != null && d.MailId == id))
            {
                EditorUtility.DisplayDialog("Galactic Mail", "Use a new, unique id (letters, digits, '_' or '-', 3-64 chars).", "OK");
                return;
            }

            Directory.CreateDirectory(MailCenterBuilder.DefinitionDir);
            var d = CreateInstance<MailDefinition>();
            AssetDatabase.CreateAsset(d, MailCenterBuilder.DefinitionDir + "/Mail_" + id + ".asset");
            var so = new SerializedObject(d);
            so.FindProperty("_mailId").stringValue = id;
            so.FindProperty("_status").intValue = (int)MailDefinitionStatus.Draft;
            so.FindProperty("_deliverAtUtc").stringValue = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            so.ApplyModifiedPropertiesWithoutUndo();
            var cso = new SerializedObject(_catalog);
            SerializedProperty list = cso.FindProperty("_mails");
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = d;
            cso.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            _selected = d;
            Audit("create_draft", d, "ok");
        }

        // ------------------------------------------------------------------ editor + preview

        private void DrawEditor()
        {
            EditorGUILayout.BeginVertical();
            if (_selected == null)
            {
                EditorGUILayout.HelpBox("Select a mail or create a draft.", MessageType.None);
                EditorGUILayout.EndVertical();
                return;
            }

            _editScroll = EditorGUILayout.BeginScrollView(_editScroll);
            bool frozen = _selected.Status == MailDefinitionStatus.Published && !_selected.IsDevSample;
            if (frozen)
            {
                EditorGUILayout.HelpBox("Published: content and attachments are frozen (claims are tied to this payload). Create a new mail id to change it.", MessageType.Info);
            }

            var so = new SerializedObject(_selected);
            using (new EditorGUI.DisabledScope(frozen))
            {
                foreach (string f in new[] { "_category", "_sender", "_subject", "_previewText", "_body", "_bannerId", "_priority", "_pinned",
                             "_deliverAtUtc", "_expiresAtUtc", "_sourceType", "_sourceId" })
                {
                    EditorGUILayout.PropertyField(so.FindProperty(f));
                }

                DrawAttachments(so);
            }

            if (so.ApplyModifiedProperties()) _validation = Validate(_selected);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(string.IsNullOrEmpty(_validation) ? "Valid." : _validation, string.IsNullOrEmpty(_validation) ? MessageType.Info : MessageType.Error);
            DrawPreview();
            DrawActions();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawAttachments(SerializedObject so)
        {
            EditorGUILayout.LabelField("Attachments", EditorStyles.boldLabel);
            SerializedProperty att = so.FindProperty("_attachments");
            for (int i = 0; i < att.arraySize; i++)
            {
                SerializedProperty e = att.GetArrayElementAtIndex(i);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(e.FindPropertyRelative("Type"), GUIContent.none, GUILayout.Width(90f));
                if ((MailAttachmentType)e.FindPropertyRelative("Type").intValue == MailAttachmentType.Item)
                {
                    EditorGUILayout.PropertyField(e.FindPropertyRelative("ItemId"), GUIContent.none);
                }

                EditorGUILayout.PropertyField(e.FindPropertyRelative("Amount"), GUIContent.none, GUILayout.Width(90f));
                if (GUILayout.Button("x", GUILayout.Width(22f))) att.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
            }

            string[] ids = _items != null ? _items.Items.Where(x => x != null).Select(x => x.Id).ToArray() : new string[0];
            EditorGUILayout.BeginHorizontal();
            _itemPick = EditorGUILayout.Popup(_itemPick, ids);
            if (GUILayout.Button("+ Item", GUILayout.Width(70f)) && ids.Length > 0) Add(att, MailAttachmentType.Item, ids[Mathf.Clamp(_itemPick, 0, ids.Length - 1)]);
            if (GUILayout.Button("+ Coins", GUILayout.Width(70f))) Add(att, MailAttachmentType.Coins, "");
            if (GUILayout.Button("+ Gems", GUILayout.Width(70f))) Add(att, MailAttachmentType.Gems, "");
            if (GUILayout.Button("+ XP", GUILayout.Width(50f))) Add(att, MailAttachmentType.PlayerXp, "");
            EditorGUILayout.EndHorizontal();
        }

        private static void Add(SerializedProperty att, MailAttachmentType type, string id)
        {
            att.InsertArrayElementAtIndex(att.arraySize);
            SerializedProperty e = att.GetArrayElementAtIndex(att.arraySize - 1);
            e.FindPropertyRelative("Type").intValue = (int)type;
            e.FindPropertyRelative("ItemId").stringValue = id;
            e.FindPropertyRelative("Amount").intValue = 1;
        }

        private void DrawPreview()
        {
            MailMessage m = _selected.ToMessage();
            EditorGUILayout.LabelField("Preview (no reward is granted)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            Sprite icon = _catalog.GetIcon(m.Category);
            Rect r = GUILayoutUtility.GetRect(64f, 64f, GUILayout.Width(64f));
            if (icon != null) GUI.DrawTexture(r, icon.texture, ScaleMode.ScaleToFit);
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(MailContentSanitizer.Plain(m.Subject, MailContentSanitizer.MaxSubjectLength), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(MailContentSanitizer.Plain(string.IsNullOrEmpty(m.PreviewText) ? m.Body : m.PreviewText, MailContentSanitizer.MaxPreviewLength));
            EditorGUILayout.LabelField("Sent " + m.SentAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC" +
                                       (m.Expires ? "   Expires " + new DateTime(m.ExpiresAtUtcTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm") + " UTC" : "   Never expires") +
                                       (m.HasAttachments ? "   [gift]" : ""), EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            Sprite banner = _catalog.GetBanner(m);
            Rect b = GUILayoutUtility.GetRect(400f, 100f, GUILayout.ExpandWidth(true));
            if (banner != null) GUI.DrawTexture(b, banner.texture, ScaleMode.ScaleAndCrop);
            EditorGUILayout.LabelField("Body (sanitized)", EditorStyles.miniBoldLabel);
            var rich = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true };
            EditorGUILayout.LabelField(MailContentSanitizer.Body(m.Body), rich);
            if (m.HasAttachments)
            {
                EditorGUILayout.LabelField("Rewards: " + string.Join(", ", m.Attachments.Select(a => a.Amount + " " + (a.Type == MailAttachmentType.Item ? a.ItemId : a.Type.ToString()))));
            }
        }

        private void DrawActions()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            bool valid = string.IsNullOrEmpty(_validation);
            bool canSend = _env == Env.Local && valid && !_selected.IsDevSample;
            using (new EditorGUI.DisabledScope(!canSend || _selected.Status == MailDefinitionStatus.Published))
            {
                if (GUILayout.Button("Publish locally")) Transition(MailDefinitionStatus.Published);
                if (GUILayout.Button("Schedule locally")) Transition(MailDefinitionStatus.Scheduled);
            }

            using (new EditorGUI.DisabledScope(_env == Env.Production || _selected.Status == MailDefinitionStatus.Cancelled))
            {
                if (GUILayout.Button("Cancel mail")) Transition(MailDefinitionStatus.Cancelled);
            }

            using (new EditorGUI.DisabledScope(true))
            {
                GUILayout.Button(new GUIContent("Send to server", "galactic_mail.js is not deployed; production is blocked."));
            }

            EditorGUILayout.EndHorizontal();
        }

        private void Transition(MailDefinitionStatus to)
        {
            MailMessage m = _selected.ToMessage();
            string rewards = m.HasAttachments ? string.Join(", ", m.Attachments.Select(a => a.Amount + " " + (a.Type == MailAttachmentType.Item ? a.ItemId : a.Type.ToString()))) : "none";
            string message = "Environment: " + _env.ToString().ToUpperInvariant() + "\nMail id: " + m.MailId + "\nAudience: every player of this build (bundled mail)" +
                             "\nRecipient count: not knowable offline" + "\nRewards per player: " + rewards +
                             (m.HasAttachments && !_catalog.LocalRewardsApproved ? "\nWARNING: local rewards are NOT approved - players will see 'not available yet'." : "") +
                             "\nDelivery: " + (_selected.DeliverAtUtcText ?? "now") + " UTC\nExpiry: " + (string.IsNullOrEmpty(_selected.ExpiresAtUtcText) ? "never" : _selected.ExpiresAtUtcText + " UTC") +
                             "\n\nNew status: " + to;
            if (!EditorUtility.DisplayDialog("Confirm mail " + to, message, to + " mail", "Cancel"))
            {
                return;
            }

            var so = new SerializedObject(_selected);
            so.FindProperty("_status").intValue = (int)to;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(_selected);
            AssetDatabase.SaveAssets();
            Audit("status:" + to, _selected, "ok; rewards=" + rewards);
        }

        // ------------------------------------------------------------------ validation + audit

        private string Validate(MailDefinition d)
        {
            var problems = new List<string>();
            MailMessage m = d.ToMessage();
            if (!System.Text.RegularExpressions.Regex.IsMatch(d.MailId ?? "", "^[A-Za-z0-9_-]{3,64}$")) problems.Add("Mail id must be 3-64 letters, digits, '_' or '-'.");
            if (_catalog.Mails.Count(x => x != null && x.MailId == d.MailId) > 1) problems.Add("Mail id is used twice.");
            if (string.IsNullOrWhiteSpace(m.Subject)) problems.Add("Subject is empty.");
            if (string.IsNullOrWhiteSpace(m.Body)) problems.Add("Body is empty.");
            if ((m.Body ?? "").Length > MailContentSanitizer.MaxBodyLength) problems.Add("Body is longer than " + MailContentSanitizer.MaxBodyLength + " characters.");
            if (!MailDefinition.TryParseUtc(d.DeliverAtUtcText, out long deliver)) problems.Add("Delivery time is not a valid UTC date.");
            if (!MailDefinition.TryParseUtc(d.ExpiresAtUtcText, out long expires)) problems.Add("Expiry time is not a valid UTC date.");
            else if (expires > 0 && expires <= deliver) problems.Add("Expiry must be after delivery.");
            string att = new MailAttachmentValidator(_items, _catalog.MaxCurrencyPerAttachment).Validate(m.Attachments);
            if (att != null) problems.Add("Attachment: " + att);
            if (m.HasAttachments && !m.Expires) problems.Add("Reward mail needs an expiry decided by the owner (no default policy).");
            return string.Join("\n", problems);
        }

        private void Audit(string operation, MailDefinition d, string outcome)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AuditPath));
            string line = "{\"at\":\"" + DateTime.UtcNow.ToString("o") + "\",\"admin\":\"" + Escape(System.Environment.UserName) + "\",\"env\":\"" + _env +
                          "\",\"op\":\"" + Escape(operation) + "\",\"mailId\":\"" + Escape(d != null ? d.MailId : "") + "\",\"audience\":\"local_build\",\"result\":\"" +
                          Escape(outcome) + "\"}";
            File.AppendAllText(AuditPath, line + "\n");
        }

        private static string Escape(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}

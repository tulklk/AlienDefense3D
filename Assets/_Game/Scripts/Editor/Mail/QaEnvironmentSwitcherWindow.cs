using System;
using AlienDefense.Core;
using AlienDefense.Online;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Editor QA Environment Switcher (Mail 4.0). One place to see and change which UGS environment and which
    /// authentication PROFILE Editor Play mode uses, without ever touching the production session:
    ///   - Production (normal): build default, profile "default" (the Editor account).
    ///   - Development - QA Player A: isolated profile "mailqaa".
    ///   - Development - my Editor account: isolated profile "devowner" that receives a COPY of the Editor account's
    ///     session (the "default" key is only read, never written or deleted). Unity player identities are project-wide,
    ///     so the same Player ID is EXPECTED but not assumed: the window shows the Player ID actually signed in.
    /// Saves are isolated by the account-bound save store (Saves/development/players/...); the production profile.json is
    /// never used on development. Unity Authentication caches sessions per profile, not per environment - which is why
    /// development never runs on "default".</summary>
    public sealed class QaEnvironmentSwitcherWindow : EditorWindow
    {
        private const string DevOwnerProfile = "devowner";
        private double _nextRepaint;

        [MenuItem("AlienDefense/Online/QA Environment Switcher")]
        private static void Open() => GetWindow<QaEnvironmentSwitcherWindow>("QA Environments").minSize = new Vector2(460f, 420f);

        private void Update()
        {
            if (EditorApplication.timeSinceStartup < _nextRepaint) return;
            _nextRepaint = EditorApplication.timeSinceStartup + 1.0;
            Repaint();
        }

        private void OnGUI()
        {
            string selected = UgsEnvironment.Selected;
            string active = PlayerPrefs.GetString("AlienDefense.Auth.ActiveProfile." + selected, string.Empty);
            string profile = selected == UgsEnvironment.Development && !string.IsNullOrEmpty(active) ? active : "default";
            EditorGUILayout.LabelField("Next Play mode", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Environment: " + selected.ToUpperInvariant() + "\nAuth profile: " + profile +
                                    "\nCached Player ID: " + CachedPlayerId(profile) +
                                    "\nOnline mail: " + (MailOnline(selected) ? "ON" : "OFF (bundled / sample mail only)") +
                                    "\nServer wallet: " + (Array.IndexOf(AlienDefense.Economy.ServerWalletService.EnabledEnvironments, selected) >= 0 ? "enabled (authoritative only for migrated accounts)" : "OFF (local Gems)"),
                selected == UgsEnvironment.Production ? MessageType.Info : MessageType.Warning);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Production (normal) - Editor account, profile 'default'"))
                {
                    Debug.Log("[QA Env] " + MailDevQaDriver.Restore());
                }

                if (GUILayout.Button("Development - QA Player A (profile 'mailqaa')"))
                {
                    Debug.Log("[QA Env] " + MailDevQaDriver.PrepareProfile(MailDevQaDriver.Profile, null));
                }

                if (GUILayout.Button("Development - my Editor account (isolated profile '" + DevOwnerProfile + "')"))
                {
                    Debug.Log("[QA Env] " + PrepareEditorAccountOnDevelopment());
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Profiles on this machine", EditorStyles.boldLabel);
            foreach (string p in new[] { "default", MailDevQaDriver.Profile, DevOwnerProfile })
            {
                EditorGUILayout.LabelField(p, (PlayerPrefs.HasKey(MailDevQaDriver.TokenKey(p)) ? "session cached" : "no session") + "  |  Player ID " + CachedPlayerId(p));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Live (Play mode)", EditorStyles.boldLabel);
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("Not playing.");
            }
            else
            {
                var root = FindFirstObjectByType<ApplicationCompositionRoot>();
                ApplicationServices s = root != null ? root.Services : null;
                if (s == null || s.PlayerAuthentication == null)
                {
                    EditorGUILayout.LabelField("Services not ready yet.");
                }
                else
                {
                    var auth = s.PlayerAuthentication;
                    EditorGUILayout.LabelField("Environment", auth.EnvironmentName ?? "(initializing)");
                    EditorGUILayout.LabelField("Player ID", string.IsNullOrEmpty(auth.PlayerId) ? "(not signed in)" : auth.PlayerId);
                    EditorGUILayout.LabelField("Online mail", s.Mail == null ? "none" : s.Mail.IsOnline ? "ON - " + s.Mail.SyncStatus + ", unread " + s.Mail.UnreadCount : "OFF");
                    EditorGUILayout.LabelField("Wallet", s.Wallet == null ? "none (local Gems)" : s.Wallet.Status + (s.Wallet.IsAuthoritative ? " - SERVER " + s.Wallet.Gems + " Gems" : " - LOCAL"));
                    EditorGUILayout.LabelField("Gems shown", s.PlayerProfileService != null ? s.PlayerProfileService.Gems.ToString() : "-");
                }
            }

            EditorGUILayout.Space();
            bool cam = EditorOnlyClearCamera.Enabled;
            bool next = EditorGUILayout.ToggleLeft("Editor only: clear camera in Play (hides 'Display 1 - No cameras rendering')", cam);
            if (next != cam) EditorOnlyClearCamera.Enabled = next;
            EditorGUILayout.HelpBox("The menus draw with no camera on purpose (about 6 ms GPU saved on device). The clear camera exists only in Editor Play mode and never in a build.", MessageType.None);
        }

        /// <summary>Copies (never moves) the Editor account's session into the isolated "devowner" profile the first time, then
        /// points Play mode at development with that profile. If development refuses the token, only "devowner" is cleared.</summary>
        public static string PrepareEditorAccountOnDevelopment()
        {
            if (EditorApplication.isPlaying) return "refused: Play mode";
            string source = MailDevQaDriver.TokenKey("default");
            string target = MailDevQaDriver.TokenKey(DevOwnerProfile);
            if (!PlayerPrefs.HasKey(target))
            {
                if (!PlayerPrefs.HasKey(source)) return "refused: the Editor account (profile 'default') holds no session";
                PlayerPrefs.SetString(target, PlayerPrefs.GetString(source)); // value never logged
                PlayerPrefs.Save();
            }

            return MailDevQaDriver.PrepareProfile(DevOwnerProfile, null) + " - expected Player ID " + CachedPlayerId("default") + " (verify after sign-in)";
        }

        private static string CachedPlayerId(string profile)
        {
            string id = PlayerPrefs.GetString(Application.cloudProjectId + "." + profile + ".unity.services.authentication.player_id", string.Empty);
            return string.IsNullOrEmpty(id) ? "-" : id;
        }

        private static bool MailOnline(string env)
        {
            var c = AssetDatabase.LoadAssetAtPath<AlienDefense.Mail.MailCatalog>("Assets/_Game/Data/Mail/MailCatalog.asset");
            return c != null && c.IsOnlineEnabledFor(env);
        }
    }

    /// <summary>Editor-only answer to the Game view notice "Display 1 - No cameras rendering": the menus intentionally run
    /// without any camera (Screen Space Overlay UI over a full-screen background; the menu camera was measured at ~6 ms GPU
    /// per frame on a Redmi Note 14). In Editor Play mode only, a clear-only camera (culling mask Nothing, lowest depth) is
    /// added so the notice disappears. It is created by Editor code at Play time and can never reach a build.</summary>
    [InitializeOnLoad]
    public static class EditorOnlyClearCamera
    {
        private const string PrefKey = "AlienDefense.EditorOnlyClearCamera";

        static EditorOnlyClearCamera()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !Enabled) return;
            var go = new GameObject("EditorOnly_ClearCamera") { hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable }; // destroyed with the Play session
            UnityEngine.Object.DontDestroyOnLoad(go);
            var cam = go.AddComponent<Camera>();
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.depth = -1000f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
        }
    }
}

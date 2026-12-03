namespace AlienDefense.Online
{
    /// <summary>The ONE place that decides which Unity Gaming Services environment the game talks to.
    ///
    /// Builds: "production", unless the scripting define ALIEN_UGS_DEV is set (then "development") - never ship a
    /// release with that define.
    /// Editor only: EditorPrefs key <see cref="EditorOverrideKey"/> ("development" / "production") overrides it for
    /// Play mode tests (menu AlienDefense/Online/...); it cannot reach a player build.
    ///
    /// UnityAuthenticationBackend passes <see cref="Selected"/> to UnityServices.InitializeAsync. Writes are refused
    /// when the environment actually initialized differs or is unknown (IPlayerAuthenticationService.EnvironmentName).</summary>
    public static class UgsEnvironment
    {
        public const string Production = "production";
        public const string Development = "development";
        public const string EditorOverrideKey = "AlienDefense.UgsEnvironmentOverride";

#if ALIEN_UGS_DEV
        public const string BuildDefault = Development;
#else
        public const string BuildDefault = Production;
#endif

        public static string Selected
        {
            get
            {
#if UNITY_EDITOR
                string o = UnityEditor.EditorPrefs.GetString(EditorOverrideKey, string.Empty);
                if (o == Development || o == Production) return o;
#endif
                return BuildDefault;
            }
        }

        public static bool IsProduction => Selected == Production;
    }
}

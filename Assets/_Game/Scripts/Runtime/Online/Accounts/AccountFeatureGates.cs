namespace AlienDefense.Online.Accounts
{
    /// <summary>GALACTIC IDENTITY 10 feature gates, per UGS environment. Account-bound save is the prerequisite of every
    /// account-changing action, so Sign Out / returning sign-in / switching are only ever on where it is on.
    ///
    /// development : everything on (QA accounts, Development data).
    /// production  : everything OFF until the owner approves the production migration (legacy single save keeps
    ///               working exactly as before; nothing of a real player's save is moved). Phase 2 flips this.</summary>
    public sealed class AccountFeatureGates
    {
        public bool AccountBoundSave { get; private set; }
        public bool SignOut { get; private set; }
        public bool ReturningSignIn { get; private set; }
        public bool CloudProgress { get; private set; }

        public static AccountFeatureGates For(string environment)
        {
            bool dev = environment == "development";
            return new AccountFeatureGates { AccountBoundSave = dev, SignOut = dev, ReturningSignIn = dev, CloudProgress = dev };
        }

        public static AccountFeatureGates AllOn() => new AccountFeatureGates { AccountBoundSave = true, SignOut = true, ReturningSignIn = true, CloudProgress = true };
        public static AccountFeatureGates AllOff() => new AccountFeatureGates();
    }
}

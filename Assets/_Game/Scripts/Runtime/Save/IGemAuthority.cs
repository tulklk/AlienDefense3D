namespace AlienDefense.Save
{
    /// <summary>Server authority over the player's Gems (Galactic Mail 4.0). When <see cref="IsAuthoritative"/> is true the
    /// balance lives on the server (Cloud Save protected "wallet_v1", written only by Cloud Code / the admin layer):
    /// PlayerProfileService then shows <see cref="Gems"/> (the last server snapshot) and refuses every LOCAL Gems change -
    /// a device can no longer create or spend Gems on its own. Spends go through the server (ServerWalletService.SpendAsync),
    /// grants through server systems (mail claim). Accounts that were never migrated keep the local economy unchanged.</summary>
    public interface IGemAuthority
    {
        /// <summary>True when the signed-in account's Gems are server-owned (also while the last snapshot is only cached).</summary>
        bool IsAuthoritative { get; }

        /// <summary>Last server balance (synchronised or cached). Meaningless when not authoritative.</summary>
        int Gems { get; }

        /// <summary>A local system tried to add or spend Gems on an authoritative account; it was refused (diagnostics).</summary>
        void ReportRefusedLocalChange(string kind, int amount);
    }

    /// <summary>Thrown by a device grant sink when a server grant carries Gems for an account whose Gems are server-owned and
    /// the granting system has no server-wallet path yet: the caller must NOT acknowledge, so the server keeps the grant
    /// (never lost) until that system pays into the wallet itself.</summary>
    public sealed class GemsNeedServerWalletException : System.Exception
    {
        public GemsNeedServerWalletException(string transactionId) : base("Gems grant " + transactionId + " needs the server wallet") { }
    }
}

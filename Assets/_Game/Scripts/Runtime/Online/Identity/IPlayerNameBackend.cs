using System;
using System.Threading.Tasks;

namespace AlienDefense.Online.Identity
{
    public enum PlayerNameErrorKind
    {
        None,
        Network,
        NotSignedIn,
        InvalidName,
        RateLimited,
        ServiceUnavailable,
        Unknown
    }

    /// <summary>Thin seam over Unity Authentication "Player Names" so PlayerDisplayNameService is testable without the
    /// network. Implementations throw PlayerNameException (never SDK exception types).</summary>
    public interface IPlayerNameBackend
    {
        /// <summary>The signed-in player's full name ("Name#1234"). Unity creates one when none exists yet.</summary>
        Task<string> GetNameAsync();

        /// <summary>Sets the base name; the service answers with the full name it stored (tag appended).</summary>
        Task<string> UpdateNameAsync(string baseName);
    }

    public sealed class PlayerNameException : Exception
    {
        public PlayerNameException(PlayerNameErrorKind kind, int code, Exception inner = null)
            : base(kind.ToString(), inner)
        {
            Kind = kind;
            Code = code;
        }

        public PlayerNameErrorKind Kind { get; }
        public int Code { get; }
    }

    /// <summary>Remembers the last known full name per Unity Player ID, so an offline start shows the same commander
    /// name as last time (never another account's name).</summary>
    public interface IPlayerNameCache
    {
        string Load(string playerId);
        void Save(string playerId, string fullName);

        /// <summary>UTC ticks of this player's recent renames (oldest first, at most a handful).</summary>
        long[] LoadRenameHistory(string playerId);
        void SaveRenameHistory(string playerId, long[] utcTicks);

        /// <summary>The local profile name this service last wrote as a mirror of an online name (device-wide, not per
        /// account): a profile name equal to it was not typed by the player, so another account may replace it.</summary>
        string LoadMirroredLocalName();
        void SaveMirroredLocalName(string name);
    }
}

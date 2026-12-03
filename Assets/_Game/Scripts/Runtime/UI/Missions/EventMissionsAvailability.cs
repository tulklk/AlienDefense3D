namespace AlienDefense.UI.Missions
{
    /// <summary>What the EVENT missions tab can honestly say while it has no mission to show. Reported by the Event Center
    /// (MainMenuPresenter wires it); Unknown = no Event Center in this scene.</summary>
    public enum EventMissionsAvailability
    {
        Unknown = 0,

        /// <summary>Events are not offered in this build / environment (no backend, or the feature flag is off).</summary>
        Unavailable = 1,

        /// <summary>The Event Center needs more campaign progress.</summary>
        Locked = 2,

        /// <summary>The event state is still being fetched.</summary>
        Loading = 3,

        /// <summary>The last fetch failed (network / server).</summary>
        Offline = 4,

        /// <summary>Loaded, but no event period with missions is running.</summary>
        NoActiveEvent = 5,

        /// <summary>An event period is running (its missions appear once the period is applied).</summary>
        Ready = 6,
    }
}

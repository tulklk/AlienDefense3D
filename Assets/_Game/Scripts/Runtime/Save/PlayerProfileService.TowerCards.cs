namespace AlienDefense.Save
{
    /// <summary>Tower Collection NEW badges (save version 9). A tower is marked new when UnlockTower adds it and stays
    /// new until its card is opened.</summary>
    public sealed partial class PlayerProfileService
    {
        public bool IsTowerNew(string towerId)
        {
            return !string.IsNullOrEmpty(towerId) && _data.NewTowerIds != null && _data.NewTowerIds.Contains(towerId);
        }

        /// <summary>The player opened the card: drop the NEW badge (saves only when something changed).</summary>
        public void ClearTowerNew(string towerId)
        {
            if (_data.NewTowerIds != null && _data.NewTowerIds.Remove(towerId))
            {
                RequestImmediateSave();
            }
        }
    }
}

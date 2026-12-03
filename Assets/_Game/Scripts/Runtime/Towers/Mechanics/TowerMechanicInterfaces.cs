namespace AlienDefense.Towers
{
    /// <summary>Optional on an IAttackStrategy: advanced every frame by TowerAttackController while attacks are
    /// enabled, target or not (lingering fields, pulse cooldowns).</summary>
    public interface ITickableAttack
    {
        void Tick(float deltaTime);
    }

    /// <summary>Optional on an IAttackStrategy: extra wait added after an attack (e.g. Gatling overheating after a
    /// burst). Asked once per successful attack.</summary>
    public interface IAttackRhythm
    {
        float ConsumeExtraDelay();
    }

    /// <summary>Optional on an IAttackStrategy: re-reads the context after the permanent level (perks) changed.</summary>
    public interface IMechanicRefresh
    {
        void Refresh();
    }
}

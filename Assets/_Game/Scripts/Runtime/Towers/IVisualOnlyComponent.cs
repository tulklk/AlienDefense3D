namespace AlienDefense.Towers
{
    /// <summary>Marks a script that only moves or describes meshes (idle motion, anchor lists) and never touches
    /// gameplay, so visual-only clones (the build hologram) may copy the subtree it lives in and simply strip it.</summary>
    public interface IVisualOnlyComponent
    {
    }
}

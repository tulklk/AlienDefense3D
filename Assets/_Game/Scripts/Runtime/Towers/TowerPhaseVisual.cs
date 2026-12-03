using System;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>How a tower looks in one of its 3 in-level phases (Phase 1 = as built, Phase 2 = first upgrade,
    /// Phase 3 = second upgrade). Visual only: stats stay on TowerDefinition's levels. The model is a visual-only
    /// prefab (meshes + TowerVisualAnchors telling the tower where its turret pivot and muzzles are); the transform
    /// below is applied to it under the tower's VisualRoot at runtime, so tuning it needs no rebuild.</summary>
    [Serializable]
    public sealed class TowerPhaseVisual
    {
        [Tooltip("Visual-only model of this phase (with TowerVisualAnchors on its root). Empty = the nearest lower " +
            "phase's model is used (then the nearest higher).")]
        public GameObject Model;

        [Tooltip("Local position under the tower's VisualRoot (metres). Keep the base on the ground: y = 0.")]
        public Vector3 Position;

        [Tooltip("Local rotation under VisualRoot. Keep every phase facing the same way as Phase 1.")]
        public Vector3 Rotation;

        [Min(0.001f)]
        [Tooltip("Uniform scale under VisualRoot (the model's own size included).")]
        public float Scale = 1f;
    }
}

using System;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>How the tower is photographed for its Choose Tower card. The picture is rendered once in the Editor
    /// (AlienDefense/Setup/HUD/Render Tower Card Previews) into TowerDefinition.CardPreviewSprite - nothing is rendered at
    /// runtime, so these values cost nothing in game. Only a clone of the model is posed; the prefab is never touched.
    /// Framing is automatic (the model's real vertices are fitted into the picture); Scale and Offset fine-tune it.</summary>
    [Serializable]
    public sealed class TowerCardPreviewSettings
    {
        [Tooltip("Turn of the whole model around Y, in degrees. The camera looks along +Z: at 0 it sees the model's -Z " +
            "side, at 180 its +Z side. Pick the angle that shows the main weapon front 3/4, never the back.")]
        public float Yaw = -25f;

        [Range(0f, 30f)]
        [Tooltip("Camera tilt looking down at the tower, degrees.")]
        public float Pitch = 12f;

        [Range(15f, 40f)]
        public float FieldOfView = 25f;

        [Range(0.5f, 1.3f)]
        [Tooltip("1 = the model fills the picture's safe box (about 84% of its height). Uniform - never stretches.")]
        public float Scale = 1f;

        [Tooltip("Moves the model in the picture, as a fraction of its size (x right, y up).")]
        public Vector2 Offset;

        [Tooltip("Optional child path (from the model root) of the turret head to turn for the picture, e.g. \"Rotator\".")]
        public string TurretPath = "";

        public Vector3 TurretEuler;

        [Tooltip("Optional child path of the gun / barrel pivot to tilt for the picture.")]
        public string GunPath = "";

        public Vector3 GunEuler;
    }
}

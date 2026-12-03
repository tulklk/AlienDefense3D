using System;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Optional per-entry tweaks for the Tower Collection's 3D review (towers, the UFO Base and announced
    /// towers all use the same struct). Every field's zero value means "default", so a new or array element needs no
    /// setup. Only the preview instance is affected - never the gameplay prefab.</summary>
    [Serializable]
    public struct TowerPreviewSettings
    {
        [Tooltip("Extra scale of the preview instance after the automatic fit. 0 = 1.")]
        [Min(0f)]
        public float Scale;

        [Tooltip("Moves the model up (+) or down (-) on the pad, in metres after fitting.")]
        public float YOffset;

        [Tooltip("Use Rotation Y instead of the renderer's default turn.")]
        public bool OverrideRotation;

        [Tooltip("Starting turn of the model (degrees) when Override Rotation is on.")]
        public float RotationY;

        [Tooltip("Camera distance factor. 0 = 1; above 1 = model smaller in the picture.")]
        [Min(0f)]
        public float CameraDistanceMultiplier;

        [Tooltip("On = the model does not turn by itself (drag still turns it).")]
        public bool DisableAutoRotate;

        [Tooltip("On = the model's own looping particle effects (glow, sparks, mist) play in the preview. Off = every particle system of the clone is switched off.")]
        public bool EnableVfx;

        public float ScaleOrDefault => Scale > 0f ? Scale : 1f;
        public float CameraDistanceOrDefault => CameraDistanceMultiplier > 0f ? CameraDistanceMultiplier : 1f;
    }
}

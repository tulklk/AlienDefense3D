using System;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.UI.Defense
{
    /// <summary>Colours, icons and animation timings of the Tower Collection card ("Alien Tech Display Case"). Every
    /// look decision lives here so it can be tuned without touching code. Built / filled by
    /// AlienDefense/Setup/36. Build Tower Cards.</summary>
    [CreateAssetMenu(fileName = "TowerCardVisualConfig", menuName = "AlienDefense/UI/Tower Card Visual Config")]
    public sealed class TowerCardVisualConfig : ScriptableObject
    {
        /// <summary>The colour set of one rarity (or of the event / locked look).</summary>
        [Serializable]
        public struct Palette
        {
            [Tooltip("Metal frame tint.")]
            public Color Frame;

            [Tooltip("Light strip along the frame and the inner edge glow.")]
            public Color Glow;

            [Tooltip("Inner display panel (dark).")]
            public Color Panel;

            [Tooltip("Bottom name strip.")]
            public Color Strip;
        }

        [Serializable]
        public struct ElementLook
        {
            public TowerElement Element;
            public Color Color;
            [Tooltip("Badge picture. Empty = use the tower's own Stats Type Icon.")]
            public Sprite Icon;
        }

        [Serializable]
        public struct UnlockSourceLook
        {
            public TowerUnlockSource Source;
            public Sprite Icon;
            [Tooltip("Tooltip line, e.g. \"Build the Engineer House\". {0} = requirement title, {1} = value.")]
            public string HowTo;
        }

        [Header("Rarity palettes")]
        public Palette Common = new Palette
        {
            Frame = Hex(0x5E7E9C), Glow = Hex(0x6FD6FF), Panel = Hex(0x082D53), Strip = Hex(0x0B2140),
        };

        public Palette Rare = new Palette
        {
            Frame = Hex(0x3FA9E0), Glow = Hex(0x00C4FF), Panel = Hex(0x07335E), Strip = Hex(0x0A2A4E),
        };

        public Palette Epic = new Palette
        {
            Frame = Hex(0x8C5BE0), Glow = Hex(0xA34CFF), Panel = Hex(0x1E1650), Strip = Hex(0x180F3C),
        };

        public Palette Legendary = new Palette
        {
            Frame = Hex(0xE0A43A), Glow = Hex(0xFFB02E), Panel = Hex(0x2A1F3E), Strip = Hex(0x23182C),
        };

        public Palette Event = new Palette
        {
            Frame = Hex(0xC2479E), Glow = Hex(0xFF3FA4), Panel = Hex(0x2A0E3E), Strip = Hex(0x220A30),
        };

        public Palette Locked = new Palette
        {
            Frame = Hex(0x36536B), Glow = Hex(0x4E7896), Panel = Hex(0x0A1A2C), Strip = Hex(0x081525),
        };

        [Header("Selection")]
        public Color SelectedFrame = Hex(0x7DFFE0);

        [Range(1f, 1.15f)]
        public float SelectedScale = 1.04f;

        [Header("Elements")]
        public ElementLook[] Elements = Array.Empty<ElementLook>();

        [Header("Unlock sources")]
        public UnlockSourceLook[] UnlockSources = Array.Empty<UnlockSourceLook>();

        [Header("Locked")]
        [Range(0.2f, 0.7f)]
        [Tooltip("Tower picture brightness on a locked card.")]
        public float LockedBrightness = 0.5f;

        [Range(0.2f, 1f)]
        [Tooltip("Tower picture brightness on an event card (active / coming soon): rare exotic tech is shown off. Ended events use Locked Brightness.")]
        public float EventBrightness = 0.78f;

        [Range(0f, 1f)]
        public float LockedOverlayAlpha = 0.2f;

        [Header("Glow")]
        [Range(0f, 1f)]
        [Tooltip("Strength of the radial glow behind the tower and of the inner edge glow.")]
        public float GlowIntensity = 0.55f;

        [Range(0f, 0.4f)]
        [Tooltip("Blueprint grid / hex pattern opacity.")]
        public float BlueprintAlpha = 0.12f;

        [Range(0f, 0.4f)]
        public float ScanLineAlpha = 0.13f;

        [Header("Animation (seconds)")]
        [Min(0.05f)]
        public float PressDuration = 0.15f;

        [Min(0.05f)]
        public float SelectDuration = 0.18f;

        [Min(0.3f)]
        public float UpgradePulsePeriod = 1.2f;

        [Min(1f)]
        public float ScanDuration = 3.2f;

        [Tooltip("Degrees per second of the holographic ring under the tower.")]
        public float RingDegreesPerSecond = 18f;

        [Min(0.3f)]
        public float LegendaryPulsePeriod = 1.8f;

        [Min(0f)]
        [Tooltip("Delay between the press pop and opening the detail popup.")]
        public float OpenDelay = 0.12f;

        public Palette GetPalette(TowerRarity rarity)
        {
            switch (rarity)
            {
                case TowerRarity.Rare: return Rare;
                case TowerRarity.Epic: return Epic;
                case TowerRarity.Legendary: return Legendary;
                default: return Common;
            }
        }

        public ElementLook GetElement(TowerElement element)
        {
            ElementLook[] list = Elements ?? Array.Empty<ElementLook>();
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].Element == element)
                {
                    return list[i];
                }
            }

            return new ElementLook { Element = element, Color = Color.white };
        }

        public UnlockSourceLook GetUnlockSource(TowerUnlockSource source)
        {
            UnlockSourceLook[] list = UnlockSources ?? Array.Empty<UnlockSourceLook>();
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].Source == source)
                {
                    return list[i];
                }
            }

            return new UnlockSourceLook { Source = source, HowTo = "{0} {1}" };
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}

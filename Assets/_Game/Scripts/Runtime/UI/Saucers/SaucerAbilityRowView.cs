using AlienDefense.Meta.Saucers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Saucers
{
    /// <summary>One ability row of the Hangar info panel: star requirement badge (green 1 / purple 3 / gold 5), the
    /// ability's own icon, name, short description, lock, and a CONCEPT tag while abilities are not approved - a
    /// concept never looks active. Locked rows are dimmed but stay readable.</summary>
    public sealed class SaucerAbilityRowView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _accent;
        [SerializeField] private Image _badge;
        [SerializeField] private TMP_Text _badgeLabel;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private GameObject _lock;
        [SerializeField] private GameObject _conceptTag;

        public static Color TierColor(int stars) =>
            stars >= 5 ? new Color(1f, 0.75f, 0.2f) : stars >= 3 ? new Color(0.72f, 0.42f, 1f) : new Color(0.35f, 0.88f, 0.4f);

        public void Set(SaucerAbility ability, bool unlocked, bool conceptOnly)
        {
            Color tier = TierColor(ability.StarRequired);
            if (_accent != null) _accent.color = new Color(tier.r, tier.g, tier.b, 0.9f);
            if (_badge != null) _badge.color = tier;
            if (_badgeLabel != null) _badgeLabel.text = ability.StarRequired.ToString();
            if (_icon != null)
            {
                _icon.sprite = ability.Icon;
                _icon.enabled = ability.Icon != null;
            }

            if (_name != null) _name.text = ability.DisplayName;
            if (_description != null) _description.text = unlocked ? ability.Description : ability.Description + "\n<color=#9FB0D0>Unlocks at " + ability.StarRequired + " stars</color>";
            if (_lock != null) _lock.SetActive(!unlocked);
            if (_conceptTag != null) _conceptTag.SetActive(conceptOnly);
            if (_group != null) _group.alpha = unlocked ? 1f : 0.62f;
        }

#if UNITY_EDITOR
        public void EditorSetup(CanvasGroup group, Image accent, Image badge, TMP_Text badgeLabel, Image icon, TMP_Text name, TMP_Text description, GameObject lockIcon, GameObject concept)
        {
            _group = group; _accent = accent; _badge = badge; _badgeLabel = badgeLabel; _icon = icon; _name = name; _description = description; _lock = lockIcon; _conceptTag = concept;
        }
#endif
    }
}

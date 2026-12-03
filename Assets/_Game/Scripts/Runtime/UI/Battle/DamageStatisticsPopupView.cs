using System;
using System.Collections.Generic;
using System.Text;
using AlienDefense.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>The "Damage Statistics" popup: "All Damage: 60.1K" on top, then one row per damage source - icon,
    /// damage-type badge, name, upgrade stars, a share bar with the percent on it, and the damage value - biggest
    /// first. One instance per level, shared by the pause, victory and defeat panels; it draws over whichever opened
    /// it and closing it returns to that panel (the panel underneath is never touched).
    ///
    /// Display only. Animations run on unscaled time, so it works while the game is paused.</summary>
    public sealed class DamageStatisticsPopupView : MonoBehaviour
    {
        /// <summary>One row of the list.</summary>
        [Serializable]
        public struct StatRow
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text NameText;
            public TMP_Text PercentText;
            public TMP_Text ValueText;
            public Image Bar;

            [Tooltip("Optional. One image per upgrade tier, filled = reached.")]
            public Image[] Stars;

            [Tooltip("Optional. Damage-type badge before the name.")]
            public Image TypeIcon;
        }

        [SerializeField]
        [Tooltip("Full-screen group: fades the popup and, while open, takes every tap meant for the panel behind.")]
        private CanvasGroup _group;

        [SerializeField]
        private RectTransform _panel;

        [SerializeField]
        private TMP_Text _totalText;

        [SerializeField]
        private StatRow[] _rows = new StatRow[0];

        [SerializeField]
        [Tooltip("Optional. Shown when nothing has dealt damage yet.")]
        private GameObject _emptyLabel;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        [Tooltip("Optional. Tapping the dimmed area outside the panel closes it too.")]
        private Button _shadeButton;

        [SerializeField]
        [Tooltip("Optional. Scroll view of the rows; reset to the top on every open.")]
        private ScrollRect _scroll;

        [SerializeField]
        private Sprite _starSprite;

        [SerializeField]
        [Tooltip("Optional. Empty star; without it unreached stars are the filled sprite, dimmed.")]
        private Sprite _noStarSprite;

        [SerializeField]
        [Tooltip("Optional. Badge for sources without a tier (the UFO).")]
        private Sprite _untieredTypeIcon;

        [SerializeField]
        [Tooltip("Optional. Icon for sources without their own (the UFO and its skills).")]
        private Sprite _fallbackIcon;

        public event Action Closed;

        public bool IsOpen { get; private set; }

        private readonly List<StatRow> _pool = new List<StatRow>();
        private Tween _tween;
        private bool _wired;

        private void Awake()
        {
            Wire();
        }

        private void Wire()
        {
            if (_wired)
            {
                return;
            }

            _wired = true;
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_shadeButton != null)
            {
                _shadeButton.onClick.AddListener(Close);
            }
            _pool.Clear();
            _pool.AddRange(_rows);
        }

        /// <summary>Fills the list and plays the open animation over the current panel.</summary>
        public void Open(IReadOnlyList<DamageResultEntry> entries, float totalDamage)
        {
            Wire();
            Populate(entries ?? Array.Empty<DamageResultEntry>(), totalDamage);

            _tween?.Kill();
            gameObject.SetActive(true);
            transform.SetAsLastSibling(); // over whichever panel opened it
            IsOpen = true;

            if (_scroll != null)
            {
                _scroll.verticalNormalizedPosition = 1f;
            }

            if (_group != null)
            {
                _group.alpha = 0f;
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }

            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (_group != null)
            {
                sequence.Insert(0f, Fade(_group, 1f, 0.15f));
            }

            if (_panel != null)
            {
                _panel.localScale = Vector3.one * 0.85f;
                sequence.Insert(0f, _panel.DOScale(1.04f, 0.16f).SetEase(Ease.OutBack));
                sequence.Insert(0.16f, _panel.DOScale(1f, 0.09f));
            }

            _tween = sequence;
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _tween?.Kill();
            if (_group != null)
            {
                _group.blocksRaycasts = false;
                _group.interactable = false;
            }

            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (_group != null)
            {
                sequence.Insert(0f, Fade(_group, 0f, 0.14f));
            }

            if (_panel != null)
            {
                sequence.Insert(0f, _panel.DOScale(0.9f, 0.14f).SetEase(Ease.InQuad));
            }

            sequence.OnComplete(() => gameObject.SetActive(false));
            _tween = sequence;
            Closed?.Invoke();
        }

        /// <summary>Gone at once, no animation (the panel that opened it is closing).</summary>
        public void HideImmediate()
        {
            _tween?.Kill();
            bool wasOpen = IsOpen;
            IsOpen = false;
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.blocksRaycasts = false;
                _group.interactable = false;
            }

            gameObject.SetActive(false);
            if (wasOpen)
            {
                Closed?.Invoke();
            }
        }

        private void Populate(IReadOnlyList<DamageResultEntry> entries, float total)
        {
            if (_totalText != null)
            {
                _totalText.text = "All Damage: " + DamageLeadersView.FormatDamage(total);
            }

            EnsureRows(entries.Count);
            for (int i = 0; i < _pool.Count; i++)
            {
                StatRow row = _pool[i];
                bool used = i < entries.Count;
                if (row.Root != null)
                {
                    row.Root.SetActive(used);
                }

                if (!used)
                {
                    continue;
                }

                DamageResultEntry entry = entries[i];
                float share = DamageResultEntry.ShareOf(entry.Damage, total);

                if (row.NameText != null)
                {
                    row.NameText.text = ShortName(entry.Name);
                }

                if (row.PercentText != null)
                {
                    row.PercentText.text = Mathf.RoundToInt(share * 100f) + "%";
                }

                if (row.ValueText != null)
                {
                    row.ValueText.text = DamageLeadersView.FormatDamage(entry.Damage);
                }

                SetIcon(row.Icon, entry.Icon != null ? entry.Icon : _fallbackIcon);
                SetIcon(row.TypeIcon, entry.TypeIcon != null ? entry.TypeIcon : (entry.MaxStars == 0 ? _untieredTypeIcon : null));
                SetBar(row.Bar, share);
                PopulateStars(row.Stars, entry);
            }

            if (_emptyLabel != null)
            {
                _emptyLabel.SetActive(entries.Count == 0);
            }
        }

        /// <summary>More sources than rows built in the editor: clone the first row until there are enough. Clones
        /// are kept, so opening again never instantiates again.</summary>
        private void EnsureRows(int count)
        {
            if (_pool.Count >= count || _pool.Count == 0 || _pool[0].Root == null)
            {
                return;
            }

            StatRow template = _pool[0];
            Transform templateRoot = template.Root.transform;
            while (_pool.Count < count)
            {
                GameObject clone = Instantiate(template.Root, templateRoot.parent, false);
                clone.name = template.Root.name + "_" + (_pool.Count + 1);
                Transform cloneRoot = clone.transform;

                Image[] stars = null;
                if (template.Stars != null)
                {
                    stars = new Image[template.Stars.Length];
                    for (int s = 0; s < stars.Length; s++)
                    {
                        stars[s] = Counterpart(template.Stars[s], templateRoot, cloneRoot);
                    }
                }

                _pool.Add(new StatRow
                {
                    Root = clone,
                    Icon = Counterpart(template.Icon, templateRoot, cloneRoot),
                    NameText = Counterpart(template.NameText, templateRoot, cloneRoot),
                    PercentText = Counterpart(template.PercentText, templateRoot, cloneRoot),
                    ValueText = Counterpart(template.ValueText, templateRoot, cloneRoot),
                    Bar = Counterpart(template.Bar, templateRoot, cloneRoot),
                    Stars = stars,
                    TypeIcon = Counterpart(template.TypeIcon, templateRoot, cloneRoot),
                });
            }
        }

        /// <summary>The component in <paramref name="cloneRoot"/> sitting where <paramref name="original"/> sits
        /// under <paramref name="templateRoot"/>.</summary>
        internal static T Counterpart<T>(T original, Transform templateRoot, Transform cloneRoot) where T : Component
        {
            if (original == null)
            {
                return null;
            }

            var path = new StringBuilder();
            for (Transform cursor = original.transform; cursor != null && cursor != templateRoot; cursor = cursor.parent)
            {
                path.Insert(0, path.Length > 0 ? cursor.name + "/" : cursor.name);
            }

            Transform match = path.Length == 0 ? cloneRoot : cloneRoot.Find(path.ToString());
            return match != null ? match.GetComponent<T>() : null;
        }

        /// <summary>Stars are the tower's permanent upgrade tier - the only star-like rating the game has. A source
        /// without a tier (the UFO), or with more tiers than star images, hides them instead of inventing a rating.</summary>
        private void PopulateStars(Image[] stars, DamageResultEntry entry)
        {
            if (stars == null)
            {
                return;
            }

            bool show = entry.MaxStars > 0 && entry.MaxStars <= stars.Length && _starSprite != null;
            for (int i = 0; i < stars.Length; i++)
            {
                Image star = stars[i];
                if (star == null)
                {
                    continue;
                }

                star.gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                bool filled = i < entry.Stars;
                star.sprite = filled ? _starSprite : (_noStarSprite != null ? _noStarSprite : _starSprite);
                star.color = filled || _noStarSprite != null ? Color.white : new Color(0.25f, 0.25f, 0.25f, 0.8f);
            }
        }

        /// <summary>A Filled image takes fillAmount; a Sliced one (rounded bar) is stretched by its right anchor so the
        /// rounded ends stay intact, with a small minimum so a 1-2% source still shows a sliver of colour.</summary>
        private static void SetBar(Image bar, float share)
        {
            if (bar == null)
            {
                return;
            }

            share = Mathf.Clamp01(share);
            if (bar.type == Image.Type.Filled)
            {
                bar.fillAmount = share;
                return;
            }

            RectTransform rect = bar.rectTransform;
            bar.enabled = share > 0f;
            rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
            rect.anchorMax = new Vector2(share > 0f ? Mathf.Max(share, 0.04f) : 0f, rect.anchorMax.y);
        }

        /// <summary>"Mortar Tower" -> "Mortar": the row has the tower's picture next to it.</summary>
        private static string ShortName(string name)
        {
            const string suffix = " Tower";
            return name != null && name.EndsWith(suffix) ? name.Substring(0, name.Length - suffix.Length) : name;
        }

        private static void SetIcon(Image image, Sprite sprite)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private static Tween Fade(CanvasGroup group, float target, float duration)
        {
            return DOTween.To(() => group.alpha, value => group.alpha = value, target, duration);
        }

        private void OnDestroy()
        {
            _tween?.Kill();
            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(Close);
            }

            if (_shadeButton != null)
            {
                _shadeButton.onClick.RemoveListener(Close);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>HOW RANKING WORKS popup body: a level-points table, titled rule cards and one worked scoring example. All
    /// text comes from the presenter (built from the real LeaderboardConfig / formula); the view only lays it out. The
    /// cards live in a vertical layout inside a scroll view, the GOT IT button stays in the fixed footer.</summary>
    public sealed class RankingsHelpView : MonoBehaviour
    {
        [Serializable]
        public struct Section
        {
            public GameObject Root;
            public TMP_Text Title;
            public TMP_Text Body;
        }

        [Serializable]
        public struct PointCell
        {
            public GameObject Root;
            public TMP_Text Label;
            public TMP_Text Value;
        }

        [SerializeField] private TMP_Text _pointsTitle;
        [SerializeField] private PointCell[] _points = Array.Empty<PointCell>();
        [SerializeField] private Section[] _sections = Array.Empty<Section>();
        [SerializeField] private GameObject _exampleRoot;
        [SerializeField] private TMP_Text _exampleLabel;
        [SerializeField] private TMP_Text _exampleValue;
        [SerializeField] private ScrollRect _scroll;

        public int SectionCount => _sections.Length;

        public void SetLevelPoints(string title, IReadOnlyList<int> points)
        {
            if (_pointsTitle != null) _pointsTitle.text = title;
            for (int i = 0; i < _points.Length; i++)
            {
                bool show = points != null && i < points.Count;
                if (_points[i].Root != null) _points[i].Root.SetActive(show);
                if (!show) continue;
                if (_points[i].Label != null) _points[i].Label.text = "L" + (i + 1);
                if (_points[i].Value != null) _points[i].Value.text = points[i].ToString("N0");
            }
        }

        /// <summary>Card i (title + rich body); a null title hides the card.</summary>
        public void SetSection(int index, string title, string body)
        {
            if (index < 0 || index >= _sections.Length) return;
            Section s = _sections[index];
            bool show = !string.IsNullOrEmpty(title);
            if (s.Root != null) s.Root.SetActive(show);
            if (s.Title != null) s.Title.text = title ?? string.Empty;
            if (s.Body != null) s.Body.text = body ?? string.Empty;
        }

        /// <summary>The worked example shown under the run-score rule (computed by the real formula); null hides it.</summary>
        public void SetExample(string label, string value)
        {
            bool show = !string.IsNullOrEmpty(label);
            if (_exampleRoot != null) _exampleRoot.SetActive(show);
            if (_exampleLabel != null) _exampleLabel.text = label ?? string.Empty;
            if (_exampleValue != null) _exampleValue.text = value ?? string.Empty;
        }

        public string ExampleValue => _exampleValue != null ? _exampleValue.text : string.Empty;

        public string SectionBody(int index) => index >= 0 && index < _sections.Length && _sections[index].Body != null ? _sections[index].Body.text : string.Empty;

        public string SectionTitle(int index) => index >= 0 && index < _sections.Length && _sections[index].Title != null ? _sections[index].Title.text : string.Empty;

        public void ResetScroll()
        {
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        }
    }
}

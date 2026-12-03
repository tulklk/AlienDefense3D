using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>"TODAY'S GALACTIC OBJECTIVES" / "THIS WEEK'S OPERATIONS" block at the top of the Daily / Weekly tab: a
    /// radial energy ring (missions completed), summary lines (claims available, points, next capsule), CLAIM ALL and
    /// the Galactic Reward Track (MilestoneBarView). The ring eases to its value; idle otherwise.</summary>
    public sealed class MissionObjectivesHeaderView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Image _ringFill;
        [SerializeField] private TMP_Text _ringValue;
        [SerializeField] private TMP_Text _ringCaption;
        [SerializeField] private RectTransform _ringOrbit;
        [SerializeField] private TMP_Text _claimsLine;
        [SerializeField] private TMP_Text _nextLine;
        [SerializeField] private Button _claimAllButton;
        [SerializeField] private TMP_Text _claimAllLabel;
        [SerializeField] private MilestoneBarView _track;
        [SerializeField] private Image _accent;

        private float _shown;
        private float _target;
        private float _t;

        public event Action ClaimAllClicked;
        public MilestoneBarView Track => _track;

        private void Awake()
        {
            if (_claimAllButton != null) _claimAllButton.onClick.AddListener(() => ClaimAllClicked?.Invoke());
        }

        public void Set(string title, int completed, int total, string claimsLine, string nextLine, int claimable, string claimAllText, Color accent,
            string ringCaption = "DONE")
        {
            if (_title != null) _title.text = title;
            if (_ringValue != null) _ringValue.text = completed + "/" + total;
            if (_ringCaption != null) _ringCaption.text = ringCaption;
            if (_claimsLine != null) _claimsLine.text = claimsLine;
            if (_nextLine != null) _nextLine.text = nextLine;
            if (_claimAllButton != null)
            {
                _claimAllButton.gameObject.SetActive(claimable > 1);
                _claimAllButton.interactable = true;
            }

            if (_claimAllLabel != null) _claimAllLabel.text = claimAllText;
            if (_accent != null) _accent.color = accent;
            if (_ringFill != null) _ringFill.color = accent;
            _target = total > 0 ? Mathf.Clamp01((float)completed / total) : 0f;
        }

        public void SetClaimAllBusy(bool busy)
        {
            if (_claimAllButton != null) _claimAllButton.interactable = !busy;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            if (!Mathf.Approximately(_shown, _target))
            {
                _shown = Mathf.MoveTowards(_shown, _target, dt * 1.5f);
                if (_ringFill != null) _ringFill.fillAmount = _shown;
            }

            if (_ringOrbit != null) _ringOrbit.localRotation = Quaternion.Euler(0f, 0f, -_t * 25f);
        }
    }
}

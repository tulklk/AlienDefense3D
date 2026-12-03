using System;
using AlienDefense.LiveOps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>End of a mode battle (instantiated into the level from GameModeCatalog.ResultPanelPrefab): outcome, the battle
    /// numbers, then the SERVER result once galactic_events answered (score, best, milestones reached, completion reward actually
    /// granted). Nothing is shown as earned before the server says so; offline shows "saved - will sync" (the finish is stored
    /// and re-sent). One button: back to the Event Center.</summary>
    public sealed class ModeResultPanelView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _outcome;
        [SerializeField] private TextMeshProUGUI _stats;
        [SerializeField] private TextMeshProUGUI _score;
        [SerializeField] private TextMeshProUGUI _best;
        [SerializeField] private GameObject _newBest;
        [SerializeField] private TextMeshProUGUI _status;
        [SerializeField] private GameObject _rewardsRow;
        [SerializeField] private TextMeshProUGUI _coins;
        [SerializeField] private TextMeshProUGUI _gems;
        [SerializeField] private TextMeshProUGUI _xp;
        [SerializeField] private TextMeshProUGUI _milestones;
        [SerializeField] private Button _continue;
        [SerializeField] private GameObject _spinner;

        public event Action ContinueClicked;

        private void Awake()
        {
            if (_continue != null) _continue.onClick.AddListener(() => ContinueClicked?.Invoke());
        }

        public void Show(string title, ModeBattleReport report, bool victory, bool practice)
        {
            if (_root != null) _root.SetActive(true);
            if (_title != null)
            {
                _title.richText = false;
                _title.text = title;
            }

            if (_outcome != null)
            {
                _outcome.text = victory ? "VICTORY!" : report.Outcome == "timeout" ? "TIME UP" : "BATTLE OVER";
                _outcome.color = victory ? new Color(1f, 0.86f, 0.25f) : new Color(0.62f, 0.86f, 1f);
            }

            int s = Mathf.Max(0, report.Seconds);
            if (_stats != null)
            {
                _stats.text = "Waves cleared  " + report.WavesCleared + "\nZombies defeated  " + report.Kills + "\nTime  " + (s / 60) + ":" + (s % 60).ToString("00") +
                    (report.Objectives.Count > 0 ? "\nObjectives  " + report.Objectives.Count : string.Empty);
            }

            if (_score != null) _score.text = report.EstimatedScore.ToString("N0");
            if (_best != null) _best.text = string.Empty;
            if (_newBest != null) _newBest.SetActive(false);
            if (_rewardsRow != null) _rewardsRow.SetActive(false);
            if (_milestones != null) _milestones.text = string.Empty;
            SetStatus(practice ? "Practice battle - no rewards" : "Sending result...", !practice);
        }

        public void ShowServerResult(BattleResultDto result)
        {
            if (result == null) return;
            if (_score != null) _score.text = result.score.ToString("N0");
            if (_best != null) _best.text = "BEST " + result.best.ToString("N0");
            if (_newBest != null) _newBest.SetActive(result.newBest);
            bool reward = result.hasGrant && result.grant != null && (result.grant.coins > 0 || result.grant.gems > 0 || result.grant.xp > 0);
            if (_rewardsRow != null) _rewardsRow.SetActive(reward);
            if (reward)
            {
                SetAmount(_coins, result.grant.coins);
                SetAmount(_gems, result.grant.gems);
                SetAmount(_xp, result.grant.xp);
            }

            if (_milestones != null)
            {
                int count = result.milestonesReached != null ? result.milestonesReached.Count : 0;
                _milestones.text = count > 0 ? count + " NEW MILESTONE" + (count > 1 ? "S" : string.Empty) + " - CLAIM IN THE EVENT CENTER" :
                    result.firstClear ? "FIRST CLEAR!" : string.Empty;
            }

            SetStatus(reward ? "Rewards added" : "Result saved", false);
        }

        public void ShowOffline(string reason)
        {
            SetStatus(reason == "session_expired" ? "This battle ended after the event closed - no rewards" :
                reason == "invalid_result" ? "Result could not be verified - no rewards" :
                "Saved - it will sync when you are online", false);
        }

        private static void SetAmount(TextMeshProUGUI label, int amount)
        {
            if (label == null) return;
            label.transform.parent.gameObject.SetActive(amount > 0);
            label.text = "+" + amount.ToString("N0");
        }

        private void SetStatus(string text, bool busy)
        {
            if (_status != null) _status.text = text;
            if (_spinner != null) _spinner.SetActive(busy);
        }

        public bool TryHandleBack()
        {
            if (_root == null || !_root.activeSelf) return false;
            ContinueClicked?.Invoke();
            return true;
        }
    }
}

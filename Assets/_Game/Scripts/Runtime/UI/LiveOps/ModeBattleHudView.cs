using System.Text;
using AlienDefense.LiveOps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Mode battle HUD (instantiated into the level by LevelCompositionRoot from GameModeCatalog.BattleHudPrefab): mode
    /// title, wave counter, live score estimate, survival / limit timer, kills, towers left, Boss Hunt phase + health bar with
    /// shield marker, Cosmic Treasure objectives and a telegraph banner for boss attacks. Refreshes 5 times a second (no
    /// per-frame string building). Shown above the campaign HUD, input-transparent.</summary>
    public sealed class ModeBattleHudView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _wave;
        [SerializeField] private TextMeshProUGUI _score;
        [SerializeField] private TextMeshProUGUI _timer;
        [SerializeField] private TextMeshProUGUI _kills;
        [SerializeField] private TextMeshProUGUI _towers;
        [SerializeField] private GameObject _bossPanel;
        [SerializeField] private TextMeshProUGUI _bossTitle;
        [SerializeField] private TextMeshProUGUI _bossPhase;
        [SerializeField] private Image _bossFill;
        [SerializeField] private GameObject _bossShield;
        [SerializeField] private GameObject _objectivesPanel;
        [SerializeField] private TextMeshProUGUI _objectives;
        [SerializeField] private GameObject _telegraph;
        [SerializeField] private TextMeshProUGUI _telegraphText;
        [SerializeField, Tooltip("Hidden while the game is paused (the pause panel sits below this canvas).")] private CanvasGroup _group;

        private readonly StringBuilder _sb = new StringBuilder(160);
        private GameModeRuntime _runtime;
        private float _nextRefresh;
        private float _telegraphUntil;

        public void Bind(GameModeRuntime runtime)
        {
            _runtime = runtime;
            if (runtime == null) return;
            if (_title != null)
            {
                _title.richText = false;
                _title.text = !string.IsNullOrEmpty(runtime.Ticket.EventTitle) ? runtime.Ticket.EventTitle : runtime.Mode.Title;
            }

            bool boss = runtime.Mode.BossHunt != null && runtime.Mode.Kind == GameModeKind.BossHunt;
            if (_bossPanel != null) _bossPanel.SetActive(false);
            if (_bossTitle != null && runtime.Mode.BossHunt != null) _bossTitle.text = runtime.Mode.BossHunt.Title;
            if (_objectivesPanel != null) _objectivesPanel.SetActive(runtime.Mode.Objectives.Length > 0);
            if (_telegraph != null) _telegraph.SetActive(false);
            if (_towers != null) _towers.gameObject.SetActive(runtime.Rules.MaxTowers > 0);
            if (_timer != null) _timer.gameObject.SetActive(runtime.HasTimeLimit || runtime.Mode.Kind == GameModeKind.EndlessSurvival || runtime.Mode.Kind == GameModeKind.ZombieInvasion);
            if (runtime.Boss != null)
            {
                runtime.Boss.Telegraphed += HandleTelegraph;
                runtime.Boss.PhaseChanged += HandlePhase;
            }

            if (_wave != null) _wave.gameObject.SetActive(!boss || runtime.TotalWaves > 0);
            Refresh();
        }

        private void HandleTelegraph(string text, float seconds)
        {
            if (_telegraph == null) return;
            _telegraph.SetActive(true);
            if (_telegraphText != null)
            {
                _telegraphText.richText = false;
                _telegraphText.text = text;
            }

            _telegraphUntil = Time.unscaledTime + Mathf.Clamp(seconds, 1.5f, 6f);
        }

        private void HandlePhase(string title)
        {
            if (_bossPhase != null) _bossPhase.text = title;
            HandleTelegraph(title, 2.5f);
        }

        private void Update()
        {
            if (_runtime == null) return;
            if (_group != null) _group.alpha = Time.timeScale > 0f && !_runtime.IsEnded ? 1f : 0f;
            if (_telegraph != null && _telegraph.activeSelf && Time.unscaledTime >= _telegraphUntil) _telegraph.SetActive(false);
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        private void Refresh()
        {
            GameModeRuntime r = _runtime;
            if (_wave != null)
            {
                _wave.text = r.TotalWaves > 0 ? "WAVE " + Mathf.Min(r.CurrentWave, r.TotalWaves) + "/" + r.TotalWaves : "WAVE " + r.CurrentWave;
            }

            if (_kills != null) _kills.text = r.Kills.ToString();
            if (_score != null)
            {
                var estimate = new ModeBattleReport { WavesCleared = r.WavesCleared, Kills = r.Kills, BossHpPercent = r.Boss != null ? r.Boss.BossHealthPercent : 100, BaseHpPercent = 100 };
                _score.text = GameModeRuntime.EstimateScore(r.Mode.Kind, estimate, false, r.TimeLeft).ToString("N0");
            }

            if (_timer != null && _timer.gameObject.activeSelf)
            {
                float seconds = r.HasTimeLimit ? r.TimeLeft : r.Elapsed;
                int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
                _timer.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            }

            if (_towers != null && r.Rules.MaxTowers > 0) _towers.text = "TOWERS " + Mathf.Max(0, r.TowersLeft) + " LEFT";
            if (r.Boss != null && _bossPanel != null)
            {
                bool show = r.Boss.BossSpawned && !r.Boss.BossDefeated;
                if (_bossPanel.activeSelf != show) _bossPanel.SetActive(show);
                if (show && _bossFill != null) _bossFill.fillAmount = r.Boss.BossHealthPercent / 100f;
                if (show && _bossShield != null && _bossShield.activeSelf != r.Boss.ShieldActive) _bossShield.SetActive(r.Boss.ShieldActive);
            }

            if (_objectives != null && r.Mode.Objectives.Length > 0)
            {
                _sb.Clear();
                foreach (CosmicObjective o in r.Mode.Objectives)
                {
                    Vector2Int p = r.ObjectiveProgress(o);
                    bool done = o.Kind == CosmicObjectiveKind.BaseHpAtLeast ? p.x >= p.y : p.x >= p.y && p.y > 0;
                    if (_sb.Length > 0) _sb.Append('\n');
                    _sb.Append(done ? "[DONE] " : "[  ] ").Append(o.Label);
                    if (o.Kind != CosmicObjectiveKind.BaseHpAtLeast) _sb.Append("  ").Append(p.x).Append('/').Append(p.y);
                }

                _objectives.richText = false;
                _objectives.SetText(_sb);
            }
        }

        private void OnDestroy()
        {
            if (_runtime != null && _runtime.Boss != null)
            {
                _runtime.Boss.Telegraphed -= HandleTelegraph;
                _runtime.Boss.PhaseChanged -= HandlePhase;
            }
        }
    }
}

using System;
using System.IO;
using System.Reflection;
using System.Text;
using AlienDefense.Building;
using AlienDefense.Core;
using AlienDefense.Input;
using AlienDefense.Pickups;
using AlienDefense.Player;
using AlienDefense.UI;
using AlienDefense.UI.MainMenu;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.QA
{
    /// <summary>Editor-only gameplay QA bot (Mail 6.0, owner-approved for DEVELOPMENT QA accounts). It plays campaign levels
    /// through the SAME inputs a player has and nothing else:
    ///  - a virtual joystick (an IPlayerInput the bot steers) drives the UFO; the tractor beam absorbs Energy as usual;
    ///  - hovering over a build node charges it as usual; when the Choose Tower popup opens it taps an affordable card
    ///    (the presenter's own tap handler re-checks the Energy);
    ///  - the x2 speed button, the menu Start button and the result Next button.
    /// It never touches stats, difficulty, Energy, waves, saves or results. The isolation gate refuses any environment other
    /// than development and any player other than the expected QA player. Never part of a build (Editor assembly).</summary>
    [InitializeOnLoad]
    public static class CampaignQaBot
    {
        private const string RunKey = "CampaignQaBot.Run";

        // ---- safety limits (Mail 7.0, after the 2026-12-01 quit loop that spent VoidPilot's development Energy) ----
        /// <summary>Accounts the bot may play without an explicit owner opt-in: isolated development QA fixtures only.</summary>
        private static readonly System.Collections.Generic.HashSet<string> Allowlist = new System.Collections.Generic.HashSet<string> { "CzsGerrnzoQMOciZZ2cJH5DIChy1" };
        private const int MaxStartsPerStep = 3;          // win retries per plan step
        private const int MaxActionsPerBattle = 400;     // card + skill taps in one battle
        private const double MaxBattleSeconds = 55 * 60; // real time
        private const double MaxLoadSeconds = 30;        // Start tapped but no battle -> stop, never tap again
        private static int _starts, _actions;
        private static double _startTappedAt;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static string _expected;
        private static string[] _plan;
        private static int _planIndex;
        private static int _attempts;
        private static string _phase = "menu";
        private static double _at, _deadline, _nextLog, _levelStart;
        private static readonly StringBuilder Report = new StringBuilder();
        private static string _reportPath;
        private static BotInput _botInput;
        private static PlayerMovement _movement;
        private static int _builds;
        private static Vector3 _lastPos;
        private static double _stuckSince;
        private static AlienDefense.Common.LevelBounds _bounds;
        private static float _beam = 1f;
        private static int _targetId;
        private static double _targetSince;
        private static float _targetBest;
        private static readonly System.Collections.Generic.HashSet<int> Unreachable = new System.Collections.Generic.HashSet<int>();

        static CampaignQaBot()
        {
            string saved = SessionState.GetString(RunKey, string.Empty);
            if (string.IsNullOrEmpty(saved)) return;
            string[] p = saved.Split('|');
            _expected = p[0];
            _plan = p[1].Split(',');
            _planIndex = int.Parse(p[2]);
            _attempts = int.Parse(p[3]);
            _starts = p.Length > 4 ? int.Parse(p[4]) : 0;
            _reportPath = "Logs/CampaignQa/run.txt";
            if (File.Exists(_reportPath)) Report.Append(File.ReadAllText(_reportPath));
            _phase = "menu";
            _at = EditorApplication.timeSinceStartup + 3;
            _deadline = EditorApplication.timeSinceStartup + 3600;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        /// <param name="plan">Comma-separated catalog indices to win in order, e.g. "0,1" = Level 1 then Level 2.</param>
        public static void Run(string expectedPlayerId, string plan) => Run(expectedPlayerId, plan, false);

        /// <param name="ownerApprovedAccount">true only when the owner approved this run on an account outside the QA allowlist.</param>
        public static void Run(string expectedPlayerId, string plan, bool ownerApprovedAccount)
        {
            if (!Allowlist.Contains(expectedPlayerId) && !ownerApprovedAccount)
            {
                Debug.LogError("[CampaignQaBot] refused: " + expectedPlayerId + " is not an isolated QA account (allowlist) and no owner approval was passed");
                return;
            }

            _starts = 0;
            _expected = expectedPlayerId;
            _plan = plan.Split(',');
            _planIndex = 0;
            _attempts = 0;
            _phase = "menu";
            Directory.CreateDirectory("Logs/CampaignQa");
            _reportPath = "Logs/CampaignQa/run.txt";
            Report.Clear();
            File.WriteAllText(_reportPath, string.Empty);
            Save();
            _at = EditorApplication.timeSinceStartup + 3;
            _deadline = EditorApplication.timeSinceStartup + 3600;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }

        private static void Save() => SessionState.SetString(RunKey, _expected + "|" + string.Join(",", _plan) + "|" + _planIndex + "|" + _attempts + "|" + _starts);

        private static void Log(string line)
        {
            Report.AppendLine(DateTime.UtcNow.ToString("HH:mm:ss") + "  " + line);
            File.WriteAllText(_reportPath, Report.ToString());
        }

        private static void Shot(string name)
        {
            Directory.CreateDirectory("Docs/Mail/Review/CampaignQa");
            ScreenCapture.CaptureScreenshot("Docs/Mail/Review/CampaignQa/" + name + ".png");
            Log("screenshot CampaignQa/" + name + ".png");
        }

        private static void Finish(string line)
        {
            Log(line);
            Log("DONE");
            SessionState.EraseString(RunKey);
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now > _deadline) { Finish("TIMEOUT in phase " + _phase); return; }
            if (!EditorApplication.isPlaying || now < _at) return;
            var appRoot = UnityEngine.Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            ApplicationServices services = appRoot != null ? appRoot.Services : null;
            if (services == null || services.PlayerAuthentication == null) return;
            var auth = services.PlayerAuthentication;
            if (string.IsNullOrEmpty(auth.PlayerId)) return;
            if (auth.EnvironmentName != AlienDefense.Online.UgsEnvironment.Development || auth.PlayerId != _expected)
            {
                Finish("ABORT: signed in to '" + auth.EnvironmentName + "' as ..." + Tail(auth.PlayerId) + " (expected development ..." + Tail(_expected) + ")");
                return;
            }

            var level = UnityEngine.Object.FindFirstObjectByType<LevelCompositionRoot>();
            try
            {
                if (level == null) TickMenu(services, now);
                else TickLevel(services, level, now);
            }
            catch (Exception e)
            {
                Log("bot exception (logged, play continues): " + e.GetType().Name + ": " + e.Message); // never trigger Error Pause
                _at = now + 0.5;
            }
        }

        // ------------------------------------------------------------------ main menu

        private static void TickMenu(ApplicationServices services, double now)
        {
            if (_planIndex >= _plan.Length)
            {
                var p = services.PlayerProfileService;
                Log("plan complete: highest unlocked " + p.HighestUnlockedLevelId + ", play energy " + (services.PlayEnergy != null ? services.PlayEnergy.GetCurrent(DateTime.UtcNow).ToString() : "?") +
                    ", Gems " + p.Gems + (services.Wallet != null ? " (wallet " + services.Wallet.Status + " SERVER " + services.Wallet.Gems + ")" : ""));
                Shot("menu_after_plan");
                Finish("environment=development player=..." + Tail(_expected));
                return;
            }

            if (_phase == "loading")
            {
                // a Start tap that did not open a battle (no Energy, refused ticket, load error): never tap again
                if (now - _startTappedAt > MaxLoadSeconds) { Shot("stop_no_battle"); Finish("STOP: Start did not open a battle within " + MaxLoadSeconds + " s - nothing retried"); }
                return;
            }

            var select = UnityEngine.Object.FindFirstObjectByType<MainMenuLevelSelectionPresenter>();
            if (select == null || services.SceneTransition == null || services.SceneTransition.IsTransitioning) return;
            DismissOnboarding();
            if (_plan[_planIndex].StartsWith("ev:", StringComparison.Ordinal)) { TickEventMenu(services, _plan[_planIndex].Substring(3), now); return; }
            bool quit = _plan[_planIndex].StartsWith("quit:", StringComparison.Ordinal);
            int index = int.Parse(quit ? _plan[_planIndex].Substring(5) : _plan[_planIndex]);
            if (_phase != "menu_starting")
            {
                var prof = services.PlayerProfileService;
                Log("menu: plan step " + (_planIndex + 1) + "/" + _plan.Length + " -> catalog index " + index + "; highest unlocked " + prof.HighestUnlockedLevelId +
                    "; Gems " + prof.Gems + (services.Wallet != null ? " (wallet " + services.Wallet.Status + " SERVER " + services.Wallet.Gems + ")" : "") +
                    "; coins " + prof.MetaCurrency);
                select.SelectLevel(index);
                _phase = "menu_starting";
                _at = now + 1.5;
                return;
            }

            if (services.Wallet != null && services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading) return; // wait for the wallet (server energy)
            if (_starts >= _plan.Length * MaxStartsPerStep) { Finish("STOP: start budget used (" + _starts + " starts)"); return; }
            _starts++;
            _startTappedAt = now;
            _actions = 0;
            Save();
            Shot("menu_before_level" + (index + 1) + "_try" + (_attempts + 1));
            typeof(MainMenuLevelSelectionPresenter).GetMethod("HandlePlayClicked", Private).Invoke(select, null); // = tap Start
            Log("tapped Start (level index " + index + ", attempt " + (_attempts + 1) + ")");
            _phase = "loading";
            _at = now + 3;
        }

        // ------------------------------------------------------------------ Event Center (normal UI flow: open, pick the event, tap Start)

        private static double _evSince;

        private static void TickEventMenu(ApplicationServices services, string eventId, double now)
        {
            var center = UnityEngine.Object.FindFirstObjectByType<AlienDefense.UI.LiveOps.EventCenterPresenter>(FindObjectsInactive.Include);
            var hub = services.LiveOps;
            if (center == null || hub == null || hub.Events == null) { Finish("STOP: no Event Center in this build/scene"); return; }
            var prof = services.PlayerProfileService;
            if (_phase != "ev_wait")
            {
                Log("menu: plan step " + (_planIndex + 1) + "/" + _plan.Length + " -> EVENT " + eventId + "; Gems " + prof.Gems +
                    (services.Wallet != null ? " (wallet " + services.Wallet.Status + " SERVER " + services.Wallet.Gems + " rev " + services.Wallet.Revision + ")" : "") + "; coins " + prof.MetaCurrency);
                center.Open(); // = tap the Events button
                _phase = "ev_wait";
                _evSince = now;
                _at = now + 2;
                return;
            }

            AlienDefense.LiveOps.EventDto e = null;
            if (hub.Events.State != null && hub.Events.State.events != null)
            {
                foreach (var x in hub.Events.State.events) if (x != null && x.eventId == eventId) e = x;
            }

            if (e == null)
            {
                if (now - _evSince > 20) Finish("STOP: event '" + eventId + "' not in the server list");
                return;
            }

            Log("event " + e.eventId + " instance " + e.instanceId + " state " + e.state + " attemptsLeft " + e.attemptsLeft + " energyCost " + e.energyCost);
            Shot("event_" + eventId + "_list");
            const BindingFlags P = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(AlienDefense.UI.LiveOps.EventCenterPresenter).GetMethod("OpenDetail", P).Invoke(center, new object[] { e.instanceId }); // = tap the card
            typeof(AlienDefense.UI.LiveOps.EventCenterPresenter).GetMethod("HandleStart", P).Invoke(center, null); // = tap START (server books the ticket)
            _starts++;
            _startTappedAt = now;
            _actions = 0;
            Save();
            Log("tapped Start on " + eventId);
            _phase = "loading";
            _at = now + 4;
        }

        // ------------------------------------------------------------------ battle

        private static void TickLevel(ApplicationServices services, LevelCompositionRoot level, double now)
        {
            if (level.GameFlow == null) return;
            GameState state = level.GameFlow.CurrentState;
            if (_phase == "loading" || _phase == "menu" || _phase == "menu_starting")
            {
                if (state != GameState.PreparingWave && state != GameState.PlayingWave) return;
                _phase = "battle";
                _builds = 0;
                _levelStart = now;
                _botInput = null;
                level.GameSpeed?.SetSpeed(2); // the x2 speed button every player has
                Log("battle started: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ", base HP " + level.BaseHealth?.CurrentHealth + "/" + level.BaseHealth?.MaxHealth +
                    ", speed x" + level.GameSpeed?.CurrentSpeed);
                Shot(PlanLabel() + "_try" + (_attempts + 1) + "_start");
                if (_plan[_planIndex].StartsWith("quit:", StringComparison.Ordinal))
                {
                    var ui0 = UnityEngine.Object.FindFirstObjectByType<GameStateUIController>();
                    typeof(GameStateUIController).GetMethod("HandleMainMenuClicked", Private).Invoke(ui0, null); // = Pause -> Main Menu (surrender: a defeat grants nothing)
                    Log("left the battle via Pause -> Main Menu (entry Energy spent, nothing granted)");
                    _planIndex++; // the menu is loaded straight away (no result screen): this step is done - never start it again
                    _attempts = 0;
                    Save();
                    _phase = "menu";
                    _at = now + 4;
                    return;
                }
            }

            if (_phase == "battle" && (state == GameState.Victory || state == GameState.Defeat))
            {
                bool win = state == GameState.Victory;
                Release();
                Log((win ? "VICTORY" : "DEFEAT") + " after " + (now - _levelStart).ToString("0") + " s real time; towers built " + _builds + "; base HP " +
                    level.BaseHealth?.CurrentHealth + "/" + level.BaseHealth?.MaxHealth);
                Shot(PlanLabel() + "_try" + (_attempts + 1) + (win ? "_victory" : "_defeat"));
                _phase = win ? "result_win" : "result_loss";
                _at = now + 6; // let the result screen submit / show the reward
                return;
            }

            if (_phase == "result_win" || _phase == "result_loss")
            {
                bool win = _phase == "result_win";
                var modePanel = UnityEngine.Object.FindFirstObjectByType<AlienDefense.UI.LiveOps.ModeResultPanelView>(FindObjectsInactive.Include);
                var root = modePanel != null ? (GameObject)typeof(AlienDefense.UI.LiveOps.ModeResultPanelView).GetField("_root", Private).GetValue(modePanel) : null;
                if (root != null && root.activeInHierarchy)
                {
                    Shot("event_result_panel");
                    var cont = (UnityEngine.UI.Button)typeof(AlienDefense.UI.LiveOps.ModeResultPanelView).GetField("_continue", Private).GetValue(modePanel);
                    if (cont == null || !cont.interactable) return; // the result is still being submitted
                    cont.onClick.Invoke(); // = tap CONTINUE
                    Log("tapped Continue on the event result");
                    win = true; // an event attempt is done whatever the outcome (attempts are limited: never retried)
                }
                else
                {
                    var ui = UnityEngine.Object.FindFirstObjectByType<GameStateUIController>();
                    if (ui == null) return;
                    typeof(GameStateUIController).GetMethod(win ? "HandleVictoryNextClicked" : "HandleDefeatNextClicked", Private).Invoke(ui, null); // = tap Next
                }
                if (win) { _planIndex++; _attempts = 0; }
                else if (_plan[_planIndex].StartsWith("quit:", StringComparison.Ordinal)) { _planIndex++; _attempts = 0; } // a planned quit is done
                else if (++_attempts >= 3) { Save(); Finish("STOP: 3 defeats on plan step " + (_planIndex + 1)); return; }
                Save();
                _phase = "menu";
                _at = now + 4;
                return;
            }

            if (_phase != "battle") return;
            if (now - _levelStart > MaxBattleSeconds) { Release(); Finish("STOP: battle exceeded " + MaxBattleSeconds + " s real time"); return; }
            if (_actions > MaxActionsPerBattle) { Release(); Finish("STOP: " + _actions + " actions in one battle"); return; }
            if (state == GameState.Paused) return;
            Steer(level, now);
        }

        private static void Steer(LevelCompositionRoot level, double now)
        {
            if (_botInput == null)
            {
                _movement = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
                if (_movement == null) return;
                FieldInfo f = typeof(PlayerMovement).GetField("_input", Private);
                _botInput = new BotInput { Original = (IPlayerInput)f.GetValue(_movement) };
                _bounds = (AlienDefense.Common.LevelBounds)typeof(PlayerMovement).GetField("_levelBounds", Private).GetValue(_movement);
                var beam = UnityEngine.Object.FindFirstObjectByType<UFOTractorBeamController>();
                _beam = beam != null ? Mathf.Max(0.5f, beam.AttractionRadius) : 1f;
                Unreachable.Clear();
                _grid = null;
                _gridLogs = 0;
                Learned.Clear();
                _learnLogs = 0;
                _path = null;
                _pathFor = 0;
                f.SetValue(_movement, _botInput);
                Log("virtual joystick attached (keyboard / touch input replaced for this battle)");
            }

            var choice = UnityEngine.Object.FindFirstObjectByType<TowerChoicePresenter>();
            if (choice != null && choice.IsShowing)
            {
                _botInput.Move = Vector2.zero;
                TapAffordableCard(choice);
                return;
            }

            var skills = UnityEngine.Object.FindFirstObjectByType<SkillChoicePresenter>();
            if (skills != null && TrySkillPick(skills))
            {
                _botInput.Move = Vector2.zero;
                return;
            }

            if (Time.timeScale <= 0.001f)
            {
                _botInput.Move = Vector2.zero; // another popup holds the game: never count this as "stuck"
                _progressAt = 0;
                _targetSince = now;
                return;
            }

            Vector3 ufo = _movement.transform.position;
            if (_grid == null || now > _gridAt)
            {
                var cc = _movement.GetComponent<CharacterController>();
                _grid = new BotNavGrid(_bounds, _movement.transform, ufo.y, cc != null ? cc.radius : 0.8f);
                foreach (Vector3 b in Learned) _grid.Block(b, 1.0f); // keep what the UFO learned the hard way
                _gridAt = now + 30; // towers / enemies change the free space: rebuild now and then
                Unreachable.Clear(); // a target given up on gets another chance on the new grid
                if (_gridLogs++ < 2) Log("nav grid " + _grid.Width + "x" + _grid.Height + ", free cells " + _grid.FreeCells);
            }

            int energy = level.EnergyWallet != null ? level.EnergyWallet.CurrentEnergy : 0;
            int cheapest = choice != null ? choice.CheapestBuildCost() : 10;
            Component goal = null;
            string why = "";
            if (energy >= cheapest)
            {
                goal = Reachable(UnityEngine.Object.FindObjectsByType<BuildNode>(FindObjectsSortMode.None), ufo, n => n.State == BuildNodeState.Available, 1.8f, now);
                if (goal != null) why = "node";
                if (goal == null)
                {
                    // every free node is built: charge an existing tower to upgrade it (same channel mechanic as building)
                    goal = Reachable(UnityEngine.Object.FindObjectsByType<BuildNode>(FindObjectsSortMode.None), ufo,
                        n => n.State == BuildNodeState.Occupied && n.CurrentTower != null && !n.CurrentTower.IsMaxLevel, 1.8f, now);
                    if (goal != null) why = "upgrade";
                }
            }

            if (goal == null && (level.EnergyWallet == null || !level.EnergyWallet.IsFull)) // a full wallet cannot absorb more
            {
                goal = Reachable(UnityEngine.Object.FindObjectsByType<EnergyPickupController>(FindObjectsSortMode.None), ufo, p => p.IsAbsorbable, Mathf.Max(0.6f, _beam * 0.8f), now);
                if (goal != null) why = "energy";
            }

            Vector2 move = Vector2.zero;
            if (goal != null)
            {
                Track(goal.GetInstanceID(), goal.transform.position - ufo, now);
                Vector3 aim = goal.transform.position;
                if (_path != null)
                {
                    while (_wp < _path.Count - 1 && Flat(_path[_wp] - ufo) < 0.9f) _wp++;
                    if (_wp < _path.Count - 1 || Flat(_path[_path.Count - 1] - ufo) > 0.5f) aim = _path[_wp];
                }

                Vector3 d = aim - ufo;
                d.y = 0f;
                float stop = why == "energy" ? 0.3f : 0.5f;
                if (Flat(goal.transform.position - ufo) > stop) move = CameraRelative(d.normalized) * Mathf.Clamp01(d.magnitude / 1.5f + 0.45f);
            }

            // learn: steering but no progress toward the aim for 1.5 s -> the cells just ahead are blocked in reality; replan
            if (false && move.sqrMagnitude > 0.01f && goal != null) // disabled: it mislabelled pauses / pickup pulls as blockers
            {
                Vector3 aimNow = _path != null && _wp < _path.Count ? _path[_wp] : goal.transform.position;
                float dist = Flat(aimNow - ufo);
                if (_progressAt <= 0 || dist < _progressBest - 0.2f) { _progressBest = dist; _progressAt = now; }
                else if (now - _progressAt > 1.5)
                {
                    Vector3 ahead = aimNow - ufo; ahead.y = 0f;
                    Vector3 blocked = ufo + ahead.normalized * 1.2f;
                    Learned.Add(blocked);
                    _grid.Block(blocked, 1.0f);
                    _pathFor = 0;
                    _progressAt = 0;
                    if (_learnLogs++ < 20) Log("learned a blocked spot at " + blocked.ToString("F1") + " (no progress), replanning");
                }
            }
            else _progressAt = 0;

            _lastPos = ufo;
            _botInput.Move = move;
            if (now > _nextLog)
            {
                _nextLog = now + 15;
                var waves = UnityEngine.Object.FindFirstObjectByType<AlienDefense.Waves.WaveController>();
                Log("t+" + (now - _levelStart).ToString("0") + "s wave " + (waves != null ? waves.CurrentWaveNumber + "/" + waves.TotalWaveCount : "?") + " energy " + energy + "/" +
                    level.EnergyWallet?.MaxEnergy + " base " + level.BaseHealth?.CurrentHealth + "/" + level.BaseHealth?.MaxHealth + " towers " + _builds + " target " + (why == "" ? "idle" : why));
            }
        }

        private static BotNavGrid _grid;
        private static readonly System.Collections.Generic.List<Vector3> Learned = new System.Collections.Generic.List<Vector3>();
        private static double _progressAt;
        private static float _progressBest;
        private static int _learnLogs;
        private static double _gridAt;
        private static int _gridLogs;
        private static System.Collections.Generic.List<Vector3> _path;
        private static int _pathFor, _wp;
        private static double _pathAt;

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>Nearest candidates by distance, first one with a flyable path (A* on the nav grid) wins; keeps that path.</summary>
        private static T Reachable<T>(T[] all, Vector3 ufo, Func<T, bool> ok, float goalRadius, double now) where T : Component
        {
            var list = new System.Collections.Generic.List<T>();
            foreach (T c in all) if (c != null && c.gameObject.activeInHierarchy && ok(c) && !Unreachable.Contains(c.GetInstanceID()) && Reachable(c.transform.position)) list.Add(c);
            list.Sort((x, y) => (x.transform.position - ufo).sqrMagnitude.CompareTo((y.transform.position - ufo).sqrMagnitude));
            foreach (T c in list)
            {
                int id = c.GetInstanceID();
                if (id == _pathFor && _path != null && now < _pathAt) return c; // keep the current plan for a while
                var p = _grid.Path(ufo, c.transform.position, goalRadius);
                if (p == null) { Unreachable.Add(id); continue; }
                _path = p; _pathFor = id; _wp = 0; _pathAt = now + 2.5;
                return c;
            }

            return null;
        }

        private static bool Reachable(Vector3 p)
        {
            if (_bounds == null) return true;
            Vector3 c = _bounds.ClampXZ(p);
            c.y = p.y;
            return (c - p).magnitude <= _beam * 0.9f;
        }

        /// <summary>Gives up on a pickup the UFO has chased for 12 s without getting closer (blocked / clamped).</summary>
        private static void Track(int id, Vector3 delta, double now)
        {
            delta.y = 0f;
            float d = delta.magnitude;
            if (id != _targetId) { _targetId = id; _targetSince = now; _targetBest = d; return; }
            if (d < _targetBest - 0.5f) { _targetBest = d; _targetSince = now; return; }
            if (now - _targetSince > 12) { Unreachable.Add(id); _targetId = 0; Log("gave up on an unreachable Energy pickup (" + d.ToString("0.0") + " m away)"); }
        }

/// <summary>UFO level-up "Ability choice": taps one offered skill (a player's choice; preference Magnet > Speed > Beam
        /// Radius > anything) through the presenter's own tap handler. Returns true while the popup is up.</summary>
        private static bool TrySkillPick(SkillChoicePresenter skills)
        {
            var view = (Component)typeof(SkillChoicePresenter).GetField("_view", Private).GetValue(skills);
            var offer = (System.Collections.IList)typeof(SkillChoicePresenter).GetField("_currentOffer", Private).GetValue(skills);
            if (view == null || !view.gameObject.activeInHierarchy || offer == null || offer.Count == 0) return false;
            if ((bool)typeof(SkillChoicePresenter).GetField("_isPlayingSelection", Private).GetValue(skills)) return true;
            int pick = 0, best = 99;
            for (int i = 0; i < offer.Count; i++)
            {
                string n = offer[i].ToString();
                int rank = n.Contains("Magnet") ? 0 : n.Contains("Speed") ? 1 : n.Contains("Radius") ? 2 : 5;
                if (rank < best) { best = rank; pick = i; }
            }

            string name = offer[pick].ToString(); // read before the tap: the presenter clears its offer
            typeof(SkillChoicePresenter).GetMethod("HandleCardClicked", Private).Invoke(skills, new object[] { pick }); // = tap skill card
            _actions++;
            Log("Ability choice: tapped " + name);
            return true;
        }

        private static void TapAffordableCard(TowerChoicePresenter choice)
        {
            if ((bool)typeof(TowerChoicePresenter).GetField("_choosing", Private).GetValue(choice)) return;
            var cards = (TowerChoiceCardData[])typeof(TowerChoicePresenter).GetField("_cards", Private).GetValue(choice);
            for (int i = 0; i < cards.Length; i++)
            {
                if (!cards[i].Affordable) continue;
                typeof(TowerChoicePresenter).GetMethod("HandleCardClicked", Private).Invoke(choice, new object[] { i }); // = tap card i
                _builds++;
                _actions++;
                Log("Choose Tower: tapped card " + (i + 1) + "/" + cards.Length + " (" + cards[i].Cost + " Energy)");
                return;
            }

            typeof(TowerChoicePresenter).GetMethod("HandleCloseClicked", Private).Invoke(choice, null); // = tap X (keep the charge)
            Log("Choose Tower: no affordable card, closed (the node keeps its charge)");
        }

        private static Vector2 CameraRelative(Vector3 worldDir)
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector2(worldDir.x, worldDir.z);
            Vector3 f = cam.transform.forward; f.y = 0; f.Normalize();
            Vector3 r = cam.transform.right; r.y = 0; r.Normalize();
            return new Vector2(Vector3.Dot(worldDir, r), Vector3.Dot(worldDir, f));
        }

        private static T Nearest<T>(T[] all, Vector3 from, Func<T, bool> ok) where T : Component
        {
            T best = null;
            float bestD = float.MaxValue;
            foreach (T c in all)
            {
                if (c == null || !c.gameObject.activeInHierarchy || !ok(c)) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }

            return best;
        }

        private static void Release()
        {
            if (_movement != null && _botInput != null)
            {
                typeof(PlayerMovement).GetField("_input", Private).SetValue(_movement, _botInput.Original);
            }

            _botInput = null;
            _movement = null;
        }

        private static void DismissOnboarding()
        {
            foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var label = b.GetComponentInChildren<TMPro.TMP_Text>();
                if (b.isActiveAndEnabled && label != null && label.text.Trim().ToUpperInvariant() == "GOT IT")
                {
                    b.onClick.Invoke();
                    Log("closed first-run popup");
                }
            }
        }

        private static string PlanLabel()
        {
            string p = _plan != null && _planIndex < _plan.Length ? _plan[_planIndex] : "?";
            return int.TryParse(p, out int i) ? "level" + (i + 1) : p.Replace(":", "_");
        }

        private static string Tail(string id) => string.IsNullOrEmpty(id) || id.Length < 6 ? id : id.Substring(id.Length - 6);

        /// <summary>The virtual joystick: same contract as the keyboard / touch reader.</summary>
        private sealed class BotInput : IPlayerInput
        {
            public IPlayerInput Original;
            public Vector2 Move;
            public Vector2 MoveInput => Move;
        }
    }
}

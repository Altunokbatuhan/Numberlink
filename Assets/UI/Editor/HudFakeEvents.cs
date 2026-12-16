using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace NumberLink.UI.Editor
{
    /// <summary>
    /// Fake GameEvents publisher for testing the HUD in Play Mode without the game loop.
    /// </summary>
    public static class HudFakeEvents
    {
        private const float DefaultNextPuzzleDelay = 0.5f;

        private static int _puzzleId = 1;
        private static bool _recordBrokenInStreak;

        [InitializeOnLoadMethod]
        private static void RegisterPlayModeReset()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.ExitingPlayMode)
            {
                _puzzleId = 1;
                _recordBrokenInStreak = false;
            }
        }

        [MenuItem("Tools/NumberLink/UI/Test/Load", false, 10)]
        public static void Load()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            _puzzleId = 1;
            _recordBrokenInStreak = false;

            GameEvents.RaiseScoreChanged(0, 0);
            GameEvents.RaiseComboChanged(0, 1f, true);
            GameEvents.RaiseRecordChanged(500);
            GameEvents.RaisePuzzleStarted(_puzzleId, PuzzleDifficulty.Easy);

            Debug.Log("[HudFakeEvents] Load -> ScoreChanged(0, 0), ComboChanged(0, 1.0, true), RecordChanged(500), PuzzleStarted(1, Easy)");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Solve (+200)", false, 20)]
        private static void MenuSolve200() => Solve(200);

        [MenuItem("Tools/NumberLink/UI/Test/Solve (+600 Rekor)", false, 21)]
        private static void MenuSolve600() => Solve(600);

        /// <summary>
        /// Simulates solving the current puzzle with the given gained points.
        /// Note: PuzzleStarted is raised immediately (without waiting 0.5s) so synchronous
        /// automated/command calls can inspect the post-solve HUD state right away.
        /// Use BeginTransition / EndTransition menu items to test the 0.5s transition lock.
        /// </summary>
        public static void Solve(int gained)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int safeGained = Mathf.Max(0, gained);
            int newStreak = GameEvents.CurrentStreak + 1;
            bool comboEnabled = GameEvents.ComboEnabled;
            float multiplier = comboEnabled
                ? (10 + Mathf.Min(newStreak - 1, 10)) / 10f
                : 1f;

            int newScore = GameEvents.CurrentScore + safeGained;
            int oldRecord = GameEvents.CurrentRecord;
            int solvedPuzzleId = _puzzleId;

            GameEvents.RaisePuzzleSolved(solvedPuzzleId, PuzzleDifficulty.Easy, safeGained, DefaultNextPuzzleDelay);
            GameEvents.RaiseComboChanged(newStreak, multiplier, comboEnabled);
            GameEvents.RaiseScoreChanged(newScore, safeGained);

            bool recordChanged = false;
            bool recordBroken = false;
            if (newScore > oldRecord)
            {
                recordChanged = true;
                GameEvents.RaiseRecordChanged(newScore);

                if (oldRecord > 0 && !_recordBrokenInStreak)
                {
                    _recordBrokenInStreak = true;
                    recordBroken = true;
                    GameEvents.RaiseRecordBroken(newScore, oldRecord);
                }
            }

            // PuzzleStarted is fired immediately without a 0.5s delay for synchronous testability.
            _puzzleId++;
            GameEvents.RaisePuzzleStarted(_puzzleId, PuzzleDifficulty.Easy);

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[HudFakeEvents] Solve({0}) -> PuzzleSolved(#{1}, delay=0.5), ComboChanged(streak={2}, mult={3:0.0}, enabled={4}), ScoreChanged({5}, {0}), RecordChanged={6}, RecordBroken={7}, PuzzleStarted(#{8})",
                safeGained,
                solvedPuzzleId,
                newStreak,
                multiplier,
                comboEnabled,
                newScore,
                recordChanged,
                recordBroken,
                _puzzleId));
        }

        [MenuItem("Tools/NumberLink/UI/Test/Skip", false, 30)]
        public static void Skip()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int skippedPuzzleId = _puzzleId;
            int lostStreak = GameEvents.CurrentStreak;
            int currentScore = GameEvents.CurrentScore;
            bool comboEnabled = GameEvents.ComboEnabled;

            GameEvents.RaisePuzzleSkipped(skippedPuzzleId, PuzzleDifficulty.Easy);

            bool comboReset = false;
            bool comboChanged = false;
            if (lostStreak > 0)
            {
                comboReset = true;
                comboChanged = true;
                GameEvents.RaiseComboReset(lostStreak);
                GameEvents.RaiseComboChanged(0, 1f, comboEnabled);
            }

            bool scoreChanged = false;
            if (currentScore > 0)
            {
                scoreChanged = true;
                GameEvents.RaiseScoreChanged(0, 0);
            }

            _recordBrokenInStreak = false;
            _puzzleId++;
            GameEvents.RaisePuzzleStarted(_puzzleId, PuzzleDifficulty.Easy);

            Debug.Log($"[HudFakeEvents] Skip -> PuzzleSkipped(#{skippedPuzzleId}), ComboReset={comboReset} (lostStreak={lostStreak}), ComboChanged={comboChanged} (enabled={comboEnabled}), ScoreChanged={scoreChanged}, PuzzleStarted(#{_puzzleId})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Combo Off", false, 40)]
        public static void ComboOff()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int streak = GameEvents.CurrentStreak;
            GameEvents.RaiseComboChanged(streak, 1f, false);

            Debug.Log($"[HudFakeEvents] ComboOff -> ComboChanged(streak={streak}, mult=1.0, enabled=false)");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Transition Start (PuzzleSolved)", false, 50)]
        public static void BeginTransition()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaisePuzzleSolved(_puzzleId, PuzzleDifficulty.Easy, 0, DefaultNextPuzzleDelay);
            Debug.Log($"[HudFakeEvents] BeginTransition -> PuzzleSolved(#{_puzzleId}, delay=0.5), IsTransitioning={GameEvents.IsTransitioning}");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Transition End (PuzzleStarted)", false, 51)]
        public static void EndTransition()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            _puzzleId++;
            GameEvents.RaisePuzzleStarted(_puzzleId, PuzzleDifficulty.Easy);
            Debug.Log($"[HudFakeEvents] EndTransition -> PuzzleStarted(#{_puzzleId}), IsTransitioning={GameEvents.IsTransitioning}");
        }

        private static bool EnsurePlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                return true;
            }

            Debug.LogWarning("[HudFakeEvents] Yalnizca Play modunda calisir.");
            return false;
        }
    }
}

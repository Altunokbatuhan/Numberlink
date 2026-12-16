using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace NumberLink.UI.Editor
{
    /// <summary>
    /// Fake GameEvents publisher for testing HUD, SFX, and CellFeedback in Play Mode
    /// without the game loop or Cell.prefab.
    /// </summary>
    public static class HudFakeEvents
    {
        private const float DefaultNextPuzzleDelay = 0.5f;
        private const string TestCellSpritePath = "Assets/Resources/SquareSliced32.png";
        private static readonly Color TestCellColor = new Color(0.16470589f, 0.18431373f, 0.30980393f, 1f);

        private static int _puzzleId = 1;
        private static bool _recordBrokenInStreak;
        private static readonly List<GameObject> SpawnedTestCells = new List<GameObject>();
        private static Sprite _fallbackTestSprite;
        private static Texture2D _fallbackTestTexture;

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
                SpawnedTestCells.Clear();
                CleanupFallbackResources();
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

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Added (0,0 -> 0,1)", false, 60)]
        private static void MenuBridgeAdded() => BridgeAdded(0, 0, 0, 1, 1);

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Added x2 (0,0 -> 0,1)", false, 61)]
        private static void MenuBridgeAddedDouble() => BridgeAdded(0, 0, 0, 1, 2);

        public static void BridgeAdded(int fromRow = 0, int fromCol = 0, int toRow = 0, int toCol = 1, int bridgeCount = 1)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int clampedCount = Mathf.Clamp(bridgeCount, 1, 2);
            GameEvents.RaiseBridgeAdded(fromRow, fromCol, toRow, toCol, clampedCount);
            Debug.Log($"[HudFakeEvents] BridgeAdded -> ({fromRow},{fromCol}) -> ({toRow},{toCol}), count={clampedCount}");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Removed (0,0 -> 0,1)", false, 62)]
        private static void MenuBridgeRemoved() => BridgeRemoved();

        public static void BridgeRemoved(int fromRow = 0, int fromCol = 0, int toRow = 0, int toCol = 1)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseBridgeRemoved(fromRow, fromCol, toRow, toCol);
            Debug.Log($"[HudFakeEvents] BridgeRemoved -> ({fromRow},{fromCol}) -> ({toRow},{toCol})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Cell Completed (0,0)", false, 63)]
        private static void MenuCellCompleted() => CellCompleted();

        public static void CellCompleted(int row = 0, int col = 0)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseCellCompleted(row, col);
            Debug.Log($"[HudFakeEvents] CellCompleted -> ({row},{col})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Rejected ZeroCell (0,0)", false, 64)]
        private static void MenuBridgeRejectedZeroCell() => BridgeRejected(0, 0, BridgeRejectReason.ZeroCell);

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Rejected Crossing (0,0)", false, 65)]
        private static void MenuBridgeRejectedCrossing() => BridgeRejected(0, 0, BridgeRejectReason.Crossing);

        [MenuItem("Tools/NumberLink/UI/Test/Bridge Rejected AlreadyMax (0,0)", false, 66)]
        private static void MenuBridgeRejectedAlreadyMax() => BridgeRejected(0, 0, BridgeRejectReason.AlreadyMax);

        public static void BridgeRejected(int row = 0, int col = 0, BridgeRejectReason reason = BridgeRejectReason.ZeroCell)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseBridgeRejected(row, col, reason);
            Debug.Log($"[HudFakeEvents] BridgeRejected -> ({row},{col}), reason={reason}");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Drag Started (0,0)", false, 70)]
        private static void MenuDragStarted() => DragStarted(0, 0);

        public static void DragStarted(int row = 0, int col = 0)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseDragStarted(row, col);
            Debug.Log($"[HudFakeEvents] DragStarted -> ({row},{col})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Drag Snapped 1 (0,0 -> 0,1)", false, 71)]
        private static void MenuDragSnapped1() => DragSnapped(0, 0, 0, 1, 1);

        [MenuItem("Tools/NumberLink/UI/Test/Drag Snapped 2 (0,0 -> 0,1)", false, 72)]
        private static void MenuDragSnapped2() => DragSnapped(0, 0, 0, 1, 2);

        public static void DragSnapped(int fromRow = 0, int fromCol = 0, int toRow = 0, int toCol = 1, int bridgeCount = 1)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int clampedCount = Mathf.Clamp(bridgeCount, 1, 2);
            GameEvents.RaiseDragSnapped(fromRow, fromCol, toRow, toCol, clampedCount);
            Debug.Log($"[HudFakeEvents] DragSnapped -> ({fromRow},{fromCol}) -> ({toRow},{toCol}), bridgeCount={clampedCount}");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Drag Unsnapped (0,0 -> 0,1)", false, 73)]
        private static void MenuDragUnsnapped() => DragUnsnapped(0, 0, 0, 1);

        public static void DragUnsnapped(int fromRow = 0, int fromCol = 0, int toRow = 0, int toCol = 1)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseDragUnsnapped(fromRow, fromCol, toRow, toCol);
            Debug.Log($"[HudFakeEvents] DragUnsnapped -> ({fromRow},{fromCol}) -> ({toRow},{toCol})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Drag Cancelled (0,0)", false, 74)]
        private static void MenuDragCancelled() => DragCancelled(0, 0);

        public static void DragCancelled(int row = 0, int col = 0)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseDragCancelled(row, col);
            Debug.Log($"[HudFakeEvents] DragCancelled -> ({row},{col})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Drag Ended (0,0)", false, 75)]
        private static void MenuDragEnded() => DragEnded(0, 0);

        public static void DragEnded(int row = 0, int col = 0)
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            GameEvents.RaiseDragEnded(row, col);
            Debug.Log($"[HudFakeEvents] DragEnded -> ({row},{col})");
        }

        [MenuItem("Tools/NumberLink/UI/Test/Spawn Test Cell (0,0)", false, 80)]
        private static void MenuSpawnTestCell() => SpawnTestCell(0, 0);

        [MenuItem("Tools/NumberLink/UI/Test/Spawn Test Cell (0,1)", false, 81)]
        private static void MenuSpawnTestCellTarget() => SpawnTestCell(0, 1);

        public static GameObject SpawnTestCell(int row = 0, int col = 0)
        {
            if (!EnsurePlayMode())
            {
                return null;
            }

            string cellName = $"TestCell_{row}_{col}";
            RemoveExistingTestCell(cellName);

            Vector3 spawnPos = Vector3.zero;
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Vector3 camPos = mainCam.transform.position;
                spawnPos = new Vector3(camPos.x + col * 1.5f, camPos.y + row * 1.5f, 0f);
            }
            else
            {
                spawnPos = new Vector3(col * 1.5f, row * 1.5f, 0f);
            }

            GameObject root = new GameObject(cellName);
            root.transform.position = spawnPos;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            TestGridCell gridCell = root.AddComponent<TestGridCell>();
            gridCell.SetCoordinates(row, col);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            SpriteRenderer spriteRenderer = visual.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = LoadOrCreateTestSprite();
            spriteRenderer.color = TestCellColor;
            spriteRenderer.sortingOrder = 10;

            visual.AddComponent<CellFeedback>();

            SpawnedTestCells.Add(root);
            Debug.Log($"[HudFakeEvents] SpawnTestCell({row}, {col}) -> created '{cellName}' at {spawnPos} with TestGridCell(IGridCell) + Visual(SpriteRenderer, CellFeedback)");
            return root;
        }

        [MenuItem("Tools/NumberLink/UI/Test/Clear Test Cells", false, 82)]
        public static void ClearTestCells()
        {
            if (!EnsurePlayMode())
            {
                return;
            }

            int destroyed = 0;
            for (int i = SpawnedTestCells.Count - 1; i >= 0; i--)
            {
                GameObject go = SpawnedTestCells[i];
                if (go != null)
                {
                    Object.Destroy(go);
                    destroyed++;
                }
            }

            SpawnedTestCells.Clear();
            Debug.Log($"[HudFakeEvents] ClearTestCells -> destroyed {destroyed} temporary test cell(s).");
        }

        private static void RemoveExistingTestCell(string cellName)
        {
            for (int i = SpawnedTestCells.Count - 1; i >= 0; i--)
            {
                GameObject existing = SpawnedTestCells[i];
                if (existing == null)
                {
                    SpawnedTestCells.RemoveAt(i);
                    continue;
                }

                if (existing.name == cellName)
                {
                    Object.Destroy(existing);
                    SpawnedTestCells.RemoveAt(i);
                }
            }
        }

        private static Sprite LoadOrCreateTestSprite()
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TestCellSpritePath);
            if (sprite != null)
            {
                return sprite;
            }

            if (_fallbackTestSprite == null)
            {
                _fallbackTestTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[32 * 32];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = Color.white;
                }

                _fallbackTestTexture.SetPixels(pixels);
                _fallbackTestTexture.Apply();
                _fallbackTestSprite = Sprite.Create(
                    _fallbackTestTexture,
                    new Rect(0f, 0f, 32f, 32f),
                    new Vector2(0.5f, 0.5f),
                    32f);
            }

            return _fallbackTestSprite;
        }

        private static void CleanupFallbackResources()
        {
            if (_fallbackTestSprite != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(_fallbackTestSprite);
                }
                else
                {
                    Object.DestroyImmediate(_fallbackTestSprite);
                }

                _fallbackTestSprite = null;
            }

            if (_fallbackTestTexture != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(_fallbackTestTexture);
                }
                else
                {
                    Object.DestroyImmediate(_fallbackTestTexture);
                }

                _fallbackTestTexture = null;
            }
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

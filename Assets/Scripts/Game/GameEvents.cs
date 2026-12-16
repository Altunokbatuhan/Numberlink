using System;
using UnityEngine;

namespace NumberLink
{
    /// AlreadyMax: bağlantıda zaten 2 köprü var (üçüncü köprü denemesi).
    public enum BridgeRejectReason { ZeroCell, Crossing, AlreadyMax }

    /// Hücre kök objesi bunu uygular; UI bileşenleri koordinatı buradan okur.
    public interface IGridCell
    {
        int Row { get; }
        int Column { get; }
    }

    /// UI SÖZLEŞMESİ (Docs/Ajanlar.md §4). Oyun mantığı Raise* ile yayınlar,
    /// UI abone olur. UI → mantık tek yön: RequestSkip().
    public static class GameEvents
    {
        // Mantık → UI
        public static event Action<int, int> ScoreChanged;                        // score, gained
        public static event Action<int> RecordChanged;                            // record
        public static event Action<int, float, bool> ComboChanged;                // streak, multiplier, comboEnabled
        public static event Action<int, int> CellCompleted;                       // row, col
        public static event Action<int, int> CellReopened;                        // row, col
        public static event Action<int, int, BridgeRejectReason> BridgeRejected;  // row, col, reason
        public static event Action<int, PuzzleDifficulty> PuzzleStarted;          // puzzleId, difficulty
        public static event Action<int, PuzzleDifficulty, int, float> PuzzleSolved; // puzzleId, difficulty, gained, nextPuzzleDelay
        public static event Action<int> ComboReset;                               // lostStreak
        public static event Action<int, int> RecordBroken;                        // newRecord, oldRecord
        public static event Action<int, int, int, int, int> BridgeAdded;          // fromRow, fromCol, toRow, toCol, bridgeCount
        public static event Action<int, int, int, int> BridgeRemoved;             // fromRow, fromCol, toRow, toCol
        public static event Action<int, PuzzleDifficulty> PuzzleSkipped;         // puzzleId, difficulty

        // Sürükleme (yalnızca görüntü/ses içindir; kural durumunu taşımaz). Docs/Ajanlar.md §4.7.
        public static event Action<int, int> DragStarted;                         // row, col: kutu tutuldu
        public static event Action<int, int, int, int, int> DragSnapped;          // fromRow, fromCol, toRow, toCol, bridgeCount: "tuttu" (bırakılırsa olacak sayı, 1|2)
        public static event Action<int, int, int, int> DragUnsnapped;             // fromRow, fromCol, toRow, toCol: "bıraktı"
        public static event Action<int, int> DragCancelled;                       // row, col: köprü denenmeden bitti ("iptal")
        public static event Action<int, int> DragEnded;                           // row, col: tutma bitti (her sonuçta)

        // UI → mantık
        public static event Action SkipRequested;

        // Son durum
        public static bool HasState { get; private set; }
        public static int CurrentScore { get; private set; }
        public static int CurrentRecord { get; private set; }
        public static int CurrentStreak { get; private set; }
        public static float CurrentMultiplier { get; private set; } = 1f;
        public static bool ComboEnabled { get; private set; } = true;
        public static bool IsTransitioning { get; private set; }

        /// UI çağırır. Geçiş sırasında yok sayılır.
        public static void RequestSkip()
        {
            if (IsTransitioning) return;
            SkipRequested?.Invoke();
        }

        public static void RaiseScoreChanged(int score, int gained)
        {
            CurrentScore = score; HasState = true;
            ScoreChanged?.Invoke(score, gained);
        }

        public static void RaiseRecordChanged(int record)
        {
            CurrentRecord = record; HasState = true;
            RecordChanged?.Invoke(record);
        }

        public static void RaiseComboChanged(int streak, float multiplier, bool comboEnabled)
        {
            CurrentStreak = streak; CurrentMultiplier = multiplier; ComboEnabled = comboEnabled; HasState = true;
            ComboChanged?.Invoke(streak, multiplier, comboEnabled);
        }

        public static void RaiseCellCompleted(int row, int col) => CellCompleted?.Invoke(row, col);
        public static void RaiseCellReopened(int row, int col) => CellReopened?.Invoke(row, col);
        public static void RaiseBridgeRejected(int row, int col, BridgeRejectReason reason) => BridgeRejected?.Invoke(row, col, reason);

        public static void RaisePuzzleStarted(int puzzleId, PuzzleDifficulty difficulty)
        {
            IsTransitioning = false;
            PuzzleStarted?.Invoke(puzzleId, difficulty);
        }

        public static void RaisePuzzleSolved(int puzzleId, PuzzleDifficulty difficulty, int gained, float nextPuzzleDelay)
        {
            IsTransitioning = true;
            PuzzleSolved?.Invoke(puzzleId, difficulty, gained, nextPuzzleDelay);
        }

        public static void RaiseComboReset(int lostStreak) => ComboReset?.Invoke(lostStreak);
        public static void RaiseRecordBroken(int newRecord, int oldRecord) => RecordBroken?.Invoke(newRecord, oldRecord);
        public static void RaiseBridgeAdded(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount) => BridgeAdded?.Invoke(fromRow, fromCol, toRow, toCol, bridgeCount);
        public static void RaiseBridgeRemoved(int fromRow, int fromCol, int toRow, int toCol) => BridgeRemoved?.Invoke(fromRow, fromCol, toRow, toCol);
        public static void RaisePuzzleSkipped(int puzzleId, PuzzleDifficulty difficulty) => PuzzleSkipped?.Invoke(puzzleId, difficulty);

        public static void RaiseDragStarted(int row, int col) => DragStarted?.Invoke(row, col);
        public static void RaiseDragSnapped(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount) => DragSnapped?.Invoke(fromRow, fromCol, toRow, toCol, bridgeCount);
        public static void RaiseDragUnsnapped(int fromRow, int fromCol, int toRow, int toCol) => DragUnsnapped?.Invoke(fromRow, fromCol, toRow, toCol);
        public static void RaiseDragCancelled(int row, int col) => DragCancelled?.Invoke(row, col);
        public static void RaiseDragEnded(int row, int col) => DragEnded?.Invoke(row, col);

        // Domain reload kapalıyken Play'ler arasında eski abone/durum kalmasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ScoreChanged = null; RecordChanged = null; ComboChanged = null;
            CellCompleted = null; CellReopened = null; BridgeRejected = null;
            PuzzleStarted = null; PuzzleSolved = null; ComboReset = null; RecordBroken = null;
            BridgeAdded = null; BridgeRemoved = null; PuzzleSkipped = null; SkipRequested = null;
            DragStarted = null; DragSnapped = null; DragUnsnapped = null; DragCancelled = null; DragEnded = null;
            HasState = false; CurrentScore = 0; CurrentRecord = 0; CurrentStreak = 0;
            CurrentMultiplier = 1f; ComboEnabled = true; IsTransitioning = false;
        }
    }
}

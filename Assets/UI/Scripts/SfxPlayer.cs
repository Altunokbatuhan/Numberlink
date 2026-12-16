using UnityEngine;

namespace NumberLink.UI
{
    /// <summary>
    /// Plays short UI/gameplay feedback sounds on HUD via GameEvents.
    /// Deduplicates identical sound events within the same frame.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SfxPlayer : MonoBehaviour
    {
        private enum SfxKind
        {
            CellComplete = 0,
            BridgeAdd = 1,
            BridgeRemove = 2,
            PuzzleSolved = 3,
            RecordBroken = 4
        }

        [Header("Audio")]
        [SerializeField] private AudioSource _audioSource;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

        [Header("Clips")]
        [SerializeField] private AudioClip _cellCompleteClip;
        [SerializeField] private AudioClip _bridgeAddClip;
        [SerializeField] private AudioClip _bridgeRemoveClip;
        [SerializeField] private AudioClip _puzzleSolvedClip;
        [SerializeField] private AudioClip _recordBrokenClip;

        private readonly int[] _lastPlayedFrame = new int[5];

        private void Awake()
        {
            EnsureAudioSource();
            ResetFrameTracking();
        }

        private void OnEnable()
        {
            EnsureAudioSource();
            ResetFrameTracking();

            GameEvents.CellCompleted += HandleCellCompleted;
            GameEvents.BridgeAdded += HandleBridgeAdded;
            GameEvents.BridgeRemoved += HandleBridgeRemoved;
            GameEvents.PuzzleSolved += HandlePuzzleSolved;
            GameEvents.RecordBroken += HandleRecordBroken;
        }

        private void OnDisable()
        {
            GameEvents.CellCompleted -= HandleCellCompleted;
            GameEvents.BridgeAdded -= HandleBridgeAdded;
            GameEvents.BridgeRemoved -= HandleBridgeRemoved;
            GameEvents.PuzzleSolved -= HandlePuzzleSolved;
            GameEvents.RecordBroken -= HandleRecordBroken;

            ResetFrameTracking();
        }

        private void EnsureAudioSource()
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }
        }

        private void ResetFrameTracking()
        {
            for (int i = 0; i < _lastPlayedFrame.Length; i++)
            {
                _lastPlayedFrame[i] = -1;
            }
        }

        private void HandleCellCompleted(int row, int col)
        {
            PlayOncePerFrame(SfxKind.CellComplete, _cellCompleteClip);
        }

        private void HandleBridgeAdded(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount)
        {
            PlayOncePerFrame(SfxKind.BridgeAdd, _bridgeAddClip);
        }

        private void HandleBridgeRemoved(int fromRow, int fromCol, int toRow, int toCol)
        {
            PlayOncePerFrame(SfxKind.BridgeRemove, _bridgeRemoveClip);
        }

        private void HandlePuzzleSolved(int puzzleId, PuzzleDifficulty difficulty, int gained, float nextPuzzleDelay)
        {
            PlayOncePerFrame(SfxKind.PuzzleSolved, _puzzleSolvedClip);
        }

        private void HandleRecordBroken(int newRecord, int oldRecord)
        {
            PlayOncePerFrame(SfxKind.RecordBroken, _recordBrokenClip);
        }

        private void PlayOncePerFrame(SfxKind kind, AudioClip clip)
        {
            if (_audioSource == null || clip == null || _volume <= 0f)
            {
                return;
            }

            int index = (int)kind;
            int currentFrame = Time.frameCount;
            if (_lastPlayedFrame[index] == currentFrame)
            {
                return;
            }

            _lastPlayedFrame[index] = currentFrame;
            _audioSource.PlayOneShot(clip, _volume);
        }
    }
}

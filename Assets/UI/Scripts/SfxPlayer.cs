using System.Collections.Generic;
using UnityEngine;

namespace NumberLink.UI
{
    /// <summary>
    /// Plays short UI/gameplay feedback sounds on HUD via GameEvents.
    /// Uses an AudioSource voice pool so per-sound pitch variation never alters
    /// currently playing clips, deduplicates same-frame triggers, and schedules
    /// delayed CellCompleted chimes to align with cell pop feedback.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SfxPlayer : MonoBehaviour
    {
        private const float VoiceReleaseBufferSeconds = 0.02f;

        private enum SfxKind
        {
            CellComplete = 0,
            BridgeAdd = 1,
            BridgeRemove = 2,
            PuzzleSolved = 3,
            RecordBroken = 4,
            DragSnap = 5,
            BridgeReject = 6
        }

        private struct PendingPlay
        {
            public AudioClip Clip;
            public float BasePitch;
            public float VolumeScale;
            public float RemainingDelay;
        }

        [Header("Audio")]
        [SerializeField] private AudioSource _audioSource;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Min(2)] private int _voicePoolSize = 8;

        [Header("Clips")]
        [SerializeField] private AudioClip _cellCompleteClip;
        [SerializeField] private AudioClip _bridgeAddClip;
        [SerializeField] private AudioClip _bridgeRemoveClip;
        [SerializeField] private AudioClip _puzzleSolvedClip;
        [SerializeField] private AudioClip _recordBrokenClip;
        [SerializeField] private AudioClip _dragSnapClip;
        [SerializeField] private AudioClip _bridgeRejectClip;

        [Header("Pitch & Timing")]
        [Tooltip("Random pitch jitter applied to every played sound (0.03 = +/-3%).")]
        [SerializeField, Range(0f, 0.2f)] private float _pitchRandomRange = 0.03f;
        [Tooltip("Pitch multiplier when bridgeCount == 2 (+2 semitones ≈ 1.122).")]
        [SerializeField, Min(0.5f)] private float _doubleBridgePitchMultiplier = 1.122462f;
        [Tooltip("Pitch multiplier when removing a bridge.")]
        [SerializeField, Min(0.5f)] private float _bridgeRemovePitchMultiplier = 0.85f;
        [Tooltip("Relative volume multiplier for AlreadyMax rejection (-4 dB ≈ 0.631 below standard reject).")]
        [SerializeField, Range(0f, 1f)] private float _alreadyMaxVolumeScale = 0.631f;
        [Tooltip("Delay in seconds before CellCompleted sound plays so it aligns with cell pop.")]
        [SerializeField, Min(0f)] private float _cellCompleteDelay = 0.04f;

        private readonly int[] _lastPlayedFrame = new int[7];
        private readonly List<PendingPlay> _pendingPlays = new List<PendingPlay>(4);

        private AudioSource[] _voices;
        private float[] _voiceEndTimes;

        private void Awake()
        {
            EnsureVoicePool();
            ResetFrameTracking();
        }

        private void OnEnable()
        {
            EnsureVoicePool();
            ResetFrameTracking();
            _pendingPlays.Clear();

            GameEvents.CellCompleted += HandleCellCompleted;
            GameEvents.BridgeAdded += HandleBridgeAdded;
            GameEvents.BridgeRemoved += HandleBridgeRemoved;
            GameEvents.BridgeRejected += HandleBridgeRejected;
            GameEvents.DragSnapped += HandleDragSnapped;
            GameEvents.PuzzleSolved += HandlePuzzleSolved;
            GameEvents.RecordBroken += HandleRecordBroken;
        }

        private void OnDisable()
        {
            GameEvents.CellCompleted -= HandleCellCompleted;
            GameEvents.BridgeAdded -= HandleBridgeAdded;
            GameEvents.BridgeRemoved -= HandleBridgeRemoved;
            GameEvents.BridgeRejected -= HandleBridgeRejected;
            GameEvents.DragSnapped -= HandleDragSnapped;
            GameEvents.PuzzleSolved -= HandlePuzzleSolved;
            GameEvents.RecordBroken -= HandleRecordBroken;

            _pendingPlays.Clear();
            ResetFrameTracking();
        }

        private void Update()
        {
            if (_pendingPlays.Count == 0)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = _pendingPlays.Count - 1; i >= 0; i--)
            {
                PendingPlay item = _pendingPlays[i];
                item.RemainingDelay -= dt;
                if (item.RemainingDelay <= 0f)
                {
                    _pendingPlays.RemoveAt(i);
                    PlayClipNow(item.Clip, item.BasePitch, item.VolumeScale);
                }
                else
                {
                    _pendingPlays[i] = item;
                }
            }
        }

        private void EnsureAudioSource()
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }
        }

        private void EnsureVoicePool()
        {
            EnsureAudioSource();
            if (_audioSource == null)
            {
                return;
            }

            int targetSize = Mathf.Max(2, _voicePoolSize);
            if (_voices != null && _voices.Length >= targetSize && _voices[0] != null)
            {
                return;
            }

            AudioSource[] existing = GetComponents<AudioSource>();
            List<AudioSource> pool = new List<AudioSource>(targetSize);
            pool.Add(_audioSource);

            for (int i = 0; i < existing.Length && pool.Count < targetSize; i++)
            {
                if (existing[i] != null && existing[i] != _audioSource)
                {
                    ConfigureVoice(existing[i], _audioSource);
                    pool.Add(existing[i]);
                }
            }

            while (pool.Count < targetSize)
            {
                AudioSource extra = gameObject.AddComponent<AudioSource>();
                ConfigureVoice(extra, _audioSource);
                pool.Add(extra);
            }

            _voices = pool.ToArray();
            _voiceEndTimes = new float[_voices.Length];
        }

        private static void ConfigureVoice(AudioSource voice, AudioSource template)
        {
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = template.spatialBlend;
            voice.outputAudioMixerGroup = template.outputAudioMixerGroup;
            voice.mute = template.mute;
            voice.bypassEffects = template.bypassEffects;
            voice.bypassListenerEffects = template.bypassListenerEffects;
            voice.bypassReverbZones = template.bypassReverbZones;
            voice.priority = template.priority;
        }

        private void ResetFrameTracking()
        {
            for (int i = 0; i < _lastPlayedFrame.Length; i++)
            {
                _lastPlayedFrame[i] = -1;
            }
        }

        private void HandleDragSnapped(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount)
        {
            float basePitch = bridgeCount == 2 ? _doubleBridgePitchMultiplier : 1f;
            PlayOncePerFrame(SfxKind.DragSnap, _dragSnapClip, basePitch, 1f);
        }

        private void HandleBridgeAdded(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount)
        {
            float basePitch = bridgeCount == 2 ? _doubleBridgePitchMultiplier : 1f;
            PlayOncePerFrame(SfxKind.BridgeAdd, _bridgeAddClip, basePitch, 1f);
        }

        private void HandleBridgeRemoved(int fromRow, int fromCol, int toRow, int toCol)
        {
            PlayOncePerFrame(SfxKind.BridgeRemove, _bridgeRemoveClip, _bridgeRemovePitchMultiplier, 1f);
        }

        private void HandleBridgeRejected(int row, int col, BridgeRejectReason reason)
        {
            float volumeScale = reason == BridgeRejectReason.AlreadyMax ? _alreadyMaxVolumeScale : 1f;
            PlayOncePerFrame(SfxKind.BridgeReject, _bridgeRejectClip, 1f, volumeScale);
        }

        private void HandleCellCompleted(int row, int col)
        {
            if (_cellCompleteClip == null || _volume <= 0f)
            {
                return;
            }

            if (!TryMarkFramePlayed(SfxKind.CellComplete))
            {
                return;
            }

            if (_cellCompleteDelay <= 0f)
            {
                PlayClipNow(_cellCompleteClip, 1f, 1f);
            }
            else
            {
                _pendingPlays.Add(new PendingPlay
                {
                    Clip = _cellCompleteClip,
                    BasePitch = 1f,
                    VolumeScale = 1f,
                    RemainingDelay = _cellCompleteDelay
                });
            }
        }

        private void HandlePuzzleSolved(int puzzleId, PuzzleDifficulty difficulty, int gained, float nextPuzzleDelay)
        {
            PlayOncePerFrame(SfxKind.PuzzleSolved, _puzzleSolvedClip, 1f, 1f);
        }

        private void HandleRecordBroken(int newRecord, int oldRecord)
        {
            PlayOncePerFrame(SfxKind.RecordBroken, _recordBrokenClip, 1f, 1f);
        }

        private void PlayOncePerFrame(SfxKind kind, AudioClip clip, float basePitch, float volumeScale)
        {
            if (clip == null || _volume <= 0f || volumeScale <= 0f)
            {
                return;
            }

            if (!TryMarkFramePlayed(kind))
            {
                return;
            }

            PlayClipNow(clip, basePitch, volumeScale);
        }

        private bool TryMarkFramePlayed(SfxKind kind)
        {
            int index = (int)kind;
            int currentFrame = Time.frameCount;
            if (_lastPlayedFrame[index] == currentFrame)
            {
                return false;
            }

            _lastPlayedFrame[index] = currentFrame;
            return true;
        }

        private void PlayClipNow(AudioClip clip, float basePitch, float volumeScale)
        {
            if (clip == null || _volume <= 0f || volumeScale <= 0f)
            {
                return;
            }

            EnsureVoicePool();
            if (_voices == null || _voices.Length == 0)
            {
                return;
            }

            float finalVolume = Mathf.Clamp01(_volume * volumeScale);
            if (finalVolume <= 0f)
            {
                return;
            }

            float jitter = _pitchRandomRange > 0f
                ? Random.Range(1f - _pitchRandomRange, 1f + _pitchRandomRange)
                : 1f;
            float finalPitch = Mathf.Clamp(basePitch * jitter, 0.25f, 3f);

            float now = Time.unscaledTime;
            int voiceIndex = AcquireVoice(now);
            if (voiceIndex < 0)
            {
                return;
            }

            AudioSource voice = _voices[voiceIndex];
            voice.Stop();
            voice.clip = clip;
            voice.volume = finalVolume;
            voice.pitch = finalPitch;
            voice.Play();

            float expectedDuration = clip.length / Mathf.Max(0.1f, Mathf.Abs(finalPitch));
            _voiceEndTimes[voiceIndex] = now + expectedDuration + VoiceReleaseBufferSeconds;
        }

        private int AcquireVoice(float now)
        {
            int fallbackIndex = -1;
            float earliestEndTime = float.PositiveInfinity;

            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource voice = _voices[i];
                if (voice == null)
                {
                    continue;
                }

                if (!voice.isPlaying && now >= _voiceEndTimes[i])
                {
                    return i;
                }

                if (_voiceEndTimes[i] < earliestEndTime)
                {
                    earliestEndTime = _voiceEndTimes[i];
                    fallbackIndex = i;
                }
            }

            return fallbackIndex;
        }
    }
}

using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NumberLink.UI
{
    /// <summary>
    /// Controls the gameplay HUD (score, record, combo, and skip button)
    /// strictly via NumberLink.GameEvents.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudController : MonoBehaviour
    {
        private const string SkipLabelDefault = "Atla";
        private const string SkipLabelConfirm = "Emin misin?";

        [Header("Texts")]
        [SerializeField] private TextMeshProUGUI _scoreValueText;
        [SerializeField] private TextMeshProUGUI _recordValueText;
        [SerializeField] private TextMeshProUGUI _comboText;
        [SerializeField] private GameObject _comboContainer;

        [Header("Skip Button")]
        [SerializeField] private Button _skipButton;
        [SerializeField] private TextMeshProUGUI _skipButtonText;
        [SerializeField] private Image _skipButtonBackground;
        [SerializeField, Min(0.1f)] private float _skipConfirmDuration = 2f;
        [SerializeField] private Color _skipConfirmColor = new Color(0.95686275f, 0.3137255f, 0.3137255f, 1f);

        [Header("Score Counter")]
        [SerializeField, Min(0.05f)] private float _scoreCountDuration = 0.35f;

        [Header("Combo Punch")]
        [SerializeField, Min(0.05f)] private float _comboPunchDuration = 0.22f;
        [SerializeField, Min(1f)] private float _comboPunchScale = 1.24f;

        [Header("Record Flash")]
        [SerializeField] private Color _recordFlashColor = new Color(0.95686275f, 0.3137255f, 0.3137255f, 1f);
        [SerializeField] private Color _recordFlashHighlightColor = new Color(1f, 0.86f, 0.42f, 1f);
        [SerializeField, Min(0.1f)] private float _recordFlashDuration = 0.9f;
        [SerializeField, Min(1)] private int _recordFlashBlinks = 3;
        [SerializeField, Min(1f)] private float _recordFlashScale = 1.22f;

        private bool _defaultsCached;
        private Color _recordBaseColor = Color.white;
        private Vector3 _recordBaseScale = Vector3.one;
        private Vector3 _comboBaseScale = Vector3.one;
        private Color _skipNormalColor = new Color(0.16470589f, 0.18431373f, 0.30980393f, 1f);

        private int _displayedScore;
        private int _targetScore;
        private int _lastStreak;

        private bool _isConfirmingSkip;
        private Coroutine _skipConfirmRoutine;
        private Coroutine _scoreCountRoutine;
        private Coroutine _comboPunchRoutine;
        private Coroutine _recordFlashRoutine;

        private void Awake()
        {
            CacheDefaults();
        }

        private void OnEnable()
        {
            CacheDefaults();

            GameEvents.ScoreChanged += HandleScoreChanged;
            GameEvents.RecordChanged += HandleRecordChanged;
            GameEvents.ComboChanged += HandleComboChanged;
            GameEvents.RecordBroken += HandleRecordBroken;
            GameEvents.PuzzleStarted += HandlePuzzleStarted;
            GameEvents.PuzzleSolved += HandlePuzzleSolved;
            GameEvents.PuzzleSkipped += HandlePuzzleSkipped;

            if (_skipButton != null)
            {
                _skipButton.onClick.AddListener(HandleSkipButtonClicked);
            }

            ResetSkipConfirm();
            StopComboPunchAndRestore();
            StopRecordFlashAndRestore();

            if (GameEvents.HasState)
            {
                SetScoreImmediate(GameEvents.CurrentScore);
                ApplyRecord(GameEvents.CurrentRecord);
                _lastStreak = GameEvents.CurrentStreak;
                ApplyCombo(GameEvents.CurrentStreak, GameEvents.CurrentMultiplier, GameEvents.ComboEnabled, punch: false);
            }
            else
            {
                SetScoreImmediate(0);
                ApplyRecord(0);
                _lastStreak = 0;
                ApplyCombo(0, 1f, GameEvents.ComboEnabled, punch: false);
            }

            SetSkipInteractable(!GameEvents.IsTransitioning);
        }

        private void OnDisable()
        {
            GameEvents.ScoreChanged -= HandleScoreChanged;
            GameEvents.RecordChanged -= HandleRecordChanged;
            GameEvents.ComboChanged -= HandleComboChanged;
            GameEvents.RecordBroken -= HandleRecordBroken;
            GameEvents.PuzzleStarted -= HandlePuzzleStarted;
            GameEvents.PuzzleSolved -= HandlePuzzleSolved;
            GameEvents.PuzzleSkipped -= HandlePuzzleSkipped;

            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveListener(HandleSkipButtonClicked);
            }

            ResetSkipConfirm();
            StopScoreCountAndSnap();
            StopComboPunchAndRestore();
            StopRecordFlashAndRestore();
        }

        private void CacheDefaults()
        {
            if (_defaultsCached)
            {
                return;
            }

            if (_recordValueText != null)
            {
                _recordBaseColor = _recordValueText.color;
                _recordBaseScale = _recordValueText.rectTransform.localScale;
            }

            Transform comboTarget = GetComboTargetTransform();
            if (comboTarget != null)
            {
                _comboBaseScale = comboTarget.localScale;
            }

            if (_skipButtonBackground != null)
            {
                _skipNormalColor = _skipButtonBackground.color;
            }

            _defaultsCached = true;
        }

        private Transform GetComboTargetTransform()
        {
            if (_comboContainer != null)
            {
                return _comboContainer.transform;
            }

            return _comboText != null ? _comboText.transform : null;
        }

        private void HandleScoreChanged(int score, int gained)
        {
            if (gained > 0 && isActiveAndEnabled && _scoreValueText != null && score != _displayedScore)
            {
                StartScoreCount(_displayedScore, score);
            }
            else
            {
                SetScoreImmediate(score);
            }
        }

        private void HandleRecordChanged(int record)
        {
            ApplyRecord(record);
        }

        private void HandleComboChanged(int streak, float multiplier, bool comboEnabled)
        {
            bool increased = comboEnabled && streak >= 2 && streak > _lastStreak;
            _lastStreak = streak;

            ApplyCombo(streak, multiplier, comboEnabled, punch: increased);

            if (streak <= 0 && _isConfirmingSkip)
            {
                ResetSkipConfirm();
            }
        }

        private void HandleRecordBroken(int newRecord, int oldRecord)
        {
            if (!isActiveAndEnabled || _recordValueText == null)
            {
                return;
            }

            StopRecordFlashAndRestore();
            _recordFlashRoutine = StartCoroutine(RecordFlashRoutine());
        }

        private void HandlePuzzleStarted(int puzzleId, PuzzleDifficulty difficulty)
        {
            ResetSkipConfirm();
            SetSkipInteractable(!GameEvents.IsTransitioning);
        }

        private void HandlePuzzleSolved(int puzzleId, PuzzleDifficulty difficulty, int gained, float nextPuzzleDelay)
        {
            ResetSkipConfirm();
            SetSkipInteractable(false);
        }

        private void HandlePuzzleSkipped(int puzzleId, PuzzleDifficulty difficulty)
        {
            ResetSkipConfirm();
        }

        private void HandleSkipButtonClicked()
        {
            if (GameEvents.IsTransitioning)
            {
                return;
            }

            if (GameEvents.CurrentStreak <= 0)
            {
                ResetSkipConfirm();
                GameEvents.RequestSkip();
                return;
            }

            if (_isConfirmingSkip)
            {
                ResetSkipConfirm();
                GameEvents.RequestSkip();
                return;
            }

            EnterSkipConfirm();
        }

        private void SetScoreImmediate(int score)
        {
            if (_scoreCountRoutine != null)
            {
                StopCoroutine(_scoreCountRoutine);
                _scoreCountRoutine = null;
            }

            _targetScore = score;
            _displayedScore = score;
            ApplyScoreText(score);
        }

        private void StartScoreCount(int fromScore, int toScore)
        {
            if (_scoreCountRoutine != null)
            {
                StopCoroutine(_scoreCountRoutine);
                _scoreCountRoutine = null;
            }

            _targetScore = toScore;
            _scoreCountRoutine = StartCoroutine(ScoreCountRoutine(fromScore, toScore));
        }

        private void StopScoreCountAndSnap()
        {
            if (_scoreCountRoutine != null)
            {
                StopCoroutine(_scoreCountRoutine);
                _scoreCountRoutine = null;
            }

            _displayedScore = _targetScore;
            ApplyScoreText(_targetScore);
        }

        private IEnumerator ScoreCountRoutine(int fromScore, int toScore)
        {
            float duration = Mathf.Max(0.05f, _scoreCountDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float inv = 1f - t;
                float eased = 1f - (inv * inv * inv);

                int value = Mathf.RoundToInt(Mathf.Lerp(fromScore, toScore, eased));
                if (value != _displayedScore)
                {
                    _displayedScore = value;
                    ApplyScoreText(value);
                }

                yield return null;
            }

            _scoreCountRoutine = null;
            _displayedScore = toScore;
            ApplyScoreText(toScore);
        }

        private void ApplyScoreText(int score)
        {
            if (_scoreValueText != null)
            {
                _scoreValueText.text = score.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void ApplyRecord(int record)
        {
            if (_recordValueText != null)
            {
                _recordValueText.text = record.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void ApplyCombo(int streak, float multiplier, bool comboEnabled, bool punch)
        {
            bool visible = comboEnabled && streak >= 2;
            Transform targetTransform = GetComboTargetTransform();
            GameObject target = targetTransform != null ? targetTransform.gameObject : null;

            if (!visible)
            {
                StopComboPunchAndRestore();
                if (target != null)
                {
                    target.SetActive(false);
                }

                return;
            }

            if (target != null)
            {
                target.SetActive(true);
            }

            if (_comboText != null)
            {
                _comboText.text = string.Format(CultureInfo.InvariantCulture, "x{0:0.0}", multiplier);
            }

            if (punch && isActiveAndEnabled && targetTransform != null)
            {
                StopComboPunchAndRestore();
                _comboPunchRoutine = StartCoroutine(ComboPunchRoutine(targetTransform));
            }
        }

        private void StopComboPunchAndRestore()
        {
            if (_comboPunchRoutine != null)
            {
                StopCoroutine(_comboPunchRoutine);
                _comboPunchRoutine = null;
            }

            Transform targetTransform = GetComboTargetTransform();
            if (targetTransform != null && _defaultsCached)
            {
                targetTransform.localScale = _comboBaseScale;
            }
        }

        private IEnumerator ComboPunchRoutine(Transform targetTransform)
        {
            float duration = Mathf.Max(0.05f, _comboPunchDuration);
            float peakScale = Mathf.Max(1f, _comboPunchScale);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                float scaleFactor;
                if (t < 0.3f)
                {
                    float up = t / 0.3f;
                    float easeOut = 1f - (1f - up) * (1f - up);
                    scaleFactor = Mathf.Lerp(1f, peakScale, easeOut);
                }
                else
                {
                    float down = (t - 0.3f) / 0.7f;
                    float smooth = down * down * (3f - 2f * down);
                    scaleFactor = Mathf.Lerp(peakScale, 1f, smooth);
                }

                if (targetTransform != null)
                {
                    targetTransform.localScale = _comboBaseScale * scaleFactor;
                }

                yield return null;
            }

            _comboPunchRoutine = null;
            StopComboPunchAndRestore();
        }

        private void SetSkipInteractable(bool interactable)
        {
            if (_skipButton != null)
            {
                _skipButton.interactable = interactable;
            }
        }

        private void EnterSkipConfirm()
        {
            _isConfirmingSkip = true;

            if (_skipButtonText != null)
            {
                _skipButtonText.text = SkipLabelConfirm;
            }

            if (_skipButtonBackground != null)
            {
                _skipButtonBackground.color = _skipConfirmColor;
            }

            if (_skipConfirmRoutine != null)
            {
                StopCoroutine(_skipConfirmRoutine);
                _skipConfirmRoutine = null;
            }

            if (isActiveAndEnabled)
            {
                _skipConfirmRoutine = StartCoroutine(SkipConfirmTimeoutRoutine());
            }
        }

        private void ResetSkipConfirm()
        {
            _isConfirmingSkip = false;

            if (_skipConfirmRoutine != null)
            {
                StopCoroutine(_skipConfirmRoutine);
                _skipConfirmRoutine = null;
            }

            if (_skipButtonText != null)
            {
                _skipButtonText.text = SkipLabelDefault;
            }

            if (_skipButtonBackground != null && _defaultsCached)
            {
                _skipButtonBackground.color = _skipNormalColor;
            }
        }

        private IEnumerator SkipConfirmTimeoutRoutine()
        {
            float duration = Mathf.Max(0.1f, _skipConfirmDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            _skipConfirmRoutine = null;
            ResetSkipConfirm();
        }

        private void StopRecordFlashAndRestore()
        {
            if (_recordFlashRoutine != null)
            {
                StopCoroutine(_recordFlashRoutine);
                _recordFlashRoutine = null;
            }

            if (_recordValueText != null && _defaultsCached)
            {
                _recordValueText.color = _recordBaseColor;
                _recordValueText.rectTransform.localScale = _recordBaseScale;
            }
        }

        private IEnumerator RecordFlashRoutine()
        {
            float duration = Mathf.Max(0.1f, _recordFlashDuration);
            int blinks = Mathf.Max(1, _recordFlashBlinks);
            float peakScale = Mathf.Max(1f, _recordFlashScale);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float normalized = Mathf.Clamp01(elapsed / duration);
                float envelope = Mathf.Sin(normalized * Mathf.PI);
                float flash = Mathf.Abs(Mathf.Sin(normalized * blinks * Mathf.PI));
                float decay = 1f - (0.3f * normalized);

                float colorBlend = Mathf.Clamp01(flash * decay);
                Color peakColor = Color.Lerp(_recordFlashColor, _recordFlashHighlightColor, 0.35f * flash);
                Color currentColor = Color.Lerp(_recordBaseColor, peakColor, colorBlend);

                float scaleAmount = (0.45f * envelope) + (0.55f * flash * decay);
                float scale = Mathf.Lerp(1f, peakScale, Mathf.Clamp01(scaleAmount));

                if (_recordValueText != null)
                {
                    _recordValueText.color = currentColor;
                    _recordValueText.rectTransform.localScale = _recordBaseScale * scale;
                }

                yield return null;
            }

            _recordFlashRoutine = null;
            StopRecordFlashAndRestore();
        }
    }
}

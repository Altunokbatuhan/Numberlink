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

        [Header("Record Flash")]
        [SerializeField] private Color _recordFlashColor = new Color(0.95686275f, 0.3137255f, 0.3137255f, 1f);
        [SerializeField, Min(0.1f)] private float _recordFlashDuration = 0.9f;
        [SerializeField, Min(1)] private int _recordFlashBlinks = 3;
        [SerializeField, Min(1f)] private float _recordFlashScale = 1.22f;

        private bool _defaultsCached;
        private Color _recordBaseColor = Color.white;
        private Vector3 _recordBaseScale = Vector3.one;
        private Color _skipNormalColor = new Color(0.16470589f, 0.18431373f, 0.30980393f, 1f);

        private bool _isConfirmingSkip;
        private Coroutine _skipConfirmRoutine;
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

            if (GameEvents.HasState)
            {
                ApplyScore(GameEvents.CurrentScore);
                ApplyRecord(GameEvents.CurrentRecord);
                ApplyCombo(GameEvents.CurrentStreak, GameEvents.CurrentMultiplier, GameEvents.ComboEnabled);
            }
            else
            {
                ApplyScore(0);
                ApplyRecord(0);
                ApplyCombo(0, 1f, GameEvents.ComboEnabled);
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

            if (_skipButtonBackground != null)
            {
                _skipNormalColor = _skipButtonBackground.color;
            }

            _defaultsCached = true;
        }

        private void HandleScoreChanged(int score, int gained)
        {
            ApplyScore(score);
        }

        private void HandleRecordChanged(int record)
        {
            ApplyRecord(record);
        }

        private void HandleComboChanged(int streak, float multiplier, bool comboEnabled)
        {
            ApplyCombo(streak, multiplier, comboEnabled);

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

        private void ApplyScore(int score)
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

        private void ApplyCombo(int streak, float multiplier, bool comboEnabled)
        {
            bool visible = comboEnabled && streak >= 2;
            GameObject target = _comboContainer != null
                ? _comboContainer
                : (_comboText != null ? _comboText.gameObject : null);

            if (target != null)
            {
                target.SetActive(visible);
            }

            if (visible && _comboText != null)
            {
                _comboText.text = string.Format(CultureInfo.InvariantCulture, "x{0:0.0}", multiplier);
            }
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
                float wave = Mathf.Sin(normalized * blinks * Mathf.PI);
                float pulse = Mathf.Abs(wave);

                if (_recordValueText != null)
                {
                    _recordValueText.color = Color.Lerp(_recordBaseColor, _recordFlashColor, pulse);
                    float scale = Mathf.Lerp(1f, peakScale, pulse);
                    _recordValueText.rectTransform.localScale = _recordBaseScale * scale;
                }

                yield return null;
            }

            _recordFlashRoutine = null;
            StopRecordFlashAndRestore();
        }
    }
}

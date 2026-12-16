using UnityEngine;

namespace NumberLink.UI
{
    /// <summary>
    /// Attached to a cell's Visual child object. Reads coordinates from parent IGridCell
    /// and animates only this Transform's localPosition, localScale, and localRotation
    /// in response to GameEvents. All channels compose cleanly and never block input.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CellFeedback : MonoBehaviour
    {
        [Header("Drag Hold (Source Cell)")]
        [SerializeField, Min(1f)] private float _dragHoldScale = 1.07f;
        [SerializeField, Min(0f)] private float _dragHoldDuration = 0.07f;
        [SerializeField, Min(0f)] private float _dragReleaseDuration = 0.09f;

        [Header("Drag Snap (Target Cell)")]
        [SerializeField, Min(1f)] private float _snapScale = 1.06f;
        [SerializeField, Min(0f)] private float _snapInDuration = 0.10f;
        [SerializeField, Min(0f)] private float _snapOutDuration = 0.09f;
        [Tooltip("Subtle EaseOutBack overshoot factor for snap-in feel.")]
        [SerializeField, Min(0f)] private float _snapBackOvershoot = 1.25f;

        [Header("Bridge Rejected Shake")]
        [SerializeField, Min(0.05f)] private float _shakeDuration = 0.20f;
        [Tooltip("Shake amplitude as a fraction of the cell SpriteRenderer width.")]
        [SerializeField, Min(0f)] private float _shakeAmplitudeRatio = 0.12f;
        [Tooltip("Fallback shake amplitude in local units when no SpriteRenderer is found.")]
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.14f;
        [SerializeField, Min(1f)] private float _shakeOscillations = 2f;

        [Header("Cell Completed Pop")]
        [SerializeField, Min(0f)] private float _completeDelay = 0.04f;
        [SerializeField, Min(0.05f)] private float _completeDuration = 0.15f;
        [SerializeField, Min(1f)] private float _completeScale = 1.14f;
        [SerializeField] private float _completeRotationAngle = 7f;

        private IGridCell _gridCell;
        private SpriteRenderer _spriteRenderer;

        private bool _baseTransformCached;
        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalScale = Vector3.one;
        private Quaternion _baseLocalRotation = Quaternion.identity;

        // Position channel: BridgeRejected shake
        private bool _isShaking;
        private float _shakeElapsed;
        private float _activeShakeAmplitude;
        private float _currentShakeOffsetX;

        // Scale channel A: DragStarted / DragEnded
        private bool _dragAnimating;
        private float _dragElapsed;
        private float _dragDuration;
        private float _dragStartScale = 1f;
        private float _dragTargetScale = 1f;
        private bool _dragUseCubic;
        private float _currentDragScale = 1f;

        // Scale channel B: DragSnapped / DragUnsnapped (target cell)
        private bool _snapAnimating;
        private float _snapElapsed;
        private float _snapDuration;
        private float _snapStartScale = 1f;
        private float _snapTargetScale = 1f;
        private bool _snapUseBack;
        private float _currentSnapScale = 1f;

        // Scale + Rotation channel C: CellCompleted delayed pop
        private bool _isCompleting;
        private float _completeElapsed;
        private float _currentCompleteScale = 1f;
        private float _currentCompleteAngle;

        private void Awake()
        {
            CacheBaseTransform();
            ResolveGridCell();
            ResolveSpriteRenderer();
        }

        private void OnEnable()
        {
            CacheBaseTransform();
            ResolveGridCell();
            ResolveSpriteRenderer();

            GameEvents.DragStarted += HandleDragStarted;
            GameEvents.DragEnded += HandleDragEnded;
            GameEvents.DragSnapped += HandleDragSnapped;
            GameEvents.DragUnsnapped += HandleDragUnsnapped;
            GameEvents.BridgeRejected += HandleBridgeRejected;
            GameEvents.CellCompleted += HandleCellCompleted;
        }

        private void OnDisable()
        {
            GameEvents.DragStarted -= HandleDragStarted;
            GameEvents.DragEnded -= HandleDragEnded;
            GameEvents.DragSnapped -= HandleDragSnapped;
            GameEvents.DragUnsnapped -= HandleDragUnsnapped;
            GameEvents.BridgeRejected -= HandleBridgeRejected;
            GameEvents.CellCompleted -= HandleCellCompleted;

            StopAllAnimationsAndRestore();
        }

        private void Update()
        {
            if (!_isShaking && !_dragAnimating && !_snapAnimating && !_isCompleting)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;

            UpdateShake(dt);
            UpdateDragScale(dt);
            UpdateSnapScale(dt);
            UpdateCompletePop(dt);

            ApplyTransform();
        }

        private void UpdateShake(float dt)
        {
            if (!_isShaking)
            {
                return;
            }

            _shakeElapsed += dt;
            float duration = Mathf.Max(0.05f, _shakeDuration);

            if (_shakeElapsed >= duration)
            {
                _isShaking = false;
                _shakeElapsed = 0f;
                _currentShakeOffsetX = 0f;
                return;
            }

            float t = _shakeElapsed / duration;
            // Smooth cubic Hermite damping: strong initial excursion with soft zero-slope settle.
            float inv = 1f - t;
            float damping = inv * inv * (1f + 2f * t);
            _currentShakeOffsetX = Mathf.Sin(t * _shakeOscillations * Mathf.PI * 2f) * damping * _activeShakeAmplitude;
        }

        private void UpdateDragScale(float dt)
        {
            if (!_dragAnimating)
            {
                return;
            }

            _dragElapsed += dt;
            if (_dragDuration <= 0f || _dragElapsed >= _dragDuration)
            {
                _dragAnimating = false;
                _dragElapsed = 0f;
                _currentDragScale = _dragTargetScale;
                return;
            }

            float t = _dragElapsed / _dragDuration;
            float eased = _dragUseCubic ? EaseOutCubic(t) : EaseOutQuad(t);
            _currentDragScale = Mathf.LerpUnclamped(_dragStartScale, _dragTargetScale, eased);
        }

        private void UpdateSnapScale(float dt)
        {
            if (!_snapAnimating)
            {
                return;
            }

            _snapElapsed += dt;
            if (_snapDuration <= 0f || _snapElapsed >= _snapDuration)
            {
                _snapAnimating = false;
                _snapElapsed = 0f;
                _currentSnapScale = _snapTargetScale;
                return;
            }

            float t = _snapElapsed / _snapDuration;
            float eased = _snapUseBack ? EaseOutBack(t, _snapBackOvershoot) : EaseOutQuad(t);
            _currentSnapScale = Mathf.LerpUnclamped(_snapStartScale, _snapTargetScale, eased);
        }

        private void UpdateCompletePop(float dt)
        {
            if (!_isCompleting)
            {
                return;
            }

            _completeElapsed += dt;
            float delay = Mathf.Max(0f, _completeDelay);
            if (_completeElapsed < delay)
            {
                _currentCompleteScale = 1f;
                _currentCompleteAngle = 0f;
                return;
            }

            float duration = Mathf.Max(0.05f, _completeDuration);
            float popTime = _completeElapsed - delay;
            if (popTime >= duration)
            {
                _isCompleting = false;
                _completeElapsed = 0f;
                _currentCompleteScale = 1f;
                _currentCompleteAngle = 0f;
                return;
            }

            float t = popTime / duration;
            float pulse = Mathf.Sin(t * Mathf.PI);
            _currentCompleteScale = Mathf.Lerp(1f, Mathf.Max(1f, _completeScale), pulse);
            _currentCompleteAngle = _completeRotationAngle * pulse;
        }

        private void ApplyTransform()
        {
            if (!_baseTransformCached)
            {
                return;
            }

            transform.localPosition = Mathf.Approximately(_currentShakeOffsetX, 0f)
                ? _baseLocalPosition
                : _baseLocalPosition + new Vector3(_currentShakeOffsetX, 0f, 0f);

            float combinedScale = _currentDragScale * _currentSnapScale * _currentCompleteScale;
            transform.localScale = Mathf.Approximately(combinedScale, 1f)
                ? _baseLocalScale
                : _baseLocalScale * combinedScale;

            transform.localRotation = Mathf.Approximately(_currentCompleteAngle, 0f)
                ? _baseLocalRotation
                : _baseLocalRotation * Quaternion.Euler(0f, 0f, _currentCompleteAngle);
        }

        private void CacheBaseTransform()
        {
            if (_baseTransformCached)
            {
                return;
            }

            _baseLocalPosition = transform.localPosition;
            _baseLocalScale = transform.localScale;
            _baseLocalRotation = transform.localRotation;
            _baseTransformCached = true;
        }

        private void ResolveGridCell()
        {
            if (_gridCell != null && !(_gridCell is Object unityObj && unityObj == null))
            {
                return;
            }

            _gridCell = GetComponentInParent<IGridCell>();
        }

        private void ResolveSpriteRenderer()
        {
            if (_spriteRenderer != null)
            {
                return;
            }

            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private float ResolveShakeAmplitude()
        {
            ResolveSpriteRenderer();
            if (_spriteRenderer != null && TryGetSpriteWidth(_spriteRenderer, out float width))
            {
                return width * Mathf.Max(0f, _shakeAmplitudeRatio);
            }

            return Mathf.Max(0f, _shakeAmplitude);
        }

        private bool TryGetSpriteWidth(SpriteRenderer spriteRenderer, out float width)
        {
            float localWidth = spriteRenderer.drawMode == SpriteDrawMode.Simple
                ? (spriteRenderer.sprite != null ? spriteRenderer.sprite.bounds.size.x : 0f)
                : spriteRenderer.size.x;

            if (localWidth <= 0f)
            {
                width = 0f;
                return false;
            }

            float scaleX = Mathf.Abs(_baseLocalScale.x);
            Transform current = spriteRenderer.transform;
            while (current != null && current != transform)
            {
                scaleX *= Mathf.Abs(current.localScale.x);
                current = current.parent;
            }

            width = localWidth * scaleX;
            return width > 0f;
        }

        private bool IsOwnCell(int row, int col)
        {
            ResolveGridCell();
            return _gridCell != null && _gridCell.Row == row && _gridCell.Column == col;
        }

        private void HandleDragStarted(int row, int col)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            StartDragScaleTween(Mathf.Max(1f, _dragHoldScale), Mathf.Max(0f, _dragHoldDuration), useCubic: true);
        }

        private void HandleDragEnded(int row, int col)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            StartDragScaleTween(1f, Mathf.Max(0f, _dragReleaseDuration), useCubic: false);
        }

        private void HandleDragSnapped(int fromRow, int fromCol, int toRow, int toCol, int bridgeCount)
        {
            if (!isActiveAndEnabled || !IsOwnCell(toRow, toCol))
            {
                return;
            }

            CacheBaseTransform();
            StartSnapScaleTween(Mathf.Max(1f, _snapScale), Mathf.Max(0f, _snapInDuration), useBack: true);
        }

        private void HandleDragUnsnapped(int fromRow, int fromCol, int toRow, int toCol)
        {
            if (!isActiveAndEnabled || !IsOwnCell(toRow, toCol))
            {
                return;
            }

            CacheBaseTransform();
            StartSnapScaleTween(1f, Mathf.Max(0f, _snapOutDuration), useBack: false);
        }

        private void HandleBridgeRejected(int row, int col, BridgeRejectReason reason)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            _activeShakeAmplitude = ResolveShakeAmplitude();
            _shakeElapsed = 0f;
            _currentShakeOffsetX = 0f;
            _isShaking = true;
            ApplyTransform();
        }

        private void HandleCellCompleted(int row, int col)
        {
            if (!isActiveAndEnabled || !IsOwnCell(row, col))
            {
                return;
            }

            CacheBaseTransform();
            _completeElapsed = 0f;
            _currentCompleteScale = 1f;
            _currentCompleteAngle = 0f;
            _isCompleting = true;
            ApplyTransform();
        }

        private void StartDragScaleTween(float targetScale, float duration, bool useCubic)
        {
            _dragStartScale = _currentDragScale;
            _dragTargetScale = targetScale;
            _dragDuration = duration;
            _dragElapsed = 0f;
            _dragUseCubic = useCubic;

            if (duration <= 0f || Mathf.Approximately(_dragStartScale, _dragTargetScale))
            {
                _currentDragScale = _dragTargetScale;
                _dragAnimating = false;
                ApplyTransform();
                return;
            }

            _dragAnimating = true;
        }

        private void StartSnapScaleTween(float targetScale, float duration, bool useBack)
        {
            _snapStartScale = _currentSnapScale;
            _snapTargetScale = targetScale;
            _snapDuration = duration;
            _snapElapsed = 0f;
            _snapUseBack = useBack;

            if (duration <= 0f || Mathf.Approximately(_snapStartScale, _snapTargetScale))
            {
                _currentSnapScale = _snapTargetScale;
                _snapAnimating = false;
                ApplyTransform();
                return;
            }

            _snapAnimating = true;
        }

        private void StopAllAnimationsAndRestore()
        {
            _isShaking = false;
            _shakeElapsed = 0f;
            _currentShakeOffsetX = 0f;

            _dragAnimating = false;
            _dragElapsed = 0f;
            _dragStartScale = 1f;
            _dragTargetScale = 1f;
            _currentDragScale = 1f;

            _snapAnimating = false;
            _snapElapsed = 0f;
            _snapStartScale = 1f;
            _snapTargetScale = 1f;
            _currentSnapScale = 1f;

            _isCompleting = false;
            _completeElapsed = 0f;
            _currentCompleteScale = 1f;
            _currentCompleteAngle = 0f;

            if (_baseTransformCached)
            {
                transform.localPosition = _baseLocalPosition;
                transform.localScale = _baseLocalScale;
                transform.localRotation = _baseLocalRotation;
            }
        }

        private static float EaseOutQuad(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv;
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            float c1 = Mathf.Max(0f, overshoot);
            float c3 = c1 + 1f;
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
